using System.Numerics;
using System.Text.RegularExpressions;
using CarPhysics;
using CityCelTest;
using Traffic;
using Xunit;
using Xunit.Abstractions;

/// <summary>The driver of "citycli drive", in the town of tiny_town.txt.</summary>
public sealed class DriverTests(ITestOutputHelper output) : IDisposable
{
    readonly string _folder = Directory.CreateTempSubdirectory("drives").FullName;
    public void Dispose() => Directory.Delete(_folder, true);
    static readonly RoadMap Map = new(TinyTown.Region);
    const float Kmh = 1 / 3.6f, East = 0;
    int _drives;

    DriveRun Run() => new(Path.Combine(_folder, $"{++_drives}"), _ => TinyTown.Ground);

    DriveRun Begin(Vector2 at, float heading, int cars, int seed = 1)
    {
        // as many as asked for: a limit by the lanes nearby would move them all into the town
        var traffic = Regex.Replace(Recording.Read("traffic.txt"), @"(?m)^(cars|seed|\w+_each)(\s+)\S+", m => $"{m.Groups[1]}{m.Groups[2]}{m.Groups[1].Value switch { "cars" => cars, "seed" => seed, _ => 0 }}");
        var run = Run();
        run.Begin([("handling.txt", Recording.Read("handling.txt")), ("cars/kei.txt", Recording.Read("cars", "kei.txt"))], [("city.txt", TinyTown.Text)],
            Things.InGame(new(5000, 5000), 0, TrafficSettings.Parse(traffic)), traffic, at, heading, w => ((World)w).StreetAt(at));
        return run;
    }

    /// <summary>Through every kind of road and crossing, in traffic: it gets to each place, touches nothing, and keeps off the sidewalks.</summary>
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void It_gets_to_every_place_in_traffic_without_a_hit(int seed)
    {
        using var run = Begin(new(20, 3), East, 40, seed);
        var hits = new List<string>();
        run.Car.Struck = b => hits.Add($"{b.Speed} m/s at {run.Steps.Count / 120f} s, {run.Car.Latest.InWorld}");
        foreach (var goal in new Vector2[] { new(0, 80), new(65, 30), new(110, 0), new(760, 65), new(131, 40) })
        {
            var driver = new Driver(Map, run.Traffic, goal, 40 * Kmh, run.Car);
            int from = run.Steps.Count, off = 0;
            while (!driver.Arrived && !driver.Lost && run.Steps.Count - from < 120 * 240)
            {
                run.Go(driver.Next(run.Car));
                if (run.Steps[^1].On is not (Surface.Road, Surface.Road, Surface.Road, Surface.Road)) off++;
            }
            output.WriteLine($"{goal}: arrived {driver.Arrived} in {(run.Steps.Count - from) / 120f:0} s, {driver.Left:0} m left, off the road {off / 120f:0.0} s, now at {run.Car.Latest.InWorld} {driver.Why}");
            Assert.True(driver.Arrived && Vector2.Distance(run.Car.Latest.InWorld, goal) < 6, $"{goal}: at {run.Car.Latest.InWorld}, {driver.Why}");
            Assert.InRange(off, 0, 60);
        }
        Assert.Empty(hits);
    }

    /// <summary>A narrow lane between two streets, and a street that ends too soon for cars to turn around there.</summary>
    const string Block = """
        hub Alpha A at 0,0
        road South street -80,0 -> 80,0
        road North street -80,80 -> 80,80
        road West  street -80,0 -> -80,80
        road East  street 80,0 -> 80,80
        road Lane  narrow 0,0 -> 0,80
        road Stub  street 40,80 -> 40,98
        area houses -80,0 -> 80,80
        """;

