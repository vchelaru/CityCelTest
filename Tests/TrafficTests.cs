using System.Numerics;
using CarPhysics;
using CityCelTest;
using CityGen;
using Traffic;
using Xunit;
using Xunit.Abstractions;

/// <summary>What the tests of the traffic share. All but CityTrafficTests drive in the tiny town.</summary>
public abstract class TrafficRuns(ITestOutputHelper output)
{
    protected readonly ITestOutputHelper output = output;

    /// <summary>Drives along the lanes, no faster than top in m/s, as if nobody else were there: over red lights and into whoever is in its way.</summary>
    internal static Func<Car, DriverInput> Reckless(TrafficRun run, Network net, int seed, string name, float top)
    {
        var luck = new Random(seed);
        var links = net.Links;
        Link on = links[luck.Next(links.Count)];
        while (on.Kind != LinkKind.Lane) on = links[luck.Next(links.Count)];
        float s = 0;
        var from = on.At(0);
        var way = on.Way(0);
        run.Driver = new Car(TinyTown.Read(name), TinyTown.Ground, TinyTown.Rules);
        run.Driver.Place(new((float)(on.X + from.X), (float)(on.Y + from.Y)), MathF.Atan2(way.Y, way.X), from.Z);
        int still = 0, back = 0;
        return car =>
        {
            var now = car.Latest;
            double x = (double)now.Origin.X + now.Position.X, y = (double)now.Origin.Y + now.Position.Y;
            // the place that it steers to stays 7 m ahead, and farther when it is fast
            float ahead = 7 + Math.Max(now.Speed - 12.5f, 0) * .6f;
            for (int k = 0; k < 200; k++)
            {
                var p = on.At(s);
                if (Math.Sqrt((on.X + p.X - x) * (on.X + p.X - x) + (on.Y + p.Y - y) * (on.Y + p.Y - y)) > ahead) break;
                if ((s += .25f) < on.Length) continue;
                var next = on.Next.Where(l => l.Kind is not (LinkKind.In or LinkKind.Out)).ToList();
                (on, s) = (next.Count > 0 ? next[luck.Next(next.Count)] : links.First(l => l.Kind == LinkKind.Lane), 0);
                if (next.Count == 0) { var q = on.At(0); var d = on.Way(0); car.Place(new((float)(on.X + q.X), (float)(on.Y + q.Y)), MathF.Atan2(d.Y, d.X), q.Z); }
            }
            var to = on.At(s);
            float turn = MathF.IEEERemainder(MathF.Atan2((float)(on.Y + to.Y - y), (float)(on.X + to.X - x)) - now.Heading, MathF.Tau);
            still = MathF.Abs(now.Speed) < .5f ? still + 1 : 0;
            if (still > 240) (back, still) = (240, 0);
            if (back-- > 0) return new(-1, -Math.Clamp(turn * 2, -1, 1), true);
            return new(now.Speed < top ? 1 : 0, Math.Clamp(turn * 2.5f, -1, 1), true);
        };
    }

    /// <summary>What has to be so however full the streets are, and whatever stands in them.</summary>
    protected static void Whole(TrafficRun[] runs)
    {
        Assert.Empty(runs.SelectMany(r => r.Red));
        Assert.Empty(runs.SelectMany(r => r.IntoPlayer));
        Assert.Empty(runs.SelectMany(r => r.Forgotten));
    }

    protected void Report(string name, TrafficRun[] runs)
    {
        var all = runs.SelectMany(r => r.Stands).ToList();
        output.WriteLine($"{name}: {runs.Length} runs, {runs.Sum(r => r.Hours):0} car hours, {runs.Sum(r => r.Trips)} trips, stood too long {all.Count} ({string.Join("+", runs.Select(r => r.Stands.Count))}), {all.Count(s => s.Ring)} in rings, {runs.Sum(r => r.Touched.Count)} touched, {runs.Sum(r => r.Off.Count)} off the road, {runs.Sum(r => r.Red.Count)} over red, {runs.Sum(r => r.Late.Count)} late, {runs.Sum(r => r.Gone.Count)} taken away, {runs.Sum(r => r.Hits)} hit, {runs.Sum(r => r.TurnedAround)} turned around");
        foreach (var g in all.GroupBy(s => s.Where.Split(" at ")[0]).OrderByDescending(g => g.Count()).Take(5)) output.WriteLine($"  {g.Count()} at {g.First().Where}: {g.First().Before}");
        foreach (var (what, list) in new[] { ("touched", runs.SelectMany(r => r.Touched)), ("off", runs.SelectMany(r => r.Off)), ("red", runs.SelectMany(r => r.Red)), ("into the player", runs.SelectMany(r => r.IntoPlayer)), ("over a sidewalk", runs.SelectMany(r => r.OverWalks)), ("gone", runs.SelectMany(r => r.Gone)), ("forgotten", runs.SelectMany(r => r.Forgotten)) })
            foreach (var line in list.Take(3)) output.WriteLine($"  {what} {line}");
    }
}

