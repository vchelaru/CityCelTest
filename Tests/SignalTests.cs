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
    const float Look = .1f;

    readonly record struct Seen(double X, double Y, float Heading, Doing Doing, Link? On, int Signal, bool Lit, float Speed, string Why);

    static List<Seen>[] Watch(TrafficRun run, int seconds)
    {
        var seen = run.Cars.All.Select(_ => new List<Seen>()).ToArray();
        for (int k = 0; k < seconds / Look; k++)
        {
            run.Run(Look - 1e-6);
            See(run, seen);
        }
        return seen;
    }

    static void See(TrafficRun run, List<Seen>[] seen)
    {
        foreach (var c in run.Cars.All) seen[c.Number].Add(new(c.X, c.Y, c.Heading, c.Doing, c.On, c.Signal, run.Cars.Lit(c), c.Speed, c.Why));
    }

    static readonly Lazy<List<Seen>[]> Runs = new(() => Enumerable.Range(1, 4).AsParallel().AsOrdered().SelectMany(seed => Watch(TinyTown.Run(24, seed), 240)).ToArray());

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

    /// <summary>The freeway in bends, and a road at its end that gets a third lane at a crossing.</summary>
    static readonly Lazy<Region> Bends = new(() => RegionBuilder.Build(RegionPlan.Parse(TinyTown.Text
        .Replace("Machi.Omote east -> Hashi", "Machi.Omote east via 298,20 663,1 -> Hashi")
        .Replace("road Oku   street 0,65   -> 70,65", "road Oku street 0,65 -> 140,65\nroad Kai avenue 70,0 -> 140,0\nroad Ura street 140,0 -> 140,65"))));

    /// <summary>The road may bend to the left while a car goes to its right lane.</summary>
    [Fact]
    public void ChangesOfLaneInABendAreSignaledToTheSideOfTheLane()
    {
        int left = 0, right = 0;
        foreach (var way in Drive(430, 0, 60))
            for (int k = 1; k < way.Count; k++)
            {
                if (way[k].On is not { Kind: LinkKind.Shift } l || way[k - 1].On == l) continue;
                var lane = way[k - 1].On!;
                int end = k;
                while (end < way.Count && way[end].On == l) end++;
                if (lane.Kind != LinkKind.Lane || end == way.Count || way[end].Doing != Doing.Driving) continue;
                // the lane that it left goes on beside the one that it came into
                int side = Left(lane.Next.First(o => o.Kind == LinkKind.Lane), way[end]);
                Assert.True(Enumerable.Range(k - 5, end - k).All(i => i < 0 || way[i].Doing != Doing.Driving || way[i].Signal == side || Rethought(way, i, k + 1)), $"at {way[k].X:0},{way[k].Y:0} to {side}: {Tell(way, k - 12, end + 4)}");
                if (side > 0) left++; else right++;
            }
        output.WriteLine($"{left} to the left, {right} to the right");
        Assert.True(left > 10 && right > 10);

        static int Left(Link lane, Seen car)
        {
            float s = lane.Closest(car.X, car.Y).S;
            var (at, way) = (lane.At(s), lane.Way(s));
            return Math.Sign(way.X * (car.Y - lane.Y - at.Y) - way.Y * (car.X - lane.X - at.X));
        }
    }

    [Fact]
    public void ChangesOfLaneInsideACrossingAreSignaledThere()
    {
        var sides = new List<int>();
        for (int k = 0; ; k++)
        {
            var run = new TrafficRun(Bends.Value, new World(Bends.Value), TinyTown.Settings(1, 1), 800, 0);
            // every way from two lanes to three, and back
            var turn = run.Cars.Map.Hub(1).Links.Where(l => l is { Side: 0, Road: "Hiro" or "Kai" } && Crossing(l)).OrderBy(l => l.Number).ElementAtOrDefault(k);
            if (turn == null) break;
            run.Cars.Put(run.Cars.All[0], turn.From!.Length - 12, 4, turn.From, turn, turn.Next[0]);
            var way = Watch(run, 40)[0];
            int first = way.FindIndex(s => s.On == turn), end = way.FindIndex(first + 1, s => s.On != turn);
            Assert.True(first > 0 && end > first, Tell(way, 0, 400));
            double aside = way[end].Y - way[first].Y;
            int side = Math.Abs(aside) < 2 ? 0 : Math.Sign(aside * Math.Cos(way[first].Heading));
            Assert.True(way.Take(first).All(s => s.Signal == 0 || Far(s, way[first]) < 3) && way[first..end].All(s => s.Signal == side), $"{turn.Road} to {side}: {Tell(way, 0, end + 12)}");
            sides.Add(side);
        }
        output.WriteLine(string.Join(" ", sides));
        Assert.True(sides.Contains(1) && sides.Contains(-1) && sides.Contains(0));
    }

    static IEnumerable<List<Seen>> Drive(double x, double y, int cars) => Enumerable.Range(1, 2).AsParallel().AsOrdered()
        .SelectMany(seed => Watch(new TrafficRun(Bends.Value, new World(Bends.Value), TinyTown.Settings(cars, seed), x, y), 200));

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

    /// <summary>Behind a car that stands across one lane, and behind two that shut the street.</summary>
    [Fact]
    public void WhoDrivesAroundSomethingOrTurnsAroundSignals()
    {
        int around = 0, back = 0;
        var streets = new (string Road, float X, float Y, float Degrees)[] { ("Nishi", -1.6f, 85, 90), ("Naka", 63.4f, 85, 90), ("Migi", 131, 42, -90), ("Migi", 131.5f, 75, -90), ("Soto", 799, 45, 90) };
        var runs = streets.SelectMany(s => new[] { (s, false), (s, true) }).Select(w =>
        {
            var (street, shut) = w;
            var run = TinyTown.Run(1, 1, TinyTown.Far("car", "car"));
            var at = TinyTown.At(run.Lane(street.Road, street.X, street.Y, street.Degrees), 1.2f);
            run.Lay(0, at);
            var way = TinyTown.Way(street.Degrees);
            if (shut) run.Lay(1, (at.X + way.Y * 2.8f, at.Y - way.X * 2.8f, at.Z, at.Heading));
            run.Put(0, street.Road, street.X - way.X * 22, street.Y - way.Y * 22, street.Degrees);
            return Watch(run, 60);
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
        Assert.True(around >= 3 && back >= 5);
    }

    /// <summary>A car stands in the left lane shortly before the crossing where it turns left.</summary>
    [Fact]
    public void WhoDrivesAroundSomethingBeforeItsTurnSignalsThatFirst()
    {
        var run = TinyTown.Run(1, 1, TinyTown.Far("car"));
        run.Lay(0, TinyTown.At(run.Lane("Omote", 48, 4.4, 0)));
        run.Put(0, "Omote", 30, 4.4, 0, 1);
        var way = Watch(run, 60)[0];
        int begins = way.FindIndex(s => s.Why == "drives around something"), turns = way.FindIndex(begins + 1, s => s.Heading > .3f);
        Assert.True(begins > 0 && turns > begins, Tell(way, 0, 400));
        Assert.True(way[begins].Signal == -1 && way[turns].Signal == 1 && way.Skip(begins).Take(turns - begins).All(s => s.Signal != 0), Tell(way, begins - 8, turns + 8));
    }

    /// <summary>Four cars that were hit in each of 16 ways.</summary>
    [Fact]
    public void WhoDrivesBackToItsLaneAfterAHitSignals()
    {
        int n = 0;
        var runs = Enumerable.Range(0, 16).AsParallel().AsOrdered().Select(k =>
        {
            var seen = Enumerable.Range(0, 4).Select(_ => new List<Seen>()).ToArray();
            int step = 0;
            TinyTown.Shoved(k, 40, run => { if (step++ % 12 == 0) See(run, seen); });
            return seen;
        }).ToArray();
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
        Assert.True(n > 15);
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
