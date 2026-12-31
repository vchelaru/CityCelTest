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

    /// <summary>A storm throws the cars against each other, and every computer sees other hits. All of them end up with those of the host.</summary>
    [Theory, InlineData(.01, 0), InlineData(.05, .02)]
    public void All_see_the_same_dents_after_a_storm(double lag, double lost)
    {
        var (net, all) = SharedTrafficTests.Begin(24, lag, lost, (new(65, 50), 0), (new(110, 60), 0), (new(300, 40), 0));
        foreach (var c in all) Bends(c);
        SharedTrafficTests.Run(net, all, 3);
        foreach (var c in all) c.Car.Wind = new(48, 10);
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
        public string Car = "";
        public int Hits;
        public Dictionary<int, (Player Of, string Car, int Hits)> Sees = [];
        double _told = double.NaN;

        public void Take(string car)
        {
            (Car, Hits) = (car, 0);
            Party!.Say(Kind.Car, Text(car));
        }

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
                var o = Sees.TryGetValue(h.From, out var known) && known.Of == of ? known : (of, "", 0);
                if (h.Kind == Kind.Car) o = (of, System.Text.Encoding.UTF8.GetString(h.Data), 0);
                if (h.Kind == Kind.Hit) o.Item3++;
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
        public string All => string.Join(", ", Party!.There.Select(p => p.Number == Party.Number ? $"{p.Number} {Name} {Car} {Hits}" : Sees.TryGetValue(p.Number, out var o) ? $"{p.Number} {p.Name} {o.Car} {o.Hits}" : $"{p.Number} {p.Name} ?"));
    }

    /// <summary>Hundreds of times somebody comes, leaves, crashes, comes back, changes the car or is hit, often at the same moment, and the host too ends the game and begins another. A quiet moment later all know the same: who is there, with which name, car and hits.</summary>
    [Theory, InlineData(1), InlineData(2), InlineData(3)]
    public void All_know_who_is_there_whatever_happened(int seed)
    {
        var net = new Net(.04, .02, .02);
        var luck = new Random(seed);
        Program host = new(1, "Host"), full = new(5, "Dan");
        Program[] guests = [new(2, "Ann"), new(3, "Bob"), new(4, "Cy"), full], all = [host, .. guests];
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
                int what = luck.Next(12);
                if (what == 0 && luck.Next(3) == 0) { host.Leaves(luck.Next(2) == 0); Go(luck.Next(2) * .3); Hosts(); }
                else if (g.Party == null) g.Party = Join(net, (Host)host.Party!, g.Port = port++, name: g.Name, who: g.Who);
                else if (what < 3) g.Leaves(true);
                else if (what < 5) g.Leaves(false);
                else if (what < 8 && g.Party is Joining { Joined: true }) g.Take($"car{luck.Next(9)}");
                else if (what < 11 && g.Party is Joining { Joined: true }) g.Hit();
                else host.Hit();
                if (luck.Next(2) == 0) Go(luck.NextDouble() * .4);           // or at the same moment as the next
            }
            Go(Party.Silence + 2);
            var there = all.Where(p => p.Party != null).ToArray();
            Assert.All(there, p => Assert.True(p.Party is Host or Joining { Joined: true }));
            Assert.InRange(there.Length, 1, 3);
            var truth = string.Join(", ", there.OrderBy(p => p.Party!.Number).Select(p => $"{p.Party!.Number} {p.Name} {p.Car} {p.Hits}"));
            foreach (var p in there) Assert.Equal(truth, p.All);
            checks += there.Length;
            if (there.Length == 3) three++;
        }
        output.WriteLine($"{port - 10} times somebody joined, {checks} views compared, {three} times of three");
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
        Assert.All(new[] { host, b, c }, p => Assert.Equal(["Host van 0", "Bob kei 0", "Cy kei 0"], p.All.Split(", ").Select(s => s[2..]).OrderBy(s => s == "Host van 0" ? 0 : s == "Bob kei 0" ? 1 : 2)));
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
}
