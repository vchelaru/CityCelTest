using System.Numerics;
using CarPhysics;
using Xunit;

public class CarTests
{
    static readonly CarValues Kei = CarValues.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "cars", "kei.txt")));
    static readonly Handling World = Handling.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "handling.txt")));

    sealed class Nothing : IWorld
    {
        public Vector2 PushOut(Vector2 c, float r) => Vector2.Zero;
        public (float, Surface) GroundAt(Vector2 p) => (0, Surface.Road);
    }

    /// <summary>Solid ground for every y above the wall line.</summary>
    sealed class Wall(float y) : IWorld
    {
        public Vector2 PushOut(Vector2 c, float r) => new(0, Math.Min(y - r - c.Y, 0));
        public (float, Surface) GroundAt(Vector2 p) => (0, Surface.Road);
    }

    /// <summary>A sidewalk, 14 cm high, for every x beyond the curb.</summary>
    sealed class Curb(float x) : IWorld
    {
        public Vector2 PushOut(Vector2 c, float r) => Vector2.Zero;
        public (float, Surface) GroundAt(Vector2 p) => p.X < x ? (0, Surface.Road) : (.14f, Surface.Sidewalk);
    }

    sealed class All(Surface surface) : IWorld
    {
        public Vector2 PushOut(Vector2 c, float r) => Vector2.Zero;
        public (float, Surface) GroundAt(Vector2 p) => (0, surface);
    }

    // changes on whole seconds only, which every frame rate below hits exactly
    static DriverInput Lap(int second) => new(second < 4 ? 1 : second < 5 ? -1 : .6f, second is 1 or 2 ? 1 : second is 4 or 5 ? -.7f : 0);

    static CarState Drive(int fps, int seconds)
    {
        var car = new Car(Kei, new Nothing(), World);
        car.Place(Vector2.Zero, 0);
        for (int i = 0; i < seconds * fps; i++) car.Advance(Lap(i / fps), 1.0 / fps);
        return car.State;
    }

    [Fact]
    public void Same_inputs_give_the_same_drive() => Assert.Equal(Drive(60, 8), Drive(60, 8));

    [Theory]
    [InlineData(30)]
    [InlineData(144)]
    [InlineData(400)]
    public void Frame_rate_does_not_change_the_handling(int fps)
    {
        CarState a = Drive(60, 8), b = Drive(fps, 8);
        Assert.True(Vector2.Distance(a.Position, new(0, 0)) > 20);
        Assert.True(Vector2.Distance(a.Position, b.Position) < .02, $"{a.Position} at 60 fps, {b.Position} at {fps}");
        Assert.Equal(a.Heading, b.Heading, .002);
        Assert.Equal(a.Gear, b.Gear);
        Assert.Equal(a.Rpm, b.Rpm, 5f);
    }

    /// <summary>The gears used, in order, while driving on with one input.</summary>
    static List<int> Gears(Car car, Func<CarState, float> throttle, int seconds)
    {
        var used = new List<int> { car.State.Gear };
        for (int i = 0; i < seconds * 60; i++)
        {
            car.Advance(new(throttle(car.State), 0), 1 / 60.0);
            if (car.State.Gear != used[^1]) used.Add(car.State.Gear);
        }
        return used;
    }

    /// <summary>The wheels on screen show what the driver does, also where the physics turns them less or into a slide.</summary>
    [Theory]
    [InlineData(1, 0)]
    [InlineData(1, -1)]
    [InlineData(-1, -1)]
    public void Front_wheels_are_drawn_where_they_are_steered(float steer, float throttle)
    {
        var car = At(90);
        float full = steer * Kei.SteerSlow * MathF.PI / 180;
        for (int i = 0; i < 180; i++)
        {
            car.Advance(new(throttle, steer), Frame);
            Assert.True(car.State.WheelAngle * steer >= 0, $"turned the other way after {i} steps");
            if (i > 60) Assert.Equal(full, car.State.WheelAngle, .001);
        }
        for (int i = 0; i < 60; i++) car.Advance(default, Frame);
        Assert.Equal(0, car.State.WheelAngle, .001);
    }

    [Fact]
    public void Shifts_up_through_every_gear_and_back_down()
    {
        var car = new Car(Kei, new Nothing(), World);
        car.Place(Vector2.Zero, 0);
        var all = Enumerable.Range(1, Kei.Gears.Length).ToList();
        Assert.Equal(all, Gears(car, _ => 1, 30));
        all.Reverse();
        Assert.Equal(all, Gears(car, s => s.Speed > 1 ? -1 : 0, 4));
        Assert.Equal(new[] { 1, -1 }, Gears(car, _ => -1, 3));
    }

    [Fact]
    public void Holds_one_gear_at_a_steady_speed()
    {
        for (int kmh = 10; kmh <= 95; kmh += 5)
        {
            var car = new Car(Kei, new Nothing(), World);
            car.Place(Vector2.Zero, 0);
            Gears(car, s => s.Speed * 3.6f < kmh ? 1 : 0, 30);
            var used = Gears(car, s => s.Speed * 3.6f < kmh ? 1 : 0, 10);            // on and off the pedal around one speed
            Assert.True(used.Count == 1, $"at {kmh} km/h it went through gears {string.Join(", ", used)}");
        }
    }

    [Fact]
    public void Slides_along_a_wall()
    {
        var car = new Car(Kei, new Wall(4), World);
        car.Place(Vector2.Zero, MathF.PI / 6);                                   // 30 degrees into the wall, full throttle
        float highest = 0, slowest = float.MaxValue, x = 0;
        for (int i = 0; i < 60 * 6; i++)
        {
            car.Advance(new(1, 0), 1 / 60.0);
            var s = car.State;
            var nose = s.Position + new Vector2(MathF.Cos(s.Heading), MathF.Sin(s.Heading)) * (Kei.Length / 2 - Kei.Width / 2);
            highest = Math.Max(highest, Math.Max(s.Position.Y, nose.Y) + Kei.Width / 2);
            if (i > 60 * 2) slowest = Math.Min(slowest, (s.Position.X - x) * 60);
            x = s.Position.X;
        }
        Assert.True(highest < 4.02, $"went {highest - 4:F2} m into the wall");
        Assert.True(slowest > 3, $"slowed to {slowest:F1} m/s along the wall");
        Assert.Equal(0, car.State.Heading, .05);
    }

    // ------------------------------------------------------------ tires
    const float Frame = 1 / 120f;

    /// <summary>kei.txt with one value changed.</summary>
    static CarValues With(string field, float value)
    {
        var h = CarValues.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "cars", "kei.txt")));
        typeof(CarValues).GetField(field)!.SetValue(h, value);
        return h;
    }

    /// <summary>A plane's heading is an angle from -pi to pi. Between two steps on either side of west the car that it carries looks west too, and not east, where the middle of the two numbers is.</summary>
    [Fact]
    public void Between_two_steps_the_heading_goes_the_short_way_around()
    {
        var car = new Car(Kei, new Nothing(), World);
        float heading = MathF.PI - .01f;
        car.Carried = _ => new(default, default, 50, heading, default, 0);
        car.Advance(default, Car.Step);
        heading = .01f - MathF.PI;
        car.Advance(default, Car.Step * 1.5);
        Assert.Equal(0, MathF.IEEERemainder(car.State.Heading - MathF.PI, MathF.Tau), .011f);
    }

    static Car At(float kmh, CarValues? handling = null, IWorld? world = null)
    {
        var car = new Car(handling ?? Kei, world ?? new Nothing(), World);
        car.Place(Vector2.Zero, 0);
        for (int i = 0; i < 60 * 120 && car.State.Speed * 3.6f < kmh; i++) car.Advance(new(1, 0), Frame);
        return car;
    }

    /// <summary>What a drive looked like. Turned: the path, radians. Slide: largest angle between nose and path, degrees.</summary>
    sealed record Trace(float Turned, float Slide, float LastSlide, float Pull, float Speed, float Meters, float Nose);

    static Trace Run(Car car, float seconds, Func<float, DriverInput> keys)
    {
        var path = new List<Vector2> { car.State.Position };
        float slide = 0, last = 0, pull = 0, meters = 0, turned = 0, nose = car.State.Heading;
        for (int i = 0; i < seconds * 120; i++)
        {
            car.Advance(keys(i * Frame), Frame);
            path.Add(car.State.Position);
            Vector2 b = path[^1] - path[^2];
            meters += b.Length();
            if (i == 0) continue;
            Vector2 a = path[^2] - path[^3];
            pull = Math.Max(pull, i > 6 ? (path[^1] - path[^7] - (path[^2] - path[^8])).Length() / 6 / (Frame * Frame) : 0);     // mean of 6 steps: positions round off
            if (b.Length() < .01f) { last = 0; continue; }                          // under 4 km/h there is no slide to speak of
            turned += MathF.Atan2(a.X * b.Y - a.Y * b.X, Vector2.Dot(a, b));
            last = MathF.Abs(MathF.IEEERemainder(car.State.Heading - MathF.Atan2(b.Y, b.X), 2 * MathF.PI)) * 180 / MathF.PI;
            slide = Math.Max(slide, last);
        }
        return new(turned, slide, last, pull, (path[^1] - path[^2]).Length() / Frame, meters, car.State.Heading - nose);
    }

    static Trace OffTheGas(float kmh, CarValues? h = null, float seconds = 1) => Run(At(kmh, h), seconds, t => new(0, t < 1 ? 1 : 0));

    [Fact]
    public void Braking_leaves_less_grip_for_turning()
    {
        Trace turn = OffTheGas(50, seconds: .6f), brake = Run(At(50), .6f, _ => new(-1, 1));
        // wider: less change of direction for every meter driven
        Assert.True(brake.Turned / brake.Meters < turn.Turned / turn.Meters * .95f, $"braking {brake.Turned / brake.Meters:F3}, only turning {turn.Turned / turn.Meters:F3} rad/m");
    }

    [Fact]
    public void Tires_never_pull_harder_than_their_grip()
    {
        float limit = Kei.Grip * 9.81f * 1.1f;                                 // the rear may hold up to a tenth more than grip says
        foreach (float throttle in new[] { -1, 0, 1 })
        {
            var t = Run(At(40), 1, _ => new(throttle, 1));
            Assert.True(t.Pull < limit, $"throttle {throttle}: {t.Pull:F1} m/s2, the tires have {limit:F1}");
        }
    }

    [Fact]
    public void Slides_at_speed_but_not_in_town()
    {
        float fast = OffTheGas(70, seconds: 2).Slide, slow = OffTheGas(30).Slide;
        Assert.True(fast > 12, $"only {fast:F0} degrees at 70 km/h");
        Assert.True(slow < 8, $"{slow:F0} degrees at 30 km/h");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void A_slide_ends_after_the_keys_are_released(float pedal)
    {
        var t = Run(At(70), 3.5f, s => s < 1 ? new(pedal, 1) : default);
        Assert.True(t.Slide > 12, $"never slid: {t.Slide:F0}");
        Assert.True(t.LastSlide < 2, $"still sliding at {t.LastSlide:F0} degrees");
        Assert.True(t.Speed > 2, "stopped instead of driving on");
        Assert.True(MathF.Abs(t.Nose) < 2, $"spun around: {t.Nose:F1} rad");
    }

    [Fact]
    public void Stands_still()
    {
        var car = new Car(Kei, new Nothing(), World);
        car.Place(new(3, 4), 1);
        for (int i = 0; i < 1200; i++) car.Advance(new(0, i / 120 % 2 == 0 ? 1 : -1), Frame);     // turning the wheel only
        Assert.Equal(new Vector2(3, 4), car.State.Position);
        Assert.Equal(1, car.State.Heading);

        car = At(15);
        Run(car, 12, t => new(0, t < 1 ? 1 : 0));
        var stopped = car.State;
        Run(car, 5, _ => default);
        Assert.Equal(stopped.Position, car.State.Position);
        Assert.Equal(stopped.Heading, car.State.Heading);
    }

    [Fact]
    public void Does_not_shiver_at_a_crawl()
    {
        var car = At(3);
        float last = 0, before = 0, most = 0;
        for (int i = 0; i < 240; i++)
        {
            float was = car.State.Heading;
            car.Advance(new(0, 1), Frame);
            float turn = car.State.Heading - was;
            if (i > 1) most = Math.Max(most, MathF.Abs(turn - 2 * last + before));
            (before, last) = (last, turn);
        }
        Assert.True(most < 5e-5f, $"the turn changes by {most:E1} rad from step to step");
    }

    [Theory]
    [InlineData(Surface.Sidewalk)]
    [InlineData(Surface.Grass)]
    public void Holds_less_beside_the_road(Surface surface)
    {
        float Turned(Surface s) => Run(At(50, world: new All(s)), .8f, _ => new(0, 1)).Turned;
        Assert.True(Turned(surface) < Turned(Surface.Road) * .95f);
    }

    // ------------------------------------------------------------ curbs
    static (float Top, float End, float LastMove, float Lost) OverCurb(float kmh, CarValues? h = null)
    {
        var world = new Curb(At(kmh, h).State.Position.X + 3);
        var car = At(kmh, h, world);
        float before = car.State.Speed, top = 0, move = 0;
        for (int i = 0; i < 240; i++)
        {
            float was = car.State.Height;
            car.Advance(new(.5f, 0), Frame);
            top = Math.Max(top, car.State.Height);
            if (i >= 180) move = Math.Max(move, MathF.Abs(car.State.Height - was));
        }
        var flat = At(kmh, h);
        Run(flat, 2, _ => new(.5f, 0));
        return (top, car.State.Height, move, flat.State.Speed - car.State.Speed);
    }

    [Fact]
    public void A_curb_kicks_the_body_up_and_it_settles()
    {
        var c = OverCurb(40);
        Assert.InRange(c.Top, .16f, .25f);                                          // above the sidewalk, but no launch
        Assert.Equal(.14f, c.End, .005f);
        Assert.True(c.LastMove < .0005f, "still bouncing");
        float free = OverCurb(40, With("CurbDrag", 0)).Lost;
        Assert.True(c.Lost > free + .3f, $"climbing cost only {c.Lost - free:F2} m/s");
    }

    [Fact]
    public void Climbs_a_curb_at_a_crawl()
    {
        var car = new Car(Kei, new Curb(3), World);
        car.Place(Vector2.Zero, 0);
        for (int i = 0; i < 120 * 8; i++) car.Advance(new(car.State.Speed < 1 ? .4f : 0, 0), Frame);
        Assert.True(car.State.Position.X > 5, $"stuck at {car.State.Position.X:F1}");
        Assert.Equal(.14f, car.State.Height, .01f);
    }

    [Fact]
    public void Curbs_push_the_car_off_its_line()
    {
        Vector2 End(IWorld world)
        {
            var car = At(50, world: world);
            Run(car, 1.5f, _ => new(.3f, .6f));
            return car.State.Position;
        }
        float x = At(50).State.Position.X;
        float off = Vector2.Distance(End(new Nothing()), End(new Curb(x + 5)));
        Assert.True(off > 1, $"only {off:F2} m");
    }

    // ------------------------------------------------------------ the basic group of kei.txt: each value does what its comment says
    /// <summary>What a basic value claims to change, measured at the low end, as shipped and at the high end of its range.</summary>
    static void Raises(string field, float low, float high, float least, Func<CarValues, float> measure)
    {
        float a = measure(With(field, low)), b = measure(Kei), c = measure(With(field, high));
        Assert.True(b - a > least && c - b > least, $"{field}: {a:F2} at {low}, {b:F2} as shipped, {c:F2} at {high}");
    }

    [Fact]
    public void Top_speed_is_the_fastest_speed() => Raises("TopSpeed", 70, 125, 15, h => Run(At(200, h), .1f, _ => new(1, 0)).Speed * 3.6f);

    [Fact]
    public void More_acceleration_is_quicker() => Raises("Acceleration", 5, 12, .3f, h => Run(At(0, h), 4, _ => new(1, 0)).Speed);

    [Fact]
    public void More_braking_stops_shorter() => Raises("Braking", 5, 11, 1, h => -Run(At(60, h), 8, t => new(t < 1.2f ? -1 : 0, 0)).Meters);

    [Fact]
    public void More_grip_turns_tighter_at_speed() => Raises("Grip", .7f, 1.2f, .05f, h => OffTheGas(60, h).Turned);

    [Fact]
    public void More_rear_slide_steps_out_further() => Raises("RearSlide", 0, 1, 3, h => OffTheGas(70, h, 2).Slide);

    [Fact]
    public void More_grip_loss_slides_further() => Raises("GripLoss", 0, .35f, 1.5f, h => OffTheGas(70, h, 2).Slide);

    [Fact]
    public void More_steering_at_speed_breaks_loose_further() => Raises("SteerAtSpeed", 5, 10, 1.5f, h => OffTheGas(70, h, 2).Slide);

    [Fact]
    public void More_curb_kick_throws_the_body_higher() => Raises("CurbKick", 0, 1.5f, .01f, h => OverCurb(40, h).Top);

    [Fact]
    public void Every_basic_value_stays_drivable_across_its_range()
    {
        foreach (var (field, low, high) in new[] { ("TopSpeed", 70f, 125f), ("Acceleration", 5, 12), ("Braking", 5, 11), ("Grip", .7f, 1.2f), ("RearSlide", 0, 1), ("GripLoss", 0, .35f), ("SteerAtSpeed", 5, 10), ("CurbKick", 0, 1.5f) })
            foreach (float value in new[] { low, high })
            {
                var t = OffTheGas(60, With(field, value), 3.5f);
                Assert.True(t.LastSlide < 2 && MathF.Abs(t.Nose) < 2, $"{field} {value}: slide {t.LastSlide:F0} degrees after the keys were released, nose turned {t.Nose:F1} rad");
            }
    }

    [Fact]
    public void New_handling_does_not_move_the_car()
    {
        var car = At(40);
        var before = car.State;
        car.Values = With("Grip", .7f);
        Assert.Equal(before, car.State);
        car.Advance(new(1, 0), Frame);
        Assert.Equal(before.Speed, car.State.Speed, .2f);
    }
}