/// <summary>By itself, and as it is recorded.</summary>
public class TrafficTests(ITestOutputHelper output) : TrafficRuns(output)
{
    /// <summary>A recorded drive only replays when the same seed gives the same traffic, to the last bit: in a second run, in one at another place in memory
    /// and on another thread, and after Reset.</summary>
    [Fact]
    public void TheSameSeedGivesTheSameTraffic()
    {
        const int cars = 40, steps = 120 * 60;
        var one = TinyTown.Run(cars, 5);
        var two = TinyTown.Run(cars, 5);
        var again = TinyTown.Run(cars, 5);
        again.Run(20);
        again.Things.Reset();
        again.Cars.Reset();
        var ways = new List<(int, double, double, float, float, string)>[3];
        Parallel.For(0, 3, k =>
        {
            var run = new[] { one, two, again }[k];
            var list = ways[k] = new();
            for (int s = 0; s < steps; s += 12)
            {
                run.Run(12 * Car.Step - 1e-6);
                foreach (var c in run.Cars.All) list.Add((c.Number, c.X, c.Y, c.Height, c.Speed, c.Why));
            }
        });
        foreach (int k in new[] { 1, 2 })
        {
            Assert.Equal(ways[0].Count, ways[k].Count);
            for (int i = 0; i < ways[0].Count; i++) Assert.True(ways[0][i] == ways[k][i], $"run {k}, look {i / cars}: {ways[0][i]} and {ways[k][i]}");
        }
        Assert.True(one.Trips > 5);
    }

    /// <summary>A car that is chosen in the middle of the traffic comes into nobody and not just before anybody.</summary>
    [Fact]
    public void ASwapOfCarsAvoidsTheTraffic()
    {
        int moved = 0, close = 0;
        foreach (int seed in new[] { 1, 2, 3 })
        {
            var run = TinyTown.Run(40, seed);
            run.Run(10);
            foreach (var c in run.Cars.All.Where(c => c.Doing == Doing.Driving))
            {
                // right behind it, or beside it where the lane of the others may be
                foreach (var (back, side) in new[] { (3.6f, 0f), (0, -2.3f) })
                {
                    var origin = Car.Near(new((float)c.X, (float)c.Y));
                    float cos = MathF.Cos(c.Heading), sin = MathF.Sin(c.Heading);
                    var car = new Car(TinyTown.Read("kei"), TinyTown.Ground, TinyTown.Rules) { Things = run.Things };
                    car.Place(new((float)(c.X - origin.X) - back * cos - side * sin, (float)(c.Y - origin.Y) - back * sin + side * cos), c.Heading, c.Height, origin);
                    if (car.Blocked() || car.InThings()) continue;
                    foreach (var name in TinyTown.Names.Skip(1))
                    {
                        if (CarSwap.Spot(car, TinyTown.Read(name)) is not { } spot) continue;
                        close++;
                        var other = new Car(TinyTown.Read(name), TinyTown.Ground, TinyTown.Rules) { Things = run.Things };
                        other.Place(spot.Position, spot.Heading, spot.Height);
                        Assert.False(other.InThings());
                        if (Vector2.Distance(spot.Position, car.Latest.InWorld) < .1f) continue;
                        moved++;
                        Assert.False(other.InThings(1), $"a {name} just before a car at {spot.Position}");
                    }
                }
            }
        }
        output.WriteLine($"{close} swaps, {moved} to another place");
        Assert.True(moved > 20);
    }

