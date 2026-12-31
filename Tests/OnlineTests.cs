using System.Net;
using System.Numerics;
using Online;
using Xunit;

/// <summary>Games of up to three players over a made-up network that loses, delays and mixes up packets. Time is made up too.</summary>
public class OnlineTests
{
    internal static readonly Same Files = new(12345);

    /// <summary>Lag, Jitter: seconds one way. Lost: share of the packets.</summary>
    internal sealed class Net(double lag = 0, double jitter = 0, double lost = 0)
    {
        public double Now, Lag = lag, Lost = lost;
        readonly Random _luck = new(7);
        readonly Dictionary<SocketAddress, List<(double At, byte[] Bytes, SocketAddress From)>> _on = [];
        public static SocketAddress Address(int port) => new IPEndPoint(IPAddress.Loopback, port).Serialize();
        public IWire Wire(int port) { _on[Address(port)] = []; return new End(this, Address(port)); }
        public void Bring(int port, byte[] bytes, int from) => _on[Address(port)].Add((Now, bytes, Address(from)));

        sealed class End(Net net, SocketAddress own) : IWire
        {
            public void Send(ReadOnlySpan<byte> packet, SocketAddress to)
            {
                Assert.InRange(packet.Length, 1, 1200);
                if (net._on.TryGetValue(to, out var there) && net._luck.NextDouble() >= net.Lost) there.Add((net.Now + net.Lag + net._luck.NextDouble() * net.Jitter, packet.ToArray(), own));
            }
            public int Receive(Span<byte> packet, SocketAddress from)
            {
                var came = net._on[own].Where(p => p.At <= net.Now).OrderBy(p => p.At).ToArray();
                if (came.Length == 0) return -1;
                net._on[own].Remove(came[0]);
                came[0].Bytes.CopyTo(packet);
                came[0].From.Buffer.Span[..from.Size].CopyTo(from.Buffer.Span);
                return came[0].Bytes.Length;
            }
            public void Dispose() => net._on.Remove(own);
        }
        double Jitter => jitter;
    }

    internal static Joining Join(Net net, Host host, int port, string? code = null, Same? same = null, string name = "") => new(net.Wire(port), Net.Address(1), code ?? host.Code, same ?? Files, name);

    static void Run(Net net, double seconds, Action? each, params Party[] all)
    {
        for (double end = net.Now + seconds; net.Now < end; net.Now += 1 / 60.0)
        {
            each?.Invoke();
            foreach (var p in all) p.Step(net.Now);
        }
    }

    static List<Happening> All(Party p)
    {
        var all = new List<Happening>();
        while (p.Next(out var h)) all.Add(h);
        return all;
    }

    static byte[] Text(string s) => System.Text.Encoding.UTF8.GetBytes(s);
    static string Seen(IEnumerable<Happening> all) => string.Join(" ", all.Where(h => h.Kind is not (Kind.Comes or Kind.Goes)).Select(h => $"{h.From}{(h.Old ? "old" : "")}:{h.Kind}{System.Text.Encoding.UTF8.GetString(h.Data)}"));

    /// <summary>A bend of 40 m at 20 m/s, like a car on a road.</summary>
    static Pose Drives(double t) => new(5000 + 40 * Math.Sin(t / 2), -3000 - 40 * Math.Cos(t / 2), 3, (float)(t / 2), 0, 0, default, new(20 * (float)Math.Cos(t / 2), 20 * (float)Math.Sin(t / 2), 0), .5f, .1f, (float)(t * 70), default, 0, false, 0);

