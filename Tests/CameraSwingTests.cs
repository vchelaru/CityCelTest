using CityCelTest;
using Xunit;

/// <summary>The arrow keys turn the driving camera. Angles are in degrees to the left.</summary>
public class CameraSwingTests
{
    const float Frame = 1 / 60f;

    /// <summary>Degrees between two views, the short way.</summary>
    static float Between(float a, float b) => MathF.Abs(MathF.IEEERemainder(a - b, 360));

    /// <summary>Holds a direction and returns the angle at the end. No frame may move far from the one before.</summary>
    static float Hold(CameraSwing swing, float right, float ahead, float seconds = .25f, float limit = 40)
    {
        for (int i = 0; i < MathF.Round(seconds / Frame); i++)
        {
            float before = Degrees(swing);
            swing.Turn(right, ahead, Frame);
            Assert.True(Between(before, Degrees(swing)) < limit, $"from {before} to {Degrees(swing)} in one frame");
        }
        return Degrees(swing);
    }

    static float Degrees(CameraSwing swing) => swing.Angle * 180 / MathF.PI;

    [Theory]
    [InlineData(1, 0, -90)]
    [InlineData(-1, 0, 90)]
    [InlineData(0, -1, 180)]
    [InlineData(0, 1, 0)]
    [InlineData(1, 1, -45)]
    [InlineData(1, -1, -135)]
    [InlineData(-1, -1, 135)]
    public void A_held_direction_is_reached_quickly_and_release_returns_to_exactly_ahead(float right, float ahead, float degrees)
    {
        var swing = new CameraSwing();
        Assert.True(Between(Hold(swing, right, ahead), degrees) < 2);
        Assert.True(Between(Hold(swing, 0, 0), 0) < 2);
        Hold(swing, 0, 0, 1);
        Assert.Equal(0, swing.Angle);
    }

    [Fact]
    public void From_behind_to_the_right_goes_the_short_way_and_not_past_ahead()
    {
        var swing = new CameraSwing();
        Hold(swing, 0, -1, 1);
        for (int i = 0; i < 15; i++)
        {
            Hold(swing, 1, 0, Frame);
            Assert.True(Between(Degrees(swing), -135) < 47, $"at {Degrees(swing)}");
        }
        Assert.True(Between(Degrees(swing), -90) < 2);
    }

    [Fact]
    public void Another_key_in_mid_swing_gives_no_jump()
    {
        var swing = new CameraSwing();
        Hold(swing, 1, 0, .05f);
        Hold(swing, -1, 0, .05f);
        Hold(swing, 0, -1, .05f);
        Assert.True(Between(Hold(swing, 1, 0, .4f), -90) < 2);
    }

    [Theory]
    [InlineData(1, 0, -90)]
    [InlineData(-1, 0, 90)]
    [InlineData(0, -1, 180)]
    [InlineData(.5f, .5f, -45)]
    [InlineData(.2f, -.2f, 0)]                // hardly pushed: a stick that rests or springs back
    public void The_right_stick_looks_where_it_points(float right, float up, float degrees)
    {
        var (x, y) = CameraSwing.Toward(0, 0, right, up);
        Assert.True(Between(Hold(new CameraSwing(), x, y), degrees) < 2);
        Assert.Equal((0, -1), CameraSwing.Toward(0, -1, right, up));       // keys win
    }
}