    /// <summary>Through the town and into its cars: the recording has only the seed and what the driver did, and yet every step comes out the same.</summary>
    [Fact]
    public void ARecordedDriveThroughTrafficRepeatsExactly()
    {
        var folder = Directory.CreateTempSubdirectory("traffic").FullName;
        var steps = new List<SessionStep>();
        string path;
        int hits = 0;
        var hit = new HashSet<int>();
        // full streets, so that it hits somebody soon
        var text = System.Text.RegularExpressions.Regex.Replace(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "traffic.txt")), @"(?m)^(cars\s+)\S+", "${1}40");
        var run = new TrafficRun(TinyTown.Region, TinyTown.Ground, TrafficSettings.Parse(text), 65, 50);
        run.Steers = Reckless(run, run.Cars.Map.Hub(0), 3, "sports", 12.5f);
        var start = run.Driver!.Latest;
        using (var log = new SessionLog(folder))
        {
            path = log.Path;
            var car = new Car(TinyTown.Read("sports"), TinyTown.Ground, TinyTown.Rules) { Things = run.Things };
            log.Uses("car", [("handling.txt", Recording.Read("handling.txt")), ("cars/sports.txt", Recording.Read("cars", "sports.txt"))]);
            log.Uses("city", [("city.txt", "")]);
            log.Uses("things", [("things.txt", Things.ToText(Enumerable.Range(0, run.Things.Count).Select(run.Things.Begins)))]);
            log.Uses("traffic", [("traffic.txt", text)]);
            car.Stepped = c => { run.Cars.Move(Player.Of(c)); hits += run.Cars.All.Count(o => o.Doing == Doing.Hit && hit.Add(o.Number)); log.Step(c); steps.Add(SessionStep.Of(steps.Count + 1, log.Input, c)); };
            void Go()
            {
                log.Placed("test", start.InWorld, start.Heading, start.Height);
                car.Place(start.InWorld, start.Heading, start.Height);
                for (int i = 0; i < 120 * 30; i++)
                {
                    // Reckless may put the car on its way anew, which a recording doesn't know
                    var at = car.Latest.InWorld;
                    var input = run.Steers(car);
                    if (Vector2.Distance(at, car.Latest.InWorld) > 1) break;
                    log.Input = input;
                    car.Advance(log.Input, Car.Step);
                    // the damage says so in the game, and a replay doesn't work that out
                    if (run.Cars.All.FirstOrDefault(c => c.Doing == Doing.Hit && !c.Wrecked) is not { } struck) continue;
                    struck.Wrecked = true;
                    log.Note($"wreck car={struck.Number} is=1");
                }
            }
            Go();
            log.Note("back");
            run.Things.Reset();
            run.Cars.Reset();
            Go();
        }
        output.WriteLine($"{steps.Count} steps, {hits} cars hit");
        Assert.True(hits > 0);
        var read = Session.Read(path);
        Assert.Equal(steps, read.Replay(_ => TinyTown.Ground));
        var again = new Driven(_ => TinyTown.Ground);
        foreach (var e in read.Events.TakeWhile(e => e.Kind != "back")) again.Take(e);
        Assert.Equal(hits > 0, again.Traffic!.All.Any(c => c.Wrecked));
        read.Events.RemoveAll(e => e.Kind == "traffic");
        Assert.NotEqual(steps, read.Replay(_ => TinyTown.Ground));
        Directory.Delete(folder, true);
    }

    /// <summary>What is thrown away every frame makes the game stop for a moment now and then, longest in a browser.</summary>
    [Fact]
    public void DrivingMakesNoGarbage()
    {
        var set = TinyTown.Settings(20, 1);
        var things = new Movables(Cars.Bodies(set), Things.Kinds);
        var map = new RoadMap(TinyTown.Region);
        var cars = new Cars(map, set, things) { World = TinyTown.Ground };
        var player = new Player(65, 50, 500, 0, 3, 1.5f, default);
        void Drive(int seconds) { for (int i = 0; i < 120 * seconds; i++) cars.Move(player); }
        long first = Allocations.Of(() => Drive(300));
        int trips = cars.All.Sum(c => c.Trips);
        long bytes = Allocations.Least(() => Drive(100));
        output.WriteLine($"{first} bytes in the first 5 minutes, {bytes} in 100 s of the next, {cars.All.Sum(c => c.Trips) - trips} trips in those");
        Assert.True(cars.All.Sum(c => c.Trips) - trips > 30);
        Assert.Equal(0, bytes);
    }

    /// <summary>Otherwise many seeds in the simulations are one run counted many times.</summary>
    [Fact]
    public void AnotherSeedGivesOtherTraffic()
    {
        var ways = new[] { 1, 2 }.Select(seed =>
        {
            var run = TinyTown.Run(40, seed);
            run.Run(30);
            return run.Cars.All.Select(c => (Math.Round(c.X), Math.Round(c.Y))).ToHashSet();
        }).ToArray();
        Assert.True(ways[0].Intersect(ways[1]).Count() < 12, $"{ways[0].Intersect(ways[1]).Count()} of 40 cars are at the same place");
    }

    /// <summary>From the town out onto the road: there are as many cars as the lanes around hold, and the ones too many go only as far away as others appear.</summary>
    [Fact]
    public void ALonelyRoadIsQuiet()
    {
        var set = TinyTown.Settings(40, 1);
        (set.ComeAt, set.GoAt, set.TownEach, set.FreewayEach) = (150, 600, 50, 300);
        var run = new TrafficRun(TinyTown.Region, TinyTown.Ground, set, 65, 50);
        run.Player = t => new(65 + 20 * Math.Clamp(t - 30, 0, 17), 0, 500, 0, 3, 1.5f, default);
        int Here() => run.Cars.All.Count(c => c.Doing != Doing.Away);
        run.Run(30);
        int town = Here();
        var was = new double[40];
        var close = new List<string>();
        run.Run(60, t =>
        {
            foreach (var c in run.Cars.All)
            {
                if (c.Doing == Doing.Away && was[c.Number] is > 0 and < 149) close.Add($"{c.Number} at {was[c.Number]:0} m");
                was[c.Number] = c.Doing == Doing.Away ? 0 : Math.Sqrt((c.X - run.Player(t).X) * (c.X - run.Player(t).X) + c.Y * c.Y);
            }
        });
        output.WriteLine($"{town} cars in the town, {Here()} on the road");
        Assert.Empty(close);
        Assert.True(town >= 15 && Here() is >= 4 and <= 14, $"{town} cars in the town, {Here()} on the road");
        Assert.True(run.Cars.All.Where(c => c.Doing != Doing.Away).Select(c => c.Kind.Model).Distinct().Count() > 1, "all of one kind");
    }

    /// <summary>At the number of cars that are usual and at half of that hardly anybody may stand for longer than a whole round of the lights. With more they jam: there only nothing may break.</summary>
    [Theory]
    [InlineData(12)]
    [InlineData(24)]
    [InlineData(80)]
    public void CarsGetWhereTheyAreGoing(int cars)
    {
        var runs = new TrafficRun[6];
        Parallel.For(0, runs.Length, k => { runs[k] = TinyTown.Run(cars, 1 + k); runs[k].Run(300); });
        Report($"{cars} cars", runs);
        Whole(runs);
        Assert.Empty(runs.SelectMany(r => r.Off));
        Assert.All(runs, r => Assert.True(r.Trips > (cars > 40 ? 8 : 20)));
        if (cars > 40) return;
        Assert.Empty(runs.SelectMany(r => r.Touched));
        Assert.True(runs.Sum(r => r.Stands.Count) <= 3 && runs.Sum(r => r.Gone.Count) <= 1 && runs.Sum(r => r.Late.Count) <= 2);
    }
}

