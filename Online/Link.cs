using System.Net;

namespace Online;

/// <summary>What a packet begins with.</summary>
enum Packet : byte { Ask = 1, Welcome, Refuse, Data, Bye, Search, Found }

/// <summary>What a part of a Data packet is.</summary>
enum Section : byte { Message = 1, Pose, Traffic }

/// <summary>One connection between two computers: messages that all arrive once and in their order, and beside them whatever is only good while it is new.</summary>
sealed class Link(IWire wire, SocketAddress to, ulong token)
{
    /// <summary>Bytes: what every network takes in one piece.</summary>
    public const int Packet = 1200, LongestMessage = 1000;
    /// <summary>So many messages may wait. Who doesn't take them is gone.</summary>
    const int Most = 8192, Ahead = 1024;
    const double Again = .15;                                           // s until a message is sent again that nobody has confirmed

    public readonly SocketAddress To = to;
    public readonly ulong Token = token;
    readonly List<(byte[] Bytes, double Sent)> _out = [];               // that aren't confirmed, from number _first on
    ushort _first, _expects;
    readonly byte[] _packet = new byte[Packet];
    public double Heard;
    /// <summary>Seconds that a packet takes, one way.</summary>
    public double Delay { get; private set; }
    const int KeptBack = 100;                                           // ms longer than the fastest, from which on a packet says nothing about the way
    readonly int[] _ahead = new int[64];                                // of the last packets, see Held: 2 s, after which a way that has become longer is the way
    int _heard;
    uint _theirs;                                                       // the time in the last packet that came, and when that was
    double _came;
    public bool Full => _out.Count > Most;
    /// <summary>For measurements: with the 28 bytes that UDP adds.</summary>
    public long Sent { get; private set; }

    public void Say(byte[] message) => _out.Add((message, double.NegativeInfinity));

    /// <summary>loose: whole sections, see Put.</summary>
    public void Send(double now, ReadOnlySpan<byte> loose)
    {
        int next = 0;
        bool lost = _out.Count > 0 && now - _out[0].Sent >= Again;       // then all after it came too early to be taken, and are sent again with it. Each at its own time, they would come too early every time
        do                                                              // more than one packet only while there are many messages
        {
            var w = new Writer(_packet);
            w.Byte((byte)Online.Packet.Data);
            w.Long(Token);
            w.Short(_expects);
            w.Int((uint)(long)(now * 1000) | 1);                         // 0: none
            w.Int(_theirs);
            w.Short((ushort)Math.Clamp((now - _came) * 1000, 0, ushort.MaxValue));
            w.Bytes(loose);
            loose = default;
            for (; next < Math.Min(_out.Count, Ahead); next++)
            {
                var (bytes, sent) = _out[next];
                if (!lost && now - sent < Again) continue;
                if (w.Left < bytes.Length + 5) break;
                w.Byte((byte)Section.Message);
                w.Short((ushort)(bytes.Length + 2));
                w.Short((ushort)(_first + next));
                w.Bytes(bytes);
                _out[next] = (bytes, now);
            }
            Raw(w.Written);
        }
        while (next < Math.Min(_out.Count, Ahead) && next < 64);
    }

    /// <summary>Only that this computer is still there: a packet without sections and times. Any thread may call it. Sent doesn't count it. repeats: the wire sends it, see IWire.Repeats.</summary>
    public void Lives(bool repeats = false)
    {
        var w = new Writer(stackalloc byte[21]);
        w.Byte((byte)Online.Packet.Data);
        w.Long(Token);
        w.Short(_expects);
        w.Int(0);
        w.Int(0);
        w.Short(0);
        if (repeats) wire.Repeats(w.Written, To); else wire.Send(w.Written, To);
    }

    public void Raw(ReadOnlySpan<byte> packet)
    {
        wire.Send(packet, To);
        Sent += packet.Length + 28;
    }

    public void Bye()
    {
        var w = new Writer(_packet);
        w.Byte((byte)Online.Packet.Bye);
        w.Long(Token);
        for (int i = 0; i < 3; i++) Raw(w.Written);
    }

    /// <summary>What follows the token.</summary>
    public void Confirm(ref Reader r, double now)
    {
        int confirmed = (ushort)(r.Short() - _first);
        var (theirs, own, waited) = (r.Int(), r.Int(), r.Short());
        if (!r.Ok) return;
        uint here = (uint)(long)(now * 1000);
        bool held = theirs != 0 && Held((int)(here - theirs));
        // an older one than the last is not answered either: the other end would take the time between the two for the way
        if (theirs == 0 || !held && (_theirs == 0 || (int)(theirs - _theirs) > 0)) (_theirs, _came) = (theirs, now);
        int took = (int)(here - own - waited);
        if (!held && own != 0 && took is >= -2 and < 2000) Delay += (Math.Max(took, 0) / 2000.0 - Delay) * .05;
        if (!r.Ok || confirmed > _out.Count) return;                    // of an older packet
        _out.RemoveRange(0, confirmed);
        _first += (ushort)confirmed;
    }

    /// <summary>Whether this packet was kept somewhere on its way: it took much longer than the fastest of the last ones. A channel does that after a gap in the line, where UDP loses,
    /// and a computer that stood still finds such packets waiting. They say nothing about how long the way is.</summary>
    /// <param name="ahead">ms from the clock there, when it was sent, to the clock here now.</param>
    bool Held(int ahead)
    {
        int least = int.MaxValue;
        for (int i = Math.Min(_heard, _ahead.Length) - 1; i >= 0; i--) least = Math.Min(least, _ahead[i]);
        _ahead[_heard++ % _ahead.Length] = ahead;
        return ahead - (long)least > KeptBack;
    }

    /// <summary>The message in a section, if it is the next one.</summary>
    public bool Next(ReadOnlySpan<byte> section, out ReadOnlySpan<byte> message)
    {
        message = default;
        var r = new Reader(section);
        if (r.Short() != _expects || !r.Ok) return false;
        _expects++;
        message = section[2..];
        return true;
    }

    /// <summary>Adds a section that may get lost.</summary>
    public static void Put(ref Writer to, Section kind, scoped ReadOnlySpan<byte> bytes)
    {
        to.Byte((byte)kind);
        to.Short((ushort)bytes.Length);
        to.Bytes(bytes);
    }
}
