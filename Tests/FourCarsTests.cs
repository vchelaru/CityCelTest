using System.Numerics;
using CarPhysics;
using CityCelTest;
using CityGen;
using Xunit;
using Xunit.Abstractions;

/// <summary>What sets the cars of cars/ apart, and that each of them can be driven everywhere. The table of all of them: dotnet test --filter Every_car_in_a_table --logger "console;verbosity=detailed".</summary>
public partial class FourCarsTests(ITestOutputHelper output)
{
    static CarValues Read(string name) => CarValues.Parse(Recording.Read("cars", name + ".txt"));
    static readonly CarValues Kei = Read("kei"), Sports = Read("sports"), Offroad = Read("offroad"), Van = Read("van"), Storm = Read("storm"), Super = Read("super"), Hatch = Read("oldhatch");
    static readonly CarValues[] All = [Kei, Sports, Offroad, Van, Storm, Super, Hatch];
    public static TheoryData<string> Names => new("kei", "sports", "offroad", "van", "storm", "super", "oldhatch");
    static readonly Handling Rules = Handling.Parse(Recording.Read("handling.txt"));
    static readonly Playground Place = new(Vector2.Zero);
    static readonly World Ground = new(Place.AddTo(new Region { Plan = new RegionPlan(), Land = new Layout { Bounds = default } }), Place);
    const float Step = (float)Car.Step, Degrees = MathF.PI / 180;

    /// <summary>Level, or a hill along x that begins at 5 m; with a thin wall across, or not.</summary>
    sealed class Land(Surface surface = Surface.Road, float slope = 0, float wall = float.MaxValue) : IWorld
    {
        public (float, Surface) GroundAt(Vector2 p) => (Math.Max(p.X - 5, 0) * slope, surface);
        public GroundPoint GroundAt(Vector2 p, float below) => new(Math.Max(p.X - 5, 0) * slope, surface, p.X > 5 ? new(slope, 0) : default);
        public Vector2 PushOut(Vector2 c, float r)
        {
            float d = c.X - wall, reach = r + .1f;
            return MathF.Abs(d) >= reach ? default : new(d < 0 ? -reach - d : reach - d, 0);
        }
    }

    static Car On(IWorld world, CarValues v, Vector2 at = default, float heading = 0, float height = 0)
    {
        var car = new Car(v, world, Rules);
        car.Place(at, heading, height);
        return car;
    }

    static float Kmh(Car car) => car.Latest.Speed * 3.6f;

    static float Until(Car car, DriverInput input, Func<Car, bool> done, float most = 120)
    {
        float t = 0;
        for (; t < most && !done(car); t += Step) car.Advance(input, Car.Step);
        return t;
    }

    static Car At(CarValues v, float kmh, IWorld? world = null)
    {
        var car = On(world ?? new Land(), v);
        Until(car, new(1, 0), c => Kmh(c) >= kmh, 60);
        return car;
    }

    static float Top(CarValues v) => Kmh(At(v, 999));
    static float Seconds(CarValues v, float kmh) => Until(On(new Land(), v), new(1, 0), c => Kmh(c) >= kmh);

    static float Stops(CarValues v, float kmh)
    {
        var car = At(v, kmh);
        float from = car.Latest.InWorld.X;
        Until(car, new(-1, 0), c => c.Latest.Speed <= .05f);
        return car.Latest.InWorld.X - from;
    }

    /// <summary>Meters across a full circle at a walking pace, and the pull to the side in m/s2 and the lean in degrees of a bend held at a speed.</summary>
    static (float Across, float Pull, float Lean) Circle(CarValues v)
    {
        var car = At(v, 9);
        float low = 0, high = 0, turned = 0, last = car.Latest.Heading;
        while (MathF.Abs(turned) < MathF.Tau * 1.2f)
        {
            car.Advance(new(Kmh(car) < 10 ? .3f : 0, 1), Car.Step);
            turned += MathF.IEEERemainder(car.Latest.Heading - last, MathF.Tau);
            last = car.Latest.Heading;
            if (turned > .6f) (low, high) = (Math.Min(low, car.Latest.Position.Y), Math.Max(high, car.Latest.Position.Y));
        }
        var fast = At(v, 60);
        float lean = 0, pull = 0;
        for (int i = 0; i < 150; i++)
        {
            fast.Advance(new(0, 1), Car.Step);
            if (i < 60) continue;
            lean = Math.Max(lean, MathF.Abs(fast.Latest.Roll) / Degrees);
            pull = Math.Max(pull, MathF.Abs(fast.Motion.Turning) * fast.Latest.Speed);
        }
        return (high - low, pull, lean);
    }