/// <summary>About city.txt itself: its towns have no place where the traffic gets stuck. What cars do by which rule is tested in the tiny town, and that every lane is free and leads on in RoadMapTests.</summary>
public class CityTrafficTests(ITestOutputHelper output) : TrafficRuns(output)
{
    /// <summary>Some minutes in every hub at the number of cars that the game has: what somebody sees who drives there.</summary>
    [Fact]
    public void CarsGetWhereTheyAreGoingInEveryTown()
    {
        var city = RegionTests.Region;
        var ground = new World(city);
        var towns = city.Hubs.Where((_, i) => city.Plan.Hubs[i].Pad == null).ToArray();
        var runs = new TrafficRun[towns.Length];
        Parallel.For(0, runs.Length, k =>
        {
            var b = towns[k].Bounds;
            var set = TrafficSettings.Parse(Recording.Read("traffic.txt"));
            (set.Cars, set.Seed) = (70, 1 + k % 2);
            runs[k] = new(city, ground, set, (b.X0 + b.X1) / 2, (b.Y0 + b.Y1) / 2);
            runs[k].Run(300);
        });
        Report("the city", runs);
        Whole(runs);
        Assert.Empty(runs.SelectMany(r => r.Off));
        Assert.Empty(runs.SelectMany(r => r.Touched));
        // Midori has 7 to 12, by the seed; the island is too small for so many. A trip ends in a space at the curb, and Jokamachi has none: nobody parks
        // on its old streets, where people walk at the edge, nor between a road over the land and the first crossing. There cars only drive through
        bool Parks(int k) => runs[k].Cars.Map.Hub(city.Hubs.IndexOf(towns[k])).Spaces.Count > 0;
        Assert.All(runs.Where((_, k) => city.Plan.Hubs[city.Hubs.IndexOf(towns[k])].Roads.Count > 4 && Parks(k)), r => Assert.True(r.Trips > 5));
        Assert.All(runs.Where((_, k) => !Parks(k)), r => Assert.True(r.Cars.All.Count(c => c.Doing == Doing.Driving) > 5));
        Assert.True(runs.Sum(r => r.Stands.Count) <= 3 && runs.Sum(r => r.Gone.Count) <= 1 && runs.Sum(r => r.Late.Count) <= 2);
    }

    /// <summary>The roads between the towns were too dangerous with one lane each way. A second one that nobody drives on would only be more asphalt.</summary>
    [Theory]
    [InlineData("Asahi")]
    [InlineData("Kita")]
    [InlineData("Yamate")]
    [InlineData("Nishi")]
    public void CarsUseBothLanesOfARoadOverTheLand(string name)
    {
        var city = RegionTests.Region;
        var f = city.Freeways.Find(f => f.Plan.Name == name)!;
        var (x, y) = f.Line.At(f.Line.Length / 2);
        var set = TrafficSettings.Parse(Recording.Read("traffic.txt"));
        (set.Cars, set.Seed) = (70, 1);
        var run = new TrafficRun(city, new World(city), set, x, y);
        var seen = new HashSet<int>[] { new(), new(), new(), new() };        // the cars by way and lane
        run.Run(40, _ =>
        {
            foreach (var c in run.Cars.All)
                if (c.On?.Road == name && f.Line.Locate(c.X, c.Y, out double s, out double off))
                    for (int lane = 0; lane < 2; lane++)
                        if (Math.Abs(Math.Abs(off) - f.Lane(lane, s)) < .6) seen[(off < 0 ? 2 : 0) + lane].Add(c.Number);
        });
        string all = string.Join(", ", seen.Select(s => s.Count));
        output.WriteLine($"{name}: {all}");
        Assert.True(f.Narrow && f.Lanes == 2 && f.Lane(1, f.Line.Length / 2) - f.Lane(0, f.Line.Length / 2) > 3);
        Assert.True(seen.All(s => s.Count >= 5), $"cars by way and lane: {all}");
        Assert.Empty(run.Touched);
    }
}

