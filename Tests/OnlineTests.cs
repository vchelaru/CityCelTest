using System.Net;
using System.Numerics;
using Online;
using Xunit;

/// <summary>Games of up to six players over a made-up network that loses, delays and mixes up packets. Time is made up too.</summary>
public class OnlineTests
{
    internal static readonly Same Files = new(12345);

    /// <summary>Lag, Jitter: seconds one way. Lost: share of the packets.</summary>
    internal sealed class Net(double lag = 0, double jitter = 0, double lost = 0)
    {
        public double Now, Lag = lag, Lost = lost;
        /// <summary>s more, one way, for what goes to or comes from this port: a computer far away.</summary>
        public readonly Dictionary<int, double> Far = [];
        double More(SocketAddress at) => Far.GetValueOrDefault(((IPEndPoint)new IPEndPoint(0, 0).Create(at)).Port);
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
                if (net._on.TryGetValue(to, out var there) && net._luck.NextDouble() >= net.Lost) there.Add((net.Now + net.Lag + net.More(to) + net.More(own) + net._luck.NextDouble() * net.Jitter, packet.ToArray(), own));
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

    internal static Joining Join(Net net, Host host, int port, string? code = null, Same? same = null, string name = "", ulong? who = null) => new(net.Wire(port), Net.Address(1), code ?? host.Code, same ?? Files, name, who ?? (ulong)port);

    static void Run(Net net, double seconds, Action? each, params Party[] all)
    {
        for (double end = net.Now + seconds; net.Now < end; net.Now += 1 / 60.0)
        {
            each?.Invoke();
            foreach (var p in all) p.Step(net.Now);
        }
    }

    [Fact]
    public void A_host_takes_a_given_code_and_otherwise_makes_one_up()
    {
        var net = new Net();
        var host = new Host(net.Wire(1), Files, "", "ACDEFGHJ");
        var a = Join(net, host, 2, "ACDEFGHJ");
        Run(net, 1, null, host, a);
        Assert.True(a.Joined);
        Assert.NotEqual(new Host(net.Wire(3), Files, "").Code, new Host(net.Wire(4), Files, "").Code);
    }

    [Fact]
    public void A_game_between_computers_for_tests_hears_only_the_same_house()
    {
        var net = new Net();
        var home = Home.Nobody;
        var host = new Host(new HomeWire(net.Wire(1), () => home), Files, "", "ACDEFGHJ");
        var a = Join(net, host, 2, "ACDEFGHJ");
        Run(net, 1, null, host, a);
        Assert.False(a.Joined);
        home = new([], []);
        Run(net, 1, null, host, a);
        Assert.True(a.Joined);
    }

    /// <summary>Whoever jumps back and forth is believed about once a second, and only when the car was put somewhere. Fast driving after a gap is no jump.</summary>
    [Theory, InlineData(true), InlineData(false)]
    public void A_car_jumps_only_now_and_then(bool put)
    {
        var net = new Net(.01);
        var host = new Host(net.Wire(1), Files, "");
        var a = Join(net, host, 2);
        Run(net, 1, () => a.Drives(Drives(0)), host, a);
        int n = 0, jumps = 0;
        double x = host[1]!.Car.Newest.X;
        Run(net, 20, () =>
        {
            n++;
            a.Drives(Drives(0) with { X = Drives(0).X + n / 3 % 2 * 5000, Put = (byte)(put ? n / 3 : 0) });
            if (Math.Abs(host[1]!.Car.Newest.X - x) > 1000) jumps++;
            x = host[1]!.Car.Newest.X;
        }, host, a);
        Assert.InRange(jumps, put ? 5 : 0, put ? 23 : 7);

        a = Join(net, host, 3);
        Pose At(double t) => Drives(0) with { X = 33 * t, Velocity = new(33, 0, 0), Heading = 0 };
        double from = net.Now;
        Run(net, 2, () => a.Drives(At(net.Now - from)), host, a);
        net.Lost = 1;
        Run(net, 3, () => a.Drives(At(net.Now - from)), host, a);
        net.Lost = 0;
        Run(net, .3, () => a.Drives(At(net.Now - from)), host, a);
        Assert.InRange(host[2]!.Car.Newest.X, 33 * (net.Now - from) - 5, 33 * (net.Now - from) + 1);
    }

    static List<Happening> All(Party p)
    {
        var all = new List<Happening>();
        while (p.Next(out var h)) all.Add(h);
        return all;
    }

