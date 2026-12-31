using System.Numerics;
using CarPhysics;
using CityCelTest;
using Traffic;
using Xunit;
using Xunit.Abstractions;

/// <summary>What the wind at the ground does to the car.</summary>
public sealed class WindTests(ITestOutputHelper output)
{
    static readonly Handling Rules = Handling.Parse(Recording.Read("handling.txt"));
    static readonly (string Name, CarValues Values)[] Cars = Array.ConvertAll(new[] { "kei", "offroad", "sports", "storm", "super", "oldhatch", "van" }, n => (n, CarValues.Parse(Recording.Read("cars", n + ".txt"))));
    static CarValues Named(string name) => Cars.First(c => c.Name == name).Values;
    const float Light = 3.6f, Storm = 25;

    /// <summary>Rises toward +x.</summary>
    sealed class Slope(float rise) : IWorld
    {
        public Vector2 PushOut(Vector2 c, float r) => default;
        public (float, Surface) GroundAt(Vector2 p) => (p.X * rise, Surface.Road);
        public GroundPoint GroundAt(Vector2 p, float below) => new(p.X * rise, Surface.Road, new(rise, 0));
    }

    static Car On(CarValues values, Vector2 wind, float rise = 0, float heading = 0)
    {
        var car = new Car(values, new Slope(rise), Rules) { Wind = wind };
        car.Place(default, heading);
        return car;
    }

    /// <summary>Its top speed in km/h, and the seconds to 99 km/h, or none: the small car takes forever for the last bit.</summary>
    static (float Top, float? Hundred) Runs(CarValues values, float wind)
    {
        var car = On(values, new(wind, 0));
        float? hundred = null;
        for (int i = 1; i <= 120 * 60; i++)
        {
            car.Advance(new(1, 0), Car.Step);
            if (hundred == null && car.Latest.Speed * 3.6f >= 99) hundred = i / 120f;
        }
        return (car.Latest.Speed * 3.6f, hundred);
    }

    [Theory]
    [InlineData("kei"), InlineData("offroad"), InlineData("sports"), InlineData("storm"), InlineData("super"), InlineData("oldhatch"), InlineData("van")]
    public void Against_the_wind_a_car_is_slower_and_with_it_faster_the_more_it_blows(string name)
    {
        var runs = new[] { -Storm, -Light, 0, Light, Storm }.Select(w => (Wind: w, Is: Runs(Named(name), w))).ToArray();
        foreach (var (wind, (top, hundred)) in runs) output.WriteLine($"{name}, {wind} m/s from behind: {top:F1} km/h, 99 km/h after {hundred:F2} s");
        Assert.All(runs.Zip(runs.Skip(1)), p => Assert.True(p.First.Is.Top + .5f < p.Second.Is.Top));
        Assert.InRange(runs[1].Is.Top / runs[2].Is.Top, .88f, .995f);          // a light wind is felt, and no more
        Assert.InRange(runs[0].Is.Top / runs[2].Is.Top, .4f, name == "storm" ? .96f : name == "super" ? .92f : .85f);            // and a storm stops nobody
        Assert.InRange(runs[4].Is.Top / runs[2].Is.Top, name == "storm" ? 1.01f : 1.02f, 1.45f);
    }

    /// <summary>Over 100 m at 100 km/h, or as fast as it gets, without a hand on the wheel: meters to the left, and degrees that it turned.</summary>
    static (float Aside, float Turned) Drifts(CarValues values, float wind)
    {
        var car = On(values, default);
        for (int i = 0; i < 120 * 60 && car.Latest.Speed * 3.6f < 99; i++) car.Advance(new(1, 0), Car.Step);
        car.Wind = new(0, wind);
        var from = car.Latest.InWorld;
        while (car.Latest.InWorld.X - from.X < 100) car.Advance(new(.8f, 0), Car.Step);
        return (car.Latest.InWorld.Y - from.Y, car.Latest.Heading * 180 / MathF.PI);
    }