    /// <summary>The steepest hill, in degrees, that it climbs from a standstill at its foot.</summary>
    static float Climbs(CarValues v, Surface surface)
    {
        for (int degrees = 4; degrees < 60; degrees++)
        {
            var car = On(new Land(surface, MathF.Tan(degrees * Degrees)), v, new(2, 0));
            Until(car, new(1, 0), c => c.Latest.Height > 12, 25);
            if (car.Latest.Height <= 12) return degrees - 1;
        }
        return 60;
    }

    /// <summary>The largest angle between the nose and the path, in degrees, after a sharp turn of the wheel at a speed, and what is left of it 3 s after letting go.</summary>
    static (float Most, float Left, float Nose) Slide(CarValues v, float kmh, float pedal)
    {
        var car = At(v, kmh);
        float most = 0, now = 0, nose = car.Latest.Heading;
        for (int i = 0; i < 120 * 4; i++)
        {
            car.Advance(i < 120 ? new(pedal, 1) : default, Car.Step);
            var m = car.Motion.Velocity;
            now = m.Length() < 1 ? 0 : MathF.Abs(MathF.IEEERemainder(car.Latest.Heading - MathF.Atan2(m.Y, m.X), MathF.Tau)) / Degrees;
            most = Math.Max(most, now);
        }
        return (most, now, MathF.Abs(car.Latest.Heading - nose));
    }

    [Fact]
    public void Every_car_in_a_table()
    {
        output.WriteLine($"{"",-14}{"top",6}{"0-50",6}{"0-100",7}{"60-0",6}{"100-0",7}{"circle",8}{"pull",6}{"lean",6}{"road",6}{"grass",6}{"slide 60",10}{"slide 60 gas",14}{"slide 100 gas",15}");
        foreach (var v in All)
        {
            var c = Circle(v);
            var (a, b, d) = (Slide(v, 60, 0), Slide(v, 60, 1), Slide(v, 98, 1));
            output.WriteLine($"{v.Name,-14}{Top(v),6:0}{Seconds(v, 50),6:0.0}{Seconds(v, 98),7:0.0}{Stops(v, 60),6:0.0}{Stops(v, 98),7:0.0}{c.Across,8:0.0}{c.Pull,6:0.0}{c.Lean,6:0.0}{Climbs(v, Surface.Road),6}{Climbs(v, Surface.Grass),6}{a.Most,7:0}/{a.Left:0}{b.Most,11:0}/{b.Left:0}{d.Most,12:0}/{d.Left:0} nose {d.Nose:0.0}");
        }
    }

    /// <summary>The steepest roads climb about 9 %. Flat out every car keeps its pace there, slower than on the level.</summary>
    [Theory]
    [MemberData(nameof(Names))]
    public void Flat_out_it_stays_fast_up_the_steepest_road(string name)
    {
        var v = Read(name);
        float Up(float slope)
        {
            var car = On(new Land(slope: slope), v);
            Until(car, new(1, 0), _ => false);
            return Kmh(car);
        }
        var (level, mild, steep) = (Up(0), Up(.056f), Up(.09f));
        output.WriteLine($"{name}: {level:0} km/h on the level, {mild:0} up 5.6 %, {steep:0} up 9 %");
        Assert.InRange(steep, 88, mild);
        Assert.InRange(mild, steep, level - .2f);
    }

