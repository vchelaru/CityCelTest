using System.Numerics;
using CarPhysics;
using Xunit;

/// <summary>Space: the hand brake, with which every car drifts and none spins.</summary>
public class HandBrakeTests
{
    const float Frame = 1 / 120f;
    static readonly Handling World = Handling.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "handling.txt")));

    public static TheoryData<string> Cars => new(Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "cars"), "*.txt").Select(f => Path.GetFileNameWithoutExtension(f)!).Order());

    sealed class Flat : IWorld
    {
        public Vector2 PushOut(Vector2 c, float r) => Vector2.Zero;
        public (float, Surface) GroundAt(Vector2 p) => (0, Surface.Road);
    }

    /// <summary>A road that climbs along x.</summary>
    sealed class Hill(float slope) : IWorld
    {
        public Vector2 PushOut(Vector2 c, float r) => Vector2.Zero;
        public (float, Surface) GroundAt(Vector2 p) => (p.X * slope, Surface.Road);
        public GroundPoint GroundAt(Vector2 p, float below) => new(p.X * slope, Surface.Road, new(slope, 0));
    }

    static Car At(string name, float kmh)
    {
        var car = new Car(CarValues.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "cars", name + ".txt"))), new Flat(), World);
        car.Place(Vector2.Zero, 0);
        for (int i = 0; i < 60 * 120 && car.State.Speed * 3.6f < kmh; i++) car.Advance(new(1, 0), Frame);
        return car;
    }

    /// <summary>The largest and the last angle between the nose and the way the car goes, degrees, and its last speed, m/s.</summary>
    static (float Most, float Last, float Speed) Slide(Car car, float seconds, DriverInput input)
    {
        float most = 0, last = 0, speed = 0;
        for (int i = 0; i < seconds * 120; i++)
        {
            var from = car.State.InWorld;
            car.Advance(input, Frame);
            var way = car.State.InWorld - from;
            speed = way.Length() / Frame;
            last = speed < 1 ? 0 : MathF.Abs(MathF.IEEERemainder(car.State.Heading - MathF.Atan2(way.Y, way.X), MathF.Tau)) * 180 / MathF.PI;
            most = Math.Max(most, last);
        }
        return (most, last, speed);
    }

    [Theory]
    [MemberData(nameof(Cars))]
    public void Every_car_drifts_as_long_as_it_is_held_and_drives_on_straight_after_it(string name)
    {
        foreach (float kmh in new[] { 50, 70, 95 })
            foreach (float side in new[] { 1, -1 })
            {
                var car = At(name, kmh);
                var held = Slide(car, 2, new(1, side, Hand: true));
                Assert.True(held.Most is > 20 and < 50, $"{name} at {kmh} km/h: {held.Most:F0} degrees");
                Assert.True(held.Speed * 3.6f > kmh * .5f, $"{name} at {kmh} km/h: only {held.Speed * 3.6f:F0} km/h left");
                var after = Slide(car, 2, new(1, 0));
                Assert.True(after.Last < 3, $"{name} at {kmh} km/h: still {after.Last:F0} degrees");
            }
    }

    [Theory]
    [MemberData(nameof(Cars))]
    public void No_car_spins_without_gas_either(string name) =>
        Assert.InRange(Slide(At(name, 95), 2.5f, new(0, 1, Hand: true)).Most, 20, 60);

    [Fact]
    public void It_steps_out_much_further_than_steering_alone()
    {
        float steered = Slide(At("kei", 50), 1, new(1, 1)).Most, held = Slide(At("kei", 50), 1, new(1, 1, Hand: true)).Most;
        Assert.True(held > steered + 10, $"{held:F0} degrees, {steered:F0} without");
    }

    [Fact]
    public void Straight_on_it_brakes_less_than_the_pedal_and_keeps_its_line()
    {
        float Left(DriverInput input, out float aside)
        {
            var car = At("kei", 60);
            Slide(car, 1, input);
            aside = MathF.Abs(car.State.InWorld.Y);
            return car.State.Speed;
        }
        float rolls = Left(default, out _), hand = Left(new(0, 0, Hand: true), out float off), pedal = Left(new(-1, 0), out _);
        Assert.True(hand < rolls - 1 && hand > pedal + 1, $"{rolls:F1} m/s rolling, {hand:F1} with the hand brake, {pedal:F1} with the pedal");
        Assert.InRange(off, 0, .05f);
    }

    [Fact]
    public void It_holds_a_standing_car_on_a_hill()
    {
        var car = new Car(CarValues.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "cars", "kei.txt"))), new Hill(.1f), World);
        car.Place(Vector2.Zero, 0);
        Slide(car, 1, new(0, 0, Hand: true));
        var at = car.State.InWorld;
        Slide(car, 3, new(0, 0, Hand: true));
        Assert.True(Vector2.Distance(at, car.State.InWorld) < .05f, $"rolled {Vector2.Distance(at, car.State.InWorld):F2} m");
    }

    [Fact]
    public void Either_the_key_or_the_button_pulls_it()
    {
        DriverInput hand = new(0, 0, Hand: true), gas = new(1, 0);
        Assert.Equal(new DriverInput(1, 0, Hand: true), gas.Or(hand));
        Assert.Equal(new DriverInput(1, 0, Hand: true), new DriverInput(0, 0, Hand: true).Or(gas));
    }
}
