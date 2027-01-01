using System.Net;
using Online;
using Xunit;

/// <summary>A host whose guests come by UDP and through channels at once (Online/Wires.cs), with channels that are made up here, and packets that come late. Time is made up too.</summary>
public class OnlineWiresTests
{
    /// <summary>Two ends of a channel in memory. Cut: nothing arrives any more, and neither end hears of it.</summary>
    sealed class Pipe(SocketAddress guestAt)
    {
        public bool Cut;
        readonly Queue<byte[]>[] _to = [new(), new()];
        public End Host => field ??= new(this, 0, guestAt);
        public End Guest => field ??= new(this, 1, Wires.Address(0));

        public sealed class End(Pipe pipe, int side, SocketAddress other) : IChannel
        {
            public bool Open { get; set; } = true;
            public string? Ended { get; set; }
            public bool Disposed { get; private set; }
            public void Send(ReadOnlySpan<byte> packet, SocketAddress to)
            {
                Assert.Equal(other, to);
                if (!pipe.Cut && Open && Ended == null) pipe._to[1 - side].Enqueue(packet.ToArray());
            }
            public int Receive(Span<byte> packet, SocketAddress from)
            {
                if (pipe.Cut) pipe._to[side].Clear();
                if (!pipe._to[side].TryDequeue(out var bytes)) return -1;
                bytes.CopyTo(packet);
                other.Buffer.Span[..other.Size].CopyTo(from.Buffer.Span);
                return bytes.Length;
            }
            public void Dispose() => (Disposed, Ended) = (true, Ended ?? "closed here");
        }
    }

    sealed class Game
    {
        public readonly OnlineTests.Net Net = new(.01);
        public readonly Wires Wires;
        public readonly Host Host;
        public readonly List<string> Log = [];
        public readonly List<Party> All = [];
        int _channels;

        public Game()
        {
            Wires = new(Net.Wire(1), () => Net.Now) { Log = Log.Add };
            All.Add(Host = new(Wires, OnlineTests.Files, "") { Home = new([], []) });         // a home that all of 127, 10 and 192.168 are in
        }

        public (Joining Guest, Pipe Pipe) Channel(ulong who, string? code = null)
        {
            var pipe = new Pipe(Wires.Address(++_channels));
            Wires.Add(Wires.Address(_channels), pipe.Host);
            var guest = new Joining(pipe.Guest, Wires.Address(0), code ?? Host.Code, OnlineTests.Files, "", who);
            All.Add(guest);
            return (guest, pipe);
        }

        public void Run(double seconds)
        {
            for (double end = Net.Now + seconds; Net.Now < end; Net.Now += 1 / 60.0)
                foreach (var p in All)
                {
                    p.Drives(At(p.Number, Net.Now));
                    p.Step(Net.Now);
                }
        }
    }

    static Pose At(int player, double t) => new(5000 + 20 * t, -3000 + 10 * player, 3, 0, 0, 0, default, new(20, 0, 0), 0, 0, 0, default, 0, false, 0);

    [Fact]
    public void No_home_has_the_address_of_a_channel()
    {
        var everything = new Home([new("all", IPAddress.Parse("10.0.0.1"), IPAddress.Parse("255.0.0.0"), true), new("more", IPAddress.Parse("192.168.1.2"), IPAddress.Parse("255.255.255.0"), true)], []);
        for (int n = 0; n < 70000; n += 333) Assert.False(everything.Has(Wires.Address(n)));
        Assert.NotEqual(Wires.Address(1), Wires.Address(257));
    }

    [Fact]
    public void A_guest_by_udp_and_two_through_channels_play_in_one_game_and_only_those_at_home_need_no_code()
    {
        var game = new Game();
        var udp = OnlineTests.Join(game.Net, game.Host, 2, code: "");
        game.All.Add(udp);
        var (wrong, _) = game.Channel(7, "");
        game.Run(1);
        Assert.True(udp.Joined);
        Assert.Equal(Why.Code, wrong.Over);
        game.All.Remove(wrong);

        var (a, _) = game.Channel(8);
        game.Run(1);
        Assert.True(a.Joined);
        Assert.Equal([0, 1, 2], game.Host.There.Select(p => p.Number));
        foreach (var p in game.All)
            foreach (var other in p.There.Where(o => o.Number != p.Number))
            {
                Assert.True(other.Car.Any, $"{p.Number} has nothing of {other.Number}");
                Assert.InRange(other.Car.Newest.X, At(0, game.Net.Now - .2).X, At(0, game.Net.Now).X);
                Assert.Equal(At(other.Number, 0).Y, other.Car.Newest.Y);
            }
        Assert.Equal(System.Net.Sockets.SocketError.Success, game.Wires.Error);
    }