    /// <summary>A road that winds around a middle, 150 m away, and climbs all the way. It begins and ends west of it.</summary>
    sealed class Winding(float slope) : IWorld
    {
        public const float Radius = 150;
        public static float Angle(Vector2 p) => MathF.Atan2(p.Y, p.X);
        public (float, Surface) GroundAt(Vector2 p) => (Angle(p) * Radius * slope, Surface.Road);
        public GroundPoint GroundAt(Vector2 p, float below) => new(Angle(p) * Radius * slope, Surface.Road, new Vector2(-p.Y, p.X) / p.LengthSquared() * Radius * slope);
        public Vector2 PushOut(Vector2 c, float r) => default;
    }

    /// <summary>Steers in taps, as with keys, which takes grip from the front tires. The bend costs about the same uphill as on the level.</summary>
    [Theory]
    [MemberData(nameof(Names))]
    public void A_bend_costs_no_more_uphill(string name)
    {
        float After(float slope)
        {
            const float start = -2.9f;
            var world = new Winding(slope);
            var from = Winding.Radius * new Vector2(MathF.Cos(start), MathF.Sin(start));
            var car = On(world, Read(name), from, start + MathF.PI / 2, world.GroundAt(from).Item1);
            float key = 0;
            for (int i = 0; Winding.Angle(car.Latest.InWorld) < 2.5f; i++)
            {
                Assert.True(i < 120 * 90, "it never got there");
                if (i % 6 == 0)
                {
                    var at = car.Latest.InWorld;
                    float turn = MathF.IEEERemainder(Winding.Angle(at) + MathF.PI / 2 - car.Latest.Heading, MathF.Tau) + (at.Length() - Winding.Radius) * .02f;
                    key = MathF.Abs(turn) < .03f ? 0 : MathF.Sign(turn);
                }
                car.Advance(new(Kmh(car) < 90 ? 1 : 0, key), Car.Step);
            }
            return Kmh(car);
        }
        var (level, steep) = (After(0), After(.09f));
        output.WriteLine($"{name}: {level:0} km/h on the level, {steep:0} up 9 %");
        Assert.InRange(steep, level - 5, level + 1);
    }

    // ------------------------------------------------------------ what each of them is for
    [Fact]
    public void The_sports_car_is_the_fastest_and_stops_first()
    {
        Assert.True(Top(Sports) > 200, $"{Top(Sports):0} km/h");
        foreach (var v in new[] { Kei, Offroad, Van })
        {
            Assert.True(Top(Sports) > Top(v) + 80 && Seconds(Sports, 50) < Seconds(v, 50) * .7f, v.Name);
            Assert.True(Stops(Sports, 60) < Stops(v, 60) * .95f, $"{v.Name}: {Stops(v, 60):0.0} m, the sports car {Stops(Sports, 60):0.0}");
        }
    }

    [Fact]
    public void The_supercar_leaves_the_sports_car_behind_on_a_road_and_is_lost_on_grass()
    {
        Assert.InRange(Top(Super), Top(Sports) + 100, 335);
        Assert.True(Seconds(Super, 98) < Seconds(Sports, 98) * .65f && Stops(Super, 98) < Stops(Sports, 98), $"{Seconds(Super, 98):0.0} s, {Stops(Super, 98):0.0} m");
        float Grass(CarValues v) => Until(On(new Land(Surface.Grass), v), new(1, 0), c => Kmh(c) >= 50);
        float Bend(CarValues v, Surface on)                                    // how far it turns in a second at 50 km/h
        {
            var car = At(v, 50, new Land(on));
            float from = car.Latest.Heading;
            for (int i = 0; i < 120; i++) car.Advance(new(0, 1), Car.Step);
            return car.Latest.Heading - from;
        }
        output.WriteLine(string.Join("\n", All.Select(v => $"{v.Name}: 50 km/h after {Seconds(v, 50):0.0} s, on grass {Grass(v):0.0}; turns {Bend(v, Surface.Road):0.00}, on grass {Bend(v, Surface.Grass):0.00}")));
        foreach (float kmh in new[] { 200f, 300, 325 })
        {
            var car = At(Super, kmh);
            output.WriteLine($"{kmh} km/h after {Seconds(Super, kmh):0.0} s and {car.Latest.InWorld.X:0} m");
        }
        foreach (var v in new[] { Kei, Sports, Offroad, Van, Storm, Hatch }) Assert.True(Bend(Super, Surface.Grass) < Bend(v, Surface.Grass) * .95f, v.Name);
    }

