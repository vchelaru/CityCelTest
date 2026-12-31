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
}
