using CityCelTest;
using Xunit;

namespace CityCli.Tests;

/// <summary>The game itself with a gamepad and with keys: the left stick's way up tilts the driving camera while the right stick is held, and the steering gets what it got.</summary>
public class LookUpTests
{
    [Fact]
    public void The_left_stick_looks_up_while_the_right_one_is_held_and_steers_as_before()
    {
        using var f = new Folder(Folder.Plan[..Folder.Plan.IndexOf("freeway")]);
        var told = f.Draw("look-up", "Alpha.Side at 40 north");
        Assert.True(told.Code == 0, told.Text);
        var said = told.Text.Split('\n').Select(l => l.Split(": ", 2)).ToDictionary(l => l[0], l => l[1]);
        string up = FormattableString.Invariant($"looks up {CameraTilt.Up * 180 / MathF.PI:0.#}");
        string steer = said["level"].Split(", ")[1];
        Assert.StartsWith("steer -0.", steer);                              // the stick is half to the right
        Assert.StartsWith("looks up 0, ", said["level"]);
        Assert.StartsWith($"{up}, {steer}, ", said["up"]);
        Assert.StartsWith($"looks up 0, {steer}, ", said["steering"]);      // a thumb that steers moves the stick up a little
        Assert.StartsWith($"looks up 0, {steer}, ", said["left_alone"]);
        Assert.StartsWith($"{up}, steer 0, ", said["keys_up"]);
        Assert.Contains("Right stick + left stick", said["up"]);
        Assert.Contains("Arrow + Home End", said["keys_up"]);
    }
}