/// <summary>Who goes first at a crossing, with cars put where they meet.</summary>
public class RightOfWayTests
{
    /// <summary>Two rows come toward it for as long as the light is green. When that ends they stop, and it goes before the others start.</summary>
    [Fact]
    public void WhoTurnsRightAtALightGoesWhenTheGreenEnds()
    {
        var run = TinyTown.Run(17);
        var car = run.Put(0, "Omote", 80, -1.6, 180, -1);
        for (int i = 1; i < 17; i++) run.Put(i, "Omote", 55 - 6 * ((i - 1) / 2), i % 2 == 0 ? 1.6 : 4.4, 0);
        run.Run(25);
        Assert.StartsWith("lets car", car.Why);
        run.Run(20);
        Assert.True(car.On?.Road == "Naka", $"at {car.X:0},{car.Y:0}: {car.Why}");
        Assert.Empty(run.Red);
    }

    /// <summary>Somebody stands right behind the crossing: whoever drove on would stand in the way of the others.</summary>
    [Fact]
    public void ACarStaysOutOfACrossingThatItCantLeave()
    {
        var run = TinyTown.Run(1);
        var car = run.Put(0, "Kita", 45, 111, 0);
        run.Player = _ => new(74, 110.9, 1.5f, 0, 3, 1.46f, default);
        run.Run(9);                                             // a little later it finds a way around
        Assert.True(car.X < 60 && car.Why.StartsWith("waits for room behind the crossing"), $"at {car.X:0.0}: {car.Why}");
    }

    /// <summary>The same behind a wide crossing: while it brakes it looks less far ahead, and must not forget who stands there.</summary>
    [Theory]
    [InlineData(75)]
    [InlineData(77)]
    [InlineData(80)]
    public void ASlowCarKnowsToo(float stands)
    {
        var run = TinyTown.Run(1);
        var car = run.Put(0, "Yoko", 40, 61, 0);
        run.Player = _ => new(stands, 61, 0, 0, 3, 1.46f, default);
        run.Run(8);
        Assert.True(car.X < 56 && car.Why.StartsWith("waits for room behind the crossing"), $"at {car.X:0.0}: {car.Why}");
    }

    /// <summary>The player creeps over a crossing, into the way of one that already turns there. It stops for them, and then drives on.</summary>
    [Theory]
    [InlineData(85, 59, 180, 1, 64, 1)]
    [InlineData(45, 61, 0, -1, 63, 1)]
    public void ACarThatTurnsStopsForAPlayerWhoCreeps(float x, float y, float degrees, int side, float from, float speed)
    {
        var run = TinyTown.Run(1);
        var car = run.Put(0, "Yoko", x, y, degrees, side, 5);
        run.Player = t => new(66.7, from - speed * t, 0, -MathF.PI / 2, 3.4f, 1.48f, new(0, -speed));
        run.Run(40);
        Assert.Empty(run.IntoPlayer);
        Assert.True(Math.Abs(car.X - 65) + Math.Abs(car.Y - 60) > 9, $"at {car.X:0.0},{car.Y:0.0}: {car.Why}");
    }

    /// <summary>Who turns around at an open end needs room behind it, so those behind it stand farther back than in another queue. Two more come over the crossing toward them, and none may stand on it.</summary>
    [Theory]
    [InlineData(26)]
    [InlineData(30)]
    [InlineData(34)]
    public void NobodyStandsOnACrossingBehindOneThatTurnsAround(int past)
    {
        var region = RegionBuilder.Build(RegionPlan.Parse($"""
            hub Machi 町 at 0,0
            road Sando street 0,0 -> {80 + past},0
            road Higashi street 80,-60 -> 80,60
            """));
        var run = new TrafficRun(region, new World(region), TinyTown.Settings(4, 1), 80, 0);
        var x = run.Cars.Map.Hub(0).Crossings.MinBy(c => Math.Abs(c.X - 80) + Math.Abs(c.Y))!;
        var over = x.Turns.Single(t => t.Side == 0 && t.Road == "Sando" && t.Way(0).X > .9f);
        Link lane = over.Next[0], around = lane.Next.Single(l => l.Around);
        for (int i = 0; i < 2; i++) run.Cars.Put(run.Cars.All[i], lane.Length - 3 - 6 * i, 0, lane, around, around.Next[0]);
        for (int i = 2; i < 4; i++) run.Cars.Put(run.Cars.All[i], over.From!.Length - 10 - 8 * (i - 2), 4, over.From, over, lane, around, around.Next[0]);
        var turned = new HashSet<int>();
        run.Run(90, t => Assert.All(run.Cars.All, c =>
        {
            Assert.False(c.On?.Crossing == x && c.Stands > 3, $"{c.Number} stands on the crossing after {t:0} s: {c.Why}");
            if (c.X > 80 && c.Why == "turns around") turned.Add(c.Number);
        }));
        Assert.Equal(4, turned.Count);
        Assert.Empty(run.Touched);
    }

    /// <summary>One that has just turned around gets the place in front of it, but not from those that it stands behind: nobody would ever go.</summary>
    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    public void NobodyWaitsForACarThatStandsBehindIt(int cars)
    {
        var run = TinyTown.Run(cars);
        for (int i = 0; i < cars; i++) run.Put(i, "Toge", 148 + 5 * i, 2.6, 0);
        run.Cars.All[0].Turned = true;
        run.Run(20);
        Assert.All(run.Cars.All, c => Assert.True(c.X > 190, $"{c.Number} at {c.X:0}: {c.Why}"));
    }

