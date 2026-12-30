using CityCelTest;
using Xunit;

public class FlyCameraTests
{
    const float Frame = 1 / 60f;

    /// <summary>Holds an arrow key, lets go, and returns how many seconds of turning at full speed that made.</summary>
    static float Turn(float held, int frames)
    {
        var turn = new FlyTurn();
        float sum = 0, last = 0;
        for (int i = 0; i < frames + 12; i++)
        {
            float now = turn.Step(i < frames ? held : 0, Frame);
            Assert.InRange(MathF.Abs(now - last), 0, .2f);
            sum += (last = now) * Frame;
        }
        Assert.Equal(0, last);
        return sum;
    }

    [Fact]
    public void A_tap_of_an_arrow_key_turns_a_little_and_holding_it_turns_at_full_speed()
    {
        Assert.InRange(Turn(1, 4), .001f, .015f);                  // under two degrees
        Assert.InRange(Turn(-1, 60), -1, -.8f);
    }

    static float Speed(float above, bool fast = false) => new FlySpeed().At(300 + above, 300, fast, Frame);

    [Fact]
    public void Its_speed_grows_with_the_height_above_the_ground()
    {
        Assert.InRange(Speed(2), 9, 9.1f);
        Assert.InRange(Speed(2, true), 40, 40.5f);
        Assert.InRange(24600 / Speed(680), 60, 150);               // seconds across the land at the height of the clouds
        Assert.InRange(24600 / Speed(680, true), 15, 40);
        for (float h = 0; h < 2500; h++) Assert.InRange(Speed(h + 1) - Speed(h), 0, .31f);
        Assert.Equal(9, new FlySpeed().At(500, null, false, Frame));       // without land
    }

    [Fact]
    public void Its_speed_changes_smoothly_over_the_edge_of_a_cliff()
    {
        var speed = new FlySpeed();
        float last = speed.At(402, 400, false, Frame);
        for (int i = 0; i < 600; i++)
        {
            float now = speed.At(402, i < 300 ? 0 : 400, false, Frame);        // over the edge, and back
            Assert.InRange(MathF.Abs(now - last), 0, 4);
            if (i == 299) Assert.InRange(now, 119, 121.5f);
            last = now;
        }
        Assert.InRange(last, 9, 9.2f);
    }
}
