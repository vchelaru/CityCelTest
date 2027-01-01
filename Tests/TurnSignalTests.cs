using CarPhysics;
using Xunit;

public class TurnSignalTests
{
    const float Frame = 1 / 60f;

    /// <summary>Holds the steering for so many seconds.</summary>
    static void Steer(TurnSignal signal, float steer, float seconds) { for (float t = 0; t < seconds; t += Frame) signal.Step(false, false, steer, Frame); }

    [Fact]
    public void A_tap_turns_it_on_and_the_same_tap_off()
    {
        var signal = new TurnSignal();
        Assert.True(signal.Step(true, false, 0, Frame));
        Assert.Equal(1, signal.Side);
        Steer(signal, 0, 5);
        Assert.Equal(1, signal.Side);                           // it stays on by itself
        Assert.True(signal.Step(true, false, 0, Frame));
        Assert.Equal((0, "tap"), (signal.Side, signal.By));
    }

    [Fact]
    public void A_tap_for_the_other_side_blinks_there()
    {
        var signal = new TurnSignal();
        signal.Step(true, false, 0, Frame);
        signal.Step(false, true, 0, Frame);
        Assert.Equal(-1, signal.Side);
        signal.Step(true, false, 0, Frame);
        Assert.Equal(1, signal.Side);
    }

    [Fact]
    public void Steering_to_the_other_side_turns_it_off_and_a_short_correction_doesnt()
    {
        var signal = new TurnSignal();
        signal.Step(true, false, 0, Frame);
        Steer(signal, 1, 3);                                    // into the turn that it announces
        Steer(signal, -1, .15f);                                // a key for a moment
        Steer(signal, 0, .5f);
        Steer(signal, -1, .15f);
        Steer(signal, -.15f, 5);                                // a stick that leans a little
        Assert.Equal(1, signal.Side);
        Steer(signal, -1, .5f);
        Assert.Equal((0, "steering"), (signal.Side, signal.By));

        signal.Step(false, true, 0, Frame);
        Steer(signal, -1, 3);
        Assert.Equal(-1, signal.Side);
        Steer(signal, .5f, 1);                                  // half of the way takes twice as long
        Assert.Equal(0, signal.Side);
    }

    /// <summary>The rule counts time and not frames: a screen of 30 Hz and one of 240 Hz turn it off after the same hold, to a frame.</summary>
    [Theory]
    [InlineData(1f, .35f)]
    [InlineData(.5f, .7f)]
    public void The_hold_that_turns_it_off_is_as_long_at_every_frame_rate(float steer, float hold)
    {
        foreach (int rate in new[] { 30, 60, 120, 240, 1000 })
        {
            var signal = new TurnSignal();
            signal.Step(true, false, 0, 1f / rate);
            float held = 0;
            while (signal.Side != 0 && held < 5) { signal.Step(false, false, -steer, 1f / rate); held += 1f / rate; }
            Assert.InRange(held, hold - .001f, hold + 1f / rate + .001f);
        }
    }

    /// <summary>Drives for so many seconds while the car turns by so many degrees to the left, at this many frames a second.</summary>
    static void Drive(TurnSignal signal, ref float heading, float steer, float degrees, float seconds, int rate = 60)
    {
        int frames = (int)MathF.Round(seconds * rate);
        for (int i = 0; i < frames; i++)
        {
            heading += degrees * MathF.PI / 180 / frames;
            signal.Step(false, false, steer, 1f / rate, heading);
        }
    }

    [Theory]
    [InlineData(1)]
    [InlineData(-1)]
    public void After_the_turn_that_it_announced_it_goes_off_once_the_car_drives_straight_again(int side)
    {
        foreach (int rate in new[] { 30, 60, 120, 240, 1000 })
        {
            var signal = new TurnSignal();
            float heading = 3;                                  // across the seam of the angles
            signal.Step(side > 0, side < 0, 0, 1f / rate, heading);
            Drive(signal, ref heading, 0, 0, 2, rate);          // up to the crossing
            Drive(signal, ref heading, side, 90 * side, 2, rate);
            Assert.Equal(side, signal.Side);                    // still in the turn
            float straight = 0;
            while (signal.Side != 0 && straight < 5) { Drive(signal, ref heading, 0, 0, 1f / rate, rate); straight += 1f / rate; }
            Assert.Equal((0, "turn"), (signal.Side, signal.By));
            Assert.InRange(straight, TurnSignal.Straight - .001f, TurnSignal.Straight + 1f / rate + .001f);
        }
    }

    [Fact]
    public void A_lane_change_keeps_it_on()
    {
        var signal = new TurnSignal();
        float heading = 0;
        signal.Step(true, false, 0, Frame, heading);
        Drive(signal, ref heading, .5f, 12, .6f);               // over into the lane
        Drive(signal, ref heading, 0, 0, 1);
        Drive(signal, ref heading, -.5f, -12, .6f);             // and along it again: too short to turn it off by steering
        Drive(signal, ref heading, 0, 0, 5);
        Assert.Equal(1, signal.Side);
    }

    [Fact]
    public void The_steering_in_the_middle_before_the_car_has_turned_keeps_it_on()
    {
        var signal = new TurnSignal();
        float heading = 0;
        signal.Step(false, true, 0, Frame, heading);
        Drive(signal, ref heading, -1, -30, 1);                 // the first part of a bend
        Drive(signal, ref heading, 0, 0, 2);
        Assert.Equal(-1, signal.Side);
        Drive(signal, ref heading, -1, -40, 1);
        Drive(signal, ref heading, 0, 0, TurnSignal.Straight / 2);       // through the middle for a moment, on the way into the next part
        Drive(signal, ref heading, -1, -20, 1);
        Assert.Equal(-1, signal.Side);
        Drive(signal, ref heading, 0, 0, 1);
        Assert.Equal((0, "turn"), (signal.Side, signal.By));
    }

    [Fact]
    public void It_blinks_about_one_and_a_half_times_a_second_and_begins_lit()
    {
        var signal = new TurnSignal();
        Assert.False(signal.Lit);
        signal.Step(false, true, 0, Frame);
        Assert.True(signal.Lit);
        int flashes = 0;
        for (int i = 0; i < 600; i++)
        {
            bool was = signal.Lit;
            signal.Step(false, false, 0, Frame);
            if (signal.Lit && !was) flashes++;
        }
        Assert.InRange(flashes, 15, 17);                        // in 10 seconds
    }
}
