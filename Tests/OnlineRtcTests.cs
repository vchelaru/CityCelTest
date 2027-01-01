using System.Diagnostics;
using System.Net;
using Online;
using Rtc;
using Xunit;

/// <summary>Two ends of a WebRTC channel in this process, with the offer and the answer handed over here. It needs libdatachannel, which is in Rtc/ for Windows and for Macs with Apple's chip, and a network of this computer, but no internet.</summary>
public class OnlineRtcTests
{
    /// <summary>Where Rtc/ brings the library. There a missing one fails the tests; elsewhere they return at once.</summary>
    public static bool Here => OperatingSystem.IsWindows() || OperatingSystem.IsMacOS() && System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture == System.Runtime.InteropServices.Architecture.Arm64;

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
        if (!Here) return;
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
        if (!Here) return;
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
        if (!Here) return;
        using var a = new RtcWire(Answers);
        a.Send(Packet(100, 1), Answers);
        Assert.Equal(-1, a.Receive(new byte[2048], new SocketAddress(System.Net.Sockets.AddressFamily.InterNetwork)));
        Assert.False(a.Open);
        Assert.Null(a.Ended);
    }

    [Fact]
    public void When_one_end_closes_the_other_has_ended_and_takes_what_is_sent_without_a_word()
    {
        if (!Here) return;
        var (a, b) = Pair();
        using var _ = b;
        a.Dispose();
        Until(() => b.Ended != null, "b never noticed");
        Assert.False(b.Open);
        b.Send(Packet(100, 1), Offers);
        a.Send(Packet(100, 1), Answers);
        Assert.NotNull(a.Ended);
    }

    /// <summary>As the game does it: who joins offers, and the host's end of the channel goes to its wires under a made-up address.</summary>
    static RtcWire Joins(Wires wires, int channel)
    {
        var guest = new RtcWire(Wires.Address(0));
        Until(() => guest.Says != null, "no offer: " + guest.Ended);
        var host = new RtcWire(Wires.Address(channel), guest.Says);
        wires.Add(Wires.Address(channel), host);
        Until(() => host.Says != null, "no answer: " + host.Ended);
        guest.Hears(host.Says!);
        Until(() => guest.Open && host.Open, $"no channel: {guest.Ended}, {host.Ended}");
        return guest;
    }

    [Fact]
    public void A_host_and_two_guests_play_through_channels_and_one_whose_channel_closes_comes_back_into_its_old_place()
    {
        if (!Here) return;
        var clock = Stopwatch.StartNew();
        var log = new List<string>();
        var wires = new Wires(new OnlineTests.Net().Wire(1)) { Log = log.Add };
        using var host = new Host(wires, OnlineTests.Files, "");
        var all = new List<Party> { host };
        Joining Guest(int channel, ulong who, string? code = null)
        {
            var guest = new Joining(Joins(wires, channel), Wires.Address(0), code ?? host.Code, OnlineTests.Files, "", who);
            all.Add(guest);
            return guest;
        }
        void Play(Func<bool> done, string what) => Until(() =>
        {
            foreach (var p in all)
            {
                p.Drives(new(5000 + clock.Elapsed.TotalSeconds, -3000 + p.Number, 3, 0, 0, 0, default, new(1, 0, 0), 0, 0, 0, default, 0, false, 0));
                p.Step(clock.Elapsed.TotalSeconds);
            }
            return done();
        }, what + "\n" + string.Join("\n", log));

        var wrong = Guest(1, 5, "AAAAAAAA");
        Play(() => wrong.Over == Why.Code, "the wrong code was not refused");         // inside the channel, where nobody but the two ends reads
        all.Remove(wrong);
        wrong.Dispose();
        using var a = Guest(2, 7);
        var b = Guest(3, 8);
        Play(() => all.All(p => p.There.Count() == 3 && p.There.All(o => o.Number == p.Number || o.Car.Any)), "not all three see each other");
        int place = b.Number;                                           // 1 or 2: whose question came first
        Assert.Equal(3 - place, a.Number);

        all.Remove(b);
        b.Dispose();                                                    // and its end of the channel with it
        Play(() => wires.Count == 1 && host[place] == null, "the channel of the guest that left was not closed");
        using var back = Guest(4, 8);
        Play(() => back.Joined && host[place]?.Car.Any == true && a[place]?.Car.Any == true, "it didn't come back");
        Assert.Equal(place, back.Number);
        Assert.Equal((Why.None, Why.None), (a.Over, host.Over));
        Assert.Equal(2, wires.Count);
    }

    [Fact]
    public void An_offer_that_is_none_ends_the_wire()
    {
        if (!Here) return;
        using var b = new RtcWire(Offers, "this is no offer");
        Assert.NotNull(b.Ended);
        Assert.False(b.Open);
    }
}
