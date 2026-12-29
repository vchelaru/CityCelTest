using System.Numerics;
using CarPhysics;
using CityCelTest;
using CityGen;
using Traffic;
using Xunit;
using Xunit.Abstractions;

/// <summary>The cars that are parked in the towns: walls and scenery until something hits them, and things from then on.</summary>
public class ParkedCarsTests(ITestOutputHelper output)
{
    static readonly Region City = RegionTests.Region;
    static readonly World Ground = new(City);
    static readonly string[] Names = ["kei", "sports", "van", "offroad"];
    static readonly Handling Rules = Handling.Parse(Recording.Read("handling.txt"));
    static CarValues Read(string name) => CarValues.Parse(Recording.Read("cars", name + ".txt"));
    static readonly (int Hub, Standing Car)[] Parked = City.Hubs.SelectMany((_, i) => WorldArea.Of(new(City), i).Parked.Select(p => (i, p))).ToArray();
    static Movables NoThings() => new([], Things.Kinds);
    static Vector2 At(Standing s) => new((float)s.X, (float)s.Y);
    static Vector2 Way(float heading) => new(MathF.Cos(heading), MathF.Sin(heading));

    static (Vector3 At, Quaternion Turn) Place(Movables t, int k) => t.Place(t.Pushed(k), default);
    static float Moved(Movables t, int k) => Place(t, k).At is var p ? Vector2.Distance(new(p.X, p.Y), At(t.Stood(k))) : 0;

    /// <summary>Is there nothing but level road behind it, for a run?</summary>
    static bool HasRun(Standing s, float run)
    {
        for (float d = 3; d < run + 2.5f; d += .5f)
        {
            var p = At(s) - Way(s.Heading) * d;
            if (Ground.PushOut(p, 1) != Vector2.Zero || Ground.GroundAt(p, s.Height + 1) is var g && (g.Surface != Surface.Road || MathF.Abs(g.Height - s.Height) > .8f)) return false;
        }
        return true;
    }

    /// <summary>Into the back of it with full gas, from some meters behind.</summary>
    static (Car Car, Movables Things) Hit(Standing s, string name, float seconds = 2.5f, float run = 9)
    {
        var things = NoThings();
        var car = new Car(Read(name), Ground, Rules) { Things = things };
        car.Place(At(s) - Way(s.Heading) * run, s.Heading, s.Height);
        for (int i = 0; i < seconds * 120; i++) car.Advance(new(1, 0), Car.Step);
        return (car, things);
    }

    // one that is a wall, or stands in no town
    [Fact]
    public void A_hit_moves_a_parked_car_in_every_town_and_with_every_car()
    {
        foreach (var town in Parked.GroupBy(p => p.Hub))
        {
            var cars = town.Select(p => p.Car).Where(s => HasRun(s, 9)).GroupBy(s => s.Kind).SelectMany(g => g.Take(2)).ToArray();
            output.WriteLine($"{City.Plan.Hubs[town.Key].Name}: {town.Count()} parked, tried {string.Join(", ", cars.Select(s => s.Kind))}");
            Assert.NotEmpty(cars);
            foreach (var s in cars)
                foreach (var name in Names)
                {
                    var (car, things) = Hit(s, name);
                    Assert.True(things.PushedCount > 0 && things.Stood(0) == s, $"{name} did not hit {s}");
                    Assert.True(Moved(things, 0) > 1, $"{name} moved {s} by {Moved(things, 0):0.00} m");
                    Assert.True(Vector2.Dot(car.Latest.InWorld - At(s), Way(s.Heading)) > -1.5f, $"{name} is stopped by {s}");
                }
        }
        Assert.Equal(["car", "taxi", "truck"], Parked.Select(p => p.Car.Kind).Distinct().Order());
    }

