using System.Diagnostics;
using System.Net;
using System.Net.Sockets;

namespace Online;

/// <summary>A wire to one other computer, which opens a while after it is made and may end by itself.</summary>
public interface IChannel : IWire
{
    bool Open { get; }
    /// <summary>Why it is over, or null.</summary>
    string? Ended { get; }
}

/// <summary>
/// The wire of a host whose guests come two ways: by UDP, as at home, and through a channel each (Rtc/RtcWire.cs), for those in the internet. A channel has a made-up address, see Address,
/// which its packets come from and which the host sends to. No home has such an address, so these guests always need the code.
/// A channel is closed and freed when it has ended, or when nothing came through it for as long as Party.Silence: then the host has given up that guest too.
/// Send may be called from any thread, everything else is for the one that calls Receive.
/// </summary>
/// <param name="clock">Seconds, for tests. Null: the real time.</param>
public sealed class Wires(IWire udp, Func<double>? clock = null) : IWire
{
    /// <summary>Seconds that a channel may take until its first packet comes.</summary>
    public const double Opens = 30;

    sealed class One(SocketAddress at, IChannel wire, double since)
    {
        public readonly SocketAddress At = at;
        public readonly IChannel Wire = wire;
        public readonly double Since = since;
        public double Heard = double.NaN;                               // none yet
        public bool Open;
    }

    volatile One[] _all = [];                                           // never changed, only replaced: Send reads it from another thread
    int _next;                                                          // where Receive looks first, so that no wire keeps the others waiting
    readonly long _began = Stopwatch.GetTimestamp();

    /// <summary>For the recording: when a channel is added, opens and is closed, and why.</summary>
    public Action<string>? Log { get; set; }
    /// <summary>Channels that are there, open or not yet.</summary>
    public int Count => _all.Length;
    public SocketError Error => udp.Error;

    double Now => clock?.Invoke() ?? Stopwatch.GetElapsedTime(_began).TotalSeconds;

    /// <summary>The address of channel n: 240.0.0.0 and up, which are no computer's, and which no Home has. 0 is the host's, for a guest.</summary>
    public static SocketAddress Address(int n) => new IPEndPoint(new IPAddress([240, (byte)(n >> 16), (byte)(n >> 8), (byte)n]), 1).Serialize();
    static bool MadeUp(SocketAddress a) => a.Family == AddressFamily.InterNetwork && a.Buffer.Span[4] == 240;

    /// <summary>From now on what comes through it comes from this address. The wire is disposed here when it is over.</summary>
    public void Add(SocketAddress at, IChannel wire)
    {
        _all = [.. _all, new(at, wire, Now)];
        Log?.Invoke($"wire added at={Home.Text(at)} channels={_all.Length}");
    }

    public void Send(ReadOnlySpan<byte> packet, SocketAddress to)
    {
        if (!MadeUp(to)) { udp.Send(packet, to); return; }
        foreach (var one in _all) if (one.At.Equals(to)) { one.Wire.Send(packet, to); return; }         // to a channel that is gone: as if it had got lost
    }

    public int Receive(Span<byte> packet, SocketAddress from)
    {
        var all = _all;
        for (int i = 0; i <= all.Length; i++)
        {
            int k = (_next + i) % (all.Length + 1);
            int n = k == all.Length ? udp.Receive(packet, from) : all[k].Wire.Receive(packet, from);
            if (n < 0) continue;
            if (k < all.Length) all[k].Heard = Now;
            _next = k + 1;
            return n;
        }
        if (all.Length > 0) Tidy(all);
        return -1;
    }

    void Tidy(One[] all)
    {
        double now = Now;
        foreach (var one in all)
        {
            if (!one.Open && one.Wire.Open)
            {
                one.Open = true;
                Log?.Invoke($"wire opens at={Home.Text(one.At)} after={now - one.Since:F2}");
            }
            string? why = one.Wire.Ended ?? (double.IsNaN(one.Heard) ? now - one.Since > Opens ? $"nothing came for {Opens:0} s" : null : now - one.Heard > Party.Silence ? $"silent for {Party.Silence:0} s" : null);
            if (why == null) continue;
            bool said = one.Wire.Ended != null;                            // before it is disposed, which ends it too
            _all = [.. _all.Where(o => o != one)];
            one.Wire.Dispose();
            Log?.Invoke(FormattableString.Invariant($"wire closed at={Home.Text(one.At)} why={why} open={(one.Open ? "yes" : "never")} by={(said ? "channel" : "silence")} heard={(double.IsNaN(one.Heard) ? "never" : $"{now - one.Heard:F1}")} lasted={now - one.Since:F0} channels={_all.Length}"));
        }
    }

    public void Dispose()
    {
        foreach (var one in _all) one.Wire.Dispose();
        _all = [];
        udp.Dispose();
    }
}
