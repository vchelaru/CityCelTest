using System.Diagnostics;
using System.Net;
using Online;
using Rtc;
using Xunit;

/// <summary>Two ends of a WebRTC channel in this process, with the offer and the answer handed over here. It needs datachannel.dll, which there is for Windows only, and a network of this computer, but no internet.</summary>
public class OnlineRtcTests
{
    static readonly SocketAddress Offers = new IPEndPoint(IPAddress.Parse("10.255.0.1"), 1).Serialize(), Answers = new IPEndPoint(IPAddress.Parse("10.255.0.2"), 2).Serialize();

    static void Until(Func<bool> done, string what)
    {
        for (var clock = Stopwatch.StartNew(); !done(); Thread.Sleep(1)) Assert.True(clock.Elapsed.TotalSeconds < 20, what);
    }

    /// <summary>a offered. Receive names b's end Answers at a, and a's end Offers at b.</summary>
    static (RtcWire A, RtcWire B) Pair()
    {
        var a = new RtcWire(Answers);
        Until(() => a.Says != null, "no offer: " + a.Ended);
        var b = new RtcWire(Offers, a.Says);
        Until(() => b.Says != null, "no answer: " + b.Ended);
        a.Hears(b.Says!);
        Until(() => a.Open && b.Open, $"no channel: {a.Ended}, {b.Ended}");
        return (a, b);
    }

    static byte[] Packet(int length, int seed) => [.. Enumerable.Range(0, length).Select(i => (byte)(i * 7 + seed))];

    static byte[]? Next(RtcWire wire, SocketAddress from, int room = 2048)
    {
        var bytes = new byte[room];
        int n = -1;
        for (var clock = Stopwatch.StartNew(); (n = wire.Receive(bytes, from)) < 0 && clock.Elapsed.TotalSeconds < 5;) Thread.Sleep(1);
        return n < 0 ? null : bytes[..n];
    }

    [Fact]
    public void Packets_of_1200_bytes_arrive_whole_both_ways_and_name_the_other_end()
    {
        if (!OperatingSystem.IsWindows()) return;
        var (a, b) = Pair();
        using var _ = a; using var __ = b;
        var from = new SocketAddress(System.Net.Sockets.AddressFamily.InterNetwork);
        for (int i = 0; i < 20; i++)
        {
            a.Send(Packet(Link.Packet, i), Answers);
            Assert.Equal(Packet(Link.Packet, i), Next(b, from));
            Assert.Equal(Offers, from);
            b.Send(Packet(Link.Packet, i + 100), Offers);
            Assert.Equal(Packet(Link.Packet, i + 100), Next(a, from));
            Assert.Equal(Answers, from);
        }
        Assert.Equal(-1, a.Receive(new byte[2048], from));
    }

    [Fact]
    public void A_packet_that_is_too_long_is_an_empty_one_and_the_next_still_comes()
    {
        if (!OperatingSystem.IsWindows()) return;
        var (a, b) = Pair();
        using var _ = a; using var __ = b;
        var from = new SocketAddress(System.Net.Sockets.AddressFamily.InterNetwork);
        a.Send(Packet(4000, 1), Answers);
        a.Send(Packet(100, 2), Answers);
        Assert.Empty(Next(b, from)!);
        Assert.Equal(Packet(100, 2), Next(b, from));
    }

    [Fact]
    public void Before_the_channel_is_open_nothing_is_sent_and_nothing_comes()
    {
        if (!OperatingSystem.IsWindows()) return;
        using var a = new RtcWire(Answers);
        a.Send(Packet(100, 1), Answers);
        Assert.Equal(-1, a.Receive(new byte[2048], new SocketAddress(System.Net.Sockets.AddressFamily.InterNetwork)));
        Assert.False(a.Open);
        Assert.Null(a.Ended);
    }

    [Fact]
    public void When_one_end_closes_the_other_has_ended_and_takes_what_is_sent_without_a_word()
    {
        if (!OperatingSystem.IsWindows()) return;
        var (a, b) = Pair();
        using var _ = b;
        a.Dispose();
        Until(() => b.Ended != null, "b never noticed");
        Assert.False(b.Open);
        b.Send(Packet(100, 1), Offers);
        a.Send(Packet(100, 1), Answers);
        Assert.NotNull(a.Ended);
    }

    [Fact]
    public void An_offer_that_is_none_ends_the_wire()
    {
        if (!OperatingSystem.IsWindows()) return;
        using var b = new RtcWire(Offers, "this is no offer");
        Assert.NotNull(b.Ended);
        Assert.False(b.Open);
    }
}
