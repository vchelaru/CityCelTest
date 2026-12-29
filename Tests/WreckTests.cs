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
    public static TheoryData<string> Names => new("kei", "sports", "offroad", "van");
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
}
