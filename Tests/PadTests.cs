using System.Numerics;
using CarPhysics;
using Xunit;

public class PadTests
{
    static readonly CarValues Kei = CarValues.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "cars", "kei.txt")));
    static readonly Handling World = Handling.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "handling.txt")));

    sealed class Flat : IWorld
    {
        public Vector2 PushOut(Vector2 c, float r) => Vector2.Zero;
        public (float, Surface) GroundAt(Vector2 p) => (0, Surface.Road);
    }

    [Fact]
    public void Full_travel_gives_full_input_and_the_dead_zone_none()
    {
        float still = World.DeadZone * .9f;
        Assert.Equal(new DriverInput(0, 0), DriverInput.FromPad(still, still, -still, World));
        Assert.Equal(new DriverInput(1, -1, true), DriverInput.FromPad(1, 0, 1, World));       // stick to the right steers right
        Assert.Equal(new DriverInput(-1, 1, true), DriverInput.FromPad(0, 1, -1, World));
    }

    [Fact]
    public void In_between_it_grows_without_jumps_and_small_moves_are_gentle()
    {
        DriverInput last = default;
        for (float x = 0; x <= 1; x += .01f)
        {
            var now = DriverInput.FromPad(x, 0, -x, World);
            Assert.InRange(now.Throttle - last.Throttle, 0, .02f);
            Assert.InRange(now.Steer - last.Steer, 0, .03f);
            last = now;
        }
        var half = DriverInput.FromPad(.5f, 0, -.5f, World);
        Assert.InRange(half.Throttle, .4f, .5f);
        Assert.InRange(half.Steer, .15f, .35f);
    }

    [Fact]
    public void Keys_win_over_the_pad_and_either_works_alone()
    {
        DriverInput pad = new(.4f, .3f, true), keys = new(-1, -1);
        Assert.Equal(keys, keys.Or(pad));
        Assert.Equal(pad, default(DriverInput).Or(pad));
        Assert.Equal(keys, keys.Or(default));
        Assert.Equal(new DriverInput(-1, .3f, true), new DriverInput(-1, 0).Or(pad));
    }

    [Fact]
    public void The_wheels_follow_a_stick_sooner_than_a_key()
    {
        float After(bool direct)
        {
            var car = new Car(Kei, new Flat(), World);
            car.Place(Vector2.Zero, 0);
            for (int i = 0; i < 6; i++) car.Advance(new(0, 1, direct), 1 / 60.0);
            return car.State.SteerAngle;
        }
        Assert.True(After(true) > After(false) * 1.8f);
    }
}