    [Fact]
    public void A_guest_whose_channel_is_dead_comes_back_through_a_new_one_into_its_old_place_and_the_dead_one_is_closed_after_the_silence()
    {
        var game = new Game();
        var (a, _) = game.Channel(7);
        game.Run(.5);
        var (b, dead) = game.Channel(8);
        game.Run(1);
        Assert.Equal((1, 2), (a.Number, b.Number));

        dead.Cut = true;
        game.All.Remove(b);
        game.Run(1);
        var (back, line) = game.Channel(8);
        game.Run(1);
        Assert.Equal((2, true, 3), (back.Number, back.Joined, game.Wires.Count));
        game.Run(Party.Silence - 2.5);
        Assert.False(dead.Host.Disposed);
        game.Run(1);
        Assert.True(dead.Host.Disposed);
        Assert.Equal(2, game.Wires.Count);
        // the recording tells a silence from a channel that said it is over, and how long ago the last packet came
        Assert.Contains(game.Log, l => l.StartsWith("wire closed at=240.0.0.2:1 why=silent") && l.Contains(" by=silence heard=") && !l.Contains("heard=never"));
        Assert.Equal((Why.None, Why.None), (a.Over, back.Over));
        Assert.InRange(game.Host[2]!.Car.Newest.X, At(0, game.Net.Now - .2).X, At(0, game.Net.Now).X);

        line.Cut = true;                                                // and one that stays away: the host gives it up, and then its channel
        game.Run(Party.Silence + 1.5);
        Assert.Equal(Why.Lost, back.Over);
        Assert.Null(game.Host[2]);
        Assert.True(line.Host.Disposed);
        Assert.Equal(1, game.Wires.Count);
        game.All.Remove(back);
        var (again, _) = game.Channel(8);
        game.Run(1);
        Assert.Equal((2, true), (again.Number, again.Joined));
    }

    [Fact]
    public void A_channel_that_has_ended_is_closed_at_once_and_one_that_never_says_anything_after_half_a_minute()
    {
        var game = new Game();
        var (a, line) = game.Channel(7);
        var never = new Pipe(Wires.Address(50)) { Cut = true };
        never.Host.Open = false;
        game.Wires.Add(Wires.Address(50), never.Host);
        game.Run(1);
        line.Host.Ended = "the connection failed";
        game.Run(.1);
        Assert.True(line.Host.Disposed);
        Assert.Contains(game.Log, l => l.StartsWith("wire closed at=240.0.0.1:1 why=the connection failed open=yes by=channel heard=") && l.EndsWith(" channels=1"));
        game.Host.Step(game.Net.Now);                                   // what it still sends there goes nowhere, and not into the UDP socket
        Assert.Equal(1, game.Wires.Count);

        game.All.Remove(a);
        game.Run(Wires.Opens - 2);
        Assert.False(never.Host.Disposed);
        game.Run(2);
        Assert.True(never.Host.Disposed);
        Assert.Contains(game.Log, l => l.StartsWith("wire closed at=240.0.0.50:1 why=nothing came") && l.Contains("open=never by=silence heard=never"));
        Assert.Equal(0, game.Wires.Count);
    }

    // ------------------------------------------------------------ late packets
    /// <summary>A line that takes 10 ms, and can keep what goes one way until later, as a channel does after a gap.</summary>
    sealed class Line : IWire
    {
        public readonly List<(double At, byte[] Bytes, SocketAddress To)> On = [];
        public double Now, KeptUntil;
        public SocketAddress? Keeps;                                    // what goes there
        public void Send(ReadOnlySpan<byte> packet, SocketAddress to) => On.Add((to.Equals(Keeps) && Now < KeptUntil ? KeptUntil : Now + .01, packet.ToArray(), to));
        public int Receive(Span<byte> packet, SocketAddress from) => -1;
        public void Dispose() { }
    }

    [Fact]
    public void Packets_that_were_kept_back_on_their_way_dont_make_the_way_seem_longer()
    {
        var line = new Line { Now = 100 };
        var (atA, atB) = (OnlineTests.Net.Address(1), OnlineTests.Net.Address(2));
        Link a = new(line, atB, 5), b = new(line, atA, 5);
        double longest = 0;
        void Run(double seconds, bool watch)
        {
            for (int ms = 0; ms < seconds * 1000; ms++, line.Now += .001)
            {
                foreach (var p in line.On.Where(p => p.At <= line.Now).ToArray())
                {
                    line.On.Remove(p);
                    var r = new Reader(p.Bytes);
                    r.Byte();
                    r.Long();
                    (p.To.Equals(atA) ? a : b).Confirm(ref r, line.Now + (p.To.Equals(atA) ? 0 : 5000));            // b's clock is another one
                }
                if (ms % 33 == 0) { a.Send(line.Now, default); b.Send(line.Now + 5000, default); }
                if (watch) longest = Math.Max(longest, Math.Max(a.Delay, b.Delay));
            }
        }
        Run(4, false);
        Assert.InRange(a.Delay, .009, .012);
        Assert.InRange(b.Delay, .009, .012);
        (line.Keeps, line.KeptUntil) = (atA, line.Now + 1);              // what b sends comes a second later at most, all at once
        Run(3, true);
        Assert.InRange(longest, .009, .015);

        (line.Keeps, line.KeptUntil) = (atB, line.Now + 1);
        Run(3, true);
        Assert.InRange(longest, .009, .015);
    }

    /// <summary>Every packet up to a second late, so most come after a newer one. Only where the car went counts for how far it may go.</summary>
    [Fact]
    public void Poses_that_come_after_newer_ones_dont_use_up_what_a_car_may_drive()
    {
        var net = new OnlineTests.Net(.01, 1);
        var host = new Host(net.Wire(1), OnlineTests.Files, "");
        var a = OnlineTests.Join(net, host, 2);
        Pose Goes(double t) => At(1, t) with { X = 33 * t, Velocity = new(33, 0, 0) };
        double worst = 0;
        for (double end = net.Now + 15; net.Now < end; net.Now += 1 / 60.0)
        {
            a.Drives(Goes(net.Now));
            host.Step(net.Now);
            a.Step(net.Now);
            if (net.Now > 5) worst = Math.Max(worst, Goes(net.Now).X - host[1]!.Car.Newest.X);
        }
        Assert.InRange(worst, 0, 33 * .6);
    }
}
