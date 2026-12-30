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
}