    /// <summary>One that has just turned around keeps its own lane free, and nobody waits who isn't in that. A taxi is longer than the others.</summary>
    [Fact]
    public void ATaxiThatTurnedAroundHoldsUpNobodyInTheOtherLane()
    {
        var run = TinyTown.Run(6);
        var taxi = run.Cars.All.First(c => c.Kind.Model == "taxibody");
        var car = run.Put(0, "Yoko", 30, 61, 0);
        run.Put(taxi.Number, "Yoko", 38, 59, 180);
        taxi.Turned = true;
        run.Run(1.5);
        Assert.True(car.Speed > 1, car.Why);
    }

    /// <summary>The player drives over a crossing without looking.</summary>
    [Fact]
    public void ACarLetsAPlayerCrossWhoIsAboutTo()
    {
        for (float when = .8f; when < 2.4f; when += .4f)
        {
            var run = TinyTown.Run(1);
            var car = run.Put(0, "Yoko", 54.5, 61.5, 0);
            run.Player = t => new(65.8, 60 + 8 * (when - t), 0, -MathF.PI / 2, 3, 1.46f, new(0, -8));
            bool lets = false;
            run.Run(when, _ => lets |= car.Why == "lets you cross");
            Assert.True(lets && car.X < 58, $"{when:0.0} s: at {car.X:0.0}, {car.Why}");
            run.Run(3);
            Assert.True(car.X > 58, $"it doesn't drive on: {car.Why}");
            Assert.Empty(run.IntoPlayer);
        }
    }
}

/// <summary>With somebody or something in its way.</summary>
public class DisturbedTrafficTests(ITestOutputHelper output) : TrafficRuns(output)
{
    /// <summary>The traffic around somebody who gets in its way. Each run has another place, seed and car.</summary>
    [Theory]
    [InlineData("across a lane")]
    [InlineData("in a crossing")]
    [InlineData("at a ramp")]
    [InlineData("a crate in a lane")]
    [InlineData("a car in a lane")]
    [InlineData("reckless")]
    public void Disturbed(string how)
    {
        string? thing = how switch { "a crate in a lane" => "crate", "a car in a lane" => "car", _ => null };
        var runs = new TrafficRun[8];
        var (met, past) = (new bool[8], new bool[8]);
        Parallel.For(0, runs.Length, k =>
        {
            var run = runs[k] = TinyTown.Run(24, 1 + k, thing == null ? null : TinyTown.Far(thing));
            var net = run.Cars.Map.Hub(0);
            var luck = new Random(k);
            var lanes = net.Links.Where(l => l.Kind == LinkKind.Lane && l.Length > 14 && l.Fastest > 7).ToList();
            var spot = how switch
            {
                "in a crossing" => net.Links.Where(l => l.Kind == LinkKind.Turn && l.Side == 0 && l.Crossing!.Lights).ElementAt(k),
                "at a ramp" => net.Enter.Values.ElementAt(k % net.Enter.Count),
                _ => lanes[luck.Next(lanes.Count)],
            };
            var at = TinyTown.At((spot, spot.Length / 2));
            // each of the four cars in turn
            var size = TinyTown.Read(TinyTown.Names[k % 4]);
            if (how == "reckless") run.Steers = Reckless(run, net, 1 + k, TinyTown.Names[k % 4], 12.5f);
            else if (thing != null) run.Lay(0, at with { Heading = at.Heading + .4f });
            else
            {
                var stands = new Player(at.X, at.Y, at.Z, at.Heading + 1.2f, size.Length, size.Width, default);
                var gone = new Player(at.X, at.Y, 500, 0, 3, 1.46f, default);
                run.Player = t => t is > 20 and < 110 ? stands : gone;
            }
            int step = 0;
            run.Run(210, _ => { if (thing != null && !past[k]) foreach (var c in run.Cars.All) past[k] |= c.Why == "drives around something"; if (run.Player != null && !met[k] && step++ % 60 == 0) foreach (var c in run.Cars.All) met[k] |= c.Why.Contains("you"); });
        });
        Report(how, runs);
        Whole(runs);
        // when the player has gone, everybody drives on
        if (runs[0].Player != null) Assert.True(runs.Sum(r => r.Stands.Count(s => s.At > 200)) < 2);
        if (runs[0].Player != null) Assert.True(met.Count(m => m) > 4, "hardly anybody met the player");
        if (how == "reckless") Assert.True(runs.Sum(r => r.Hits) > 10, "nobody was hit");
        // what lies in a street doesn't hold up the whole street: those behind it drive around it, or turn around where it leaves no room
        if (thing != null) Assert.True(runs.Sum(r => r.Stands.Count) < 10 && runs.Sum(r => r.TurnedAround) + past.Count(p => p) > 0, $"{runs.Sum(r => r.TurnedAround)} turned around, in {past.Count(p => p)} runs somebody drove past");
        if (thing != null) output.WriteLine($"in {past.Count(p => p)} of 8 runs somebody drove past it");
        Assert.True(runs.Sum(r => r.Trips) > 120);
    }