    internal static byte[] Text(string s) => System.Text.Encoding.UTF8.GetBytes(s);
    static string Seen(IEnumerable<Happening> all) => string.Join(" ", all.Where(h => h.Kind is not (Kind.Comes or Kind.Goes)).Select(h => $"{h.From}{(h.Old ? "old" : "")}:{h.Kind}{System.Text.Encoding.UTF8.GetString(h.Data)}"));

    /// <summary>A bend of 40 m at 20 m/s, like a car on a road.</summary>
    static Pose Drives(double t) => new(5000 + 40 * Math.Sin(t / 2), -3000 - 40 * Math.Cos(t / 2), 3, (float)(t / 2), 0, 0, default, new(20 * (float)Math.Cos(t / 2), 20 * (float)Math.Sin(t / 2), 0), .5f, .1f, (float)(t * 70), default, 0, false, 0);

    [Fact]
    public void Six_players_see_each_other_and_a_seventh_is_refused()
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

        Assert.Equal(6, Party.Players);
        Joining[] more = [.. Enumerable.Range(0, Party.Players - 3).Select(i => Join(net, host, 10 + i, name: $"More {i}"))];
        Party[] six = [host, a, b, .. more];
        Run(net, 2, () => { for (int i = 0; i < six.Length; i++) six[i].Drives(Drives(net.Now + i)); }, six);
        Assert.Equal(Enumerable.Range(0, Party.Players), six.Select(p => p.Number).Order());
        foreach (var p in six)
        {
            Assert.Equal(Enumerable.Range(0, Party.Players), p.There.Select(o => o.Number));
            foreach (var o in p.There.Where(o => o.Number != p.Number)) Assert.True(o.Car.Any);
        }

        var c = Join(net, host, 4);
        Run(net, 7, null, [.. six, c]);
        Assert.Equal(Why.Full, c.Over);
        foreach (var m in more) m.Dispose();
        a.Dispose();                                                    // says that it leaves
        Run(net, .5, null, host, b);
        Assert.Equal([0, 2], b.There.Select(o => o.Number));
        Assert.Contains(All(b), h => h.Kind == Kind.Goes && h.Data[0] == 1);
        var again = Join(net, host, 5);
        Run(net, 1, null, host, b, again);
        Assert.Equal(1, again.Number);
        Assert.Equal("0old:Carkei", Seen(All(again)));                  // nothing of who was there before
    }

    /// <summary>
    /// One guest at home and one far away in the same game: each shows the other's car where it is now only if it knows how long that one's packets take to the host. The host
    /// measures that and says it with every pose.
    /// </summary>
    [Fact]
    public void A_guest_knows_how_long_another_guests_way_to_the_host_is()
    {
        var net = new Net(.005);
        net.Far[3] = .08;
        var host = new Host(net.Wire(1), Files, "");
        Joining near = Join(net, host, 2), far = Join(net, host, 3);
        Run(net, 8, () => { host.Drives(Drives(net.Now)); near.Drives(Drives(net.Now + 1)); far.Drives(Drives(net.Now + 2)); }, host, near, far);
        Assert.Equal((1, 2), (near.Number, far.Number));
        // as each end measures its way, a frame of this test is in it: packets are only read once in a frame
        Assert.InRange(near[0]!.Car.Delay, .005, .025);
        Assert.InRange(far[0]!.Car.Delay, .085, .105);
        double both = near[0]!.Car.Delay + far[0]!.Car.Delay + Party.Every / 2;      // from one guest to the host, on to the other, and the wait at the host between them
        Assert.InRange(near[2]!.Car.Delay, both - .008, both + .008);   // not twice the own way, which is 0.05 here
        Assert.InRange(far[1]!.Car.Delay, both - .008, both + .008);    // and 0.21 here
    }

    static readonly string[] Dichromats = ["none", "protan", "deutan"];