    [Fact]
    public void A_heavier_one_moves_less()
    {
        float[] speeds = Array.ConvertAll(new[] { "car", "truck", "taxi" }, kind =>
        {
            var things = new Movables([new(kind, default, 0, 0)], Things.Kinds);
            var hitter = new Hitter { Solid = Things.Kinds["car"].Solid, At = new(-5, 0, .5f), Turn = Quaternion.Identity, Mass = 700, Inertia = 1.2f, Velocity = new(10, 0, 0) };
            for (int i = 0; i < 120 && !things.Step(1 / 120f, new Level(), default, ref hitter); i++) hitter.At.X += 10 / 120f;
            return things.Motion(0).Velocity.X;
        });
        output.WriteLine($"car, truck, taxi: {string.Join(", ", speeds)} m/s");
        Assert.True(speeds[0] > speeds[1] + .1f && speeds[1] > speeds[2] + .5f && speeds[2] > 3);
    }

    sealed class Level : IWorld
    {
        public Vector2 PushOut(Vector2 center, float radius) => default;
        public (float, Surface) GroundAt(Vector2 point) => (0, Surface.Road);
    }

    // the traffic, the choice of a car and the places on the map ask the world, and must still find them there
    [Fact]
    public void One_that_nobody_hit_stays_as_solid_as_it_was_for_everybody_else()
    {
        var things = NoThings();
        var car = new Car(Read("kei"), Ground, Rules) { Things = things };
        var random = new Random(1);
        foreach (var (_, s) in Parked)
            for (int i = 0; i < 20; i++)
            {
                var p = At(s) + new Vector2(random.NextSingle() * 6 - 3, random.NextSingle() * 6 - 3);
                Assert.Equal(Ground.PushOut(p, .7f, s.Height), car.World.PushOut(p, .7f, s.Height));
                if (Vector2.Distance(p, At(s)) < .7f) Assert.NotEqual(default, car.World.PushOut(p, .7f, s.Height));
            }
        car.Place(At(Parked[0].Car), 0, Parked[0].Car.Height);
        Assert.True(car.Blocked());
        // driving past closely touches none
        var one = Parked.Select(p => p.Car).First(s => HasRun(s, 20));
        var left = new Vector2(-Way(one.Heading).Y, Way(one.Heading).X);
        foreach (int side in new[] { -1, 1 })
        {
            car.Place(At(one) - Way(one.Heading) * 12 + left * (side * 1.62f), one.Heading, one.Height);
            for (int i = 0; i < 240; i++) car.Advance(new(car.Latest.Speed < 6 ? 1 : 0, 0), Car.Step);
        }
        Assert.Equal(0, things.PushedCount);
    }

    [Fact]
    public void A_pushed_one_stays_there_when_its_town_comes_anew_and_goes_back_with_everything()
    {
        var s = Parked.Select(p => p.Car).First(s => HasRun(s, 9));
        var (car, things) = Hit(s, "offroad");
        for (int i = 0; i < 600; i++) car.Advance(new(car.Latest.Speed > .2f ? -1 : 0, 0), Car.Step);
        Assert.Equal(0, things.Awake);
        var there = Place(things, 0);
        // far away, then the same town built again
        car.Place(new(3000, 3000), 0);
        car.World = new World(City);
        for (int i = 0; i < 120; i++) car.Advance(new(1, 0), Car.Step);
        Assert.Equal(there, Place(things, 0));
        Assert.Equal(default, car.World.PushOut(At(s), .5f, s.Height));
        Assert.Equal(default, car.World.From(new(1024, 0)).PushOut(At(s) - new Vector2(1024, 0), .5f, s.Height));
        things.Reset();
        Assert.Equal(0, things.PushedCount);
        Assert.NotEqual(default, car.World.PushOut(At(s), .5f, s.Height));
        // and it can be hit again
        car.Place(At(s) - Way(s.Heading) * 9, s.Heading, s.Height);
        for (int i = 0; i < 300; i++) car.Advance(new(1, 0), Car.Step);
        Assert.True(Moved(things, 0) > 1);
    }