    [Theory]
    [InlineData("kei"), InlineData("offroad"), InlineData("sports"), InlineData("super"), InlineData("oldhatch"), InlineData("van")]
    public void Wind_from_the_side_pushes_a_car_aside_a_little_and_hardly_turns_it(string name)
    {
        var (light, storm, other) = (Drifts(Named(name), Light), Drifts(Named(name), Storm), Drifts(Named(name), -Storm));
        output.WriteLine($"{name}: {light} at {Light} m/s, {storm} at {Storm} m/s");
        Assert.InRange(light.Aside, .03f, .3f);
        Assert.InRange(storm.Aside, light.Aside * 4, 2);
        Assert.InRange(storm.Turned, -1.5f, 1.5f);
        Assert.Equal(storm.Aside, -other.Aside, .05f);
    }

    /// <summary>Two seconds at 60 km/h in a wind from the right, from which the driver steers back by this much for each meter it is off its line, or not at all: how far off it was at most, and in the end.</summary>
    static (float Most, float End) Holds(CarValues values, float wind, float steers)
    {
        var car = On(values, default);
        while (car.Latest.Speed * 3.6f < 60) car.Advance(new(1, 0), Car.Step);
        car.Wind = new(0, wind);
        float most = 0, end = 0, was = car.Latest.InWorld.Y, before = was;
        for (int i = 0; i < 120 * 2; i++)
        {
            float off = car.Latest.InWorld.Y - was, goes = (car.Latest.InWorld.Y - before) * 120;
            before = car.Latest.InWorld.Y;
            car.Advance(new(Math.Clamp((60 / 3.6f - car.Latest.Speed) * .5f, -1, 1), Math.Clamp(-steers * (off + goes * .5f), -steers, steers)), Car.Step);
            most = Math.Max(most, MathF.Abs(end = car.Latest.InWorld.Y - was));
        }
        return (most, end);
    }

    /// <summary>Stands for 10 s in a wind from this side, in degrees from its nose: how far it is moved, and how many degrees it leans at most.</summary>
    static (float Moved, float Leans) Shoved(CarValues values, float wind, float degrees)
    {
        var car = On(values, wind * new Vector2(MathF.Cos(degrees * MathF.PI / 180), MathF.Sin(degrees * MathF.PI / 180)));
        float leans = 0;
        for (int i = 0; i < 1200; i++)
        {
            car.Advance(default, Car.Step);
            leans = Math.Max(leans, MathF.Max(MathF.Abs(car.Latest.Roll), MathF.Abs(car.Latest.Pitch)) * 180 / MathF.PI);
        }
        return (car.Latest.InWorld.Length(), leans);
    }

    [Fact]
    public void The_storm_chaser_holds_its_lane_and_its_place_where_the_small_car_is_blown_away()
    {
        const float strong = 61, strongest = 90;                               // m/s where EF3 begins, and EF5
        CarValues small = Named("kei"), storm = Named("storm");
        foreach (var (name, values) in Cars)
            output.WriteLine($"{name}: at 60 km/h, 2 s: {string.Join("; ", new[] { strong, strongest }.Select(w => $"in {w} m/s {Holds(values, w, 0).Most:F2} m aside without steering, {Holds(values, w, .3f).Most:F2} with a little, {Holds(values, w, .6f).Most:F2} with more"))}; parked in {strongest} m/s, 10 s: {string.Join(", ", new[] { 0f, 45, 90, 180 }.Select(d => (d, Is: Shoved(values, strongest, d))).Select(s => $"{s.Is.Moved:F3} m and {s.Is.Leans:F1} degrees from {s.d}"))}");
        Assert.InRange(Holds(storm, strong, 0).Most, 0, .5f);                  // its weight alone doesn't do that
        Assert.InRange(Holds(storm, strong, .3f).Most, 0, .15f);
        Assert.True(Holds(small, strong, .3f).Most > 1.5f);
        foreach (float degrees in new[] { 0f, 45, 90, 135, 180 }) Assert.InRange(Shoved(storm, strongest, degrees).Moved, 0, .02f);
        Assert.True(Shoved(small, strongest, 90).Moved > 20);
    }