    [Fact]
    public void Three_players_see_each_other_and_a_fourth_is_refused()
    {
        var net = new Net(.1, .03, .03);
        var host = new Host(net.Wire(1), Files, "");
        var a = Join(net, host, 2, name: "Ann");
        Run(net, 1, null, host, a);
        host.Say(Kind.Car, Text("kei"));
        a.Say(Kind.Car, Text("van"));
        a.Say(Kind.Hit, Text("1"));
        a.Say(Kind.Hit, Text("2"));
        Run(net, 1, null, host, a);
        var b = Join(net, host, 3, name: "a name that is much too long\n");
        Run(net, 2, () => { host.Drives(Drives(net.Now)); a.Drives(Drives(net.Now + 1)); b.Drives(Drives(net.Now + 2)); }, host, a, b);
        Assert.Equal((0, 1, 2), (host.Number, a.Number, b.Number));
        foreach (var p in new Party[] { host, a, b })
        {
            Assert.Equal(["Player 1", "Ann", "a name that is m"], p.There.Select(o => o.Name));
            foreach (var o in p.There.Where(o => o.Number != p.Number)) Assert.True(o.Car.Any);
        }
        Assert.Equal("0:Carkei", Seen(All(a)));
        Assert.Equal("1:Carvan 1:Hit1 1:Hit2", Seen(All(host)));
        Assert.Equal("0old:Carkei 1old:Carvan 1old:Hit1 1old:Hit2", Seen(All(b)));

        var c = Join(net, host, 4);
        Run(net, 1, null, host, a, b, c);
        Assert.Equal(Why.Full, c.Over);
        a.Dispose();                                                    // says that it leaves
        Run(net, .5, null, host, b);
        Assert.Equal([0, 2], b.There.Select(o => o.Number));
        Assert.Contains(All(b), h => h.Kind == Kind.Goes && h.Data[0] == 1);
        var again = Join(net, host, 5);
        Run(net, 1, null, host, b, again);
        Assert.Equal(1, again.Number);
        Assert.Equal("0old:Carkei", Seen(All(again)));                  // nothing of who was there before
    }

    [Fact]
    public void Who_is_silent_is_gone_and_makes_room()
    {
        var net = new Net(.05);
        var host = new Host(net.Wire(1), Files, "");
        var (a, b) = (Join(net, host, 2), Join(net, host, 3));
        Run(net, 1, null, host, a, b);
        Run(net, 3, null, host, b);                                     // a crashes
        Assert.Equal(3, host.There.Count());
        var back = Join(net, host, 4);
        Run(net, 1, null, host, b, back);
        Assert.Equal(Why.None, back.Over);
        Assert.Equal(1, back.Number);
        Run(net, Party.Silence + 1, null, host, back);                  // so does b
        Assert.Equal(2, host.There.Count());
        Run(net, Party.Silence + 1, null, back);                        // and the host
        Assert.Equal(Why.Lost, back.Over);
    }

    [Fact]
    public void Says_why_somebody_cannot_join()
    {
        var net = new Net(.01);
        var host = new Host(net.Wire(1), Files, "");
        var wrong = Join(net, host, 2, "AAAA1");
        var other = Join(net, host, 3, same: new(1));
        var nobody = new Joining(net.Wire(4), Net.Address(99), host.Code, Files, "");
        var small = Join(net, host, 5, $" {host.Code.ToLowerInvariant()} ");
        Run(net, 1, null, host, wrong, other, nobody, small);
        Assert.Equal((Why.Code, Why.Files, Why.None, true), (wrong.Over, other.Over, nobody.Over, small.Joined));
        Run(net, 6, null, host, nobody, small);
        Assert.Equal(Why.NoAnswer, nobody.Over);
        host.Dispose();
        Run(net, .1, null, small);
        Assert.Equal(Why.Closed, small.Over);
    }

    [Fact]
    public void Who_tries_codes_is_slowed_down()
    {
        var net = new Net();
        var host = new Host(net.Wire(1), Files, "");
        var tries = Enumerable.Range(0, 30).Select(i => Join(net, host, 100 + i, "WRONG")).ToArray();
        host.Step(net.Now = 1);
        foreach (var t in tries) t.Step(1);
        host.Step(1.1);
        net.Now = 1.2;
        foreach (var t in tries) t.Step(1.2);
        Assert.Equal(10, tries.Count(t => t.Over == Why.Code));
    }