    // a thing that flies into one, or a car of the traffic after a bump
    [Fact]
    public void Something_that_was_hit_pushes_a_parked_one_too()
    {
        var s = Parked.Select(p => p.Car).First(s => HasRun(s, 12));
        var things = new Movables([new("taxibody", At(s) - Way(s.Heading) * 6, s.Height, s.Heading)], Things.Kinds);
        // hit once, and from then on nothing else is there
        var origin = Car.Near(At(s));
        var near = Ground.From(origin);
        var hitter = new Hitter { Solid = Things.Kinds["taxibody"].Solid, At = new(At(s) - Way(s.Heading) * 11 - origin, s.Height + .6f), Turn = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, s.Heading), Mass = 2000, Inertia = 1.2f, Velocity = new(Way(s.Heading) * 14, 0) };
        for (int i = 0; i < 20; i++)
        {
            things.Step((float)Car.Step, near, origin, ref hitter);
            hitter.At += hitter.Velocity * (float)Car.Step;
        }
        Assert.Equal((1, 0), (things.Awake, things.PushedCount));
        for (int i = 0; i < 600; i++) things.Step((float)Car.Step, near, origin);
        Assert.Equal(1, things.PushedCount);
        Assert.True(Moved(things, 0) > .3f, $"{Moved(things, 0)} m");
    }

    [Fact]
    public void Driving_past_them_makes_no_garbage_and_no_things()
    {
        var things = NoThings();
        var car = new Car(Read("kei"), Ground, Rules) { Things = things };
        var road = Parked.Select(p => p.Car).First(s => HasRun(s, 20));
        var left = new Vector2(-Way(road.Heading).Y, Way(road.Heading).X);
        long Drive()
        {
            car.Place(At(road) - Way(road.Heading) * 14 - left * 1.8f, road.Heading, road.Height);
            car.Advance(default, .1);
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 400; i++) car.Advance(new(car.Latest.Speed < 7 ? 1 : 0, 0), Car.Step);
            return GC.GetAllocatedBytesForCurrentThread() - before;
        }
        // the least of three: once, a single drive without things had 1056 bytes more, while all other tests ran
        long Least() { Drive(); return Enumerable.Range(0, 3).Min(_ => Drive()); }
        long with = Least();
        car.Things = null;
        long without = Least();
        output.WriteLine($"{with} bytes with things, {without} without");
        Assert.Equal(without, with);
        Assert.Equal(0, things.PushedCount);
    }

    /// <summary>Hits them, lets them come to rest, and puts them where they are wanted, as if they had been pushed there.</summary>
    static void PushTo(TrafficRun run, IReadOnlyList<Standing> cars, IReadOnlyList<(double X, double Y, float Z, float Heading)> to)
    {
        for (int k = 0; k < cars.Count; k++)
        {
            var s = cars[k];
            var origin = Car.Near(At(s));
            var near = Ground.Without(run.Things.Gone).From(origin);
            var hitter = new Hitter { Solid = Things.Kinds["car"].Solid, At = new(At(s) - origin, s.Height + .6f), Turn = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, s.Heading), Mass = 700, Inertia = 1.2f };
            run.Things.Step((float)Car.Step, near, origin, ref hitter);
            Assert.Equal(k + 1, run.Things.PushedCount);
            for (int i = 0; i < 1200 && run.Things.Awake > 0; i++) run.Things.Step((float)Car.Step, near, origin);
        }
        Assert.Equal(0, run.Things.Awake);
        for (int k = 0; k < cars.Count; k++)
        {
            Put(run.Things, run.Things.Pushed(k), to[k]);
        }
    }

    static void Put(Movables things, int i, (double X, double Y, float Z, float Heading) to)
    {
        var o = Car.Near(new((float)to.X, (float)to.Y));
        things.Drive(i, o, new((float)(to.X - o.X), (float)(to.Y - o.Y), to.Z), Quaternion.CreateFromAxisAngle(Vector3.UnitZ, to.Heading), default);
    }

    static TrafficRun Traffic(int hub, int seed, RoadMap map, IEnumerable<Placed>? things = null)
    {
        var set = TrafficSettings.Parse(Recording.Read("traffic.txt"));
        (set.Cars, set.Seed) = (70, seed);
        var b = City.Hubs[hub].Bounds;
        return new(City, Ground, set, (b.X0 + b.X1) / 2, (b.Y0 + b.Y1) / 2, things, map);
    }

    static (double, double, float, float) On(Link l, float s, float turn) => l.At(s) is var p && l.Way(s) is var w ? (l.X + p.X, l.Y + p.Y, p.Z, MathF.Atan2(w.Y, w.X) + turn) : default;

    /// <summary>
    /// Some of each town in its lanes, for five minutes. To the traffic they are what things in the same places are, to the last trip. How well it
    /// gets around things is what DisturbedTrafficTests is about.
    /// </summary>
    [Fact]
    public void The_traffic_arrives_with_pushed_cars_in_its_lanes()
    {
        static int Count(int k) => k % 2 == 0 ? 3 : 1;    // in every second town
        var hubs = Parked.GroupBy(p => p.Hub).Where(g => g.Count() >= 3 && City.Plan.Hubs[g.Key].Roads.Count > 3).Select(g => g.Key).ToArray();
        var runs = new TrafficRun[hubs.Length * 3];
        Parallel.For(0, runs.Length, k =>
        {
            int hub = hubs[k / 3], how = k % 3;           // pushed, things, nothing
            var map = new RoadMap(City);
            var luck = new Random(hub);
            var lanes = map.Hub(hub).Links.Where(l => l.Kind == LinkKind.Lane && l.Length > 20 && l.Fastest > 7).OrderBy(_ => luck.Next()).DistinctBy(l => l.Road).Take(Count(k / 3)).ToArray();
            var cars = Parked.Where(p => p.Hub == hub).Take(lanes.Length).Select(p => p.Car).ToArray();
            var to = lanes.Select(l => On(l, l.Length / 2, .4f)).ToArray();
            var far = cars.Select((c, i) => (c.X + 3000, c.Y + i * 10, 0f, 0f)).ToArray();
            var run = runs[k] = Traffic(hub, 1 + k / 3, map, how == 2 ? null : cars.Select((c, i) => new Placed(c.Kind, new((float)far[i].Item1, (float)far[i].Item2), 0, 0)));
            // the ones are in the lanes and the others far away, or the other way around
            if (how < 2) PushTo(run, cars, how == 0 ? to : far);
            for (int i = 0; how == 1 && i < cars.Length; i++) Put(run.Things, i, to[i]);
            run.Run(300);
        });
        string Said(TrafficRun r) => $"{r.Trips} trips, stood too long {r.Stands.Count}, turned around {r.TurnedAround}, off {r.Off.Count}, touched {r.Touched.Count}, gone {r.Gone.Count}, late {r.Late.Count}";
        for (int k = 0; k < hubs.Length; k++)
        {
            output.WriteLine($"{City.Plan.Hubs[hubs[k]].Name}\n  pushed  {Said(runs[k * 3])}\n  things  {Said(runs[k * 3 + 1])}\n  nothing {Said(runs[k * 3 + 2])}");
            Assert.Equal(Said(runs[k * 3 + 1]), Said(runs[k * 3]));
        }
        var pushed = runs.Where((_, k) => k % 3 == 0).ToArray();
        Assert.True(pushed.Sum(r => r.TurnedAround) > 0, "nobody met one");
        Assert.All(pushed, r => Assert.True(r.Trips > 4, $"{r.Trips} trips"));
        Assert.True(pushed.Sum(r => r.Trips) > runs.Where((_, k) => k % 3 == 2).Sum(r => r.Trips) * .75f);
        Assert.True(pushed.Where((_, k) => Count(k) == 1).Sum(r => r.Stands.Count) < 5);
        // nobody drove into one
        Assert.All(pushed, r => Assert.All(Enumerable.Range(0, r.Things.PushedCount), i => Assert.False(r.Things.IsAwake(r.Things.Pushed(i)))));
    }

    [Fact]
    public void Nobody_parks_in_a_space_that_has_a_pushed_car_in_it()
    {
        int hub = City.Plan.Hubs.FindIndex(h => h.Name == "Tenjin");
        var map = new RoadMap(City);
        var spaces = map.Hub(hub).Spaces;
        int count = Math.Min(spaces.Count / 2, Parked.Count(p => p.Hub == hub));
        var filled = spaces.Take(count).Select(s => On(s.In, s.In.Length, 0)).ToArray();
        int trips = 0, parked = 0;
        Parallel.ForEach(new[] { 1, 2 }, seed =>
        {
            var run = Traffic(hub, seed, new RoadMap(City));
            int step = 0;
            PushTo(run, Parked.Where(p => p.Hub == hub).Take(count).Select(p => p.Car).ToArray(), filled);
            run.Run(300, _ =>
            {
                if (step++ % 30 != 0) return;                                // whoever parks stands there for longer
                foreach (var c in run.Cars.All)
                {
                    if (c.Doing != Doing.Parked) continue;
                    Interlocked.Increment(ref parked);
                    foreach (var (x, y, _, _) in filled) Assert.True(Math.Abs(c.X - x) + Math.Abs(c.Y - y) > 2, $"{c.Number} is parked in the car at {x:0},{y:0}");
                }
            });
            output.WriteLine($"{count} of {spaces.Count} spaces filled: {run.Trips} trips, stood too long {run.Stands.Count}, late {run.Late.Count}, gone {run.Gone.Count}");
            Interlocked.Add(ref trips, run.Trips);
            Assert.True(run.Stands.Count < 5);
        });
        Assert.True(trips > 40 && parked > 0, $"{trips} trips");
    }

    /// <summary>Through two parked cars, back to the start, and again. One time the world is only what the game has loaded, the other all of it, as in a replay.</summary>
    [Fact]
    public void A_recorded_drive_into_parked_cars_repeats_exactly()
    {
        var folder = Directory.CreateTempSubdirectory("parked").FullName;
        var targets = Parked.Where(p => HasRun(p.Car, 9)).GroupBy(p => p.Hub).Take(3).Select(g => g.First()).ToArray();
        var steps = new List<SessionStep>();
        var placed = Things.InPlayground().ToArray();
        var things = new Movables(placed, Things.Kinds);
        var built = new BuiltRegion(City);
        string path;
        using (var log = new SessionLog(folder))
        {
            path = log.Path;
            var car = new Car(Read("sports"), Ground, Rules) { Things = things, Stepped = c => { log.Step(c); steps.Add(SessionStep.Of(steps.Count + 1, log.Input, c)); } };
            log.Uses("car", [("handling.txt", Recording.Read("handling.txt")), ("cars/sports.txt", Recording.Read("cars", "sports.txt"))]);
            log.Uses("city", [("city.txt", "")]);
            log.Uses("things", [("things.txt", Things.ToText(placed))]);
            void Go()
            {
                foreach (var (hub, s) in targets.Append(targets[0]))
                {
                    car.World = new World([WorldArea.Of(built, hub), WorldArea.Of(built, City.Hubs.Count)]);          // only this town is there, and the drive ends before it gets to what belongs to others
                    var from = At(s) - Way(s.Heading) * 9;
                    log.Placed("test", from, s.Heading, s.Height);
                    car.Place(from, s.Heading, s.Height);
                    for (int i = 0; i < 300; i++) { log.Input = new(1, i > 200 ? .3f : 0); car.Advance(log.Input, Car.Step); }
                }
            }
            Go();
            Assert.True(things.PushedCount >= targets.Length);
            log.Note("back");
            things.Reset();
            Go();
        }
        var read = Session.Read(path);
        Assert.Equal(steps, read.Replay(_ => new World(City)));
        read.Events.RemoveAll(e => e.Kind == "back");
        Assert.NotEqual(steps, read.Replay(_ => new World(City)));
        Directory.Delete(folder, true);
    }
}
