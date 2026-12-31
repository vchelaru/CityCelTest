using System.Numerics;
using CarPhysics;
using CityCelTest;
using Xunit;
using Xunit.Abstractions;

/// <summary>What a hit does to the bodies of the cars on their springs.</summary>
public sealed class WreckTests(ITestOutputHelper output)
{
    static readonly Handling Rules = Handling.Parse(Recording.Read("handling.txt"));
    static CarValues Read(string name) => CarValues.Parse(Recording.Read("cars", name + ".txt"));
    public static TheoryData<string> Names => new("kei", "sports", "offroad", "van", "storm", "super", "oldhatch");
    const float Degrees = MathF.PI / 180;

    /// <summary>Level, with a wall across the way at some x, or none.</summary>
    sealed class Level(float wall = float.MaxValue) : IWorld
    {
        public Vector2 PushOut(Vector2 c, float r) => c.X + r > wall ? new(wall - c.X - r, 0) : default;
        public (float, Surface) GroundAt(Vector2 point) => (0, Surface.Road);
    }

    /// <summary>A car on its way with this speed.</summary>
    static Car Coming(string name, float kmh, float heading = 0)
    {
        var car = new Car(Read(name), new Level(), Rules);
        car.Place(default, heading);
        while (car.Latest.Speed * 3.6f < kmh) car.Advance(new(1, 0), Car.Step);
        return car;
    }

