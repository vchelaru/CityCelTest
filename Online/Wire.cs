using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using System.Numerics;
using System.Text;

namespace Online;

/// <summary>Writes a packet. What doesn't fit is left out, and Fits says so.</summary>
public ref struct Writer(Span<byte> to)
{
    readonly Span<byte> _to = to;
    public int Count { get; private set; }
    public bool Fits { get; private set; } = true;
    public readonly ReadOnlySpan<byte> Written => _to[..Count];
    public readonly int Left => _to.Length - Count;

    Span<byte> Next(int n)
    {
        if (n > Left) { Fits = false; return new byte[n]; }
        Count += n;
        return _to[(Count - n)..Count];
    }

    public void Byte(int v) => Next(1)[0] = (byte)v;
    public void Short(ushort v) => BinaryPrimitives.WriteUInt16LittleEndian(Next(2), v);
    public void Int(uint v) => BinaryPrimitives.WriteUInt32LittleEndian(Next(4), v);
    public void Long(ulong v) => BinaryPrimitives.WriteUInt64LittleEndian(Next(8), v);
    public void Float(float v) => BinaryPrimitives.WriteSingleLittleEndian(Next(4), v);
    public void Vector(Vector3 v) { Float(v.X); Float(v.Y); Float(v.Z); }
    public void Bytes(scoped ReadOnlySpan<byte> v) => v.CopyTo(Next(v.Length));
    /// <summary>In steps of 1/per, and no more than 16 bits hold.</summary>
    public void Small(float v, float per) => Short((ushort)(short)Math.Clamp(MathF.Round(v * per), short.MinValue, short.MaxValue));
    /// <summary>In 65536 parts of a turn.</summary>
    public void Angle(float v) => Short((ushort)(int)MathF.Round(MathF.IEEERemainder(v, MathF.Tau) / MathF.Tau * 65536));

    public void Text(string v)
    {
        var bytes = Encoding.UTF8.GetBytes(v).AsSpan();
        bytes = bytes[..Math.Min(bytes.Length, 255)];
        Byte(bytes.Length);
        Bytes(bytes);
    }
}

/// <summary>Reads what somebody sent, who may be anybody. When something is missing or no number, it gives zeros and Ok is false from then on.</summary>
public ref struct Reader(ReadOnlySpan<byte> from)
{
    ReadOnlySpan<byte> _from = from;
    public bool Ok { get; private set; } = true;
    public readonly int Left => _from.Length;

    public ReadOnlySpan<byte> Bytes(int n)
    {
        if (n > _from.Length) { _from = default; Ok = false; return new byte[Math.Min(n, 256)]; }
        var bytes = _from[..n];
        _from = _from[n..];
        return bytes;
    }

    public byte Byte() => Bytes(1)[0];
    public ushort Short() => BinaryPrimitives.ReadUInt16LittleEndian(Bytes(2));
    public uint Int() => BinaryPrimitives.ReadUInt32LittleEndian(Bytes(4));
    public ulong Long() => BinaryPrimitives.ReadUInt64LittleEndian(Bytes(8));
    public float Small(float per) => (short)Short() / per;
    public float Angle() => (short)Short() * (MathF.Tau / 65536);
    public Vector3 Vector(float most) => new(Float(most), Float(most), Float(most));

    /// <summary>most: a larger one is wrong, and so is one that is no number.</summary>
    public float Float(float most)
    {
        float v = BinaryPrimitives.ReadSingleLittleEndian(Bytes(4));
        if (MathF.Abs(v) <= most) return v;
        Ok = false;
        return 0;
    }

    /// <summary>What was read can't be.</summary>
    public void Wrong() => Ok = false;

    /// <summary>most: bytes. A longer one is cut there, and what follows it is read all the same.</summary>
    public string Text(int most)
    {
        var bytes = Bytes(Byte());
        return Encoding.UTF8.GetString(bytes[..Math.Min(bytes.Length, most)]);
    }
}

/// <summary>Carries packets, which may get lost, come twice or in another order.</summary>
public interface IWire : IDisposable
{
    void Send(ReadOnlySpan<byte> packet, SocketAddress to);
    /// <summary>The next packet that has come, or -1. from: is overwritten.</summary>
    int Receive(Span<byte> packet, SocketAddress from);
    /// <summary>What the system said to the last packet that was sent.</summary>
    SocketError Error => SocketError.Success;
    /// <summary>For a program with one thread, which a browser doesn't call while its page is in the background: from now on the wire sends this packet by itself whenever nothing else was sent for a while. Other wires need no such thing.</summary>
    void Repeats(ReadOnlySpan<byte> packet, SocketAddress to) { }
}

/// <summary>Hears only computers in the same house, for a game whose code can be guessed.</summary>
public sealed class HomeWire(IWire wire, Func<Home> home) : IWire
{
    public void Send(ReadOnlySpan<byte> packet, SocketAddress to) => wire.Send(packet, to);

    public int Receive(Span<byte> packet, SocketAddress from)
    {
        int n = wire.Receive(packet, from);
        return n <= 0 || home().Has(from) ? n : 0;                          // as an empty one, which nobody takes
    }

    public SocketError Error => wire.Error;
    public void Dispose() => wire.Dispose();
}

/// <summary>A UDP socket.</summary>
public sealed class UdpWire : IWire
{
    readonly Socket _socket = new(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp) { Blocking = false };

    public SocketError Error { get; private set; }

    /// <summary>at: where others can reach it. Port 0: any that is free. toAll: it may send to a whole network.</summary>
    public UdpWire(IPEndPoint at, bool toAll = false)
    {
        try
        {
            const int ignoreUnreachable = -1744830452;                 // SIO_UDP_CONNRESET: on Windows one player who is gone would break the receiving from all
            if (OperatingSystem.IsWindows()) _socket.IOControl(ignoreUnreachable, [0], null);
            _socket.EnableBroadcast = toAll;
            _socket.Bind(at);
        }
        catch { _socket.Dispose(); throw; }
    }

    public int Port => ((IPEndPoint)_socket.LocalEndPoint!).Port;

    public void Send(ReadOnlySpan<byte> packet, SocketAddress to)
    {
        try
        {
            _socket.SendTo(packet, SocketFlags.None, to);
            Error = SocketError.Success;
        }
        catch (SocketException e) { Error = e.SocketErrorCode; }                                    // as if it had got lost on the way
    }

    public int Receive(Span<byte> packet, SocketAddress from)
    {
        // not Available: that is 0 on Linux for an empty packet, which would then stay in front of all others
        try { return _socket.Poll(0, SelectMode.SelectRead) ? _socket.ReceiveFrom(packet, SocketFlags.None, from) : -1; }
        catch (SocketException e) when (e.SocketErrorCode == SocketError.WouldBlock) { return -1; }
        catch (SocketException) { return 0; }                           // too long, or an old one that didn't arrive
    }

    public void Dispose() => _socket.Dispose();
}
