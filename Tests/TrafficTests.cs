using System.Numerics;
using CarPhysics;
using CityCelTest;
using CityGen;
using Traffic;
using Xunit;
using Xunit.Abstractions;

/// <summary>What the tests of the traffic share. They are in two classes, which run beside each other.</summary>
public abstract class TrafficRuns(ITestOutputHelper output)
{
    protected readonly ITestOutputHelper output = output;
    protected static readonly Region City = RegionTests.Region;
    protected static readonly World Ground = new(City);
    protected static TrafficSettings Settings(int cars, int seed)
    {
        var s = TrafficSettings.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "traffic.txt")));
        (s.Cars, s.Seed) = (cars, seed);
        return s;
    }

    protected static TrafficRun In(int hub, int cars, int seed)
    {
        var b = City.Hubs[hub].Bounds;
        return new(City, Ground, Settings(cars, seed), (b.X0 + b.X1) / 2, (b.Y0 + b.Y1) / 2);
    }

    internal static readonly string[] Names = ["kei", "sports", "van", "offroad"];
    protected static CarValues Read(string car) => CarValues.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "cars", car + ".txt")));
    protected static readonly Handling Rules = Handling.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "handling.txt")));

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
        run.Driver = new Car(Read(name), Ground, Rules);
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
        const int cars = 120, steps = 120 * 90;
        int hub = City.Plan.Hubs.FindIndex(h => h.Name == "Tenjin");
        var one = In(hub, cars, 5);
        var two = In(hub, cars, 5);
        var again = In(hub, cars, 5);
        again.Run(30);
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
            var run = In(City.Plan.Hubs.FindIndex(h => h.Name == "Tenjin"), 210, seed);
            run.Run(30);
            foreach (var c in run.Cars.All.Where(c => c.Doing == Doing.Driving))
            {
                // right behind it, or beside it where the lane of the others may be
                foreach (var (back, side) in new[] { (3.6f, 0f), (0, -2.3f) })
                {
                    var origin = Car.Near(new((float)c.X, (float)c.Y));
                    float cos = MathF.Cos(c.Heading), sin = MathF.Sin(c.Heading);
                    var car = new Car(Read("kei"), Ground, Rules) { Things = run.Things };
                    car.Place(new((float)(c.X - origin.X) - back * cos - side * sin, (float)(c.Y - origin.Y) - back * sin + side * cos), c.Heading, c.Height, origin);
                    if (car.Blocked() || car.InThings()) continue;
                    foreach (var name in Names.Skip(1))
                    {
                        if (CarSwap.Spot(car, Read(name)) is not { } spot) continue;
                        close++;
                        var other = new Car(Read(name), Ground, Rules) { Things = run.Things };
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

    /// <summary>Through the city and into its cars: the recording has only the seed and what the driver did, and yet every step comes out the same.</summary>
    [Fact]
    public void ARecordedDriveThroughTrafficRepeatsExactly()
    {
        var folder = Directory.CreateTempSubdirectory("traffic").FullName;
        var steps = new List<SessionStep>();
        string path;
        int hits = 0;
        var hit = new HashSet<int>();
        // full streets, so that it hits somebody soon
        var text = System.Text.RegularExpressions.Regex.Replace(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "traffic.txt")), @"(?m)^(cars\s+)\S+", "${1}210");
        var map = new RoadMap(City);
        int hub = City.Plan.Hubs.FindIndex(h => h.Name == "Tenjin");
        var run = new TrafficRun(City, Ground, TrafficSettings.Parse(text), 0, 0, null, map);
        run.Steers = Reckless(run, map.Hub(hub), 3, "sports", 12.5f);
        var start = run.Driver!.Latest;
        using (var log = new SessionLog(folder))
        {
            path = log.Path;
            var car = new Car(Read("sports"), Ground, Rules) { Things = run.Things };
            log.Uses("car", [("handling.txt", Recording.Read("handling.txt")), ("cars/sports.txt", Recording.Read("cars", "sports.txt"))]);
            log.Uses("city", [("city.txt", "")]);
            log.Uses("things", [("things.txt", Things.ToText(Enumerable.Range(0, run.Things.Count).Select(run.Things.Begins)))]);
            log.Uses("traffic", [("traffic.txt", text)]);
            car.Stepped = c => { run.Cars.Move(Player.Of(c)); hits += run.Cars.All.Count(o => o.Doing == Doing.Hit && hit.Add(o.Number)); log.Step(c); steps.Add(SessionStep.Of(steps.Count + 1, log.Input, c)); };
            void Go()
            {
                log.Placed("test", start.InWorld, start.Heading, start.Height);
                car.Place(start.InWorld, start.Heading, start.Height);
                for (int i = 0; i < 120 * 60; i++)
                {
                    // Reckless may put the car on its way anew, which a recording doesn't know
                    var at = car.Latest.InWorld;
                    var input = run.Steers(car);
                    if (Vector2.Distance(at, car.Latest.InWorld) > 1) break;
                    log.Input = input;
                    car.Advance(log.Input, Car.Step);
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
        Assert.Equal(steps, read.Replay(_ => Ground));
        read.Events.RemoveAll(e => e.Kind == "traffic");
        Assert.NotEqual(steps, read.Replay(_ => Ground));
        Directory.Delete(folder, true);
    }

    /// <summary>What is thrown away every frame makes the game stop for a moment now and then, longest in a browser.</summary>
    [Theory]
    [InlineData("Tenjin")]
    [InlineData("Sakura")]
    public void DrivingMakesNoGarbage(string hub)
    {
        var b = City.Hubs[City.Plan.Hubs.FindIndex(h => h.Name == hub)].Bounds;
        var set = Settings(70, 1);
        var things = new Movables(Cars.Bodies(set), Things.Kinds);
        var map = new RoadMap(City);
        var cars = new Cars(map, set, things) { World = Ground };
        var player = new Player((b.X0 + b.X1) / 2, (b.Y0 + b.Y1) / 2, 500, 0, 3, 1.5f, default);
        long Drive(int seconds)
        {
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 120 * seconds; i++) cars.Move(player);
            return GC.GetAllocatedBytesForCurrentThread() - before;
        }
        long first = Drive(300);
        int trips = cars.All.Sum(c => c.Trips);
        long bytes = Drive(300);
        output.WriteLine($"{first} bytes in the first 5 minutes, {bytes} in the next, {cars.All.Sum(c => c.Trips) - trips} trips in those");
        Assert.True(cars.All.Sum(c => c.Trips) - trips > 30);
        Assert.Equal(0, bytes);
    }

    /// <summary>Otherwise many seeds in the simulations are one run counted many times.</summary>
    [Fact]
    public void AnotherSeedGivesOtherTraffic()
    {
        var ways = new[] { 1, 2 }.Select(seed =>
        {
            var run = In(City.Plan.Hubs.FindIndex(h => h.Name == "Tenjin"), 70, seed);
            run.Run(60);
            return run.Cars.All.Select(c => (Math.Round(c.X), Math.Round(c.Y))).ToHashSet();
        }).ToArray();
        Assert.True(ways[0].Intersect(ways[1]).Count() < 20, $"{ways[0].Intersect(ways[1]).Count()} of 70 cars are at the same place");
    }

    /// <summary>
    /// Ten minutes in every hub at the number of cars that the game has, and five at three times that many. The first is what somebody sees who drives there or
    /// follows a car: hardly anybody may stand for longer than a whole round of the lights. At the second the streets jam; there only nothing may break.
    /// </summary>
    [Theory]
    [InlineData(70)]
    [InlineData(210)]
    public void CarsGetWhereTheyAreGoing(int cars)
    {
        var runs = new TrafficRun[7];
        Parallel.For(0, runs.Length, k => { runs[k] = In(k, cars, 1 + k % 2); runs[k].Run(cars > 100 ? 300 : 600); });
        Report($"{cars} cars", runs);
        Whole(runs);
        Assert.Empty(runs.SelectMany(r => r.Off));
        Assert.All(runs, r => Assert.True(r.Trips > (cars > 100 ? 10 : 20)));
        if (cars > 100) return;
        Assert.Empty(runs.SelectMany(r => r.Touched));
        Assert.True(runs.Sum(r => r.Stands.Count) <= 3 && runs.Sum(r => r.Gone.Count) <= 1 && runs.Sum(r => r.Late.Count) <= 2);
    }
}

/// <summary>With somebody or something in its way.</summary>
public class DisturbedTrafficTests(ITestOutputHelper output) : TrafficRuns(output)
{
    /// <summary>The traffic around somebody who gets in its way, at the normal number of cars. Each town has another place, seed and car.</summary>
    [Theory]
    [InlineData("across a lane")]
    [InlineData("in a crossing")]
    [InlineData("at a ramp")]
    [InlineData("a crate in a lane")]
    [InlineData("a car in a lane")]
    [InlineData("reckless")]
    public void Disturbed(string how)
    {
        var hubs = new[] { "Tenjin", "Shinto", "Midori", "Sakura", "Yunohana", "Minato" }.Select(n => City.Plan.Hubs.FindIndex(h => h.Name == n)).ToArray();
        var runs = new TrafficRun[hubs.Length];
        Parallel.For(0, runs.Length, k =>
        {
            int hub = hubs[k], seed = 1 + k % 2;
            var map = new RoadMap(City);
            var net = map.Hub(hub);
            var luck = new Random(k);
            var b = City.Hubs[hub].Bounds;
            Vector2 middle = new((float)(b.X0 + b.X1) / 2, (float)(b.Y0 + b.Y1) / 2);
            var lanes = net.Links.Where(l => l.Kind == LinkKind.Lane && l.Length > 14 && l.Fastest > 7).ToList();
            var spot = how switch
            {
                "in a crossing" => net.Links.Where(l => l.Kind == LinkKind.Turn && l.Side == 0 && l.Crossing!.Lights).OrderBy(_ => luck.Next()).First(),
                "at a ramp" => net.Enter.Values.ElementAt(luck.Next(net.Enter.Count)),
                _ => lanes[luck.Next(lanes.Count)],
            };
            var p = spot.At(spot.Length / 2);
            var way = spot.Way(spot.Length / 2);
            double x = spot.X + p.X, y = spot.Y + p.Y;
            float heading = MathF.Atan2(way.Y, way.X);
            string? thing = how switch { "a crate in a lane" => "crate", "a car in a lane" => "car", _ => null };
            // each of the four cars in turn
            var size = Read(Names[k % 4]);
            var run = runs[k] = new(City, Ground, Settings(70, seed), x, y, thing == null ? null : [new(thing, middle + new Vector2(3000, 0), 0, 0)], map);
            if (how == "reckless") run.Steers = Reckless(run, net, seed, Names[k % 4], 12.5f);
            else if (thing != null)
            {
                var origin = Car.Near(new((float)x, (float)y));
                run.Things.Drive(0, origin, new((float)(x - origin.X), (float)(y - origin.Y), p.Z), Quaternion.CreateFromAxisAngle(Vector3.UnitZ, heading + .4f), default);
            }
            else
            {
                var stands = new Player(x, y, p.Z, heading + 1.2f, size.Length, size.Width, default);
                var gone = new Player(x, y, 500, 0, 3, 1.46f, default);
                run.Player = t => t is > 60 and < 180 ? stands : gone;
            }
            run.Run(300);
        });
        Report(how, runs);
        Whole(runs);
        // when the player has gone, everybody drives on
        if (runs[0].Player != null) Assert.True(runs.Sum(r => r.Stands.Count(s => s.At > 270)) < 2);
        if (runs[0].Player != null) Assert.True(runs.Sum(r => r.Stands.Count(s => s.Before.Contains("you"))) > 0, "nobody met the player");
        if (how == "reckless")
        {
            Assert.True(runs.Sum(r => r.Hits) > 10, "nobody was hit");
            Assert.Empty(runs.SelectMany(r => r.OverWalks));
        }
        // what lies in a street costs those behind it a turn, and doesn't hold up the whole street
        if (thing(how)) Assert.True(runs.Sum(r => r.Stands.Count) < 10 && runs.Sum(r => r.TurnedAround) > 0);
        Assert.True(runs.Sum(r => r.Trips) > 160);

        static bool thing(string how) => how is "a crate in a lane" or "a car in a lane";
    }

    /// <summary>One that nothing can help may go while the player is near, but only where the player can't see it.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AShutInCarGoesOnlyWhenThePlayerCantSeeIt(bool seen)
    {
        int hub = City.Plan.Hubs.FindIndex(h => h.Name == "Shinto");
        var map = new RoadMap(City);
        var b = City.Hubs[hub].Bounds;
        var run = new TrafficRun(City, Ground, Settings(70, 1), (b.X0 + b.X1) / 2, (b.Y0 + b.Y1) / 2, Enumerable.Range(0, 4).Select(i => new Placed("car", new((float)b.X0 + 3000, (float)b.Y0 + 20 * i), 0, 0)), map);
        run.Run(30);
        // the player stands on a sidewalk beside a lane, and one of the cars is some streets away
        var found = (from c in run.Cars.All
                     where c.Doing == Doing.Driving && c.On is { Kind: LinkKind.Lane, Length: > 20 }
                     from l in map.Hub(hub).Links
                     where l.Kind == LinkKind.Lane
                     let p = l.At(l.Length / 2)
                     let way = l.Way(l.Length / 2)
                     let at = new Vector2((float)l.X + p.X + way.Y * -3.4f, (float)l.Y + p.Y + way.X * 3.4f)
                     let car = new Vector2((float)c.X, (float)c.Y)
                     where Vector2.Distance(at, car) is > 140 and < 300 && MathF.Abs(c.Height - p.Z) < 1
                     let around = Enumerable.Range(0, 16).Select(k => at + 10 * new Vector2(MathF.Cos(k * MathF.Tau / 16), MathF.Sin(k * MathF.Tau / 16))).Append(at)
                     where seen ? Ground.Sight(at, car, .5f) == 1 : around.All(q => Ground.Sight(q, car, -1.5f) < 1)
                     select (Car: c, At: at, p.Z)).First();
        run.Player = _ => new(found.At.X, found.At.Y, found.Z, 0, 3, 1.46f, default);
        run.Run(1);
        var it = found.Car;
        var gone = new List<int>();
        run.Cars.OnTakenAway = (o, _) => gone.Add(o.Number);
        var origin = Car.Near(new((float)it.X, (float)it.Y));
        Vector2 middle = new((float)(it.X - origin.X), (float)(it.Y - origin.Y)), ahead = new(MathF.Cos(it.Heading), MathF.Sin(it.Heading)), left = new(-MathF.Sin(it.Heading), MathF.Cos(it.Heading));
        var spots = new[] { ahead * 6.5f, ahead * -6.5f, left * 2.6f, left * -2.6f };
        for (int i = 0; i < 4; i++) run.Things.Drive(i, origin, new(middle + spots[i], it.Height), Quaternion.CreateFromAxisAngle(Vector3.UnitZ, it.Heading), default);
        run.Run(150);
        output.WriteLine($"{it.Number} at {it.X:0},{it.Y:0}, player at {found.At}, still {it.Stands:0} s: {it.Why}; gone {string.Join(" ", gone)}");
        Assert.Equal(!seen, gone.Contains(it.Number));
    }

    /// <summary>A car waits at the second of two things that lie in the street as it does at the first.</summary>
    [Fact]
    public void TwoThingsMayLieInOneStreet()
    {
        int hub = City.Plan.Hubs.FindIndex(h => h.Name == "Midori");
        var map = new RoadMap(City);
        var b = City.Hubs[hub].Bounds;
        var run = new TrafficRun(City, Ground, Settings(70, 1), (b.X0 + b.X1) / 2, (b.Y0 + b.Y1) / 2, [new("crate", new((float)b.X0 + 3000, (float)b.Y0), 0, 0), new("crate", new((float)b.X0 + 3000, (float)b.Y0 + 9), 0, 0)], map);
        foreach (var (l, i) in map.Hub(hub).Links.Where(l => l.Kind == LinkKind.Lane && l.Length > 30).Take(2).Select((l, i) => (l, i)))
        {
            var p = l.At(l.Length / 2);
            var origin = Car.Near(new((float)l.X, (float)l.Y));
            run.Things.Drive(i, origin, new((float)(l.X - origin.X) + p.X, (float)(l.Y - origin.Y) + p.Y, p.Z), Quaternion.Identity, default);
        }
        run.Run(120);
        Assert.Contains(run.Cars.All, c => c.Trips > 0);
    }

    /// <summary>Along a freeway with full gas, into everybody. Whom it hits flies, but nothing gets lost or stays in something, and afterwards the others drive on.</summary>
    [Fact]
    public void EachCarMayRamTheOthersAtFullSpeed()
    {
        var runs = new TrafficRun[8];
        var fastest = new float[8];
        Parallel.For(0, runs.Length, k =>
        {
            var map = new RoadMap(City);
            var net = map.Freeway(k / 4 * 2);
            var p = net.Links[0].At(0);
            var run = runs[k] = new(City, Ground, Settings(70, 1 + k), net.Links[0].X + p.X, net.Links[0].Y + p.Y, null, map);
            var drive = Reckless(run, net, k, Names[k % 4], 100);
            run.Steers = car => { fastest[k] = Math.Max(fastest[k], car.Latest.Speed); return drive(car); };
            run.Run(150, _ => Assert.All(run.Cars.All, c => Assert.True(double.IsFinite(c.X + c.Y + c.Height) && (c.Doing == Doing.Away || c.Height > -5 && c.Height < 60), $"{c.X} {c.Y} {c.Height}")));
            var end = Player.Of(run.Driver!);
            run.Driver = null;
            run.Player = _ => end with { Height = 500, Velocity = default };
            run.Run(150);
        });
        Report("at full speed", runs);
        for (int k = 0; k < 8; k++) output.WriteLine($"{Names[k % 4]}: up to {fastest[k] * 3.6f:0} km/h, {runs[k].Hits} hit, still off its way at the end: {runs[k].Cars.All.Count(c => c.Doing == Doing.Hit)}");
        Assert.True(fastest.Max() > 50, "nobody was fast");
        Assert.True(runs.Sum(r => r.Hits) > 20, "nobody was hit");
        Whole(runs);
    }
}