    /// <summary>Its largest and smallest pitch and roll from the ground after the hit, in degrees, and when it last leaned by more than 1.5 of them.</summary>
    static (float Dive, float Rise, float Right, float Left, float Calm) Hit(Car car, float seconds = 3)
    {
        float dive = 0, rise = 0, right = 0, left = 0, calm = 0, hit = -1;
        for (int i = 0; i < 240 && hit < 0 || i < hit + seconds / Car.Step; i++)
        {
            var was = car.Motion.Velocity;
            car.Advance(default, Car.Step);
            if (hit < 0 && (car.Motion.Velocity - was).Length() > 1) hit = i;
            if (hit < 0) continue;
            float pitch = (car.Latest.Pitch - car.Latest.Stands.X) / Degrees, roll = (car.Latest.Roll - car.Latest.Stands.Y) / Degrees;
            (dive, rise, right, left) = (Math.Max(dive, pitch), Math.Min(rise, pitch), Math.Max(right, roll), Math.Min(left, roll));
            if (MathF.Abs(pitch) + MathF.Abs(roll) > 1.5f) calm = (i - hit) * (float)Car.Step;
        }
        Assert.True(hit >= 0, "it hits nothing");
        return (dive, rise, right, left, calm);
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void At_a_wall_the_nose_dives_and_from_the_side_it_leans_toward_the_hit_and_then_it_settles(string name)
    {
        foreach (float kmh in new[] { 20f, 40, 60 })
        {
            var car = Coming(name, kmh);
            car.World = new Level(car.Latest.InWorld.X + 3);
            var ahead = Hit(car);
            // the wall is on its right
            car = Coming(name, kmh, 60 * Degrees);
            car.World = new Level(car.Latest.InWorld.X + car.Values.Length / 4 + car.Values.Width / 2);
            var side = Hit(car, .1f);
            output.WriteLine($"{name} {kmh} km/h: wall ahead {ahead}, to the right {side}");
            Assert.True(ahead.Dive > kmh / 20 && ahead.Dive > -ahead.Rise, $"{ahead}");
            Assert.InRange(ahead.Calm, 0, 1.5f);
            // before its tires, which slide sideways then, lean it too
            Assert.True(side.Right > kmh / 60 && side.Right > -side.Left, $"{side}");
        }
    }

    // a push that goes on works on the body in every step
    [Theory]
    [InlineData("wall")]
    [InlineData("car")]
    public void Pushing_on_against_something_does_not_shake_the_body(string what)
    {
        var things = new Movables(what == "car" ? [new("car", new(3.2f, 0), 0, MathF.PI / 2)] : [], Things.Kinds);
        var car = new Car(Read("kei"), new Level(what == "wall" ? 2 : float.MaxValue), Rules) { Things = things };
        car.Place(default, 0);
        float most = 0;
        for (int i = 0; i < 480; i++)
        {
            car.Advance(new(.25f, 0), Car.Step);
            if (i > 240) most = Math.Max(most, Math.Max(MathF.Abs(car.Motion.Pitching), MathF.Abs(car.Motion.Rolling)));
        }
        output.WriteLine($"{most / Degrees:0.00} degrees per second");
        Assert.InRange(most / Degrees, 0, 1.5f);
    }

    /// <summary>A kei car drives into this one, which stands across its way or with its nose toward it.</summary>
    static (Movables Things, Car Car) At(string kind, float kmh, bool side)
    {
        var car = Coming("kei", kmh);
        var things = new Movables([new(kind, new(car.Latest.InWorld.X + 5, 0), 0, side ? MathF.PI / 2 : MathF.PI)], Things.Kinds);
        car.Things = things;
        return (things, car);
    }

    [Theory]
    [InlineData("car")]
    [InlineData("taxi")]
    [InlineData("truck")]
    [InlineData("carbody")]
    public void A_car_that_is_hit_leans_over_its_wheels_and_then_stands_still(string kind)
    {
        foreach (float kmh in new[] { 20f, 40, 60 })
            foreach (bool side in new[] { false, true })
            {
                var (things, car) = At(kind, kmh, side);
                float first = 0, most = 0, calm = 0, late = 0;
                int hit = -1;
                for (int i = 0; i < 1200; i++)
                {
                    // the driver brakes, and doesn't push it any more
                    car.Advance(new(hit < 0 ? 0 : -1, 0), Car.Step);
                    if (hit < 0 && things.IsAwake(0)) hit = i;
                    if (hit < 0) continue;
                    var lean = things.Lean(0);
                    float on = side ? -lean.Y : lean.X;
                    if (first == 0 && MathF.Abs(on) > 1 * Degrees) first = on;
                    most = Math.Max(most, lean.Length() / Degrees);
                    if (things.Motion(0).Velocity.Length() > .5f) calm = i;
                    else if (lean.Length() > 1.5f * Degrees) late = (i - calm) * (float)Car.Step;
                }
                output.WriteLine($"{kind} {kmh} km/h {(side ? "from the side" : "head-on")}: first {first / Degrees:0.0}, most {most:0.0} degrees, calm {late:0.00} s after it stands");
                // its nose points at the driven car: pushed back at its frame, it dives. Across, it leans toward the hit, which is on its left
                Assert.True(first > 0, $"{kind} {kmh} {side}: {first}");
                Assert.InRange(most, kmh / 20, 15);
                Assert.InRange(late, 0, 1.5f);
                Assert.False(things.IsAwake(0));
                var (at, turn) = things.Leaning(0, default);
                Assert.InRange(things.Lean(0).Length() / Degrees, 0, .5f);
                for (int i = 0; i < 120; i++) car.Advance(new(-1, 0), Car.Step);
                Assert.Equal((at, turn), things.Leaning(0, default));
            }
    }

    [Fact]
    public void The_wheels_of_a_car_that_leans_stay_on_the_road()
    {
        var (things, car) = At("car", 40, true);
        float body = 0, wheels = 0;
        for (int i = 0; i < 240; i++)
        {
            car.Advance(default, Car.Step);
            Vector3 Up((Vector3, Quaternion Turn) of) => Vector3.Transform(Vector3.UnitZ, of.Turn);
            body = Math.Max(body, MathF.Acos(Math.Min(1, Up(things.Leaning(0, default)).Z)) / Degrees);
            wheels = Math.Max(wheels, MathF.Acos(Math.Min(1, Up(things.Place(0, default)).Z)) / Degrees);
        }
        output.WriteLine($"body {body:0.0}, wheels {wheels:0.0} degrees");
        Assert.True(body > 4 && wheels < body / 2, $"{body} {wheels}");
    }

    [Fact]
    public void A_truck_swings_slower_and_a_reset_ends_it()
    {
        float Quarter(string kind)
        {
            var (things, car) = At(kind, 40, false);
            int hit = 0, top = 0;
            float most = 0;
            for (int i = 0; i < 240; i++)
            {
                car.Advance(default, Car.Step);
                if (hit == 0 && things.IsAwake(0)) hit = i;
                if (things.Lean(0).X > most) (most, top) = (things.Lean(0).X, i);
            }
            things.Reset();
            Assert.Equal(default, things.Lean(0));
            return (top - hit) * (float)Car.Step;
        }
        var (light, truck) = (Quarter("car"), Quarter("truck"));
        output.WriteLine($"car {light:0.000} s, truck {truck:0.000} s to the farthest");
        Assert.True(truck > light, $"{light} {truck}");
    }
}