    /// <summary>With 100 ms of lag, 40 ms of jitter and 3 % loss a car moves as evenly as at home, and what happened to it is seen where it happened.</summary>
    [Fact]
    public void A_car_moves_smoothly_over_a_bad_network()
    {
        var net = new Net(.1, .04, .03);
        var host = new Host(net.Wire(1), Files, "");
        var a = Join(net, host, 2);
        Run(net, 1, null, host, a);
        (Pose Pose, double At)? last = null;
        double worst = 0, wrong = 0, late = 0;
        int frames = 0;
        double hitAt = net.Now + 3, seenAt = 0;
        Run(net, 12, () =>
        {
            a.Drives(Drives(net.Now));
            if (hitAt > 0 && net.Now >= hitAt) { a.Say(Kind.Hit, default); hitAt = -net.Now; }
            if (!host[1]!.Car.Any || net.Now < 2) return;
            var p = host[1]!.Car.Show(net.Now);
            double shows = 2 * (p.Heading < 0 ? p.Heading + Math.Tau : p.Heading);                 // the time there that is shown here
            while (shows < net.Now - 6) shows += 4 * Math.PI;
            var there = Drives(shows);
            wrong = Math.Max(wrong, Math.Sqrt((p.X - there.X) * (p.X - there.X) + (p.Y - there.Y) * (p.Y - there.Y)));
            late = Math.Max(late, net.Now - shows);
            if (last is { } l)
            {
                double speed = Math.Sqrt((p.X - l.Pose.X) * (p.X - l.Pose.X) + (p.Y - l.Pose.Y) * (p.Y - l.Pose.Y)) / (net.Now - l.At);
                worst = Math.Max(worst, Math.Abs(speed - 20));
                frames++;
            }
            last = (p, net.Now);
            foreach (var h in All(host)) if (h.Kind == Kind.Hit) seenAt = shows;
        }, host, a);
        Assert.True(frames > 600);
        Assert.InRange(worst, 0, 3);                                    // m/s that it seems faster or slower in any frame
        Assert.InRange(wrong, 0, .15);
        Assert.InRange(late, .15, .3);
        Assert.InRange(seenAt + hitAt, 0, .1);                          // hitAt is negative now
    }

    [Fact]
    public void A_car_that_is_put_somewhere_jumps_and_one_that_is_cut_off_stops()
    {
        var car = new Smooth();
        for (int i = 0; i < 30; i++) car.Take((uint)(i * 33), Drives(i * .033), 5 + i * .033);
        car.Take(1000, Drives(0) with { X = 100, Put = 1 }, 6);
        for (double t = 6; t < 6.09; t += .005) Assert.True(car.Show(t).X > 4000);
        Assert.InRange(car.Show(6.12).X, 100, 101);
        Assert.InRange(car.Show(8).X, 104.9, 105.1);                    // 20 m/s for a quarter of a second
        Assert.Equal(car.Show(8), car.Show(9));
    }

    [Fact]
    public void Broken_and_made_up_packets_change_nothing()
    {
        var net = new Net();
        var host = new Host(net.Wire(1), Files, "");
        var a = Join(net, host, 2);
        Run(net, 1, () => a.Drives(Drives(net.Now)), host, a);
        var luck = new Random(3);
        for (int i = 0; i < 20000; i++)
        {
            var bytes = new byte[luck.Next(1, 1400)];
            luck.NextBytes(bytes);
            bytes[0] = (byte)luck.Next(0, 7);
            // half of them from the right address and with the right token
            if (i % 2 == 0 && bytes.Length > 9) Token(a).CopyTo(bytes, 1);
            net.Bring(1, bytes, i % 4 < 3 ? 2 : 77);
            net.Bring(2, bytes, i % 4 < 3 ? 1 : 77);
            if (i % 100 == 0) { net.Now += .7; host.Step(net.Now); a.Step(net.Now); All(host); All(a); if (host[1] == null || a.Over != Why.None) { a = Join(net, host, 2); Run(net, 1, null, host, a); } }
        }
        foreach (var p in new Party[] { host, a })
            foreach (var o in p.There.Where(o => o.Number != p.Number && o.Car.Any))
            {
                var pose = o.Car.Show(net.Now);
                Assert.True(double.IsFinite(pose.X + pose.Y + pose.Height + pose.Heading + pose.Spin));
            }
        var b = Join(net, host, 3);
        Run(net, 9, null, host, b);
        Assert.True(b.Joined && b.Over == Why.None);
    }