    [Fact]
    public void The_strongest_wind_is_felt_in_the_storm_chaser_too()
    {
        const float strongest = 90;
        var storm = Named("storm");
        Assert.InRange(Holds(storm, strongest, 0).Most, 1.5f, 3);               // out of its lane
        Assert.InRange(Holds(storm, strongest, .3f).Most, .4f, 1);              // and steering keeps it there
        Assert.InRange(Shoved(storm, strongest, 90).Leans, 3, 5);              // parked, it leans on its springs
    }

    /// <summary>In 20 seconds. rise: a level road, a hill in a town, and a steep one.</summary>
    [Theory]
    [InlineData(0), InlineData(.06f), InlineData(.25f)]
    public void A_car_that_stands_without_gas_stays_there_in_gusts(float rise)
    {
        foreach (var (name, values) in Cars)
            for (int k = 0; k < 8; k++)
            {
                var car = On(values, default, rise, k * MathF.PI / 4);
                void Stand(float seconds, Func<float, Vector2> wind)
                {
                    for (int i = 0; i < seconds * 120; i++) { car.Wind = wind(i / 120f); car.Advance(default, Car.Step); }
                }
                Stand(3, _ => default);
                var from = car.Latest.InWorld;
                Stand(20, t => new Vector2(-.8f, .6f) * (Storm * (.5f + .5f * MathF.Sin(t * 5))));
                float crept = Vector2.Distance(from, car.Latest.InWorld);
                output.WriteLine($"{name}, heading {k * 45}, slope {rise}: {crept * 1000:F1} mm, and turned {(car.Latest.Heading - k * MathF.PI / 4) * 180 / MathF.PI:F2} degrees");
                Assert.InRange(crept, 0, .005f);
            }
    }

    /// <summary>Flat, between walls at 60 m to all sides.</summary>
    sealed class Yard : IWorld
    {
        public const float Wall = 60;
        public Vector2 PushOut(Vector2 c, float r) => new(Out(c.X, r), Out(c.Y, r));
        static float Out(float x, float r) => x + r > Wall ? Wall - x - r : x - r < -Wall ? r - Wall - x : 0;
        public (float, Surface) GroundAt(Vector2 p) => (0, Surface.Road);
    }

    static Movables Loose(params Placed[] all) => new(all, Things.Kinds) { Air = Rules.WindThings };
    static void Step(Movables t, float seconds, IWorld world) { for (int i = 0; i < seconds * 120; i++) t.Step((float)Car.Step, world); }
    static (Vector3, Quaternion)[] Places(Movables t) => Enumerable.Range(0, t.Count).Select(i => t.Place(i, default)).ToArray();

    [Theory]
    [InlineData("carton", 9, 14), InlineData("cone", 10, 16), InlineData("crate", 13, 18), InlineData("barrel", 15, 21), InlineData("car", 35, 45), InlineData("truck", 35, 45)]
    public void A_loose_thing_lies_still_until_the_wind_beats_its_grip(string kind, float still, float moves)
    {
        float Goes(float wind)
        {
            var t = Loose(new Placed(kind, default, 0, .3f));
            t.Wind = wind * Vector2.Normalize(new(1, .4f));
            var from = t.Place(0, default).At;
            Step(t, 3, new Yard());
            var by = t.Place(0, default).At - from;
            Assert.Equal(by.Length() > 0, wind > still);
            return Vector2.Dot(new(by.X, by.Y), Vector2.Normalize(new(1, .4f)));
        }
        output.WriteLine($"{kind}: {Goes(moves):F1} m in 3 s at {moves} m/s, {Goes(100):F1} m at 100 m/s");
        Assert.Equal(0, Goes(still));
        Assert.True(Goes(moves) > .3f);
    }