    [Fact]
    public void It_drives_through_roads_without_lanes_and_stops_in_them()
    {
        var region = CityGen.RegionBuilder.Build(CityGen.RegionPlan.Parse(Block));
        var (map, ground) = (new RoadMap(region), new World(region));
        Assert.DoesNotContain(map.Hub(0).Links, l => l.Road is "Lane" or "Stub" && l.Kind == LinkKind.Lane);
        var hits = new List<string>();
        // along the lane, and out of it into the stub
        using var out1 = From(new(0, 20), MathF.PI / 2);
        Go(out1, new(0, 45));
        Go(out1, new(40, 94));
        // there it can't turn around
        var stands = new Driver(map, out1.Traffic, new(-60, 2), null, out1.Car);
        stands.Next(out1.Car);
        Assert.True(stands.Lost);
        // from the street into the lane
        using var into = From(new(-60, 2), East);
        Go(into, new(0, 30));
        Assert.Empty(hits);

        DriveRun From(Vector2 at, float heading)
        {
            var run = new DriveRun(Path.Combine(_folder, $"{++_drives}"), _ => ground);
            run.Begin([("handling.txt", Recording.Read("handling.txt")), ("cars/kei.txt", Recording.Read("cars", "kei.txt"))], [("city.txt", Block)],
                Things.InGame(new(5000, 5000), 0, TrafficSettings.Parse(Recording.Read("traffic.txt"))), Regex.Replace(Recording.Read("traffic.txt"), @"(?m)^(cars|\w+_each)(\s+)\S+", "$1${2}0"), at, heading, w => ((World)w).StreetAt(at));
            run.Car.Struck = b => hits.Add($"{b.Speed} m/s at {run.Car.Latest.InWorld}");
            return run;
        }

        void Go(DriveRun run, Vector2 goal)
        {
            var driver = new Driver(map, run.Traffic, goal, null, run.Car);
            for (int from = run.Steps.Count; !driver.Arrived && !driver.Lost && run.Steps.Count - from < 120 * 60;) run.Go(driver.Next(run.Car));
            Assert.True(driver.Arrived && Vector2.Distance(run.Car.Latest.InWorld, goal) < 4, $"{goal}: at {run.Car.Latest.InWorld}, {driver.Why}");
        }
    }

    /// <summary>Three streets 7 m wide without sidewalks, as Uo_kaido, Sugi and Mura_michi of Watase meet.</summary>
    const string Old = """
        hub Alpha A at 0,0
        road Uo   old 616,-4 -> 776,51 -> 789,57 -> 935,150
        road Sugi old 635,164 -> 804,130 -> 826,114 -> 843,85
        road Mura old 620,-4 -> 635,164
        area oldtown 600,-20 -> 950,200
        """;

    /// <summary>
    /// Issue 69. A left turn from one such street into another is 6 m long, tighter than the wheels turn at the speed of an ordinary bend, and the lane of
    /// those who come out of that street lies 2.5 m beside its end. A car stands there at the line.
    /// </summary>
    [Theory]
    [InlineData("Uo", "Sugi")]
    [InlineData("Sugi", "Mura")]
    public void It_turns_into_a_street_without_sidewalks_past_a_car_that_waits_at_its_line(string from, string into)
    {
        var region = CityGen.RegionBuilder.Build(CityGen.RegionPlan.Parse(Old));
        var (map, ground) = (new RoadMap(region), new World(region));
        var links = map.Hub(0).Links;
        static Vector2 At(Link l, float s) => new((float)(l.X + l.At(s).X), (float)(l.Y + l.At(s).Y));
        var turn = links.Single(l => l.Kind == LinkKind.Turn && l.From!.Road == from && l.Next[0].Road == into);
        var (before, after) = (turn.From!, turn.Next[0]);
        Assert.True(turn.Side > 0 && turn.Length < 7);
        var waits = links.Where(l => l.Kind == LinkKind.Lane && l.Road == into && l != after).MinBy(l => Vector2.Distance(At(l, l.Length), At(turn, turn.Length)))!;
        Assert.InRange(Vector2.Distance(At(waits, waits.Length), At(turn, turn.Length)), 2.3f, 2.7f);

        var traffic = Regex.Replace(Recording.Read("traffic.txt"), @"(?m)^(cars|\w+_each)(\s+)\S+", m => $"{m.Groups[1]}{m.Groups[2]}{(m.Groups[1].Value == "cars" ? 1 : 0)}");
        using var run = new DriveRun(Path.Combine(_folder, $"{++_drives}"), _ => ground);
        var (at, way) = (At(before, before.Length - 40), before.Way(before.Length - 40));
        run.Begin([("handling.txt", Recording.Read("handling.txt")), ("cars/kei.txt", Recording.Read("cars", "kei.txt"))], [("city.txt", Old)],
            Things.InGame(new(5000, 5000), 0, TrafficSettings.Parse(traffic)), traffic, at, MathF.Atan2(way.Y, way.X), w => ((World)w).StreetAt(at));
        var hits = new List<string>();
        run.Car.Struck = b => hits.Add($"{b.Speed} m/s at {run.Car.Latest.InWorld}");
        var driver = new Driver(map, run.Traffic, At(after, 30), null, run.Car);
        float slowest = float.MaxValue;
        for (int i = 0; i < 120 * 40 && !driver.Arrived; i++)
        {
            run.Traffic!.Put(run.Traffic.All[0], waits.Length - 1.5f, 0, waits, waits.Next[0]);
            run.Go(driver.Next(run.Car));
            if (Vector2.Distance(run.Car.Latest.InWorld, At(turn, turn.Length / 2)) < 5) slowest = Math.Min(slowest, run.Car.Latest.Speed);
        }
        output.WriteLine($"{run.Steps.Count / 120f:0.0} s, {slowest / Kmh:0.0} km/h at least in the turn");
        Assert.True(driver.Arrived, driver.Why);
        Assert.Empty(hits);
        Assert.InRange(slowest / Kmh, 5, 12);
        Assert.InRange(run.Steps.Count / 120f, 10, 20);
    }