    [Fact]
    public void The_old_hatchback_is_faster_than_the_small_car_and_turns_in_sooner()
    {
        float Bend(CarValues v)                                                // how far it has turned half a second after the wheel, at 60 km/h
        {
            var car = At(v, 60);
            float from = car.Latest.Heading;
            for (int i = 0; i < 60; i++) car.Advance(new(0, 1), Car.Step);
            return car.Latest.Heading - from;
        }
        output.WriteLine(string.Join("\n", All.Select(v => $"{v.Name}: turned {Bend(v):0.000}, 98 km/h after {Seconds(v, 98):0.0} s")));
        Assert.InRange(Top(Hatch), Top(Kei) + 20, 140);
        Assert.True(Seconds(Hatch, 50) < Seconds(Kei, 50) && Seconds(Hatch, 98) < Seconds(Kei, 98) * .7f);
        foreach (var v in new[] { Kei, Offroad, Van, Storm }) Assert.True(Bend(Hatch) > Bend(v) * 1.03f, v.Name);
    }

    [Fact]
    public void The_sports_car_slides_when_pushed_and_catches_itself()
    {
        var s = Slide(Sports, 100, -1);
        Assert.InRange(s.Most, 12, 45);
        Assert.True(s.Left < 2 && s.Nose < 1.5f, $"{s}");
        Assert.True(Slide(Sports, 40, 0).Most < 8);
    }

    [Theory]
    [InlineData(Surface.Road)]
    [InlineData(Surface.Grass)]
    public void The_off_road_car_climbs_what_stops_the_others(Surface surface)
    {
        float its = Climbs(Offroad, surface);
        foreach (var v in new[] { Kei, Sports, Van }) Assert.True(its > Climbs(v, surface) + 6, $"{v.Name} {Climbs(v, surface)} degrees, the off-road car {its}");
    }

    [Fact]
    public void The_off_road_car_loses_the_least_grip_on_grass()
    {
        // how far it turns in a second at 50 km/h, compared with the road
        static float Share(CarValues v)
        {
            float Turns(Surface on)
            {
                var car = At(v, 50, new Land(on));
                float from = car.Latest.Heading;
                for (int i = 0; i < 120; i++) car.Advance(new(0, 1), Car.Step);
                return car.Latest.Heading - from;
            }
            return Turns(Surface.Grass) / Turns(Surface.Road);
        }
        output.WriteLine(string.Join(", ", All.Select(v => $"{v.Name} {Share(v):0.00}")));
        foreach (var v in new[] { Kei, Sports, Van }) Assert.True(Share(Offroad) > Share(v) + .08f, $"{v.Name} {Share(v):0.00}, the off-road car {Share(Offroad):0.00}");
    }

    [Fact]
    public void The_van_is_the_slowest_to_go_and_to_stop()
    {
        foreach (var v in new[] { Kei, Sports, Offroad })
            Assert.True(Seconds(Van, 50) > Seconds(v, 50) * 1.4f && Stops(Van, 60) > Stops(v, 60) * 1.15f, v.Name);
    }

    [Fact]
    public void The_van_and_the_off_road_car_lean_and_the_sports_car_stays_flat()
    {
        float small = Circle(Kei).Lean;
        Assert.True(Circle(Van).Lean > small + 1.5f && Circle(Offroad).Lean > small + 1.5f && Circle(Sports).Lean < small - 2);
    }

    /// <summary>Meters from 100 km/h to a halt on a level road, and for the supercar from its top speed too, where the air presses it onto the road.</summary>
    [Fact]
    public void Each_car_stops_in_its_distance()
    {
        foreach (var (v, kmh, least, most) in new[] { (Super, 100f, 24f, 26f), (Super, 329, 185, 200), (Sports, 100, 32, 34), (Hatch, 100, 34, 36), (Kei, 99.5f, 34.5f, 37), (Offroad, 100, 37, 39), (Storm, 100, 41, 43.5f), (Van, 100, 44.5f, 47) })
        {
            float way = Stops(v, kmh);
            output.WriteLine($"{v.Name} from {kmh} km/h: {way:0.0} m");
            Assert.True(way > least && way < most, $"{v.Name} from {kmh} km/h: {way:0.0} m instead of {least} to {most}");
        }
    }