    /// <summary>One that nothing can help may go while the player is near, but only where the player can't see it.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AShutInCarGoesOnlyWhenThePlayerCantSeeIt(bool seen)
    {
        var run = TinyTown.Run(1, 1, TinyTown.Far("car", "car", "car", "car"));
        var it = seen ? run.Put(0, "Omote", 10, 1.6, 0) : run.Put(0, "Kita", 20, 110, 0);
        // the player stands on a sidewalk beside a lane, some streets away from the car
        var car = new Vector2((float)it.X, (float)it.Y);
        var found = (from net in new[] { run.Cars.Map.Hub(0), run.Cars.Map.Freeway(0) }
                     from l in net.Links
                     where l.Kind == LinkKind.Lane
                     let p = l.At(l.Length / 2)
                     let way = l.Way(l.Length / 2)
                     let at = new Vector2((float)l.X + p.X + way.Y * -3.4f, (float)l.Y + p.Y + way.X * 3.4f)
                     where Vector2.Distance(at, car) is > 125 and < 300 && MathF.Abs(it.Height - p.Z) < 2
                     let around = Enumerable.Range(0, 16).Select(k => at + 10 * new Vector2(MathF.Cos(k * MathF.Tau / 16), MathF.Sin(k * MathF.Tau / 16))).Append(at)
                     where seen ? TinyTown.Ground.Sight(at, car, .5f) == 1 : around.All(q => TinyTown.Ground.Sight(q, car, -1.5f) < 1)
                     select (At: at, p.Z)).First();
        run.Player = _ => new(found.At.X, found.At.Y, found.Z, 0, 3, 1.46f, default);
        run.Run(.1);
        it.Keep = false;
        var gone = new List<int>();
        run.Cars.OnTakenAway = (o, _) => gone.Add(o.Number);
        var origin = Car.Near(new((float)it.X, (float)it.Y));
        Vector2 middle = new((float)(it.X - origin.X), (float)(it.Y - origin.Y)), ahead = new(MathF.Cos(it.Heading), MathF.Sin(it.Heading)), left = new(-MathF.Sin(it.Heading), MathF.Cos(it.Heading));
        var spots = new[] { ahead * 4.5f, ahead * -4.5f, left * 2.6f, left * -2.6f };
        for (int i = 0; i < 4; i++) run.Things.Drive(i, origin, new(middle + spots[i], it.Height), Quaternion.CreateFromAxisAngle(Vector3.UnitZ, it.Heading), default);
        run.Run(100);
        output.WriteLine($"{it.Number} at {it.X:0},{it.Y:0}, player at {found.At}, still {it.Stands:0} s: {it.Why}; gone {string.Join(" ", gone)}");
        Assert.Equal(!seen, gone.Contains(it.Number));
    }

    /// <summary>One that was hit and stands on the road again gets back to a lane by the road, whichever way it was pushed.</summary>
    [Fact]
    public void AShovedCarGetsBackToALaneByTheRoad()
    {
        var runs = new TrafficRun[16];
        Parallel.For(0, runs.Length, k => runs[k] = TinyTown.Shoved(k, 50));
        Report("shoved", runs);
        Assert.True(runs.Sum(r => r.Hits) > 60);
        // where it finds no way that stays on the road it may cross a sidewalk, but only after 20 s: 2 of these 64 do
        var over = runs.SelectMany(r => r.OverWalks).ToList();
        Assert.True(over.Count <= 2 && over.All(o => int.Parse(o.Split(" at ")[^1].Split(' ')[0]) > 20), string.Join("; ", over));
        Assert.True(runs.Sum(r => r.Cars.All.Count(c => c.Doing == Doing.Driving)) > 45);
    }

    /// <summary>A car waits at the second of two things that lie in the street as it does at the first, and gets around it.</summary>
    [Fact]
    public void TwoThingsMayLieInOneStreet()
    {
        var run = TinyTown.Run(2, 1, TinyTown.Far("crate", "crate"));
        run.Lay(0, TinyTown.At(run.Lane("Omote", 90, 1.6, 0)));
        run.Lay(1, TinyTown.At(run.Lane("Naka", 64, 90, 90)));
        var cars = new[] { run.Put(0, "Omote", 75, 1.6, 0), run.Put(1, "Naka", 64, 70, 90) };
        var waited = new bool[2];
        run.Run(40, _ => { for (int i = 0; i < 2; i++) waited[i] |= cars[i].Why == "something lies in its way"; });
        Assert.Equal([true, true], waited);
        Assert.All(cars, c => Assert.True(c.Trips > 0 || c.Took > 0 && c.Stands < 30, c.Why));
    }