    /// <summary>The way then has its last point already, and a second one there had no direction.</summary>
    /// <summary>It drove down the middle of the whole street, toward whoever came the other way.</summary>
    [Fact]
    public void From_one_crossing_of_a_street_to_another_it_keeps_to_its_lane()
    {
        var region = CityGen.RegionBuilder.Build(CityGen.RegionPlan.Parse(Block.Replace("narrow", "street")));
        var (map, ground) = (new RoadMap(region), new World(region));
        // m left of the middle, halfway to the corner
        float Left(float from)
        {
            var car = new Car(TinyTown.Read("kei"), ground, TinyTown.Rules);
            car.Place(new(from, 0), East);
            var driver = new Driver(map, null, new(79, 0), null, car);
            float left = 0;
            for (int i = 0; i < 120 * 60 && !driver.Arrived && !driver.Lost; i++)
            {
                car.Advance(driver.Next(car), Car.Step);
                if (car.Latest.InWorld.X < 45) left = car.Latest.InWorld.Y;
            }
            Assert.True(driver.Arrived, $"from {from}: at {car.Latest.InWorld}, {driver.Why}");
            return left;
        }
        float lane = Left(15);
        Assert.True(lane > .5f, $"{lane}");
        Assert.Equal(lane, Left(0), .2f);
    }

    [Fact]
    public void It_drives_a_way_of_whole_meters()
    {
        using var run = Begin(new(20, 3), East, 1);
        var driver = new Driver(Map, run.Traffic, new(40, 3), 40 * Kmh, run.Car);
        while (!driver.Arrived && !driver.Lost && run.Steps.Count < 120 * 20) run.Go(driver.Next(run.Car));
        Assert.True(driver.Arrived);
        Assert.InRange(run.Car.Latest.InWorld.X, 38, 42);
    }

    [Fact]
    public void It_holds_the_speed_that_was_asked_for()
    {
        var (x, y) = TinyTown.Region.Freeways[0].Line.At(100, 4);
        using var run = Begin(new((float)x, (float)y), East, 1);
        var driver = new Driver(Map, run.Traffic, new(760, 65), 40 * Kmh, run.Car);
        for (int i = 0; i < 120 * 25; i++) run.Go(driver.Next(run.Car));
        Assert.All(run.Steps.Skip(120 * 10), s => Assert.InRange(s.Motion.Velocity.Length() / Kmh, 39, 41));
    }

    /// <summary>From a freeway through a main road into a street.</summary>
    [Fact]
    public void Without_a_speed_it_drives_as_fast_as_the_traffic_on_each_road()
    {
        var (x, y) = TinyTown.Region.Freeways[0].Line.At(20, 4);
        using var run = Begin(new((float)x, (float)y), East, 1);
        var driver = new Driver(Map, run.Traffic, new(800, 50), null, run.Car);
        while (!driver.Arrived && !driver.Lost && run.Steps.Count < 120 * 120) run.Go(driver.Next(run.Car));
        Assert.True(driver.Arrived);
        float Most(Func<Vector2, bool> there) => run.Steps.Where(s => there(s.InWorld)).Max(s => s.Motion.Velocity.Length()) / Kmh;
        Assert.InRange(Most(_ => true), 75, 82);
        Assert.InRange(Most(p => p.X > 740 && p.Y < 8), 25, 42);
        Assert.InRange(Most(p => p.Y > 15), 20, 32);
        // and it names the roads of its way, see "drive" of citycli
        Assert.Equal(["Toge", "Hiro", "Soto"], driver.Roads.Select(r => r.Road));
        Assert.InRange(driver.Roads.Sum(r => r.Meters), 600, 900);
    }