    // ------------------------------------------------------------ and all of them everywhere
    /// <summary>A step at 330 km/h is 76 cm, and the thinnest wall is 20 cm. The circles along the car hold it: up to 700 km/h none of the cars got through.</summary>
    [Theory]
    [MemberData(nameof(Names))]
    public void No_wall_lets_it_through_at_top_speed(string name)
    {
        var v = Read(name);
        foreach (float degrees in new[] { 0f, 10, 30, 60 })
            for (float more = 0; more < .6f; more += .1f)
            {
                var hit = On(new Land(), v, default, degrees * Degrees);
                Until(hit, new(1, 0), _ => false, 40);
                float wall = hit.Latest.InWorld.X + 12 + more, most = float.MinValue, tilt = 0;
                hit.World = new Land(wall: wall);
                for (int i = 0; i < 360; i++)
                {
                    hit.Advance(new(1, 0), Car.Step);
                    var s = hit.Latest;
                    float nose = s.InWorld.X + MathF.Abs(MathF.Cos(s.Heading)) * (v.Length - v.Width) / 2 + v.Width / 2;
                    most = Math.Max(most, nose - (wall - .1f));
                    tilt = Math.Max(tilt, Math.Max(MathF.Abs(s.Pitch), MathF.Abs(s.Roll)));
                }
                // for a moment the nose is in it by less than what it drives in a step
                Assert.True(most < v.TopSpeed / 3.6f * Step / 2 + .05f && tilt < 1, $"{degrees} degrees, {more}: {most:0.00} m into the wall, tilted {tilt:0.00}");
                // it leans over the wheels on one side, and comes back down
                Assert.True(Math.Max(MathF.Abs(hit.Latest.Pitch), MathF.Abs(hit.Latest.Roll)) < .25f, $"{degrees} degrees, {more}: still tilted, {hit.Latest.Pitch:0.00} and {hit.Latest.Roll:0.00}");
            }
    }

    static readonly (string Name, float X, float Y, float Degrees, float Height)[] Ramps =
    [
        ("jump", -60, 0, 0, 0), ("small jump", -60, -16, 0, 0), ("climb 8", -45, 16, 0, 0), ("climb 14", -45, 27, 0, 0), ("climb 20", -45, 38, 0, 0), ("bridge", -68, -45, 0, 0), ("hill", 75, -50, 0, 0),
        ("washboard", -65, -108, 0, 0), ("rollers", 20, -108, 0, 0), ("crest", 20, -125, 0, 0), ("big jump", -40, -145, 0, 0), ("platform", -70, -168, 0, 0),
        ("deck one", -6.5f, 120, 90, 3.4f), ("deck two", 6, 116, 90, 6.8f), ("deck three", -40, 134, 0, 10.2f), ("high road", 14, 134, 0, 10.2f),
    ];

    /// <summary>Straight over every ramp and off every deck, gently and with all it has: it lands on its wheels, or gets back on them, and drives on.</summary>
    [Theory]
    [MemberData(nameof(Names))]
    public void It_takes_every_ramp_and_every_deck(string name)
    {
        var bad = new List<string>();
        var v = Read(name);
        foreach (var r in Ramps)
            foreach (float speed in new[] { 7f, 13, 100 })
            {
                var car = On(Ground, v, new(r.X, r.Y), r.Degrees * Degrees, r.Height);
                float tilt = 0, high = 0, fast = 0;
                for (int i = 0; i < 120 * 12; i++)
                {
                    var s = car.Latest;
                    car.Advance(new(Math.Clamp((speed - s.Speed) * 2, -1, 1), 0), Car.Step);
                    (tilt, high, fast) = (Math.Max(tilt, Math.Max(MathF.Abs(s.Pitch), MathF.Abs(s.Roll))), Math.Max(high, s.Height), Math.Max(fast, s.Speed));
                    if (!float.IsFinite(s.Height + s.Speed) || s.Height < -1 || s.Height > 25) { bad.Add($"{r.Name} at {speed}: {s}"); break; }
                }
                float way = 0;
                for (int i = 0; i < 120 * 16 && way < 4; i++)
                {
                    var from = car.Latest.Position;
                    car.Advance(new(i / 240 % 2 == 0 ? -1 : 1, .3f), Car.Step);
                    way = Math.Max(MathF.Abs(car.Latest.Pitch), MathF.Abs(car.Latest.Roll)) < .5f ? way + Vector2.Distance(from, car.Latest.Position) : 0;
                }
                output.WriteLine($"{r.Name} at {speed}: up to {fast * 3.6f:0} km/h, {high:0.0} m high, tilt {tilt / Degrees:0}");
                if (way < 4) bad.Add($"{r.Name} at {speed}: stuck at {car.Latest.Position}, height {car.Latest.Height:0.0}, pitch {car.Latest.Pitch:0.0}, roll {car.Latest.Roll:0.0}");
            }
        Assert.True(bad.Count == 0, string.Join("\n", bad));
    }

