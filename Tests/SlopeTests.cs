using System.Numerics;
using CarPhysics;
using Xunit;
using Xunit.Abstractions;

/// <summary>Hills, ramps, jumps and bridges.</summary>
public class SlopeTests(ITestOutputHelper output)
{
    static readonly CarValues Kei = CarValues.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "cars", "kei.txt")));
    static readonly Handling Rules = Handling.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "handling.txt")));
    const float Frame = 1 / 120f, Gravity = 9.81f;

    /// <summary>Ground whose height depends on the place, with its slope.</summary>
    sealed class Hills(Func<Vector2, float> height) : IWorld
    {
        public Vector2 PushOut(Vector2 c, float r) => Vector2.Zero;
        public (float, Surface) GroundAt(Vector2 p) => (height(p), Surface.Road);
        public GroundPoint GroundAt(Vector2 p, float below)
        {
            const float e = .01f;
            return new(height(p), Surface.Road, new((height(p + new Vector2(e, 0)) - height(p - new Vector2(e, 0))) / (2 * e), (height(p + new Vector2(0, e)) - height(p - new Vector2(0, e))) / (2 * e)));
        }
    }

    static float Tan(float degrees) => MathF.Tan(degrees * MathF.PI / 180);
    static float Sin(float degrees) => MathF.Sin(degrees * MathF.PI / 180);
    /// <summary>Rises toward +x.</summary>
    static Hills Slope(float degrees) => new(p => p.X * Tan(degrees));

    static Car On(IWorld world, float x = 0, float y = 0, float heading = 0, CarValues? values = null)
    {
        var car = new Car(values ?? Kei, world, Rules);
        car.Place(new(x, y), heading, world.GroundAt(new(x, y)).Height);
        return car;
    }

    static void Run(Car car, float seconds, DriverInput input = default)
    {
        for (int i = 0; i < seconds * 120; i++) car.Advance(input, Frame);
    }

    static float Off(Car car, Func<Vector2, float> height) => car.Latest.Height - height(car.Latest.Position);

    // ------------------------------------------------------------ on a slope
    /// <summary>While somebody talks nobody drives.</summary>
    [Theory]
    [InlineData(0, 5)]
    [InlineData(14, 0)]
    [InlineData(14, 5)]
    [InlineData(-14, 5)]
    public void Told_to_stop_it_comes_to_rest_and_stands(float degrees, float speed)
    {
        var car = On(Slope(degrees));
        for (int i = 0; i < 1200 && car.Latest.Speed < speed; i++) car.Advance(new(1, 0), Frame);
        var from = car.Latest.InWorld;
        Run(car, 3, new(0, 0, Stop: true));
        Assert.InRange(Vector2.Distance(from, car.Latest.InWorld), 0, 5);
        from = car.Latest.InWorld;
        Run(car, 20, new(0, 0, Stop: true));
        Assert.InRange(Vector2.Distance(from, car.Latest.InWorld), 0, .02f);
    }

    static readonly (string Name, CarValues Values)[] Cars = Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "cars"), "*.txt").Order(StringComparer.Ordinal)
        .Select(f => (Path.GetFileNameWithoutExtension(f), CarValues.Parse(File.ReadAllText(f)))).ToArray();

    /// <summary>Brakes with the pedal that also drives back, and lets go when it stands.</summary>
    static void Brake(Car car)
    {
        for (int i = 0; i < 1200 && car.Latest.Speed > .05f; i++) car.Advance(new(-1, 0), Frame);
    }

    /// <summary>A car of the traffic comes down the hill into its nose, and is gone when it has hit.</summary>
    static void Hit(Car car, float degrees, float speed)
    {
        var things = new Movables([new("car", new(9, 0), 9 * Tan(degrees), MathF.PI)], CityCelTest.Things.Kinds);
        car.Things = things;
        var down = new Vector3(-MathF.Cos(degrees * MathF.PI / 180), 0, -Sin(degrees));
        var at = new Vector3(9, 0, 9 * Tan(degrees));
        var turn = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI) * Quaternion.CreateFromAxisAngle(Vector3.UnitY, degrees * MathF.PI / 180);
        for (int i = 0; i < 1200 && car.Knocked == 0; i++)
        {
            things.Drive(0, default, at += down * speed * Frame, turn, down * speed);
            car.Advance(default, Frame);
        }
        Run(car, .1f);
        car.Things = null;
    }

    /// <summary>Up, down, across and at an angle. Across, the tires give way a little before they hold.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(180)]
    [InlineData(90)]
    [InlineData(35)]
    public void Every_car_that_stops_on_a_hill_stays_there(float heading)
    {
        foreach (var (name, values) in Cars)
            foreach (float degrees in new[] { 2, 5.1f, 10, 20, 25 })
            {
                var car = On(Slope(degrees), heading: heading * MathF.PI / 180, values: values);
                Run(car, 1, new(1, 0));
                Brake(car);
                Run(car, .5f);
                var before = car.Latest;
                Run(car, 5);
                Assert.True(Vector2.Distance(before.Position, car.Latest.Position) < .01f, $"{name}, {degrees} degrees: moved {Vector2.Distance(before.Position, car.Latest.Position):0.000} m");
                Assert.Equal(before.Heading, car.Latest.Heading, .002f);
            }
    }

    [Fact]
    public void It_coasts_up_a_hill_until_it_stands_and_stays_there()
    {
        var car = On(Slope(5));
        Run(car, 1.5f, new(1, 0));
        float speed = car.Latest.Speed, x = car.Latest.Position.X;
        for (int i = 0; i < 1200 && car.Latest.Speed > .05f; i++) car.Advance(default, Frame);
        float expected = speed * speed / 2 / (Gravity * Sin(5) + Kei.Coasting);
        Assert.InRange(car.Latest.Position.X - x, expected * .85f, expected * 1.02f);         // the air takes some
        x = car.Latest.Position.X;
        Run(car, 5);
        Assert.Equal(x, car.Latest.Position.X, .01f);
    }

    /// <summary>gas: also as little as the hill is stronger than. It then stays where it is.</summary>
    [Theory]
    [InlineData(5.1f, 1)]
    [InlineData(14, 1)]
    [InlineData(14, .15f)]
    [InlineData(20, .3f)]
    public void It_drives_off_uphill_without_rolling_back(float degrees, float gas)
    {
        foreach (var (name, values) in Cars)
            foreach (int way in new[] { 1, -1 })                                 // or tail first, in reverse
            {
                var car = On(Slope(degrees), heading: way > 0 ? 0 : MathF.PI, values: values);
                Run(car, 1);
                float x = car.Latest.Position.X, lowest = x, speed = car.Latest.Speed, jerk = 0;
                for (int i = 0; i < 240; i++)
                {
                    car.Advance(new(gas * way, 0), Frame);
                    lowest = Math.Min(lowest, car.Latest.Position.X);
                    jerk = Math.Max(jerk, MathF.Abs(car.Latest.Speed - speed));
                    speed = car.Latest.Speed;
                }
                Assert.True(lowest > x - .005f, $"{name}, {way}: {x - lowest:0.000} m back");
                Assert.True(jerk <= values.Acceleration * gas * Frame + .01f, $"{name}, {way}: {jerk:0.000} m/s in one step");
                if (gas == 1) Assert.True(car.Latest.Position.X > x + 1, $"{name}, {way}: only {car.Latest.Position.X - x:0.0} m");
            }
    }

    [Theory]
    [InlineData(14)]
    [InlineData(-14)]
    public void The_brake_pedal_still_drives_back_when_it_is_held(float degrees)
    {
        var car = On(Slope(degrees));
        Run(car, 1, new(1, 0));
        Brake(car);
        Run(car, 1.5f, new(-1, 0));
        Assert.InRange(car.Latest.Speed, -7, -1.5f);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(6)]
    public void A_parked_car_that_is_hit_moves(float speed)
    {
        var car = On(Slope(5));
        Run(car, 1);
        float x = car.Latest.Position.X;
        Hit(car, 5, speed);
        Run(car, 1);
        output.WriteLine($"{x - car.Latest.Position.X:0.00} m");
        Assert.True(car.Latest.Position.X < x - .02f * speed);
    }

    [Fact]
    public void A_hill_that_is_too_steep_for_the_tires_carries_a_parked_car_away()
    {
        var car = On(Slope(-50));
        Run(car, 3);
        Assert.True(car.Latest.Speed > 3);
    }

    [Theory]
    [InlineData(8)]
    [InlineData(14)]
    [InlineData(20)]
    public void It_rolls_back_as_gravity_says(float degrees)
    {
        var car = On(Slope(degrees));
        Hit(car, degrees, 5);                                                    // it's parked, and in gear it would hold back
        float from = car.Latest.Speed;
        Run(car, 2);
        float expected = -2 * (Gravity * Sin(degrees) - .15f);
        Assert.InRange(car.Latest.Speed - from, expected * 1.03f, expected * .9f);
        Assert.Equal(degrees, car.Latest.Pitch * -57.29578f, .8f);
        Assert.InRange(Off(car, p => p.X * Tan(degrees)), -.03f, .03f);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(180)]
    public void A_hill_costs_speed_going_up_and_gives_it_going_down(float heading)
    {
        float Gained(float degrees)
        {
            var car = On(Slope(degrees), heading: heading * MathF.PI / 180);
            Run(car, 1.5f, new(1, 0));
            return car.Latest.Speed;
        }
        float change = (Gained(10) - Gained(0)) * (heading == 0 ? -1 : 1);
        output.WriteLine($"{change:0.00} m/s in 1.5 s; gravity alone {1.5f * Gravity * Sin(10):0.00}");
        // up, the lighter front tires also hold a little less; down, the air and the higher gears take some
        Assert.InRange(change, 1.5f * Gravity * Sin(10) * .6f, 1.5f * Gravity * Sin(10) * 1.5f);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(90)]
    [InlineData(35)]
    public void It_stands_still_where_brakes_or_tires_hold_it(float heading)
    {
        // downhill in gear the engine holds it on 6 degrees; across, the tires do on 15
        var car = On(Slope(heading == 90 ? 15 : -6), heading: heading * MathF.PI / 180);
        Run(car, 1);
        var before = car.Latest;
        Run(car, 20);
        Assert.True(Vector2.Distance(before.Position, car.Latest.Position) < .05f, $"crept {Vector2.Distance(before.Position, car.Latest.Position):0.000} m in 20 s");
        Assert.Equal(before.Heading, car.Latest.Heading, .01f);
    }

    [Fact]
    public void A_slope_that_is_too_steep_for_the_tires_stops_the_climb()
    {
        var car = On(Slope(35));
        Run(car, 3, new(1, 0));
        Assert.True(car.Latest.Position.X < 0, "climbed a slope of 35 degrees with front-wheel drive");
        car = On(Slope(20));
        Run(car, 3, new(1, 0));
        Assert.True(car.Latest.Position.X > 2, $"could not climb 20 degrees: {car.Latest.Position.X}");
    }

    [Fact]
    public void Brakes_stop_it_later_downhill()
    {
        float Meters(float degrees)
        {
            var car = On(Slope(-degrees));
            while (car.Latest.Speed < 12) car.Advance(new(1, 0), Frame);
            float x = car.Latest.Position.X;
            while (car.Latest.Speed > .3f) car.Advance(new(-1, 0), Frame);
            return car.Latest.Position.X - x;
        }
        Assert.True(Meters(12) > Meters(0) * 1.2f, $"{Meters(12):0.0} and {Meters(0):0.0} m");
    }

    [Fact]
    public void A_bank_holds_a_turn_that_slides_on_level_ground()
    {
        // a cone: the ground rises away from 0,0 at 18 degrees. Around it, 26 m out
        float Radius(float degrees)
        {
            var world = new Hills(p => p.Length() * Tan(degrees));
            var car = On(world, 26, 0, MathF.PI / 2);
            float most = 0;
            for (int i = 0; i < 120 * 6; i++)
            {
                var s = car.Latest;
                float inward = MathF.Atan2(s.Position.X, -s.Position.Y), off = MathF.IEEERemainder(MathF.Atan2(s.Position.X, -s.Position.Y) - s.Heading, MathF.Tau);
                car.Advance(new(s.Speed < 16.5f ? 1 : 0, Math.Clamp(off * 3 + (s.Position.Length() - 26) * .3f, -1, 1)), Frame);
                most = Math.Max(most, car.Latest.Position.Length());
            }
            return most;
        }
        float level = Radius(0), banked = Radius(18);
        output.WriteLine($"level {level:0.0} m, banked {banked:0.0} m");
        Assert.True(banked < level - .5f);
    }

    // ------------------------------------------------------------ in the air
    /// <summary>A ramp from x = 40 with this steepness and height, and level ground after it.</summary>
    static Func<Vector2, float> Ramp(float degrees, float top) => p => p.X < 40 || p.X > 40 + top / Tan(degrees) ? 0 : (p.X - 40) * Tan(degrees);

    [Theory]
    [InlineData(12, 1)]
    [InlineData(18, 1.8f)]
    public void It_flies_in_an_arc_and_lands_on_its_springs(float degrees, float top)
    {
        var height = Ramp(degrees, top);
        var car = On(new Hills(height));
        var flight = new List<CarState>();
        var after = new List<CarState>();
        float lowest = 1, hardest = 0;
        for (int i = 0; i < 120 * 8; i++)
        {
            car.Advance(new(car.Latest.Speed < 16 ? 1 : 0, 0), Frame);
            bool air = !car.Contacts.ToArray().Any(c => c.Touches);
            if (air && after.Count == 0 && car.Latest.Position.X > 40) flight.Add(car.Latest);
            else if (flight.Count > 40) after.Add(car.Latest);
            else flight.Clear();                                                 // only a hop at the foot of the ramp
            if (flight.Count <= 40) continue;
            // the middle of the floor, and both bumpers
            var s = car.Latest;
            foreach (float x in new[] { -1.5f, 0, 1.5f }) lowest = Math.Min(lowest, s.Height + .18f * MathF.Cos(s.Pitch) - x * MathF.Sin(s.Pitch));
            if (after.Count > 1) hardest = Math.Max(hardest, MathF.Abs(after[^1].Height - after[^2].Height));
        }
        Assert.True(flight.Count > 60, $"only {flight.Count} steps in the air");
        float seconds = (flight.Count - 1) * Frame, meters = flight[^1].Position.X - flight[0].Position.X;
        output.WriteLine($"{seconds:0.00} s and {meters:0.0} m in the air, nose from {-57.3f * flight[0].Pitch:0.0} to {-57.3f * flight[^1].Pitch:0.0} degrees, lowest part {lowest:0.000} m above the ground after it");

        // free fall, the whole way, and no change of the turning
        float from = flight[0].Height, climbs = (flight[^1].Height - from) / seconds + Gravity * seconds / 2;
        for (int i = 0; i < flight.Count; i++) Assert.Equal(from + climbs * i * Frame - Gravity * i * Frame * i * Frame / 2, flight[i].Height, .04f);
        float Turn(int i) => (flight[i + 10].Pitch - flight[i].Pitch) / (10 * Frame);
        Assert.Equal(Turn(5), Turn(flight.Count - 12), .02f);
        Assert.InRange(flight[^1].Speed, flight[0].Speed - 2.5f, flight[0].Speed + 2.5f);

        // it goes down on its springs, in no jump, and is calm two seconds later. A bumper that hits first bends for a moment
        Assert.True(lowest > -.1f, $"{lowest:0.000} m into the ground");
        Assert.True(hardest < .09f, $"{hardest:0.000} m in one step");
        Assert.InRange(after.Take(60).Min(s => s.Height), -.3f, -.03f);
        Assert.Equal(0, after[240].Height, .02f);
        Assert.Equal(0, after[240].Pitch, .03f);                                  // on the gas or off it
    }

    [Fact]
    public void Steering_and_pedals_do_nothing_in_the_air()
    {
        CarState After(DriverInput input)
        {
            var car = On(new Hills(Ramp(15, 1.5f)));
            while (car.Latest.Position.X < 46) car.Advance(new(car.Latest.Speed < 16 ? 1 : 0, 0), Frame);
            while (car.Contacts.ToArray().Any(c => c.Touches)) car.Advance(default, Frame);
            Run(car, .4f, input);
            Assert.DoesNotContain(car.Contacts.ToArray(), c => c.Touches);
            return car.Latest;
        }
        CarState a = After(default), b = After(new(1, 1)), c = After(new(-1, -1));
        Assert.Equal(a.Heading, b.Heading, 1e-5f);
        Assert.Equal(a.Pitch, c.Pitch, 1e-5f);
        Assert.True(Vector2.Distance(a.Position, b.Position) < .02f && Vector2.Distance(a.Position, c.Position) < .02f);
    }

    [Fact]
    public void A_ramp_under_one_side_rolls_the_car()
    {
        var car = On(new Hills(p => p.Y > 0 ? Ramp(12, 1)(p) : 0), 30);
        float roll = 0;
        for (int i = 0; i < 120 * 6 && car.Latest.Position.X < 45; i++)
        {
            car.Advance(new(car.Latest.Speed < 8 ? 1 : 0, 0), Frame);
            roll = Math.Max(roll, car.Latest.Roll);
        }
        Assert.InRange(roll * 57.3f, 25, 55);                                    // left side up
    }

    // ------------------------------------------------------------ two heights in one place
    /// <summary>A bridge 4.5 m up for y from -4 to 4, over a road along y, with a railing.</summary>
    sealed class Bridge : IWorld
    {
        public Vector2 PushOut(Vector2 c, float r) => throw new InvalidOperationException("the car has a height");
        public Vector2 PushOut(Vector2 c, float r, float height) => height > 3 && c.Y > 4 - r ? new(0, 4 - r - c.Y) : Vector2.Zero;
        public (float, Surface) GroundAt(Vector2 p) => (0, Surface.Road);
        public GroundPoint GroundAt(Vector2 p, float below) => new(MathF.Abs(p.Y) < 4 && below >= 4.5f ? 4.5f : 0, Surface.Road);
    }

    [Fact]
    public void It_drives_over_a_bridge_and_under_it()
    {
        var over = new Car(Kei, new Bridge(), Rules);
        over.Place(Vector2.Zero, .15f, 4.5f);
        Run(over, 5, new(.6f, 0));                                                 // long enough to reach the railing
        Assert.Equal(4.5f, over.Latest.Height, .02f);
        Assert.InRange(over.Latest.Position.Y, 2, 4 - Kei.Width / 2 + .05f);       // along the railing

        var under = new Car(Kei, new Bridge(), Rules);
        under.Place(new(0, -12), MathF.PI / 2);
        for (int i = 0; i < 360; i++)
        {
            under.Advance(new(.6f, 0), Frame);
            Assert.InRange(under.Latest.Height, -.05f, .05f);
        }
        Assert.True(under.Latest.Position.Y > 6);
    }
}
