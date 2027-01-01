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