    /// <summary>A strip that fell off a car is driven over, also while it still flies. A hood is something to drive around.</summary>
    [Theory]
    [InlineData(1.4f, .05f, .06f, false)]
    [InlineData(1.3f, 1.1f, .15f, true)]
    public void SmallPartsOnTheRoadHoldNobodyUp(float length, float width, float height, bool waits)
    {
        var run = TinyTown.Run(1, 1, TinyTown.Far("part"));
        var it = run.Put(0, "Omote", 75, 1.6, 0);
        var at = TinyTown.At(run.Lane("Omote", 90, 1.6, 0));
        var origin = Car.Near(new((float)at.X, (float)at.Y));
        run.Things.Throw(new(0, new(length, width, height), 2, origin, new((float)(at.X - origin.X), (float)(at.Y - origin.Y), at.Z + .5f), Quaternion.CreateFromAxisAngle(Vector3.UnitZ, 1), new(-3, 0, 2), default));
        var (held, hit) = (false, false);
        run.Run(15, _ => { held |= it.Why is "something lies in its way" or "drives around something"; hit |= it.Doing == Doing.Hit; });
        Assert.Equal((waits, false), (held, hit && !waits));
    }

    /// <summary>Along a freeway with full gas, into everybody. Whom it hits flies, but nothing gets lost or stays in something, and afterwards the others drive on.</summary>
    [Fact]
    public void EachCarMayRamTheOthersAtFullSpeed()
    {
        var runs = new TrafficRun[8];
        var fastest = new float[8];
        Parallel.For(0, runs.Length, k =>
        {
            var run = runs[k] = TinyTown.Run(40, 1 + k);
            // all of them there, on both sides
            for (int i = 0; i < run.Cars.All.Count; i++) run.Put(i, "Toge", 160 + 27 * (i / 2), (i % 4 < 2 ? 2.6 : 6.2) * (1 - i % 2 * 2), i % 2 * 180);
            var drive = Reckless(run, run.Cars.Map.Freeway(0), k, TinyTown.Names[k % 4], 100);
            run.Steers = car => { fastest[k] = Math.Max(fastest[k], car.Latest.Speed); return drive(car); };
            run.Run(.1);
            foreach (var c in run.Cars.All) c.Keep = false;
            run.Run(100, _ => Assert.All(run.Cars.All, c => Assert.True(double.IsFinite(c.X + c.Y + c.Height) && (c.Doing == Doing.Away || c.Height > -5 && c.Height < 60), $"{c.X} {c.Y} {c.Height}")));
            var end = Player.Of(run.Driver!);
            run.Driver = null;
            run.Player = _ => end with { Height = 500, Velocity = default };
            run.Run(100);
        });
        Report("at full speed", runs);
        for (int k = 0; k < 8; k++) output.WriteLine($"{TinyTown.Names[k % 4]}: up to {fastest[k] * 3.6f:0} km/h, {runs[k].Hits} hit, still off its way at the end: {runs[k].Cars.All.Count(c => c.Doing == Doing.Hit)}");
        Assert.True(fastest.Max() > 50, "nobody was fast");
        Assert.True(runs.Sum(r => r.Hits) > 20, "nobody was hit");
        Whole(runs);
    }

    /// <summary>One that was hit drives on, unless it is a wreck. That stays for as long as the player is near, and is as new when it comes again.</summary>
    [Theory, InlineData(false), InlineData(true)]
    public void AWreckStaysWhereItIsUntilNobodySeesIt(bool wreck)
    {
        var run = TinyTown.Run(1);
        var it = run.Put(0, "Omote", 32, 1.6, 0, 0, 5);
        run.Run(.5);
        run.Shove(it, 170, 6);
        double x = it.X, y = it.Y;
        run.Player = _ => new(x, y - 30, it.Height, 0, 3, 1.5f, default);
        run.Run(.1);
        Assert.Equal(Doing.Hit, it.Doing);
        it.Wrecked = wreck;
        run.Run(10);
        (x, y) = (it.X, it.Y);
        run.Run(110);
        Assert.Equal((wreck, wreck), (it.Doing == Doing.Hit, (x, y) == (it.X, it.Y)));
        if (!wreck) return;
        Assert.Empty(run.Gone);
        Assert.Equal("is a wreck", it.Why);
        // it can still be pushed
        run.Shove(it, 90, 11);
        run.Run(5);
        Assert.True(Math.Abs(it.X - x) + Math.Abs(it.Y - y) > .5);
        it.Keep = false;
        run.Player = _ => new(x + 700, y, 0, 0, 3, 1.5f, default);
        int came = it.Came;
        run.Run(80);
        Assert.True(it.Came != came && !it.Wrecked, "it left, and is whole wherever it comes again");
    }

    /// <summary>R puts all cars back.</summary>
    [Fact]
    public void AfterRNoCarIsAWreck()
    {
        var run = TinyTown.Run(4);
        for (int i = 0; i < 4; i++) run.Put(i, "Omote", 20 + 12 * i, 1.6, 0).Wrecked = true;
        run.Things.Reset();
        run.Cars.Reset();
        Assert.All(run.Cars.All, c => Assert.False(c.Wrecked));
    }

    [Fact]
    public void SettingsFromBeforeThereWereWrecksHaveNone()
    {
        string text = Recording.Read("traffic.txt"), old = System.Text.RegularExpressions.Regex.Replace(text, @"(?m)^wrecked_at.*\n", "");
        Assert.InRange(TrafficSettings.Parse(text).WreckedAt, 1, 300);
        Assert.Equal(0, TrafficSettings.Parse(old).WreckedAt);
    }
}