    /// <summary>
    /// One parked car at its curb, and one that comes toward it and would be beside that one at the same time. A taxi (4) is wider: where both have moved
    /// over, before the parked car or behind it, the two would stand in front of each other for good.
    /// </summary>
    [Theory]
    [InlineData(3.5f, 1)]
    [InlineData(4f, 1)]
    [InlineData(3.5f, 4)]
    [InlineData(4.5f, 4)]
    public void Beside_a_parked_car_it_lets_an_oncoming_one_pass_first(float after, int who)
    {
        using var run = Begin(new(63.3f, 6), MathF.PI / 2, 6);
        var driver = new Driver(Map, run.Traffic, new(65, 90), 40 * Kmh, run.Car);
        var cars = run.Traffic!;
        run.Go(driver.Next(run.Car));
        var links = cars.Map.Hub(0);
        var space = links.Spaces.Where(s => s.In.Road == "Naka" && s.In.Way(0).Y > .9f && s.In.Y + s.In.At(s.In.Length).Y is > 25 and < 50).First();
        double parked = space.In.Y + space.In.At(space.In.Length).Y;
        // the others stand in other streets
        var elsewhere = links.Spaces.Where(s => s.In.Road != "Naka").Take(6).ToArray();
        for (int i = 0; i < 6; i++)
        {
            var at = i == 0 ? space.In : elsewhere[i].In;
            cars.Put(cars.All[i], at.Length, 0, at);
            (cars.All[i].Doing, cars.All[i].Until) = (Doing.Parked, long.MaxValue);
        }
        var other = cars.All[who];
        var lane = links.Links.Where(l => l.Kind == LinkKind.Lane && l.Road == "Naka" && l.Way(0).Y < -.9f).MinBy(l => l.Closest(66, parked + 12).Far)!;
        for (int i = 0; i < 120 * after; i++) run.Go(driver.Next(run.Car));
        cars.Put(other, lane.Closest(66, parked + 22).S, 8, lane, lane.Next[0]);
        bool beside = false;
        for (int i = 0; i < 120 * 30 && !driver.Arrived; i++)
        {
            run.Go(driver.Next(run.Car));
            beside |= Math.Abs(run.Car.Latest.InWorld.Y - parked) < 3 && Math.Abs(other.Y - parked) < 3 && other.Doing == Doing.Driving;
        }
        Assert.True(driver.Arrived && !beside, $"arrived {driver.Arrived}, three beside each other {beside}");
    }

    /// <summary>In the middle of a bend, in traffic. The same inputs without a break come out the same, to the last bit.</summary>
    [Fact]
    public void A_later_drive_goes_on_exactly_where_the_one_before_ended()
    {
        const int half = 700;
        DriverInput Input(int i) => new(i < 500 ? .4f : .1f, i > 600 ? .5f : 0, true);
        using var whole = Begin(new(20, 3), East, 20);
        for (int i = 0; i < 2 * half; i++) whole.Go(Input(i));
        var first = Begin(new(20, 3), East, 20);
        for (int i = 0; i < half; i++) first.Go(Input(i));
        first.Dispose();
        Assert.True(first.Steps[^1].Motion.Velocity.Length() > 3 && MathF.Abs(first.Steps[^1].Motion.Turning) > .1f, "it should be in a bend");
        var second = Run();
        Assert.True(second.Begin(Session.Read(first.Path)));
        Assert.Equal(first.Steps, second.Steps);
        for (int i = half; i < 2 * half; i++) second.Go(Input(i));
        second.Dispose();
        Assert.Equal(whole.Steps, second.Steps);
        Assert.Equal(whole.Traffic!.All.Select(c => (c.X, c.Y, c.Speed)), second.Traffic!.All.Select(c => (c.X, c.Y, c.Speed)));
        // and its recording is one like any other
        Assert.Equal(second.Steps, Session.Read(second.Path).Replay(_ => TinyTown.Ground));
    }
}
