using System.Numerics;
using CarPhysics;
using CityCelTest;
using Xunit;

/// <summary>When the driving camera looks back by itself, and how it turns there. Speeds in m/s, angles in degrees to the left.</summary>
public class RearLookTests
{
    const float Fastest = 20 / 3.6f;

    sealed class Drive(float rate = 60)
    {
        public readonly RearLook Rear = new();
        public readonly CameraSwing Swing = new();
        public float Angle => Swing.Angle * 180 / MathF.PI;

        /// <summary>The car moves so for some seconds. Returns the largest angle from ahead.</summary>
        public float Go(int gear, float speed, float seconds, float sideways = 0, float right = 0, float ahead = 0)
        {
            float most = 0;
            for (int i = 0; i < MathF.Round(seconds * rate); i++)
            {
                Rear.Step(gear, speed, sideways, Fastest, gear < 0, 1 / rate);
                Swing.Turn(right, ahead, 1 / rate, Rear.On);
                most = Math.Max(most, MathF.Abs(Angle));
            }
            return most;
        }
    }

    [Theory]
    [InlineData(20)]
    [InlineData(60)]
    [InlineData(240)]
    public void Rolling_backward_for_a_quarter_of_a_second_turns_the_view_back_at_any_frame_rate_and_driving_ahead_turns_it_again(float rate)
    {
        var car = new Drive(rate);
        Assert.Equal(0, car.Go(-1, -2, .2f));
        car.Go(-1, -2, .2f);
        Assert.InRange(car.Angle, 20, 90);                       // it began .15 s ago, or up to a frame more
        car.Go(-1, -2, .6f);
        Assert.InRange(car.Angle, 170, 180);
        car.Go(-1, 0, 5);                                        // it stands
        Assert.Equal(180, car.Angle, .01f);
        car.Go(1, 2, .2f);
        Assert.Equal(180, car.Angle, .01f);
        car.Go(1, 2, 2);
        Assert.Equal(0, car.Angle);
    }

    [Fact]
    public void Braking_to_a_stop_and_standing_in_reverse_gear_turn_nothing()
    {
        var car = new Drive();
        float most = 0;
        for (float v = 15; v > 0; v -= .15f) most = Math.Max(most, car.Go(3, v, 1 / 60f));
        Assert.Equal(0, Math.Max(most, car.Go(-1, 0, 3)));
    }

    sealed class Level : IWorld
    {
        public Vector2 PushOut(Vector2 c, float r) => default;
        public (float, Surface) GroundAt(Vector2 p) => (0, Surface.Road);
    }

    /// <summary>The real car brakes to a stop, and the brake stays down a little longer, so it begins to roll back in reverse gear. then: the throttle after that.</summary>
    [Theory]
    [InlineData("kei", 0)]
    [InlineData("kei", 1)]
    [InlineData("super", 0)]              // the quickest in reverse
    [InlineData("super", 1)]
    public void A_brake_let_go_a_moment_after_the_stop_turns_nothing(string name, float then)
    {
        var values = CarValues.Parse(Recording.Read("cars", name + ".txt"));
        var car = new Car(values, new Level(), Handling.Parse(Recording.Read("handling.txt")));
        car.Place(Vector2.Zero, 0);
        var rear = new RearLook();
        float back = 0;
        void Go(float throttle, float seconds)
        {
            for (int i = 0; i < seconds * 60; i++)
            {
                car.Advance(new(throttle, 0), 1 / 60f);
                rear.Step(car.State.Gear, car.State.Speed, 0, values.ReverseSpeed / 3.6f, throttle < 0, 1 / 60f);
                back = Math.Min(back, car.State.Speed);
                Assert.False(rear.On);
            }
        }
        Go(1, 1.5f);
        for (int i = 0; i < 600 && car.State.Speed > .02f; i++) Go(-1, 1 / 60f);
        Go(-1, .2f);
        Go(then, 2);
        Assert.True(back < -.3f, "it never rolled back");
    }

    [Fact]
    public void A_three_point_turn_with_short_rolls_keeps_the_view()
    {
        var car = new Drive();
        for (int i = 0; i < 4; i++) Assert.Equal(0, Math.Max(car.Go(-1, -1.5f, .2f), car.Go(1, 1.5f, .2f)));
        car.Go(-1, -1.5f, 2);
        for (int i = 0; i < 4; i++)
        {
            car.Go(1, 1.5f, .2f);
            car.Go(-1, -1.5f, .2f);
            Assert.Equal(180, car.Angle, .01f);
        }
    }

    [Theory]
    [InlineData(1, -1, 0)]            // rolls back on a hill that it drives up
    [InlineData(2, -6, 0)]            // pushed back by a hit
    [InlineData(-1, -3, 5)]           // spins, with the brake held, which is reverse as soon as it moves backward
    [InlineData(-1, -12, 1)]          // slides backward after the spin, faster than any car reverses
    public void A_hill_a_hit_and_a_spin_turn_nothing(int gear, float speed, float sideways) =>
        Assert.Equal(0, new Drive().Go(gear, speed, 3, sideways));

    [Theory]
    [InlineData(1, 0, -90)]
    [InlineData(0, 1, 0)]
    public void A_held_direction_wins_and_letting_go_looks_back_again_quickly(float right, float ahead, float degrees)
    {
        var car = new Drive();
        car.Go(-1, -2, .7f, right: right, ahead: ahead);
        Assert.Equal(degrees, car.Angle, 1f);
        car.Go(-1, -2, .25f);
        Assert.InRange(MathF.Abs(MathF.IEEERemainder(car.Angle - 180, 360)), 0, 3);
        car.Go(-1, -2, .25f, right: right, ahead: ahead);                          // in the middle of a drive back too
        Assert.InRange(MathF.Abs(MathF.IEEERemainder(car.Angle - degrees, 360)), 0, 3);
    }

    [Fact]
    public void A_car_that_is_put_somewhere_looks_ahead_at_once()
    {
        var car = new Drive();
        car.Go(-1, -2, 2);
        car.Rear.Away();
        car.Swing.Ahead();
        Assert.Equal(0, car.Go(-1, 0, 1));
    }
}