    /// <summary>
    /// The color of each of the six players, on the car, the name and the arrow on the map: as far from every other as the first three were from each other, also for eyes that can't
    /// tell red from green (Viénot, Brettel and Mollon 1999, in linear light, and the distance in what a screen is given).
    /// </summary>
    [Fact]
    public void Each_of_six_players_has_a_color_that_also_red_green_blind_eyes_tell_from_the_others()
    {
        string[] paints = CityCelTest.PlayerPaints.All;
        Assert.Equal(Party.Players, paints.Distinct().Count());
        CityCelTest.CityFiles.FindRoot();
        var light = File.ReadLines(CityCelTest.CityFiles.Materials).Select(l => l.Split(' ', StringSplitOptions.RemoveEmptyEntries)).Where(w => w.Length > 1 && w[1].StartsWith('#')).GroupBy(w => w[0])
            .ToDictionary(g => g.Key, g => Enumerable.Range(0, 3).Select(i => Math.Pow(Convert.ToInt32(g.First()[1].Substring(1 + 2 * i, 2), 16) / 255.0, 2.2)).ToArray());
        double[] Seen(double[] c, string eyes) => (eyes switch
        {
            "protan" => [.11238 * c[0] + .88762 * c[1], .11238 * c[0] + .88762 * c[1], .00401 * c[0] - .00401 * c[1] + c[2]],
            "deutan" => [.29275 * c[0] + .70725 * c[1], .29275 * c[0] + .70725 * c[1], -.02234 * c[0] + .02234 * c[1] + c[2]],
            _ => c,
        }).Select(v => Math.Pow(Math.Max(v, 0), 1 / 2.2)).ToArray();
        for (int a = 0; a < paints.Length; a++)
            for (int b = a + 1; b < paints.Length; b++)
                foreach (string eyes in Dichromats)
                {
                    double apart = Math.Sqrt(Seen(light[paints[a]], eyes).Zip(Seen(light[paints[b]], eyes), (x, y) => (x - y) * (x - y)).Sum());
                    Assert.True(apart > .3, $"{paints[a]} and {paints[b]} are {apart:F2} apart for {eyes} eyes");
                }
    }

    [Fact]
    public void Who_is_silent_is_gone_and_makes_room()
    {
        var net = new Net(.05);
        var host = new Host(net.Wire(1), Files, "");
        var (a, b) = (Join(net, host, 2), Join(net, host, 3));
        Run(net, 1, null, host, a, b);
        Party[] rest = [.. Enumerable.Range(0, Party.Players - 3).Select(i => Join(net, host, 20 + i))];            // the game is full
        Run(net, 1, null, [host, a, b, .. rest]);
        Run(net, 2, null, [host, b, .. rest]);                          // a crashes
        Assert.Equal(Party.Players, host.There.Count());
        var back = Join(net, host, 4);
        Run(net, 2, null, [host, b, back, .. rest]);
        Assert.False(back.Joined);                                      // a may only have a bad line
        Run(net, 3, null, [host, b, back, .. rest]);
        Assert.True(back.Joined);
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
        var nobody = new Joining(net.Wire(4), Net.Address(99), host.Code, Files, "", 0);
        var small = Join(net, host, 5, $" {host.Code.ToLowerInvariant().Replace("-", "")} ");
        Run(net, 1, null, host, wrong, other, nobody, small);
        Assert.Equal((Why.Code, true, Why.None, true), (wrong.Over, other.Joined, nobody.Over, small.Joined));
        Run(net, 6, null, host, nobody, small);
        Assert.Equal(Why.NoAnswer, nobody.Over);
        host.Dispose();
        Run(net, .1, null, small);
        Assert.Equal(Why.Closed, small.Over);
    }

    [Fact]
    public void Wrong_codes_get_few_answers_and_never_keep_the_right_one_out()
    {
        var net = new Net();
        var host = new Host(net.Wire(1), Files, "");
        var tries = Enumerable.Range(0, 30).Select(i => Join(net, host, 100 + i, "WRONG")).ToArray();
        host.Step(net.Now = 1);
        foreach (var t in tries) t.Step(1);
        host.Step(1.1);
        var right = Join(net, host, 200);
        right.Step(net.Now = 1.2);
        host.Step(1.2);
        foreach (var t in tries.Append(right)) t.Step(1.25);
        Assert.Equal(10, tries.Count(t => t.Over == Why.Code));
        Assert.True(right.Joined);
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
        Assert.Equal((Why.None, 2), (a.Over, host.There.Count()));        // it is only skipped: a newer game may have a reason to say it
        Assert.Equal("", Seen(All(host)));
    }

