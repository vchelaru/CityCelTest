using CityCelTest;
using Xunit;

/// <summary>The propeller of the plane: blades while it stands, a see-through disc at speed, and evenly from one to the other. Mark 147.</summary>
public class PropLookTests
{
    [Fact]
    public void Blades_give_way_to_the_disc_with_the_throttle()
    {
        Assert.Equal(0, PropLook.Turns(0));
        Assert.Equal((1, 0), (PropLook.Blades(PropLook.Turns(0)), PropLook.Disc(PropLook.Turns(0))));
        Assert.Equal(0, PropLook.Blades(PropLook.Turns(1)));
        Assert.InRange(PropLook.Disc(PropLook.Turns(1)), .2f, .5f);            // one still sees the land through it
        // at idle the blades are what one sees
        Assert.InRange(PropLook.Blades(PropLook.Turns(.1f)), .7f, 1);
        for (int i = 1; i <= 1000; i++)
        {
            float before = PropLook.Turns((i - 1) / 1000f), now = PropLook.Turns(i / 1000f);
            Assert.True(PropLook.Blades(now) <= PropLook.Blades(before) && PropLook.Disc(now) >= PropLook.Disc(before), $"backward at throttle {i / 1000f}");
            // no pop: a thousandth of the throttle changes neither by more than a hundredth
            Assert.InRange(PropLook.Blades(before) - PropLook.Blades(now), 0, .01f);
            Assert.InRange(PropLook.Disc(now) - PropLook.Disc(before), 0, .01f);
        }
    }

    [Fact]
    public void Keeping_the_turn_small_moves_neither_blades_nor_streaks()
    {
        float whole = MathF.Tau * PropLook.StreaksSlower, turned = whole + 1.25f;
        Assert.Equal(1.25f, PropLook.Kept(turned), 3);
        // the streaks are the same after half a turn of theirs
        Assert.Equal(0, MathF.IEEERemainder((turned - PropLook.Kept(turned)) / PropLook.StreaksSlower, MathF.PI), 3);
    }
}
