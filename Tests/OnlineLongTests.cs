using System.Collections;
using System.Numerics;
using System.Reflection;
using CarPhysics;
using CityCelTest;
using Damage;
using Online;
using Traffic;
using Xunit;
using Xunit.Abstractions;
using static OnlineTests;
using Computer = SharedTrafficTests.Computer;
using Player = Online.Player;

/// <summary>Long games, storms, and players who come and go, over a made-up network and with made-up time.</summary>
public class OnlineLongTests(ITestOutputHelper output)
{
    // ------------------------------------------------------------ an hour
    /// <summary>How many things somebody has in lists, queues and arrays, with all that these have.</summary>
    static long Weight(object? o, HashSet<object>? seen = null)
    {
        if (o == null || o is string or IWire or Delegate || o.GetType() is var t && (t.IsPrimitive || t.IsEnum)) return 0;
        if (!t.IsValueType && !(seen ??= new(ReferenceEqualityComparer.Instance)).Add(o)) return 0;
        long all = 0;
        if (o is Array a)
        {
            if (t.GetElementType()!.IsPrimitive) return a.Length;
            foreach (var e in a) all += 1 + Weight(e, seen);
            return all;
        }
        if (o is IEnumerable many and not System.Net.SocketAddress && t.Namespace!.StartsWith("System")) { foreach (var e in many) all += 1 + Weight(e, seen); return all; }
        for (var c = t; c != null && c != typeof(object); c = c.BaseType)
            foreach (var f in c.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)) all += Weight(f.GetValue(o), seen);
        return all;
    }

    /// <summary>The computers' clocks begin at different times and don't go equally fast, their milliseconds begin at 0 again in the middle of it, and more messages are said than their numbers count to.</summary>
    [Fact]
    public void After_an_hour_everything_is_as_in_the_first_minutes()
    {
        const double hour = 3600, wraps = 4294967.296, step = 1 / 30.0;
        var net = new Net(.05, .01, .01) { Now = wraps - hour / 2 };
        double began = net.Now;
        bool swapped = false;                                           // whichever came first is number 1
        double Clock(int i, double now) => i == 0 ? now : i == 1 != swapped ? now * 1.00005 - 400 : now * .99995 + 300;
        var host = new Host(net.Wire(1), Files, "");
        Party[] all = [host, Join(net, host, 2), Join(net, host, 3)];
        for (; !all[1..].All(p => ((Joining)p).Joined); net.Now += step) for (int i = 0; i < 3; i++) all[i].Step(Clock(i, net.Now));
        if (all[1].Number == 2) (all[1], all[2], swapped) = (all[2], all[1], true);
        began = net.Now;
        var (said, heard, wrong, came) = (new int[3], new int[3, 3], 0, new int[3]);
        var late = new List<double>[2] { [], [] };
        List<long> weights = [];
        double delayLeast = 9, delayMost = 0;
        for (int n = 0; net.Now < began + hour; n++, net.Now += step)
        {
            double t = net.Now - began;
            for (int i = 0; i < 3; i++)
            {
                var p = all[i];
                p.Drives(new(20 * t, 0, 0, 0, 0, 0, default, new(20, 0, 0), 0, 0, 0, default, 0, false, 0));
                if (t > 2 && n % 4 == 0) p.Say(Kind.Dent, BitConverter.GetBytes(said[i]++));
                if (n % 1800 == 90 + i) p.Say(Kind.Car, Text("kei"));
                if (n % 30 == i) p.Say(Kind.Hit, new byte[Bump.Size]);
                if (i == 0 && n % 15 == 0) p.Say(Kind.Sky, new byte[53]);
                p.Step(Clock(i, net.Now));
                while (p.Next(out var h))
                {
                    came[i]++;
                    if (h.Kind == Kind.Dent && BitConverter.ToInt32(h.Data) != heard[i, h.From]++) wrong++;
                }
                if (t < 10) continue;
                foreach (var o in p.There)
                    if (o.Number != i)
                    {
                        double behind = t - o.Car.Show(Clock(i, net.Now)).X / 20;
                        late[i == 0 || o.Number == 0 ? 0 : 1].Add(behind);
                        if (i == 0) (delayLeast, delayMost) = (Math.Min(delayLeast, o.Car.Delay), Math.Max(delayMost, o.Car.Delay));
                    }
            }
            if (n % (30 * 60) == 30 * 60 - 1) weights.Add(all.Sum(p => Weight(p)));
        }
        output.WriteLine($"{string.Join(" ", came)} messages came, {string.Join(" ", said)} dents said; weights {string.Join(" ", weights)}; behind {late[0].Min():F3} to {late[0].Max():F3} s and {late[1].Min():F3} to {late[1].Max():F3} s; delay {delayLeast:F3} to {delayMost:F3}");
        Assert.All(all, p => Assert.Equal((Why.None, 3), (p.Over, p.There.Count())));
        Assert.Equal(0, wrong);
        for (int i = 0; i < 3; i++) for (int k = 0; k < 3; k++) if (i != k) Assert.InRange(heard[i, k], said[k] - 20, said[k]);
        Assert.True(came[1] > 65536);
        Assert.InRange(weights.Skip(30).Max(), 0, weights.Take(10).Max() * 1.1);
        Assert.InRange(late[0].Min(), .13, .3);
        Assert.InRange(late[0].Max(), .13, .3);
        Assert.InRange(late[1].Min(), .18, .4);
        Assert.InRange(late[1].Max(), .18, .4);
        Assert.InRange(delayLeast, .04, .09);
        Assert.InRange(delayMost, .04, .09);
    }

    /// <summary>With many of them and some packets lost, a message is late only once and not later with every one that gets lost.</summary>
    [Fact]
    public void Messages_do_not_come_later_and_later()
    {
        var net = new Net(.05, 0, .03);
        var host = new Host(net.Wire(1), Files, "");
        var a = Join(net, host, 2);
        double latest = 0;
        int heard = 0;
        for (int n = 0; n < 60 * 120; n++, net.Now += 1 / 60.0)
        {
            if (a.Joined && n % 8 == 0) a.Say(Kind.Dent, BitConverter.GetBytes(net.Now));
            host.Step(net.Now);
            a.Step(net.Now);
            while (host.Next(out var h)) if (h.Kind == Kind.Dent) (latest, heard) = (Math.Max(latest, net.Now - BitConverter.ToDouble(h.Data)), heard + 1);
        }
        output.WriteLine($"{heard} came, {latest:F2} s late at most");
        Assert.InRange(heard, 850, 900);
        Assert.InRange(latest, .05, 1);
    }

    // ------------------------------------------------------------ the traffic
    /// <summary>As the game does it: every hit that leaves something is kept and told.</summary>
    static void Bends(Computer c) => c.Car.Things!.Hurt = (body, b) =>
    {
        if (body - (c.Car.Things!.Count - c.Cars.All.Count) is >= 0 and var number && body < c.Car.Things.Count && new Hit(b.At, b.Way, b.Speed, b.Wide, b.High, b.Slides) is var hit && hit.Speed > hit.Harmless
            && c.Shared.Hit(c.Cars.All[number], new(b.At, b.Way, b.Speed, b.Wide, b.High, b.Slides))) c.Bent[number]++;
    };

    /// <summary>
    /// A storm throws the cars against each other, and every computer sees other hits. All of them end up with those of the host.
    /// It blows at an angle to the streets, because houses keep the wind off what stands across it behind them (Shelter), and too few cars would go.
    /// </summary>
    [Theory, InlineData(.01, 0), InlineData(.05, .02)]
    public void All_see_the_same_dents_after_a_storm(double lag, double lost)
    {
        var (net, all) = SharedTrafficTests.Begin(24, lag, lost, (new(65, 50), 0), (new(110, 60), 0), (new(300, 40), 0));
        foreach (var c in all) Bends(c);
        SharedTrafficTests.Run(net, all, 3);
        foreach (var c in all) c.Car.Wind = new(40, 40);
        SharedTrafficTests.Run(net, all, 8);
        foreach (var c in all) c.Car.Wind = default;
        SharedTrafficTests.Run(net, all, 8);
        var here = all[0].Cars.All.Where(c => c.Doing != Doing.Away && all.All(o => o.Cars.All[c.Number].Doing != Doing.Away)).Select(c => c.Number).ToArray();
        output.WriteLine($"{here.Length} cars; dents {string.Join(" ", here.Select(n => string.Join("/", all.Select(c => c.Bent.GetValueOrDefault(n)))))}");
        Assert.InRange(here.Sum(n => all[0].Bent.GetValueOrDefault(n)), 10, 100000);
        foreach (var c in all[1..]) Assert.Equal(here.Select(n => $"{n}: {all[0].Bent.GetValueOrDefault(n)}"), here.Select(n => $"{n}: {c.Bent.GetValueOrDefault(n)}"));
    }

    /// <summary>Whoever sees a dented car, is away while others come in its place, and comes back finds a whole one, however often another one came: a packet only counts to 4.</summary>
    [Theory, InlineData(1), InlineData(4), InlineData(8)]
    public void Old_dents_never_come_back(int others)
    {
        var (net, all) = SharedTrafficTests.Begin(4, .03, .02, (new(100, 60), 0), (new(110, 60), 0));
        var (host, guest) = (all[0], all[1]);
        SharedTrafficTests.Run(net, all, 1);
        Assert.True(host.Hit(0));
        SharedTrafficTests.Run(net, all, .5);
        Assert.Equal((1, 1), (host.Bent[0], guest.Bent[0]));
        guest.Place(new(1300, 60), 0);
        SharedTrafficTests.Run(net, all, 3);
        Assert.Equal(Doing.Away, guest.Cars.All[0].Doing);
        int came = host.Cars.All[0].Came;
        for (int i = 0; i < 400 && (byte)(host.Cars.All[0].Came - came) < others; i++)
        {
            if (host.Cars.All[0].Doing != Doing.Away) host.Cars.Reset();
            SharedTrafficTests.Run(net, all, .05);
        }
        Assert.Equal((byte)(came + others), host.Cars.All[0].Came);
        guest.Place(new(110, 60), 0);
        SharedTrafficTests.Run(net, all, 1);
        Assert.NotEqual(Doing.Away, guest.Cars.All[0].Doing);
        Assert.Equal((0, 0), (host.Bent[0], guest.Bent[0]));
    }

    // ------------------------------------------------------------ who comes and goes
    /// <summary>One program, with what its player did and what it knows about the others, as the game keeps it.</summary>
    sealed class Program(int port, string name)
    {
        public int Port = port;                                          // another one each time that it joins
        public readonly ulong Who = (ulong)port;
        public readonly string Name = name;
        public Party? Party;
        public string Car = "", Paint = "";
        public int Hits;
        public Dictionary<int, (Player Of, string Car, int Hits, string Paint)> Sees = [];
        double _told = double.NaN;

        public void Take(string car)
        {
            (Car, Hits, Paint) = (car, 0, "");
            Party!.Say(Kind.Car, Text(car));
        }

        public void Paints(string look) => Party!.Say(Kind.Paint, Text(Paint = look));

        public void Hit() { Hits++; Party!.Say(Kind.Hit, new byte[Bump.Size]); }

        public void Step(double now, double x)
        {
            if (Party == null) return;
            Party.Drives(new(x, 0, 0, 0, 0, 0, default, default, 0, 0, 0, default, 0, false, 0));
            Party.Step(now);
            if (Party.Over != Why.None) { Leaves(false); return; }
            if (Party is Joining { Joined: true } && double.IsNaN(_told)) { _told = now; Take("kei"); }
            while (Party.Next(out var h))
            {
                if (h.From == Party.Number) continue;
                var of = Party[h.From]!;
                var o = Sees.TryGetValue(h.From, out var known) && known.Of == of ? known : (of, "", 0, "");
                if (h.Kind == Kind.Car) o = (of, System.Text.Encoding.UTF8.GetString(h.Data), 0, "");
                if (h.Kind == Kind.Hit) o.Item3++;
                if (h.Kind == Kind.Paint) o.Item4 = System.Text.Encoding.UTF8.GetString(h.Data);
                Sees[h.From] = o;
            }
            foreach (int n in Sees.Keys.Where(n => Party[n] != Sees[n].Of).ToArray()) Sees.Remove(n);
        }

        /// <summary>says: or it crashes.</summary>
        public void Leaves(bool says)
        {
            if (says) Party!.Dispose();
            (Party, _told) = (null, double.NaN);
            Sees = [];
        }

        /// <summary>Everybody it knows, with their cars.</summary>
        public string All => string.Join(", ", Party!.There.Select(p => p.Number == Party.Number ? $"{p.Number} {Name} {Car}{Paint} {Hits}" : Sees.TryGetValue(p.Number, out var o) ? $"{p.Number} {p.Name} {o.Car}{o.Paint} {o.Hits}" : $"{p.Number} {p.Name} ?"));
    }

    /// <summary>Hundreds of times somebody comes, leaves, crashes, comes back, changes the car, paints it or is hit, often at the same moment, and the host too ends the game and begins another. A quiet moment later all know the same: who is there, with which name, car, look and hits.</summary>
    [Theory, InlineData(1), InlineData(2), InlineData(3)]
    public void All_know_who_is_there_whatever_happened(int seed)
    {
        var net = new Net(.04, .02, .02);
        var luck = new Random(seed);
        Program host = new(1, "Host");
        Program[] guests = [.. "Ann Bob Cy Dan Eve Fay Gus".Split(' ').Select((name, i) => new Program(2 + i, name))], all = [host, .. guests];            // one more than fit in
        int port = 10, checks = 0, three = 0;
        void Hosts() { host.Party = new Host(net.Wire(1), Files, host.Name); host.Take("van"); }
        void Go(double seconds) { for (double end = net.Now + seconds; net.Now < end; net.Now += 1 / 60.0) foreach (var p in all) p.Step(net.Now, p.Who * 10); }
        Hosts();
        for (int round = 0; round < 120; round++)
        {
            int many = luck.Next(1, 5);
            for (int i = 0; i < many; i++)
            {
                var g = guests[luck.Next(guests.Length)];
                int what = luck.Next(14);
                if (what == 0 && luck.Next(3) == 0) { host.Leaves(luck.Next(2) == 0); Go(luck.Next(2) * .3); Hosts(); }
                else if (g.Party == null) g.Party = Join(net, (Host)host.Party!, g.Port = port++, name: g.Name, who: g.Who);
                else if (what < 3) g.Leaves(true);
                else if (what < 5) g.Leaves(false);
                else if (what < 8 && g.Party is Joining { Joined: true }) g.Take($"car{luck.Next(9)}");
                else if (what < 11 && g.Party is Joining { Joined: true }) g.Hit();
                else if (what == 11) host.Hit();
                else if (what == 12 && g.Party is Joining { Joined: true }) g.Paints($"look{luck.Next(9)}");
                else host.Paints($"look{luck.Next(9)}");
                if (luck.Next(2) == 0) Go(luck.NextDouble() * .4);           // or at the same moment as the next
            }
            Go(Party.Silence + 2);
            var there = all.Where(p => p.Party != null).ToArray();
            Assert.All(there, p => Assert.True(p.Party is Host or Joining { Joined: true }));
            Assert.InRange(there.Length, 1, Party.Players);
            var truth = string.Join(", ", there.OrderBy(p => p.Party!.Number).Select(p => $"{p.Party!.Number} {p.Name} {p.Car}{p.Paint} {p.Hits}"));
            foreach (var p in there) Assert.Equal(truth, p.All);
            checks += there.Length;
            if (there.Length == Party.Players) three++;
        }
        output.WriteLine($"{port - 10} times somebody joined, {checks} views compared, {three} times of {Party.Players}");
        Assert.InRange(three, 20, 120);
    }

    /// <summary>The game is full, somebody asks, and one of those there leaves: the place is given on, and nobody mixes the two up.</summary>
    [Theory, InlineData(true), InlineData(false)]
    public void Who_waits_gets_in_when_somebody_leaves(bool says)
    {
        var net = new Net(.04, .01, .02);
        Program host = new(1, "Host"), a = new(2, "Ann"), b = new(3, "Bob"), c = new(4, "Cy");
        Program[] all = [host, a, b, c];
        void Go(double seconds) { for (double end = net.Now + seconds; net.Now < end; net.Now += 1 / 60.0) foreach (var p in all) p.Step(net.Now, p.Who * 10); }
        host.Party = new Host(net.Wire(1), Files, host.Name);
        host.Take("van");
        a.Party = Join(net, (Host)host.Party, 2, name: "Ann");
        b.Party = Join(net, (Host)host.Party, 3, name: "Bob");
        Go(1);
        all = [.. all, .. Enumerable.Range(0, Party.Players - 3).Select(i => new Program(10 + i, $"More {i}") { Party = Join(net, (Host)host.Party, 10 + i, name: $"More {i}") })];      // the game is full
        Go(1);
        for (int i = 0; i < 5; i++) a.Hit();
        Go(1);
        if (!says) a.Leaves(false);                                      // it takes the host 5 s to believe that
        c.Party = Join(net, (Host)host.Party, 4, name: "Cy");
        Go(2);
        Assert.False(((Joining)c.Party).Joined);
        if (says) a.Leaves(true);
        Go(says ? 1 : 3.9);
        Assert.True(((Joining)c.Party!).Joined);
        Go(1);
        Assert.All(new[] { host, b, c }, p => Assert.Equal(["Host van 0", "Bob kei 0", "Cy kei 0"], p.All.Split(", ").Select(s => s[2..]).Where(s => !s.StartsWith("More ")).OrderBy(s => s == "Host van 0" ? 0 : s == "Bob kei 0" ? 1 : 2)));
    }

    /// <summary>Lost between the host's answer and its own first word: nobody hears of it, and the place is free again.</summary>
    [Fact]
    public void Who_is_lost_while_joining_leaves_nothing()
    {
        var net = new Net(.04);
        var host = new Host(net.Wire(1), Files, "");
        var a = Join(net, host, 2);
        void Go(double seconds, params Party[] all) { for (double end = net.Now + seconds; net.Now < end; net.Now += 1 / 60.0) foreach (var p in all) p.Step(net.Now); }
        Go(1, host, a);
        for (int i = 0; i < 6; i++)                                      // each asks, the host answers, and that is the last of it
        {
            Join(net, host, 10 + i).Step(net.Now);
            Go(.2, host, a);
        }
        Assert.Equal((2, 2), (host.There.Count(), a.There.Count()));
        Go(5, host, a);
        var b = Join(net, host, 30, name: "Bob");
        Go(1, host, a, b);
        Assert.True(b.Joined);
        Assert.Equal("Bob", a[2]?.Name);
    }

    // ------------------------------------------------------------ the same for all
    /// <summary>Three players drive, are put beside each other and far apart, hit cars, press R and H, each at any time. After every one of these all have the same cars around them, with the same dents, no more than there may be, none in another one and none in a player.</summary>
    [Theory, InlineData(1), InlineData(2)]
    public void All_have_the_same_traffic_whatever_they_did(int seed)
    {
        const int cars = 24;
        var (net, all) = SharedTrafficTests.Begin(cars, .04, .02, (new(65, 50), 0), (new(110, 60), 0), (new(150, 40), 0));
        var luck = new Random(seed);
        Vector2[] places = [new(65, 50), new(110, 60), new(150, 40), new(760, 30), new(300, 40), new(1300, 60)];
        foreach (var c in all) Bends(c);
        int seen = 0, hits = 0;
        double worst = 0;
        var left = new double[cars];                                     // when the host last had each
        void Go(double seconds) => SharedTrafficTests.Run(net, all, seconds, () => { foreach (var o in all[0].Cars.All) if (o.Doing != Doing.Away) left[o.Number] = net.Now; });
        Go(3);
        for (int round = 0; round < 24; round++)
        {
            string did = "";
            for (int i = 0; i < 2; i++)
            {
                int who = luck.Next(3), what = luck.Next(8);
                var c = all[who];
                did += $" {who}:{what}";
                if (what < 3) c.Place(places[luck.Next(places.Length)] + new Vector2(0, 6 * who), 0);
                else if (what == 3) { c.Car.Things!.Reset(); c.Cars.Reset(); c.Bent.Clear(); if (who == 0) c.Dents.Clear(); }        // R
                else if (what == 4) c.Again(cars);                       // H
                else if (what == 5) c.Input = new() { Throttle = luck.Next(2) };
                else if (c.Cars.All.Where(o => o.Doing != Doing.Away).MinBy(o => Vector2.Distance(new((float)o.X, (float)o.Y), c.Car.State.InWorld)) is { } near && Vector2.Distance(new((float)near.X, (float)near.Y), c.Car.State.InWorld) < 60) { if (c.Hit(near.Number)) hits++; }
                Go(luck.NextDouble() * .3);
            }
            Go(4);
            foreach (var c in all)
            {
                var here = c.Cars.All.Where(o => o.Doing != Doing.Away).ToArray();
                Assert.InRange(here.Length, 0, cars);
                foreach (var o in here)
                {
                    var there = all[0].Cars.All[o.Number];
                    if (Vector2.Distance(new((float)o.X, (float)o.Y), c.Car.State.InWorld) > 200) continue;
                    if (there.Doing == Doing.Away && net.Now - left[o.Number] < .6) continue;            // the news is on its way, maybe a second time
                    seen++;
                    double apart = SharedTrafficTests.Apart(o, there);
                    worst = Math.Max(worst, apart);
                    Assert.True(there.Doing != Doing.Away && apart < 6 && c.Shared.Came(o) % 4 == all[0].Shared.Came(there) % 4, $"round {round},{did}: car {o.Number} of player {c.Party.Number} is {apart:F1} m off, {o.Doing} and {there.Doing}, came {c.Shared.Came(o)} and {all[0].Shared.Came(there)}");
                    Assert.True(c.Bent.GetValueOrDefault(o.Number) == all[0].Bent.GetValueOrDefault(o.Number), $"round {round},{did}: car {o.Number} of player {c.Party.Number} has {c.Bent.GetValueOrDefault(o.Number)} dents and not {all[0].Bent.GetValueOrDefault(o.Number)}");
                    Assert.True(here.All(x => x == o || SharedTrafficTests.Apart(x, o) > 1), $"round {round},{did}: car {o.Number} of player {c.Party.Number} is in another one");
                    Assert.True(all.All(x => Vector2.Distance(new((float)o.X, (float)o.Y), x.Car.State.InWorld) > 1), $"round {round},{did}: car {o.Number} of player {c.Party.Number} is in a player");
                }
            }
        }
        output.WriteLine($"{seen} cars compared, {hits} hits, {worst:F1} m off at most");
        Assert.InRange(seen, 300, 100000);
    }

    // ------------------------------------------------------------ the weather
    /// <summary>The host changes the weather slowly, then many times in a second, while packets are lost. All end with its last one, and have every lightning in its order and at about the same moment, whoever comes in the middle of it too.</summary>
    [Fact]
    public void A_storm_is_the_same_for_all()
    {
        var net = new Net(.05, .02, .05);
        var host = new Host(net.Wire(1), Files, "");
        List<Joining> guests = [Join(net, host, 2)];
        var (sky, bolts) = (new Dictionary<Party, Weather>(), new Dictionary<Party, List<(int Of, double At)>>());
        List<(int Of, double At)> struck = [];
        var last = new Weather(18, .5f, 700, new(12, -3), 0, false, default, 50, 480, .6f, .7f, .8f);
        double told = 0;
        var luck = new Random(4);
        for (int n = 0; n < 60 * 90; n++, net.Now += 1 / 60.0)
        {
            double t = n / 60.0;
            if (n == 60 * 40) guests.Add(Join(net, host, 3));            // in the middle
            bool fast = t % 30 > 20;                                     // somebody moves the sliders there
            last = last with { Hour = (float)(18 + t / 120), Drifted = new((float)t * 12, 0) };
            if (n % (fast ? 5 : 60) == 0) last = last with { Rain = luck.NextSingle(), Hail = luck.Next(2) == 0, Wind = new(luck.Next(5, 45), luck.Next(-9, 9)), Much = luck.NextSingle(), Most = luck.NextSingle() };
            if (net.Now >= told) { told = net.Now + .5; host.Say(Kind.Sky, last.Bytes()); }
            if (n % 100 == 50) { struck.Add((n, net.Now)); host.Say(Kind.Strike, new Bolt(n, false, new(900, 200), new(10, 20, 900), 12).Bytes()); }
            foreach (Party p in guests.Prepend<Party>(host))
            {
                p.Step(net.Now);
                while (p.Next(out var h))
                {
                    if (h.Kind == Kind.Sky) sky[p] = Weather.Read(h.Data)!.Value;
                    if (h.Kind == Kind.Strike) (bolts.TryGetValue(p, out var l) ? l : bolts[p] = []).Add((Bolt.Read(h.Data)!.Value.Of, net.Now));
                }
            }
            if (t is > 41 and < 41.01) Assert.InRange(Math.Abs(sky[guests[1]].Hour - last.Hour), 0, .02);      // who comes doesn't wait for a change
        }
        host.Say(Kind.Sky, last.Bytes());
        for (int n = 0; n < 60; n++, net.Now += 1 / 60.0) foreach (Party p in guests.Prepend<Party>(host)) { p.Step(net.Now); while (p.Next(out var h)) if (h.Kind == Kind.Sky) sky[p] = Weather.Read(h.Data)!.Value; else if (h.Kind == Kind.Strike) bolts[p].Add((Bolt.Read(h.Data)!.Value.Of, net.Now)); }
        Assert.All(guests, g => Assert.Equal(last, sky[g]));
        Assert.Equal(struck.Select(b => b.Of), bolts[guests[0]].Select(b => b.Of));
        Assert.Equal(struck.Where(b => b.Of >= bolts[guests[1]][0].Of).Select(b => b.Of), bolts[guests[1]].Select(b => b.Of));
        Assert.InRange(bolts[guests[1]].Count, 28, 31);
        var late = guests.SelectMany(g => bolts[g].Select(b => b.At - struck.First(s => s.Of == b.Of).At)).ToArray();
        output.WriteLine($"lightning {late.Average():F2} s late, {late.Max():F2} at most");
        Assert.InRange(late.Max(), .04, .6);

        guests[0].Say(Kind.Strike, new Bolt(1, false, new(900, 200), new(10, 20, 900), 12).Bytes());
        for (int n = 0; n < 60; n++, net.Now += 1 / 60.0) foreach (Party p in guests.Prepend<Party>(host)) { p.Step(net.Now); while (p.Next(out var h)) Assert.NotEqual(Kind.Strike, h.Kind); }
        Assert.Equal((Why.Closed, 2), (guests[0].Over, host.There.Count()));
    }

    /// <summary>Hits go on while somebody joins, so some are on their way right then: they too arrive once, in the same order.</summary>
    [Fact]
    public void Who_joins_while_a_car_is_hit_has_every_dent_once()
    {
        for (int k = 0; k < 12; k++)
        {
            var (net, all) = SharedTrafficTests.Begin(1, .04, .02, (new(100, 60), 0), (new(110, 60), 0));
            SharedTrafficTests.Run(net, all, 1 + k * .023);
            all[1].Place(new((float)all[0].Cars.All[0].X, (float)all[0].Cars.All[0].Y - 4), 0);
            SharedTrafficTests.Run(net, all, .3);
            int n = 0;
            void Hits() { if (++n % 8 == 0) all[n / 8 % 2].Shared.Hit(all[n / 8 % 2].Cars.All[0], new(new(1, 0, .5f), new(-1, 0, 0), 5 + n * .01f, 1, 1, null)); }
            SharedTrafficTests.Run(net, all, 1, Hits);
            var late = new Computer(Join(net, (Host)all[0].Party, 9), 1, new(105, 60), 0);
            SharedTrafficTests.Run(net, all = [.. all, late], 1.5, Hits);
            SharedTrafficTests.Run(net, all, 2);
            var dents = all.Select(c => c.Dents.Of(0, c.Shared.Came(c.Cars.All[0])).Select(h => Bump.Read(h)!.Value.Speed).ToArray()).ToArray();
            Assert.InRange(dents[0].Length, 15, 25);
            Assert.All(dents, d => Assert.Equal(dents[0], d));
        }
    }

    /// <summary>A guest's computer stands still for a moment, and the news of that time come all at once. Then the traffic is again where the host has it: far cars were ahead for half a minute.</summary>
    [Theory, InlineData(1), InlineData(4)]
    public void Traffic_is_right_again_after_a_guest_stood_still(double stall)
    {
        var (net, all) = SharedTrafficTests.Begin(40, .01, 0, (new(65, 50), 0), (new(560, 30), 0));
        SharedTrafficTests.Run(net, all, 20);
        SharedTrafficTests.Run(net, all[..1], stall);
        SharedTrafficTests.Run(net, all, 1);
        int far = 0;
        double most = 0;
        SharedTrafficTests.Run(net, all, 3, () =>
        {
            foreach (var o in all[1].Cars.All)
            {
                var h = all[0].Cars.All[o.Number];
                if (o.Doing != Doing.Driving || h.Doing != Doing.Driving || h.Speed < 6 || all[1].Shared.Came(o) % 4 != h.Came % 4) continue;
                if (Vector2.Distance(new((float)o.X, (float)o.Y), all[1].Car.State.InWorld) > 380) far++;
                double ahead = ((o.X - h.X) * Math.Cos(h.Heading) + (o.Y - h.Y) * Math.Sin(h.Heading)) / h.Speed;
                if (Math.Abs(ahead) > Math.Abs(most)) most = ahead;
            }
        });
        output.WriteLine($"{far} times a far car, at most {most:F2} s ahead");
        Assert.InRange(far, 50, 100000);
        Assert.InRange(most, -.2, .2);
    }
}
