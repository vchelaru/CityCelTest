using System.Numerics;
using CarPhysics;
using CityCelTest;
using CityGen;
using Traffic;
using Xunit;
using Xunit.Abstractions;

/// <summary>The blinkers, judged by what the cars really do afterwards: by the way they drove, not by the route they had planned.</summary>
public class SignalTests(ITestOutputHelper output)
{
    static readonly Region City = RegionTests.Region;
    static readonly World Ground = new(City);
    const float Look = .1f;

    readonly record struct Seen(double X, double Y, float Heading, Doing Doing, Link? On, int Signal, bool Lit, float Speed, string Why);

    static TrafficSettings Settings(int seed)
    {
        var s = TrafficSettings.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "traffic.txt")));
        (s.Cars, s.Seed) = (70, seed);
        return s;
    }

    static List<Seen>[] Drive(string hub, int seconds, IEnumerable<Placed>? things = null, Action<TrafficRun>? first = null, int seed = 3)
    {
        var b = City.Hubs[City.Plan.Hubs.FindIndex(h => h.Name == hub)].Bounds;
        var run = new TrafficRun(City, Ground, Settings(seed), (b.X0 + b.X1) / 2, (b.Y0 + b.Y1) / 2, things);
        run.Run(1);
        first?.Invoke(run);
        var seen = run.Cars.All.Select(_ => new List<Seen>()).ToArray();
        for (int k = 0; k < seconds / Look; k++)
        {
            run.Run(Look - 1e-6);
            foreach (var c in run.Cars.All) seen[c.Number].Add(new(c.X, c.Y, c.Heading, c.Doing, c.On, c.Signal, run.Cars.Lit(c), c.Speed, c.Why));
        }
        return seen;
    }

    static readonly Lazy<List<Seen>[]> Runs = new(() => new[] { "Tenjin", "Shinto", "Sakura", "Midori" }.AsParallel().AsOrdered().SelectMany(h => Drive(h, 240)).ToArray());

    static float Turned(Seen from, Seen to) => MathF.IEEERemainder(to.Heading - from.Heading, MathF.Tau);
    static double Far(Seen a, Seen b) => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));
    /// <summary>The first look, that way in time, from which it is so many meters away, or -1 when it stopped being on its way before, or was put somewhere else.</summary>
    static int After(List<Seen> way, int from, double meters, int by = 1)
    {
        for (int k = from; k >= 0 && k < way.Count && way[k].Doing == Doing.Driving && (k == from || Far(way[k], way[k - by]) < 5); k += by) if (Far(way[k], way[from]) >= meters) return k;
        return -1;
    }

    /// <summary>Everything that a car drove from one kind of link to the next: the first look on it, and the first behind it.</summary>
    static IEnumerable<(List<Seen> Way, int In, int Out)> On(Func<Link, bool> which)
    {
        foreach (var way in Runs.Value)
            for (int k = 1; k < way.Count; k++)
            {
                if (way[k].On is not { } l || way[k - 1].On is not { } before || before == l || !which(l)) continue;
                int end = k;
                while (end < way.Count && way[end].On == l) end++;
                if (end < way.Count && way[end].Doing == Doing.Driving) yield return (way, k, end);
            }
    }

    static string Tell(List<Seen> way, int from, int to) => string.Join(" ", Enumerable.Range(from, to - from).Where(i => i >= 0 && i < way.Count && i % 4 == 0).Select(i => $"[{way[i].On?.Kind}{(way[i].On is { } l && Crossing(l) ? "x" + l.Side : "")} {way[i].Signal} v{way[i].Speed:0} h{way[i].Heading:0.0}{(way[i].Why == "on its way" ? "" : " " + way[i].Why)}]"));

    static bool Crossing(Link l) => l is { Kind: LinkKind.Turn, Crossing.Plain: false };

    [Fact]
    public void EveryTurnIsSignaledBeforeItStartsAndNotAfterwards()
    {
        int left = 0, right = 0, off = 0;
        foreach (var (way, first, end) in On(Crossing))
        {
            int before = After(way, first, 12, -1), after = After(way, end, 4);
            if (before < 0 || after < 0) continue;
            float turned = Turned(way[first], way[after]);
            if (MathF.Abs(turned) < .9f) continue;
            int side = Math.Sign(turned);
            // one that changes its mind at the line has less time
            string where = $"{way[first].On!.Network.Name}.{way[first].On!.Road} at {way[first].X:0},{way[first].Y:0}, {(side > 0 ? "left" : "right")}";
            Assert.True(way[first].Signal == side, $"{where}: signal {way[first].Signal} when it began to turn {Tell(way, first - 20, end + 20)}");
            Assert.True(Enumerable.Range(first, end - first).All(k => way[k].Signal == side), $"{where}: went off in the turn");
            for (int k = before; k <= first; k++) Assert.True(way[k].Signal == side || Rethought(way, k, first) || Behind(way, k), $"{where}: signal {way[k].Signal} {Far(way[k], way[first]):0.0} m before {Tell(way, k - 20, end + 20)}");
            if (side > 0) left++; else right++;
            // off, unless there is something else to come
            if (Quiet(way, end)) { Assert.True(way[after].Signal == 0, $"{where}: still on 4 m behind it"); off++; }
        }
        output.WriteLine($"{left} to the left, {right} to the right, {off} looked at behind it");
        Assert.True(left > 40 && right > 40 && off > 40);
    }

    /// <summary>It took another way while it stood there.</summary>
    static bool Rethought(List<Seen> way, int from, int to) => Enumerable.Range(from, to - from).Any(k => way[k].Speed < 1 && way[k].Signal != way[to].Signal);

    /// <summary>It has just come out of another turn or a parking space.</summary>
    static bool Behind(List<Seen> way, int k) => After(way, k, 3, -1) is var j && (j < 0 || Enumerable.Range(j, k - j).Any(i => way[i].On!.Kind != LinkKind.Lane));

    /// <summary>For the next 70 m it goes straight on in its lane.</summary>
    static bool Quiet(List<Seen> way, int from)
    {
        int far = After(way, from, 75), begin = After(way, from, 5);
        if (far < 0 || begin < 0) return false;
        for (int k = from; k <= far; k++)
            if (way[k].On!.Kind is not (LinkKind.Lane or LinkKind.Turn) || way[k].Why is "drives around something" || k > begin && MathF.Abs(Turned(way[begin], way[k])) > .3f) return false;
        return true;
    }

    [Fact]
    public void WhoGoesStraightOnNeverSignals()
    {
        int through = 0, waited = 0;
        foreach (var (way, first, end) in On(Crossing))
        {
            int before = After(way, first, 8, -1);
            // a turn that comes behind the crossing isn't signaled before it
            if (before >= 0 && way[before..first].All(s => s.On is { Kind: LinkKind.Lane }) && MathF.Abs(Turned(way[before], way[end])) < .3f)
            {
                int early = Enumerable.Range(before, first - before).FirstOrDefault(k => way[k].Signal != 0 && !Rethought(way, k, first) && !Behind(way, k) && way[k].Why != "drives around something", -1);
                Assert.True(early < 0, early < 0 ? "" : $"at {way[early].X:0},{way[early].Y:0}: signal {way[early].Signal} before a crossing that it went straight over {Tell(way, before - 20, end + 60)}");
            }
            if (before < 0 || MathF.Abs(Turned(way[before], way[end])) > .3f || !Quiet(way, before) || way[before..end].Any(s => s.On is not { Kind: LinkKind.Lane or LinkKind.Turn })) continue;
            int on = Enumerable.Range(before, end - before).FirstOrDefault(k => way[k].Signal != 0 && !Rethought(way, k, end) && !Behind(way, k), -1);
            Assert.True(on < 0, on < 0 ? "" : $"{way[first].On!.Network.Name}.{way[first].On!.Road} at {way[on].X:0},{way[on].Y:0}: signal {way[on].Signal} and went straight on {Tell(way, before - 20, end + 60)}");
            through++;
            if (way[before..first].Any(s => s.Speed < .1f)) waited++;
        }
        output.WriteLine($"{through} straight over a crossing, {waited} of them had to stop");
        Assert.True(through > 60 && waited > 15);
    }

    [Fact]
    public void ChangesOfLaneAreSignaledBefore()
    {
        int n = 0;
        foreach (var (way, first, end) in On(l => l.Kind == LinkKind.Shift))
        {
            var (a, b) = (way[first], way[end]);
            int side = Math.Sign(MathF.Cos(a.Heading) * (float)(b.Y - a.Y) - MathF.Sin(a.Heading) * (float)(b.X - a.X));
            for (int k = Math.Max(first - 8, 0); k < end - 5; k++) if (way[k].Doing == Doing.Driving) Assert.True(way[k].Signal == side || Rethought(way, k, first + 1), $"at {way[k].X:0},{way[k].Y:0}: signal {way[k].Signal}, {k - first} looks from its start");
            n++;
        }
        output.WriteLine($"{n} changes of lane");
        Assert.True(n > 5);
    }

    [Fact]
    public void ParkingSpacesAreSignaled()
    {
        int into = 0, away = 0;
        foreach (var way in Runs.Value)
            for (int k = 25; k + 60 < way.Count; k++)
            {
                if (way[k - 1].Doing == Doing.Parked && way[k].Doing == Doing.Driving)
                {
                    // out of its space to the side of the road, which it begins 1.5 s after the first light
                    int side = Side(way[k], way[Math.Max(After(way, k, 7), k)]);
                    if (side == 0 || Enumerable.Range(k - 20, 20).Any(i => way[i].Doing != Doing.Parked)) continue;
                    Assert.True(Enumerable.Range(k - 15, 16).All(i => way[i].Signal == side), $"pulls out at {way[k].X:0},{way[k].Y:0} to {side}: {string.Join(" ", Enumerable.Range(k - 15, 16).Select(i => way[i].Signal))}");
                    away++;
                }
                if (way[k - 1].Doing == Doing.Driving && way[k].Doing == Doing.Parked)
                {
                    // from where it left its lane
                    int from = k - 1;
                    while (from > 0 && way[from].On is { Kind: LinkKind.In }) from--;
                    if (from == k - 1 || from == 0) continue;
                    int side = Side(way[from], way[k]);
                    Assert.True(way[from].Signal == side && way[k - 1].Signal == side, $"parks at {way[k].X:0},{way[k].Y:0} on side {side}: {way[from].Signal}, {way[k - 1].Signal}");
                    Assert.True(way[k + 1].Signal == 0, "still on when it is parked");
                    into++;
                }
            }
        output.WriteLine($"{into} parked, {away} pulled out");
        Assert.True(into > 5 && away > 5);

        static int Side(Seen a, Seen b) => MathF.Cos(a.Heading) * (float)(b.Y - a.Y) - MathF.Sin(a.Heading) * (float)(b.X - a.X) is var d && MathF.Abs(d) < .5f ? 0 : Math.Sign(d);
    }

    static readonly string[] Hubs = ["Tenjin", "Shinto", "Midori", "Sakura", "Yunohana", "Minato"];
    /// <summary>Two runs in each town, with two of the four cars and seeds.</summary>
    static readonly (string Hub, int Seed)[] Many = Hubs.SelectMany((h, i) => Enumerable.Range(1, 2).Select(s => (h, s + i % 2 * 2))).ToArray();

    /// <summary>With a car across a narrow street.</summary>
    [Fact]
    public void WhoDrivesAroundSomethingOrTurnsAroundSignals()
    {
        int around = 0, back = 0;
        var runs = Many.AsParallel().AsOrdered().Select(m =>
        {
            var (hub, seed) = m;
            var b = City.Hubs[City.Plan.Hubs.FindIndex(h => h.Name == hub)].Bounds;
            return Drive(hub, 400, [new("car", new((float)b.X0 + 3000, (float)b.Y0), 0, 0)], run =>
            {
                var l = run.Cars.Map.Hub(City.Plan.Hubs.FindIndex(h => h.Name == hub)).Links.Where(l => l.Kind == LinkKind.Lane && l.Fastest > 7).OrderByDescending(l => l.Length).ElementAt(seed - 1);
                var (p, way) = (l.At(l.Length * .6f), l.Way(l.Length * .6f));
                var origin = Car.Near(new((float)l.X, (float)l.Y));
                run.Things.Drive(0, origin, new((float)(l.X - origin.X) + p.X, (float)(l.Y - origin.Y) + p.Y, p.Z), Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.Atan2(way.Y, way.X) + 1.2f), default);
            }, seed);
        }).ToArray();
        foreach (var seen in runs)
            foreach (var way in seen)
                for (int k = 1; k + 20 < way.Count; k++)
                {
                    if (way[k].Why == "drives around something" && way[k - 1].Why != way[k].Why)
                    {
                        Assert.True(way[k].Signal != 0, $"no signal around something at {way[k].X:0},{way[k].Y:0}");
                        around++;
                    }
                    if (way[k].Why == "turns around" && way[k - 1].Why is not ("turns around" or "waits for room to turn around"))
                    {
                        int far = k;
                        while (far + 1 < way.Count && way[far + 1].Why is "turns around" or "waits for room to turn around") far++;
                        Assert.True(Enumerable.Range(k, far - k).All(i => way[i].Signal == -1), $"turns around at {way[k].X:0},{way[k].Y:0} without a signal to the right");
                        back++;
                    }
                }
        output.WriteLine($"{around} around it, {back} turned around");
        Assert.True(around > 3 && back > 1);
    }

    /// <summary>Behind a player who rams everybody.</summary>
    [Fact]
    public void WhoDrivesBackToItsLaneAfterAHitSignals()
    {
        int n = 0;
        var runs = Many.AsParallel().AsOrdered().Select(m => Drive(m.Hub, 300, null, run =>
            run.Steers = TrafficRuns.Reckless(run, run.Cars.Map.Hub(City.Plan.Hubs.FindIndex(h => h.Name == m.Hub)), m.Seed, TrafficRuns.Names[m.Seed - 1], 12.5f), m.Seed)).ToArray();
        foreach (var seen in runs)
            foreach (var way in seen)
                for (int k = 1; k + 30 < way.Count; k++)
                {
                    if (way[k - 1].Doing != Doing.Hit || way[k].Doing != Doing.Driving || way[k].Why is "turns around" or "waits for room to turn around") continue;
                    int far = After(way, k, 6);
                    if (far < 0) continue;
                    if (way.Skip(k).Take(far - k).Any(s => s.Why == "turns around")) continue;      // it waited first, and then signaled that
                    float left = MathF.Cos(way[k].Heading) * (float)(way[far].Y - way[k].Y) - MathF.Sin(way[k].Heading) * (float)(way[far].X - way[k].X);
                    if (MathF.Abs(left) < .7f) continue;
                    Assert.True(way[k].Signal == Math.Sign(left), $"drives {left:0.0} m to the left at {way[k].X:0},{way[k].Y:0}: signal {way[k].Signal} {Tell(way, k, k + 40)}");
                    n++;
                }
        output.WriteLine($"{n} drove back");
        Assert.True(n > 3);
    }

    [Fact]
    public void TheyBlinkAboutOneAndAHalfTimesASecondEachWithItsOwnBeat()
    {
        float slowest = 9, fastest = 0;
        foreach (var way in Runs.Value)
            for (int k = 0, begin; k < way.Count; k++)
            {
                if (way[k].Signal == 0) { Assert.False(way[k].Lit); continue; }
                begin = k;
                while (k + 1 < way.Count && way[k + 1].Signal == way[k].Signal) k++;
                if (k - begin < 100) continue;
                var on = Enumerable.Range(begin + 1, k - begin).Where(i => way[i].Lit && !way[i - 1].Lit).ToArray();
                Assert.True(on.Length > 5, $"{on.Length} times in {(k - begin) * Look} s");
                float rate = (on.Length - 1) / ((on[^1] - on[0]) * Look);
                Assert.True(rate is > 1.35f and < 1.65f, $"{rate} a second");
                (slowest, fastest) = (Math.Min(slowest, rate), Math.Max(fastest, rate));
            }
        output.WriteLine($"{slowest:0.00} to {fastest:0.00} a second");
        Assert.True(fastest > slowest + .12f);
    }
}