    /// <summary>From the side it falls over before it slides, in a wind in which small cars still stand. From ahead it stands.</summary>
    [Theory]
    [InlineData(90, 31, true), InlineData(90, 35, false), InlineData(-90, 35, false), InlineData(60, 38, false), InlineData(0, 45, true)]
    public void A_wind_from_the_side_blows_a_delivery_truck_over(float from, float wind, bool stands)
    {
        var t = Loose(new("carbody_boxtruck", default, 0, 0), new("car", new(0, 20), 0, 0));
        t.Wind = wind * TinyTown.Way(from);
        Step(t, 10, new Yard());
        var (at, turn) = t.Place(0, default);
        output.WriteLine($"{at.Length():0.0} m, up {Vector3.Transform(Vector3.UnitZ, turn).Z:0.00}");
        Assert.Equal(stands, Vector3.Transform(Vector3.UnitZ, turn).Z > .99f);
        Assert.InRange(at.Length(), 0, stands ? 0 : 5);
        if (wind <= 35) Assert.Equal(new(0, 20, 0), t.Place(1, default).At);
    }

    [Fact]
    public void In_a_light_wind_all_things_do_exactly_what_they_do_in_still_air()
    {
        (Vector3, Quaternion)[] After(float wind)
        {
            var t = Loose(Things.InPlayground().Select(p => p with { Position = p.Position + new Vector2(40, 0) }).Append(new("barrel", new(0, 3), .5f, 0)).ToArray());
            t.Wind = new(wind, 0);
            Step(t, .5f, new Yard());
            if (wind <= Light) Assert.Equal(0, t.Awake);
            t.WakeAll();
            t.Turn(t.Count - 1, new(3, 9, 0));                                 // and one that rolls
            Step(t, 4, new Yard());
            return Places(t);
        }
        Assert.Equal(After(0), After(Light));
        Assert.NotEqual(After(0), After(Storm));
    }