    [Fact]
    public void A_pose_and_a_hit_arrive_as_they_were()
    {
        var bytes = new byte[Pose.Size];
        var w = new Writer(bytes);
        var p = new Pose(-123456.789, 98765.432, -12.5f, 3, -.2f, .3f, new(.1f, -.1f), new(12.34f, -56.78f, 9), -1.5f, .6f, 1234.5f, new(.1f, -.1f, .2f, -.2f), 1, true, 200) { Signal = -1 };
        p.Write(ref w);
        Assert.Equal(Pose.Size, w.Count);
        var r = new Reader(bytes);
        var q = Pose.Read(ref r);
        Assert.True(r.Ok && r.Left == 0);
        Assert.Equal((p.X, p.Y, p.Height, p.Spin, p.Held, p.Brakes, p.Put, p.Signal), (q.X, q.Y, q.Height, q.Spin, q.Held, q.Brakes, q.Put, q.Signal));
        // the blinker is in the byte of the brakes, where a version from before it reads the brakes alone and writes 0 or 1
        Assert.Equal(1 | 4, bytes[Pose.Size - 2]);
        bytes[Pose.Size - 2] = 1;
        r = new Reader(bytes);
        var old = Pose.Read(ref r);
        Assert.Equal((true, 0), (old.Brakes, old.Signal));
        Assert.True(Vector3.Distance(p.Velocity, q.Velocity) < .01f && MathF.Abs(p.Heading - q.Heading) < .001f && MathF.Abs(p.WheelAngle - q.WheelAngle) < .001f && Vector4.Distance(p.Wheels, q.Wheels) < .002f);
        var b = new Bump(new(1, 2, 3), Vector3.UnitX, 12, 9, 1, new(4, 5, 6));
        Assert.Equal(b, Bump.Read(b.Bytes()));
        Assert.Null(Bump.Read((b with { Speed = float.NaN }).Bytes()));
        Assert.Null(Bump.Read((b with { Way = new(1, 1, 0) }).Bytes()));
        Assert.Null(Bump.Read(b.Bytes().AsSpan(1)));
    }

