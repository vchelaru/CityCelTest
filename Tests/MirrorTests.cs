using System.Numerics;
using CarPhysics;
using CityCelTest;
using Xunit;

/// <summary>When the rear-view mirror comes and goes. Speeds in m/s along the nose.</summary>
public class MirrorTests
{
    static float After(MirrorSlide mirror, int gear, float speed, float seconds, float rate = 60)
    {
        for (int i = 0; i < MathF.Round(seconds * rate); i++) mirror.Step(gear, speed, gear < 0, 1 / rate);
        return mirror.Share;
    }

    [Theory]
    [InlineData(20)]
    [InlineData(60)]
    [InlineData(240)]
    public void It_comes_once_the_car_backs_up_and_leaves_half_a_second_after_that_at_any_frame_rate(float rate)
    {
        var mirror = new MirrorSlide();
        Assert.Equal(0, After(mirror, 1, 10, 1, rate));
        Assert.Equal(0, After(mirror, -1, -2, .1f, rate));
        Assert.InRange(After(mirror, -1, -2, .2f, rate), .1f, .95f);      // it began .12 s ago, or up to a frame less
        Assert.Equal(1, After(mirror, -1, -2, .3f, rate));
        Assert.Equal(1, After(mirror, 1, 2, .4f, rate));
        Assert.Equal(0, After(mirror, 1, 2, .4f, rate));
    }

    [Fact]
    public void Reverse_gear_alone_brings_nothing_while_the_car_stands_or_still_rolls_forward()
    {
        var mirror = new MirrorSlide();
        Assert.Equal(0, After(mirror, -1, 9, 3));                // the brake was let go at speed, as in the recording of 2 January 2027
        Assert.Equal(0, After(mirror, -1, 0, 3));
        Assert.Equal(0, After(mirror, 1, -2, 3));                // rolls back on a hill that it drives up
    }

    [Fact]
    public void It_stays_through_the_stop_between_back_and_forth_and_while_the_car_coasts_backward()
    {
        var mirror = new MirrorSlide();
        After(mirror, -1, -2, .6f);
        for (int i = 0; i < 4; i++)
        {
            Assert.Equal(1, After(mirror, 1, 1, .4f));
            Assert.Equal(1, After(mirror, -1, -2, .3f));
        }
        for (int i = 0; i < 120; i++) mirror.Step(-1, -2, false, 1 / 60f);
        Assert.Equal(1, mirror.Share);
        mirror.Away();
        Assert.Equal(0, mirror.Share);
        Assert.Equal(0, After(mirror, -1, -2, .1f));             // and it waits anew
    }

    sealed class Level : IWorld
    {
        public Vector2 PushOut(Vector2 c, float r) => default;
        public (float, Surface) GroundAt(Vector2 p) => (0, Surface.Road);
    }

    sealed class Driven(string name)
    {
        public readonly Car Car = new(CarValues.Parse(Recording.Read("cars", name + ".txt")), new Level(), Handling.Parse(Recording.Read("handling.txt")));
        public readonly MirrorSlide Mirror = new();
        public float Most, Back;
        public bool Reverse;

        /// <summary>Returns the seconds until the mirror began to come, or more than there were.</summary>
        public float Go(float throttle, float seconds)
        {
            float first = float.MaxValue;
            for (int i = 0; i < MathF.Round(seconds * 60); i++)
            {
                Car.Advance(new(throttle, 0), 1 / 60f);
                Mirror.Step(Car.State.Gear, Car.State.Speed, throttle < 0, 1 / 60f);
                (Most, Back, Reverse) = (Math.Max(Most, Mirror.Share), Math.Min(Back, Car.State.Speed), Reverse || Car.State.Gear < 0);
                if (Mirror.Share > 0) first = Math.Min(first, (i + 1) / 60f);
            }
            return first;
        }

        public void Stop() { for (int i = 0; i < 600 && Car.State.Speed > .02f; i++) Go(-1, 1 / 60f); }
    }

    /// <summary>The real car. then: the throttle after the brake.</summary>
    [Theory]
    [InlineData("kei", 0)]
    [InlineData("kei", 1)]
    [InlineData("super", 0)]              // the quickest in reverse
    [InlineData("super", 1)]
    public void Braking_to_a_stop_with_the_brake_let_go_a_moment_late_brings_no_mirror(string name, float then)
    {
        var car = new Driven(name);
        car.Car.Place(Vector2.Zero, 0);
        car.Go(1, 1.5f);
        car.Stop();
        car.Go(-1, .15f);
        car.Go(then, 2);
        Assert.True(car.Reverse && car.Back < -.3f, "it never rolled back in reverse gear");
        Assert.Equal(0, car.Most);
    }

    [Fact]
    public void A_brake_let_go_slowly_at_speed_is_reverse_gear_for_as_long_as_the_car_rolls_on_and_brings_no_mirror()
    {
        var car = new Driven("kei");
        car.Car.Place(Vector2.Zero, 0);
        car.Go(1, 4);
        car.Go(-1, .3f);
        car.Go(-.003f, .05f);                                    // the trigger on its way up
        Assert.True(car.Car.State.Gear < 0 && car.Car.State.Speed > 5, $"gear {car.Car.State.Gear} at {car.Car.State.Speed} m/s");
        car.Go(0, 3);
        Assert.True(car.Car.State.Gear < 0);
        Assert.Equal(0, car.Most);
    }

    [Theory]
    [InlineData("kei")]
    [InlineData("super")]
    public void Backing_up_brings_it_within_a_quarter_second_of_the_start_and_stopping_takes_it_away(string name)
    {
        var car = new Driven(name);
        car.Car.Place(Vector2.Zero, 0);
        car.Go(0, .5f);
        Assert.InRange(car.Go(-1, 1), .15f, .3f);
        car.Go(-1, 1);
        Assert.Equal(1, car.Mirror.Share);
        car.Go(1, .1f);                                          // the brake, while it rolls backward
        for (int i = 0; i < 600 && car.Car.State.Speed < -.02f; i++) car.Go(1, 1 / 60f);
        car.Go(0, .8f);
        Assert.Equal(0, car.Mirror.Share);
    }
}
