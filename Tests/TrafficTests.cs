using System.Numerics;
using CarPhysics;
using CityCelTest;
using CityGen;
using Traffic;
using Xunit;
using Xunit.Abstractions;

public class TrafficTests(ITestOutputHelper output)
{
    static readonly Region City = RegionTests.Region;
    static readonly World Ground = new(City);
    static TrafficSettings Settings(int cars, int seed)
    {
        var s = TrafficSettings.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "traffic.txt")));
        (s.Cars, s.Seed) = (cars, seed);
        return s;
    }

    static TrafficRun In(int hub, int cars, int seed)
    {
        var b = City.Hubs[hub].Bounds;
        return new(City, Ground, Settings(cars, seed), (b.X0 + b.X1) / 2, (b.Y0 + b.Y1) / 2);
    }

    /// <summary>A recorded drive only replays when the same seed gives the same traffic, to the last bit: in a second run, in one at another place in memory
    /// and on another thread, and after Reset.</summary>
    [Fact]
    public void TheSameSeedGivesTheSameTraffic()
    {
        const int cars = 120, steps = 120 * 180;
        int hub = City.Plan.Hubs.FindIndex(h => h.Name == "Tenjin");
        var one = In(hub, cars, 5);
        var two = In(hub, cars, 5);
        var again = In(hub, cars, 5);
        again.Run(60);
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
        Assert.True(one.Trips > 10);
    }

    static readonly CarValues Kei = CarValues.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "cars", "kei.txt")));
    static readonly Handling Rules = Handling.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "handling.txt")));

    /// <summary>Drives along the lanes at 45 km/h as if nobody else were there: over red lights and into whoever is in its way.</summary>
    static Func<Car, DriverInput> Reckless(TrafficRun run, int hub, int seed)
    {
        var luck = new Random(seed);
        var links = run.Cars.Map.Hub(hub).Links;
        Link on = links[luck.Next(links.Count)];
        while (on.Kind != LinkKind.Lane) on = links[luck.Next(links.Count)];
        float s = 0;
        var from = on.At(0);
        var way = on.Way(0);
        run.Driver = new Car(Kei, Ground, Rules);
        run.Driver.Place(new((float)(on.X + from.X), (float)(on.Y + from.Y)), MathF.Atan2(way.Y, way.X), from.Z);
        int still = 0, back = 0;
        return car =>
        {
            var now = car.Latest;
            double x = (double)now.Origin.X + now.Position.X, y = (double)now.Origin.Y + now.Position.Y;
            // the place that it steers to stays 7 m ahead
            for (int k = 0; k < 40; k++)
            {
                var p = on.At(s);
                if (Math.Sqrt((on.X + p.X - x) * (on.X + p.X - x) + (on.Y + p.Y - y) * (on.Y + p.Y - y)) > 7) break;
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
            return new(now.Speed < 12.5f ? 1 : 0, Math.Clamp(turn * 2.5f, -1, 1), true);
        };
    }

    /// <summary>The traffic around somebody who gets in its way, at the normal number of cars.</summary>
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
        const int seeds = 2;
        var runs = new TrafficRun[hubs.Length * seeds];
        Parallel.For(0, runs.Length, k =>
        {
            int hub = hubs[k / seeds], seed = 1 + k % seeds;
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
            var run = runs[k] = new(City, Ground, Settings(70, seed), x, y, thing == null ? null : [new(thing, middle + new Vector2(3000, 0), 0, 0)], map);
            if (how == "reckless") run.Steers = Reckless(run, hub, seed);
            else if (thing != null)
            {
                var origin = Car.Near(new((float)x, (float)y));
                run.Things.Drive(0, origin, new((float)(x - origin.X), (float)(y - origin.Y), p.Z), Quaternion.CreateFromAxisAngle(Vector3.UnitZ, heading + .4f), default);
            }
            else
            {
                var stands = new Player(x, y, p.Z, heading + 1.2f, 3, 1.46f, default);
                var gone = new Player(x, y, 500, 0, 3, 1.46f, default);
                run.Player = t => t is > 60 and < 240 ? stands : gone;
            }
            run.Run(600);
        });
        Report(how, runs);
        Whole(runs);
        // when the player has gone, everybody drives on
        if (runs[0].Player != null) Assert.True(runs.Sum(r => r.Stands.Count(s => s.At > 330)) < 4);
        if (runs[0].Player != null) Assert.True(runs.Sum(r => r.Stands.Count(s => s.Before.Contains("you"))) > 0, "nobody met the player");
        if (how == "reckless") Assert.True(runs.Sum(r => r.Hits) > 20, "nobody was hit");
        Assert.True(runs.Sum(r => r.Trips) > 700);
    }

    /// <summary>What has to be so however full the streets are, and whatever stands in them.</summary>
    static void Whole(TrafficRun[] runs)
    {
        Assert.Empty(runs.SelectMany(r => r.Red));
        Assert.Empty(runs.SelectMany(r => r.IntoPlayer));
        Assert.Empty(runs.SelectMany(r => r.Forgotten));
    }

    void Report(string name, TrafficRun[] runs)
    {
        var all = runs.SelectMany(r => r.Stands).ToList();
        output.WriteLine($"{name}: {runs.Length} runs, {runs.Sum(r => r.Hours):0} car hours, {runs.Sum(r => r.Trips)} trips, stood too long {all.Count} ({string.Join("+", runs.Select(r => r.Stands.Count))}), {all.Count(s => s.Ring)} in rings, {runs.Sum(r => r.Touched.Count)} touched, {runs.Sum(r => r.Off.Count)} off the road, {runs.Sum(r => r.Red.Count)} over red, {runs.Sum(r => r.Late.Count)} late, {runs.Sum(r => r.Gone.Count)} taken away, {runs.Sum(r => r.Hits)} hit");
        foreach (var g in all.GroupBy(s => s.Where.Split(" at ")[0]).OrderByDescending(g => g.Count()).Take(5)) output.WriteLine($"  {g.Count()} at {g.First().Where}: {g.First().Before}");
        foreach (var (what, list) in new[] { ("touched", runs.SelectMany(r => r.Touched)), ("off", runs.SelectMany(r => r.Off)), ("red", runs.SelectMany(r => r.Red)), ("into the player", runs.SelectMany(r => r.IntoPlayer)), ("gone", runs.SelectMany(r => r.Gone)), ("forgotten", runs.SelectMany(r => r.Forgotten)) })
            foreach (var line in list.Take(3)) output.WriteLine($"  {what} {line}");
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
    /// Ten minutes in every hub, at the number of cars that the game has and at three times that many. The first is what somebody sees who drives there or
    /// follows a car: hardly anybody may stand for longer than a whole round of the lights. At the second the streets jam; there only nothing may break.
    /// </summary>
    [Theory]
    [InlineData(70)]
    [InlineData(210)]
    public void CarsGetWhereTheyAreGoing(int cars)
    {
        int seeds = cars > 100 ? 1 : 2;
        var runs = new TrafficRun[7 * seeds];
        Parallel.For(0, runs.Length, k => { runs[k] = In(k / seeds, cars, 1 + k % seeds); runs[k].Run(600); });
        Report($"{cars} cars", runs);
        Whole(runs);
        Assert.Empty(runs.SelectMany(r => r.Off));
        Assert.All(runs, r => Assert.True(r.Trips > 20));
        if (cars > 100) return;
        Assert.Empty(runs.SelectMany(r => r.Touched));
        Assert.True(runs.Sum(r => r.Stands.Count) <= 6 && runs.Sum(r => r.Gone.Count) <= 2 && runs.Sum(r => r.Late.Count) <= 4);
    }
}