    /// <summary>Says something as a changed game could: without its own limits.</summary>
    internal static void Force(Party p, Kind kind, byte[] data)
    {
        if (p is Joining) ((Link)typeof(Joining).GetField("_link", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(p)!).Say([(byte)p.Number, (byte)kind, 0, 0, 0, 0, .. data]);
    }

    [Fact]
    public void Who_says_too_much_is_cut_and_the_car_is_the_same_for_all()
    {
        var net = new Net(.02);
        var host = new Host(net.Wire(1), Files, "");
        var (a, b) = (Join(net, host, 2), Join(net, host, 3));
        Run(net, 1, null, host, a, b);
        // as the game does it: all of them arrive, in their order, some later
        a.Say(Kind.Car, Text("x"));
        for (int i = 0; i < 160; i++) a.Say(Kind.Hit, Text($"{i} "));
        Run(net, 8, null, host, a, b);
        string all = "1:Carx " + string.Join(" ", Enumerable.Range(0, 160).Select(i => $"1:Hit{i} "));
        Assert.Equal((all, all), (Seen(All(host)), Seen(All(b))));
        // and as nobody should
        for (int i = 0; i < 900; i++) Force(a, i % 100 == 0 ? Kind.Car : Kind.Hit, Text($"{i}"));
        Run(net, 8, null, host, a, b);
        var (atHost, atB) = (All(host), All(b));
        Assert.Equal(Seen(atHost), Seen(atB));
        Assert.InRange(atHost.Count(h => h.Kind == Kind.Hit), 50, 250);
        Assert.InRange(atHost.Count(h => h.Kind == Kind.Car), 1, 14);
        // no car has more hits than it can take, also not for somebody who comes later
        a.Say(Kind.Car, Text("y"));
        for (int i = 0; i < 100; i++) { for (int k = 0; k < 40; k++) Force(a, Kind.Hit, []); Run(net, 3, null, host, a, b); }
        Assert.Equal(Party.MostHits, All(host).Count(h => h.Kind == Kind.Hit));
        b.Dispose();
        var c = Join(net, host, 4);
        Run(net, 9, null, host, a, c);
        Assert.Equal(Party.MostHits, All(c).Count(h => h.Kind == Kind.Hit));
    }

    /// <summary>A guest that says one look after the other, or one that is no name at all, neither stalls nor crashes anybody, and all have the same. Who comes later hears of one look, before the hits.</summary>
    [Fact]
    public void Looks_may_be_anything_and_only_the_last_one_counts()
    {
        var net = new Net(.02);
        var host = new Host(net.Wire(1), Files, "");
        var (a, b) = (Join(net, host, 2), Join(net, host, 3));
        Run(net, 1, null, host, a, b);
        a.Say(Kind.Car, Text("x"));
        a.Say(Kind.Hit, Text("1"));
        for (int i = 0; i < 50; i++) a.Say(Kind.Paint, Text($"{i}"));   // as the game says it: the last one arrives
        Run(net, 3, null, host, a, b);
        Assert.Equal("1:Carx 1:Hit1 1:Paint0 1:Paint1 1:Paint2 1:Paint3 1:Paint49", Seen(All(host)));
        All(b);
        Run(net, 5, null, host, a, b);
        for (int i = 0; i < 900; i++) Force(a, Kind.Paint, Text($"{i}"));
        Run(net, 8, null, host, a, b);
        var (atHost, atB) = (All(host), All(b));
        Assert.Equal(Seen(atHost), Seen(atB));
        Assert.InRange(atHost.Count, 1, 20);
        foreach (var (said, heard) in new[] { (Text(new('a', 900)), ""), ([0xff, 0xfe, 0x5b, 0], null), ([], "") })
        {
            Run(net, 2, null, host, a, b);
            Force(a, Kind.Paint, said);
            Run(net, 1, null, host, a, b);
            foreach (var p in new Party[] { host, b }) Assert.Equal(heard == null ? said : Text(heard), Assert.Single(All(p)).Data);
        }
        a.Say(Kind.Paint, Text("last"));
        Run(net, 1, null, host, a, b);
        b.Dispose();
        var c = Join(net, host, 4);
        Run(net, 1, null, host, a, c);
        Assert.Equal("1old:Carx 1old:Paintlast 1old:Hit1", Seen(All(c)));
    }

    /// <summary>What lies on a car: the last one arrives, it goes with the car, more than a byte is nothing, and who comes later hears of it once, before the hits.</summary>
    [Fact]
    public void All_know_what_lies_on_a_car()
    {
        var net = new Net(.02);
        var host = new Host(net.Wire(1), Files, "");
        var (a, b) = (Join(net, host, 2), Join(net, host, 3));
        Run(net, 1, null, host, a, b);
        All(host);
        a.Say(Kind.Car, Text("x"));
        a.Say(Kind.Hit, Text("1"));
        for (int i = 0; i < 50; i++) a.Say(Kind.Load, Text($"{i % 10}"));
        Run(net, 5, null, host, a, b);
        var heard = All(host);
        Assert.Equal("1:Carx 1:Hit1 1:Load0 1:Load1 1:Load2 1:Load3 1:Load9", Seen(heard));
        Assert.Equal(Seen(heard), Seen(All(b).Where(h => h.Kind != Kind.Comes).ToList()));
        Force(a, Kind.Load, new byte[900]);
        Run(net, 1, null, host, a, b);
        foreach (var p in new Party[] { host, b }) Assert.Empty(Assert.Single(All(p)).Data);
        a.Say(Kind.Load, Text("3"));
        host.Say(Kind.Car, Text("y"));
        host.Say(Kind.Load, Text("2"));
        host.Say(Kind.Car, Text("z"));
        Run(net, 2, null, host, a, b);
        b.Dispose();
        var c = Join(net, host, 4);
        Run(net, 1, null, host, a, c);
        Assert.Equal("0old:Carz 1old:Carx 1old:Load3 1old:Hit1", Seen(All(c)));
    }

    [Fact]
    public void An_address_that_is_made_up_gets_one_short_answer_and_nobody_hears_of_it()
    {
        var net = new Net();
        var host = new Host(net.Wire(1), Files, "");
        var a = Join(net, host, 2);
        Run(net, .5, null, host, a);
        var forged = net.Wire(77);                                      // hears what comes, and never answers
        var asks = new Joining(new Copies(net, 77), Net.Address(1), host.Code, Files, "", 9);
        asks.Step(net.Now);
        Run(net, 4, null, host, a);
        int bytes = 0, packets = 0;
        for (var into = new byte[2000]; forged.Receive(into, Net.Address(0)) is >= 0 and var n; packets++) bytes += n;
        Assert.Equal(1, packets);
        Assert.InRange(bytes, 1, Joining.AskSize);
        Assert.Equal((2, 2), (host.There.Count(), a.There.Count()));
    }

    /// <summary>Sends as if from another address.</summary>
    sealed class Copies(Net net, int port) : IWire
    {
        public void Send(ReadOnlySpan<byte> packet, SocketAddress to) => net.Bring(1, packet.ToArray(), port);
        public int Receive(Span<byte> packet, SocketAddress from) => -1;
        public void Dispose() { }
    }

    [Fact]
    public void Who_comes_back_gets_the_old_place_at_once()
    {
        var net = new Net(.02);
        var host = new Host(net.Wire(1), Files, "");
        var (a, b) = (Join(net, host, 2), Join(net, host, 3));
        Run(net, 1, null, host, a, b);
        var back = Join(net, host, 4, who: 2);                          // the game is full, and the host still waits for a
        Run(net, .5, null, host, b, back);
        Assert.True(back.Joined);
        Assert.Equal((a.Number, 3), (back.Number, host.There.Count()));
    }

    [Fact]
    public void All_hear_when_the_hosts_city_changes()
    {
        var net = new Net();
        var host = new Host(net.Wire(1), Files, "");
        var a = Join(net, host, 2);
        Run(net, 1, null, host, a);
        All(a);
        host.Same = Files;
        host.Same = new(777);
        Run(net, 1, null, host, a);
        Assert.Equal(new Same(777), Same.Read(Assert.Single(All(a)).Data));
        var old = Join(net, host, 3);
        Run(net, 1, null, host, a, old);
        Assert.Equal((true, new Same(777)), (old.Joined, old.HostHas));   // who has another one comes in all the same, and knows it
    }

    [Fact]
    public void A_car_that_cannot_be_where_or_as_fast_as_it_says_stays_where_it_was()
    {
        var net = new Net();
        var host = new Host(net.Wire(1), Files, "") { Land = (0, 0, 1000, 1000) };
        var a = Join(net, host, 2);
        var good = new Pose(500, 500, 0, 0, 0, 0, default, new(50, 0, 0), 0, 0, 0, default, 0, false, 0);
        foreach (var wrong in new[] { good with { X = -1 }, good with { Y = 1e6 }, good with { Velocity = new(90, 90, 0) }, good with { Height = 6000 } })
        {
            Run(net, 1, () => a.Drives(good), host, a);
            Run(net, 1, () => a.Drives(wrong), host, a);
            Assert.Equal(good, host[1]!.Car.Newest with { Heading = 0 });
        }
    }

    [Fact]
    public void A_name_is_only_letters()
    {
        Assert.Equal("FontSize=9999big", Party.Clean("[FontSize=9999]big", 1));
        Assert.Equal("Player 2", Party.Clean("[]", 1));
    }

    [Fact]
    public void An_empty_packet_does_not_stay_in_front_of_the_others()
    {
        using var to = new UdpWire(new(IPAddress.Loopback, 0));
        using var from = new UdpWire(new(IPAddress.Loopback, 0));
        var at = new IPEndPoint(IPAddress.Loopback, to.Port).Serialize();
        from.Send([], at);
        from.Send([1, 2, 3], at);
        var into = new byte[100];
        var got = new List<int>();
        for (int i = 0; i < 200 && !got.Contains(3); i++) { got.Add(to.Receive(into, Net.Address(0))); Thread.Sleep(1); }
        Assert.Equal([0, 3], got.Where(n => n >= 0));
    }

    [Fact]
    public void Works_over_real_sockets_of_this_computer()
    {
        using var hosts = new UdpWire(new(IPAddress.Loopback, 0));
        using var host = new Host(hosts, Files, "");
        using var a = new Joining(new UdpWire(new(IPAddress.Loopback, 0)), new IPEndPoint(IPAddress.Loopback, hosts.Port).Serialize(), host.Code, Files, "", 0);
        var clock = System.Diagnostics.Stopwatch.StartNew();
        a.Drives(Drives(0));
        while (clock.Elapsed.TotalSeconds < 5 && !(host[1]?.Car.Any == true && a.There.Count() == 2)) { host.Step(clock.Elapsed.TotalSeconds); a.Step(clock.Elapsed.TotalSeconds); Thread.Sleep(1); }
        Assert.True(host[1]?.Car.Any);
        Assert.Equal(2, a.There.Count());
    }

    /// <summary>The program of one of them does nothing for longer than anybody may be silent, as while H loads the city on a slow computer. It stays, unless its program is dead or hangs for good. The clock goes four times as fast, and twice where nobody may be lost: a busy computer once let the thread that says so wait for 2 s, which were 8.</summary>
    [Theory, InlineData(true, 60), InlineData(false, 60), InlineData(true, 0), InlineData(false, 0), InlineData(true, 1), InlineData(false, 1)]
    public void Who_stands_still_for_long_stays_and_who_is_dead_or_hangs_is_gone(bool hostStands, double hangs)
    {
        using var hosts = new UdpWire(new(IPAddress.Loopback, 0));
        using var host = new Host(hosts, Files, "");
        using var a = new Joining(new UdpWire(new(IPAddress.Loopback, 0)), new IPEndPoint(IPAddress.Loopback, hosts.Port).Serialize(), host.Code, Files, "", 0);
        Party stands = hostStands ? host : a, other = hostStands ? a : host;
        other.KeepAlive();
        if (hangs > 0) stands.KeepAlive(hangs);
        var clock = System.Diagnostics.Stopwatch.StartNew();
        double Now() => clock.Elapsed.TotalSeconds * (hangs < 60 ? 4 : 2);
        void Go(double seconds, params Party[] all)
        {
            for (double end = Now() + seconds; Now() < end; Thread.Sleep(1)) foreach (var p in all) p.Step(Now());
        }
        Go(4, host, a);
        Assert.Equal((2, 2), (host.There.Count(), a.There.Count()));
        Go(Party.Silence - 2, other);
        Assert.Equal((2, Why.None), (host.There.Count(), a.Over));
        Go(8, other);                                                   // 14 s in all, or 3.5 to 7 of the real ones
        if (hangs < 60)
        {
            Assert.Equal((hostStands ? 2 : 1, hostStands ? Why.Lost : Why.None), (host.There.Count(), a.Over));
            return;
        }
        Go(2, host, a);
        Assert.Equal((2, 2, Why.None), (host.There.Count(), a.There.Count(), a.Over));
        stands.Say(Kind.Car, Text("kei"));
        Go(2, host, a);
        Assert.Contains(All(other), h => h.Kind == Kind.Car && h.From == stands.Number);
    }
}

public class OneThreadTests
{
    /// <summary>A wire that sends by itself what it was told to, as CityWeb/wwwroot/net.js does.</summary>
    sealed class Page(IWire wire) : IWire
    {
        public byte[]? Repeated;
        public void Send(ReadOnlySpan<byte> packet, SocketAddress to) => wire.Send(packet, to);
        public void Repeats(ReadOnlySpan<byte> packet, SocketAddress to) => Repeated = packet.ToArray();
        public int Receive(Span<byte> packet, SocketAddress from) => wire.Receive(packet, from);
        public void Dispose() => wire.Dispose();
    }

