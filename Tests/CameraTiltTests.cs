using CityCelTest;
using Xunit;

/// <summary>While the arrow keys or the right stick turn the driving camera, Home and End or the left stick's way up and down tilt it. Angles are in degrees up.</summary>
public class CameraTiltTests
{
    const float Frame = 1 / 60f;
    static readonly float Up = CameraTilt.Up * 180 / MathF.PI, Down = CameraTilt.Down * 180 / MathF.PI;

    /// <summary>Holds the sticks and returns the angle at the end. No frame may move far from the one before.</summary>
    static float Hold(CameraTilt tilt, float rightStick, float leftUp, float seconds = .25f)
    {
        for (int i = 0; i < MathF.Round(seconds / Frame); i++)
        {
            float before = Degrees(tilt);
            tilt.Turn(CameraTilt.Toward(0, false, rightStick, 0, leftUp), Frame);
            Assert.True(MathF.Abs(before - Degrees(tilt)) < 12, $"from {before} to {Degrees(tilt)} in one frame");
        }
        return Degrees(tilt);
    }

    static float Degrees(CameraTilt tilt) => tilt.Angle * 180 / MathF.PI;

    [Fact]
    public void The_left_stick_alone_tilts_nothing()
    {
        Assert.Equal(0, Hold(new CameraTilt(), 0, 1));
        Assert.Equal(0, Hold(new CameraTilt(), .2f, 1));            // a right stick that rests or springs back, as for CameraSwing
    }

    [Fact]
    public void With_the_right_stick_held_the_left_one_tilts_up_and_down_to_the_limits()
    {
        Assert.InRange(Hold(new CameraTilt(), 1, 1), Up - .5f, Up);
        Assert.InRange(Hold(new CameraTilt(), 1, -1), -Down, -Down + .5f);
        Assert.InRange(Hold(new CameraTilt(), -1, .7f), Up * .5f, Up * .6f);        // half of the way past the dead zone
        Assert.True(Down < Up);
    }

    [Theory]
    [InlineData(.3f)]
    [InlineData(-.3f)]
    [InlineData(0)]
    public void A_thumb_that_steers_stays_in_the_dead_zone(float leftUp) => Assert.Equal(0, Hold(new CameraTilt(), 1, leftUp));

    [Fact]
    public void Letting_go_of_the_right_stick_eases_back_to_exactly_level()
    {
        var tilt = new CameraTilt();
        Hold(tilt, 1, 1);
        float first = Hold(tilt, 0, 1, Frame);
        Assert.InRange(first, Up * .5f, Up);                        // no jump
        Assert.True(MathF.Abs(Hold(tilt, 0, 1)) < 1);
        Hold(tilt, 0, 1, 1);
        Assert.Equal(0, tilt.Angle);
    }

    [Fact]
    public void Home_and_End_count_while_an_arrow_key_is_held_and_then_win()
    {
        Assert.Equal(1, CameraTilt.Toward(1, true, 0, 0, 0));
        Assert.Equal(-1, CameraTilt.Toward(-1, true, 1, 0, 1));
        Assert.Equal(0, CameraTilt.Toward(1, false, 0, 0, 0));
    }

    [Fact]
    public void A_raised_look_keeps_its_length_and_turns_by_the_angle()
    {
        var (along, up) = CameraTilt.Raised(10, -2, CameraTilt.Up);
        Assert.Equal(MathF.Sqrt(104), MathF.Sqrt(along * along + up * up), 3);
        Assert.Equal(Up, (MathF.Atan2(up, along) - MathF.Atan2(-2, 10)) * 180 / MathF.PI, 3);
        Assert.Equal((10, -2), CameraTilt.Raised(10, -2, 0));
    }
}