    static byte[] Token(Joining a)
    {
        var link = typeof(Joining).GetField("_link", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(a);
        return BitConverter.GetBytes(link == null ? 0 : (ulong)link.GetType().GetField("Token")!.GetValue(link)!);
    }

    [Fact]
    public void Only_the_host_says_what_the_sky_is_like()
    {
        var net = new Net();
        var host = new Host(net.Wire(1), Files, "");
        var a = Join(net, host, 2);
        host.Say(Kind.Sky, Text("rain"));
        Run(net, 1, null, host, a);
        Assert.Equal("0:Skyrain", Seen(All(a)));
        a.Say(Kind.Sky, Text("sun"));
        Run(net, 1, null, host, a);
        Assert.Equal(Why.Closed, a.Over);
        Assert.Single(host.There);
        Assert.Equal("", Seen(All(host)));
    }

    [Fact]
    public void A_pose_and_a_hit_arrive_as_they_were()
    {
        var bytes = new byte[Pose.Size];
        var w = new Writer(bytes);
        var p = new Pose(-123456.789, 98765.432, -12.5f, 3, -.2f, .3f, new(.1f, -.1f), new(12.34f, -56.78f, 9), -1.5f, .6f, 1234.5f, new(.1f, -.1f, .2f, -.2f), 1, true, 200);
        p.Write(ref w);
        Assert.Equal(Pose.Size, w.Count);
        var r = new Reader(bytes);
        var q = Pose.Read(ref r);
        Assert.True(r.Ok && r.Left == 0);
        Assert.Equal((p.X, p.Y, p.Height, p.Spin, p.Held, p.Brakes, p.Put), (q.X, q.Y, q.Height, q.Spin, q.Held, q.Brakes, q.Put));
        Assert.True(Vector3.Distance(p.Velocity, q.Velocity) < .01f && MathF.Abs(p.Heading - q.Heading) < .001f && MathF.Abs(p.WheelAngle - q.WheelAngle) < .001f && Vector4.Distance(p.Wheels, q.Wheels) < .002f);
        var b = new Bump(new(1, 2, 3), Vector3.UnitX, 12, 9, 1, new(4, 5, 6));
        Assert.Equal(b, Bump.Read(b.Bytes()));
        Assert.Null(Bump.Read((b with { Speed = float.NaN }).Bytes()));
        Assert.Null(Bump.Read((b with { Way = new(1, 1, 0) }).Bytes()));
        Assert.Null(Bump.Read(b.Bytes().AsSpan(1)));
    }

    [Fact]
    public void Works_over_real_sockets_of_this_computer()
    {
        using var hosts = new UdpWire(new(IPAddress.Loopback, 0));
        using var host = new Host(hosts, Files, "");
        using var a = new Joining(new UdpWire(new(IPAddress.Loopback, 0)), new IPEndPoint(IPAddress.Loopback, hosts.Port).Serialize(), host.Code, Files, "");
        var clock = System.Diagnostics.Stopwatch.StartNew();
        a.Drives(Drives(0));
        while (clock.Elapsed.TotalSeconds < 5 && !(host[1]?.Car.Any == true && a.There.Count() == 2)) { host.Step(clock.Elapsed.TotalSeconds); a.Step(clock.Elapsed.TotalSeconds); Thread.Sleep(1); }
        Assert.True(host[1]?.Car.Any);
        Assert.Equal(2, a.There.Count());
    }
}

public class WeatherOnlineTests
{
    static readonly Weather Storm = new(18.5f, .9f, 700, new(12, -3), .8f, true, new(20000, -400), 5, 480, .6f, .7f, .8f);

    [Fact]
    public void The_weather_arrives_as_it_was_and_a_wrong_one_is_left_out()
    {
        Assert.Equal(Storm, Weather.Read(Storm.Bytes()));
        foreach (var wrong in new[] { Storm with { Hour = 24 }, Storm with { Hour = float.NaN }, Storm with { Deep = 0 }, Storm with { Rain = -1 }, Storm with { Wind = default }, Storm with { Much = 2 } })
            Assert.Null(Weather.Read(wrong.Bytes()));
        Assert.Null(Weather.Read(Storm.Bytes()[..^1]));
        var bolt = new Bolt(-77, true, new(9000, -200), new(10, 20, 900), 12);
        Assert.Equal(bolt, Bolt.Read(bolt.Bytes()));
        Assert.Null(Bolt.Read((bolt with { Heart = new(0, 0, float.PositiveInfinity) }).Bytes()));
    }

    [Fact]
    public void Told_lightning_only_strikes_when_told_and_never_more_than_3_times_a_second()
    {
        var settings = new Effects.LightningSettings { FromCloudy = .5f, PerMinute = 60, Lasts = .3f, Again = 1, BoltWidth = 3 };
        var (own, told) = (new Effects.Lightning(settings), new Effects.Lightning(settings) { Told = true });
        int strikes = 0;
        for (int i = 0; i < 120 * 60; i++)
        {
            if (own.Step(1, 1) != null) strikes++;
            Assert.Null(told.Step(1, 1));
        }
        Assert.True(strikes > 10);
        var flashes = Enumerable.Range(0, 20).Select(i => told.Tell(i, false, 0)).Where(s => s != null).Sum(s => s!.Flares.Length);
        Assert.InRange(flashes, 1, 3);
    }
}