    /// <summary>Drives as fast as it can over curbs from any side, and stays the right way up.</summary>
    [Theory]
    [MemberData(nameof(Names))]
    public void A_curb_at_top_speed_does_not_throw_it_over(string name)
    {
        var v = Read(name);
        foreach (float degrees in new[] { 0f, 20, 45, 70 })
        {
            var car = On(new Land(), v, default, degrees * Degrees);
            Until(car, new(1, 0), _ => false, 40);
            car.World = new Curb(car.Latest.InWorld.X + 5);
            float tilt = 0, high = 0;
            for (int i = 0; i < 360; i++)
            {
                car.Advance(new(1, 0), Car.Step);
                (tilt, high) = (Math.Max(tilt, Math.Max(MathF.Abs(car.Latest.Pitch), MathF.Abs(car.Latest.Roll))), Math.Max(high, car.Latest.Height));
            }
            output.WriteLine($"{degrees} degrees: {high:0.00} m, tilt {tilt / Degrees:0.0}");
            Assert.True(tilt < .35f && high < .9f && MathF.Abs(car.Latest.Height - .14f) < .1f, $"{degrees} degrees: {high:0.00} m high, tilt {tilt / Degrees:0}, ends at {car.Latest.Height:0.00}");
        }
    }

    sealed class Curb(float x) : IWorld
    {
        public Vector2 PushOut(Vector2 c, float r) => default;
        public (float, Surface) GroundAt(Vector2 p) => p.X > x ? (.14f, Surface.Sidewalk) : (0, Surface.Road);
    }

    [Fact]
    public void The_engine_drives_the_axles_that_the_file_says()
    {
        // which wheels spin on grass, with more pull than it holds
        bool[] Spins(float rear)
        {
            var v = Read("sports");
            v.RearDrive = rear;
            var car = On(new Land(Surface.Grass), v);
            for (int i = 0; i < 30; i++) car.Advance(new(1, 0), Car.Step);
            return [car.Contacts[0].Lengthwise > .01f, car.Contacts[2].Lengthwise > .01f];
        }
        Assert.Equal([true, false], Spins(0));
        Assert.Equal([false, true], Spins(1));
        Assert.Equal([true, true], Spins(.5f));
    }

    /// <summary>What the first recordings say about their car.</summary>
    [Fact]
    public void A_file_without_the_later_values_is_the_small_car()
    {
        string[] later = ["name", "mass", "rear_drive", "loose_grip", "smoke_late", "roof_height", "roof_back", "roof_ahead", "roof_width", "side_height"];
        var old = CarValues.Parse(string.Join('\n', Recording.Read("cars", "kei.txt").Split('\n').Where(l => !later.Contains(l.Split(' ')[0]))));
        foreach (var f in typeof(CarValues).GetFields().Where(f => f.Name != "Name")) Assert.Equal(f.GetValue(Kei), f.GetValue(old));
        Assert.Equal(Kei.Corners, old.Corners);
        Assert.Throws<FormatException>(() => CarValues.Parse(string.Join('\n', Recording.Read("cars", "kei.txt").Split('\n').Where(l => !l.StartsWith("grip ")))));
    }
}