    /// <summary>A page in the background gets no frames, so nobody calls Step. No thread: a browser has none.</summary>
    [Theory, InlineData(true), InlineData(false)]
    public void A_page_in_the_background_stays_by_what_its_wire_repeats(bool repeats)
    {
        var (net, files) = (new OnlineTests.Net(), new Same(1));
        using var host = new Host(net.Wire(1), files, "");
        var page = new Page(net.Wire(2));
        using var guest = new Joining(page, OnlineTests.Net.Address(1), host.Code, files, "", 0);
        guest.KeepAlive(alone: true);
        void Go(double seconds, bool there)
        {
            for (double end = net.Now + seconds, next = net.Now; net.Now < end; net.Now += 1 / 60.0)
            {
                host.Step(net.Now);
                if (there) guest.Step(net.Now);
                else if (repeats && net.Now >= next) { page.Send(page.Repeated, OnlineTests.Net.Address(1)); next += .5; }
            }
        }
        Go(2, true);
        Assert.Equal(2, host.There.Count());
        host.Say(Kind.Car, "kei"u8);                                    // and the repeated packet confirms no message that hasn't come
        Go(Party.Silence + 4, false);
        Assert.Equal(repeats ? 2 : 1, host.There.Count());
        if (!repeats) return;
        Go(2, true);
        Assert.Equal((Why.None, 2), (guest.Over, guest.There.Count()));
        bool heard = false;
        while (guest.Next(out var h)) heard |= h.Kind == Kind.Car;
        Assert.True(heard);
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

public class WildfireOnlineTests
{
    static readonly Blaze Fire = new(-48213, 60007, 3, new(3.3f, -1.25f), 41.5f, float.PositiveInfinity,
        [new(-48213, 60007, 3, new(1.25f, -.5f, 1012.375f), 9.5f, 2.25f, 0), new(-48213 + 480, 60007 - 480, 0, new(0, 0, -1.625f), .5f, .25f, 12.5f), new(-48213, 60011, 4, new(0, 2, 327.7f), 12, 3, 12.5f)]);

    static Blaze With(int i, Blaze.Tree tree) => Fire with { Trees = [.. Fire.Trees.Select((t, k) => k == i ? tree : t)] };

    /// <summary>The heights of cars were in 16 bits of cm once, so they floated for whoever was far below the host.</summary>
    [Fact]
    public void A_fire_arrives_as_it_was_from_the_sea_to_the_mountains()
    {
        foreach (var fire in new[] { Fire, Fire with { Rain = 30 } })
        {
            var read = Blaze.Read(fire.Bytes())!;
            Assert.Equal(fire with { Trees = read.Trees }, read);
            Assert.Equal(fire.Trees, read.Trees);
        }
        var largest = Fire with { Trees = [.. Enumerable.Range(0, Blaze.Most).Select(i => Fire.Trees[0] with { X = Fire.X + i, At = i })] };
        Assert.InRange(largest.Bytes().Length, 1, Party.LongestData);
        Assert.Equal(Blaze.Most, Blaze.Read(largest.Bytes())!.Trees.Length);
    }

    [Fact]
    public void A_fire_that_cannot_be_is_left_out()
    {
        var (first, last) = (Fire.Trees[0], Fire.Trees[2]);
        Blaze[] wrong =
        [
            Fire with { Trees = [] }, Fire with { Trees = [.. Enumerable.Repeat(first, Blaze.Most + 1)] }, Fire with { Trunk = 5 }, Fire with { Age = -1 }, Fire with { Age = float.NaN }, Fire with { Age = 1e9f },
            Fire with { Wind = new(float.NaN, 0) }, Fire with { Wind = new(0, 1e5f) }, With(0, first with { At = 1 }), With(0, first with { X = Fire.X + 1 }), With(2, last with { Trunk = 5 }), With(2, last with { At = 3 }),
            With(2, last with { At = float.NaN }), With(2, last with { X = Fire.X + 600 }), With(2, last with { Y = Fire.Y - 600 }), With(2, last with { Foot = new(0, 0, float.NaN) }), With(2, last with { Foot = new(0, 0, 1e6f) }),
            With(2, last with { Foot = new(200, 0, 0) }), With(2, last with { High = -1 }), With(2, last with { High = 200 }), With(2, last with { Wide = 0 }), With(2, last with { Wide = 100 }),
        ];
        for (int i = 0; i < wrong.Length; i++) Assert.True(Blaze.Read(wrong[i].Bytes()) == null, $"number {i}");
        var right = Fire.Bytes();
        for (int n = 0; n < right.Length; n++) Assert.Null(Blaze.Read(right.AsSpan(0, n)));
        Assert.NotNull(Blaze.Read([.. right, 0]));                       // a later version says more
    }

    [Fact]
    public void The_host_tells_all_of_every_fire_and_only_the_host_hears_who_asks_for_one()
    {
        var net = new OnlineTests.Net(.05, .02, .1);
        var host = new Host(net.Wire(1), OnlineTests.Files, "");
        var (a, b) = (OnlineTests.Join(net, host, 2), OnlineTests.Join(net, host, 3));
        var seen = new Dictionary<Party, List<int>> { [host] = [], [a] = [], [b] = [] };
        void Run(double seconds)
        {
            for (double end = net.Now + seconds; net.Now < end; net.Now += 1 / 60.0)
                foreach (var p in seen.Keys) { p.Step(net.Now); while (p.Next(out var h)) if (h.Kind == Kind.Blaze) seen[p].Add(h.Data.Length == 0 ? -1 : Blaze.Read(h.Data)!.X); }
        }
        Run(2);
        // more at once than may be said in a second, as when rain begins, and another car in between
        for (int i = 0; i < 12; i++) host.Say(Kind.Blaze, (Fire with { X = i, Trees = [Fire.Trees[0] with { X = i }] }).Bytes());
        host.Say(Kind.Car, "kei"u8);
        host.Say(Kind.Blaze, []);
        Run(20);
        int[] all = [.. Enumerable.Range(0, 12), -1];
        Assert.Equal(all, seen[a]);
        Assert.Equal(all, seen[b]);
        Assert.Empty(seen[host]);
        // one who asks without end
        var asks = Fire.Bytes();
        for (int i = 0; i < 100; i++) a.Say(Kind.Blaze, asks);
        Run(4);
        Assert.InRange(seen[host].Count, 1, 10);
        Assert.Equal(all, seen[b]);
        Assert.Equal((3, Why.None), (host.There.Count(), a.Over));
        // who has just come gets all that there are, however many
        host.SayTo(b.Number, Kind.Blaze, asks);
        for (int i = 0; i < 40; i++) host.SayTo(b.Number, Kind.Blaze, asks);
        Run(4);
        Assert.Equal(all.Length + 41, seen[b].Count);
    }
}