    [Fact]
    public void In_a_tornado_things_stay_inside_the_walls_and_not_all_of_them_fly_at_once()
    {
        var kinds = new[] { "cone", "crate", "car", "carton", "barrel", "truck" };
        var t = Loose(Enumerable.Range(0, 300).Select(i => new Placed(kinds[i % 6], new(-50 + i % 20 * 5, -35 + i / 20 * 5), 0, i)).ToArray());
        t.Wind = new(80, 60);
        var yard = new Yard();
        int most = 0, least = 999;
        float fastest = 0;
        var watch = System.Diagnostics.Stopwatch.StartNew();
        for (int i = 0; i < 120 * 20; i++)
        {
            t.Step((float)Car.Step, yard);
            most = Math.Max(most, t.Awake);
            if (i > 120 * 8) least = Math.Min(least, t.Awake);
            for (int k = 0; k < t.Awake; k++)
            {
                int n = t.AwakeOne(k);
                var (at, _) = t.Place(n, default);
                fastest = Math.Max(fastest, t.Motion(n).Velocity.Length());
                Assert.True(MathF.Abs(at.X) < Yard.Wall + 1.5f && MathF.Abs(at.Y) < Yard.Wall + 1.5f && at.Z is > -1.5f and < 40, $"{t.Kind(n).Name} at {at} after {i / 120f:F1} s");
            }
        }
        output.WriteLine($"{most} awake at most, {least} at least, {fastest:F0} m/s, {watch.Elapsed.TotalMilliseconds / 2400:F2} ms for a step");
        Assert.InRange(most, 20, 170);                                         // 210 if the wind had no limit
        Assert.InRange(least, 0, 80);                                          // and a heap at a wall gets quiet
        Assert.InRange(fastest, 20, 60);
        long bytes = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 60; i++) t.Step((float)Car.Step, yard);
        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - bytes);
    }

    [Fact]
    public void A_tornado_takes_parked_cars_and_those_of_the_traffic_and_a_usual_wind_none()
    {
        TrafficRun Blows(float wind)
        {
            var run = TinyTown.Run(30, things: Enumerable.Range(0, 20).Select(i => new Placed(i % 2 == 0 ? "cone" : "crate", new(59 + i % 5 * 3, 45 + i / 5 * 3), .15f, 0)));
            run.Driver = new Car(Named("van"), TinyTown.Ground, Rules) { Things = run.Things };
            run.Driver.Place(new(65, 41), 0);
            run.Steers = _ => default;
            run.Driver.Wind = wind * Vector2.Normalize(new(1, .4f));
            int most = 0;
            run.Run(5, _ => most = Math.Max(most, run.Things.Awake));
            output.WriteLine($"{wind} m/s: {most} awake at most, {run.Things.PushedCount} parked cars moved, {run.Hits} cars of the traffic");
            return run;
        }
        var calm = Blows(Light);
        Assert.Equal((0, 0, 0), (calm.Hits, calm.Things.PushedCount, calm.Things.Awake));
        var tornado = Blows(100);
        Assert.InRange(tornado.Hits, 3, 30);
        Assert.InRange(tornado.Things.PushedCount, 3, 30);
        // none got into a building or below the ground
        var town = TinyTown.Ground.Without(tornado.Things.Gone);
        for (int i = 0; i < tornado.Things.Count + 1 + tornado.Things.PushedCount; i++)
        {
            if (i == tornado.Things.Count) continue;                           // the driven car
            var (at, turn) = tornado.Things.Place(i, default);
            if (at.Z < -50) continue;                                          // not in the world
            var middle = at + Vector3.Transform(tornado.Things.Kind(i).Solid.Center, turn);
            Assert.Equal(default, town.PushOut(new(middle.X, middle.Y), .05f, middle.Z));
            Assert.True(middle.Z > town.GroundAt(new(middle.X, middle.Y)).Height, $"{tornado.Things.Kind(i).Name} at {middle}");
        }
    }

    const float Seen = 400;                                                    // m, from which on the traffic takes cars away because nobody sees it

    /// <summary>A road without end along x, with cars parked every so many m on both sides, turned in all ways, and houses 12 m behind them, with something that sticks out every 40 m.</summary>
    sealed class Street(float from, float to, float each) : IWorld
    {
        public readonly Standing[] All = Enumerable.Range(0, (int)((to - from) / each)).Select(i => new Standing(i % 3 == 0 ? "truck" : i % 3 == 1 ? "car" : "taxi", from + i * each, i % 2 * 12 - 6, 0, i * .7f, "")).ToArray();
        public HashSet<(double, double)> Gone = [];
        static float Wall(float x) => MathF.Abs(MathF.IEEERemainder(x, 40)) < 1 ? 9 : 18;
        public Vector2 PushOut(Vector2 c, float r) => new(0, Math.Max(Wall(c.X) - r, 0) is var y ? Math.Clamp(c.Y, -y, y) - c.Y : 0);
        public (float, Surface) GroundAt(Vector2 p) => (0, Surface.Road);
        public void Standing(Vector2 at, float reach, List<Standing> into) => into.AddRange(All.Where(s => !Gone.Contains(s.Key) && Vector2.Distance(new((float)s.X, (float)s.Y), at) < reach));
    }

    /// <summary>One step, with the car that is driven at x.</summary>
    static void Beside(Movables t, IWorld world, float x)
    {
        var car = new Hitter { Solid = Things.Kinds["car"].Solid, At = new(x, 0, 50), Turn = Quaternion.Identity, Mass = 700, Inertia = 1 };
        t.Step((float)Car.Step, world, default, ref car);
    }

    [Theory]
    [InlineData("car", 44), InlineData("truck", 44), InlineData("taxi", 44), InlineData("car", 65), InlineData("truck", 65), InlineData("car", 30), InlineData("truck", 30)]
    public void The_wind_does_the_same_to_a_car_at_300_m_as_at_30_and_nothing_more_when_somebody_comes(string kind, float wind)
    {
        (Vector3, Quaternion) After(float far, bool comes)
        {
            var t = Loose(new Placed(kind, default, 0, .5f));
            t.Wind = new(wind, 0);
            for (int i = 0; i < 120 * 15; i++) Beside(t, new Yard(), -far);
            var rests = t.Place(0, default);
            for (int i = 0; comes && i < 120 * 10; i++) Beside(t, new Yard(), -far + (far - 30) * i / 1200);
            if (comes) Assert.InRange(Vector3.Distance(rests.At, t.Place(0, default).At), 0, .3f);
            return rests;
        }
        var near = After(30, false);
        output.WriteLine($"{kind} at {wind} m/s: {near.Item1}");
        Assert.Equal(wind > 35, near.Item1.Length() > 5);
        Assert.Equal(near, After(300, true));
    }

    /// <summary>At 100 km/h in EF3. The wind has just begun, so the first ones may still be on their way.</summary>
    [Theory]
    [InlineData(20, 62), InlineData(62, 20), InlineData(-60, -25)]
    public void Whoever_drives_fast_along_a_street_full_of_parked_cars_finds_none_that_still_waits_for_the_wind(float along, float across)
    {
        var street = new Street(300, 2000, 16);
        var t = new Movables([], Things.Kinds) { Air = Rules.WindThings, Wind = new(along, across) };
        street.Gone = t.Gone;
        float closest = float.MaxValue, moves = float.MaxValue;
        int most = 0;
        for (int i = 0; i < 120 * 40; i++)
        {
            float x = 100 / 3.6f * i / 120;
            Beside(t, street, x);
            most = Math.Max(most, t.Awake);
            if (i % 12 != 0 || i < 120 * 5) continue;
            foreach (var s in street.All) if (!t.Gone.Contains(s.Key)) closest = Math.Min(closest, MathF.Abs((float)s.X - x));
            for (int k = 0; k < t.Awake; k++) moves = Math.Min(moves, t.FromCar(t.AwakeOne(k)));
        }
        output.WriteLine($"{t.PushedCount} of {street.All.Length} taken, {most} at once; the closest that still stood was {closest:F0} m away, the closest that moved {moves:F0} m");
        Assert.InRange(most, 5, 70);
        Assert.True(closest > 150);
    }

    [Fact]
    public void Traffic_drives_slower_in_a_strong_wind_and_stands_or_lies_in_one_that_carries_cars_off_however_far_away_you_are()
    {
        TrafficRun In(float wind, float far)
        {
            var run = TinyTown.Run(12);
            run.Things.Air = Rules.WindThings;
            run.Player = _ => new(65 - far, 50, 0, 0, 3, 1.5f, default);
            run.Run(10);
            run.Things.Wind = wind * Vector2.Normalize(new(1, .4f));
            run.Run(20);
            return run;
        }
        float Fastest(TrafficRun run, float seconds)
        {
            float most = 0;
            run.Run(seconds, _ => most = Math.Max(most, run.Cars.All.Max(c => c.Doing == Doing.Driving && Math.Abs(c.X - 65) < Seen - 100 ? c.Speed : 0)));
            return most;
        }
        float still = Fastest(In(0, 300), 10), light = Fastest(In(Light, 300), 10), strong = Fastest(In(28, 300), 10);
        output.WriteLine($"fastest: {still:F1} m/s in still air, {light:F1} in a light wind, {strong:F1} at 28 m/s");
        Assert.Equal(still, light);
        Assert.InRange(strong, .5f, still * .8f);
        foreach (float far in new[] { 30f, 300 })
        {
            var run = In(48, far);
            float drives = Fastest(run, 40);
            output.WriteLine($"48 m/s, {far} m away: {string.Join(", ", run.Cars.All.GroupBy(c => $"{c.Doing}: {c.Why}").Select(g => $"{g.Count()} {g.Key}"))}, fastest {drives:F2} m/s, {run.Things.Awake} awake");
            Assert.InRange(drives, 0, .01f);
            Assert.All(run.Cars.All, c => Assert.False(c.Doing != Doing.Away && run.Things.IsAwake(c.Body) && Math.Abs(c.X - 65 + far) < Seen, c.Why));
            run.Things.Wind = default;
            Assert.True(Fastest(run, 60) > 3, "and they go on when it is over");
        }
    }

    /// <summary>The end of the wind's slider, stronger than where EF5 begins. For 10 seconds, on a car that stands and on one at full throttle, from all around.</summary>
    [Fact]
    public void The_strongest_wind_shoves_a_car_away_and_it_drives_on_afterwards()
    {
        foreach (var (name, values) in Cars)
            foreach (float gas in new[] { 0f, 1 })
                for (int k = 0; k < 8; k++)
                {
                    var car = On(values, new(100, 0), 0, k * MathF.PI / 4);
                    float low = 0, high = 0, fast = 0, last = 0, turns = 0;
                    void Go(float seconds, DriverInput input)
                    {
                        for (int i = 0; i < seconds * 120; i++)
                        {
                            var before = car.Latest;
                            car.Advance(input, Car.Step);
                            var now = car.Latest;
                            Assert.True(float.IsFinite(now.InWorld.X + now.InWorld.Y + now.Heading + now.Height + now.Pitch + now.Roll), $"{name}: {now}");
                            (low, high) = (Math.Min(low, now.Height), Math.Max(high, now.Height));
                            fast = Math.Max(fast, last = Vector2.Distance(now.InWorld, before.InWorld) * 120);
                            turns = Math.Max(turns, MathF.Abs(now.Heading - before.Heading) * 120);
                        }
                    }
                    Go(10, new(gas, 0));
                    float shoved = car.Latest.InWorld.X;
                    car.Wind = default;
                    Go(40, new(0, 0, true));
                    float left = last;
                    Go(5, new(1, 0));
                    output.WriteLine($"{name}, gas {gas}, heading {k * 45}: shoved {shoved:F0} m, at most {fast:F0} m/s and {turns:F1} rad/s, height {low:F2} to {high:F2} m; then {left:F2} m/s, and {car.Latest.Speed:F1} m/s with gas");
                    if (gas == 0 && name == "kei") Assert.True(shoved > 20, $"{shoved} m");         // heavier ones may hold on with their brakes
                    Assert.InRange(fast, 0, 100);
                    Assert.InRange(low, -.3f, 0);
                    Assert.InRange(high, 0, .3f);
                    Assert.InRange(left, 0, .1f);
                    Assert.InRange(car.Latest.Speed, 5, 100);
                }
    }

    [Fact]
    public void A_recorded_drive_in_a_wind_that_changes_repeats_exactly()
    {
        var folder = Directory.CreateTempSubdirectory("wind").FullName;
        var steps = new List<SessionStep>();
        string path;
        (Vector3, Quaternion)[] blown;
        using (var log = new SessionLog(folder))
        {
            path = log.Path;
            var car = On(Named("kei"), default);
            var things = new Placed[] { new("crate", new(24, 1), 0, 0), new("cone", new(25, 2), 0, 0), new("barrel", new(26, 3), 0, 0), new("car", new(300, 9), 0, .4f) };
            car.Things = new(things, Things.Kinds);
            car.Stepped = c => { log.Step(c); steps.Add(SessionStep.Of(steps.Count + 1, log.Input, c)); };
            log.Uses("car", [("handling.txt", Recording.Read("handling.txt")), ("cars/kei.txt", Recording.Read("cars", "kei.txt"))]);
            log.Uses("city", [("city.txt", "")]);
            log.Uses("things", [("things.txt", Things.ToText(things))]);
            log.Placed("test", default, 0);
            log.Input = new(1, .1f);
            foreach (var wind in new Vector2[] { new(3.3f, 1.3f), new(-40.1f, -4.7f), default })
            {
                log.Blows(car.Wind = wind);
                for (int i = 0; i < 200; i++) car.Advance(log.Input, Car.Step);
            }
            Assert.True(car.Things.Place(0, default).At.X < 20, "the storm brought the crate");
            Assert.True(car.Things.Place(3, default).At.X < 299, "and moved a car that is far away");
            blown = Places(car.Things);
        }
        var read = Session.Read(path);
        Directory.Delete(folder, true);
        Assert.Equal(steps, read.Replay(_ => new Slope(0)));
        // the things end where they did, too
        var again = new Driven(_ => new Slope(0));
        int next = 0;
        foreach (var step in read.Steps)
        {
            for (; next < read.Events.Count && read.Events[next].Step <= step.Number; next++) again.Take(read.Events[next]);
            again.Car.Advance(step.Input, Car.Step);
        }
        Assert.Equal(blown, Places(again.Car.Things!));
        read.Events.RemoveAll(e => e.Kind == "wind");
        Assert.NotEqual(steps, read.Replay(_ => new Slope(0)));
    }
}
