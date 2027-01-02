using Xunit;
using Xunit.Abstractions;

/// <summary>The round map is turned by where the picture looks, and so are the arrow of the car and the N on it.</summary>
[Collection("pictures")]
public class MiniMapViewTests(ITestOutputHelper output)
{
    [Fact]
    public void In_the_game_what_is_ahead_in_the_picture_is_up_on_the_round_map_while_the_stick_turns_the_view()
    {
        using var f = new CityCli.Tests.Folder(CityCli.Tests.Folder.Plan[..CityCli.Tests.Folder.Plan.IndexOf("hub Beta")], here: false);
        var (text, code) = f.Draw(Environment.GetEnvironmentVariable("PICTURES") is { Length: > 0 } pictures ? ["minimap-view", pictures] : ["minimap-view"]);
        Assert.True(code == 0, text);
        output.WriteLine(text);
        var lines = text.Split('\n');
        // the car points east. On the dial x is to the right and y down, and the car is at 0, 0.42; an arrow at 90 points up and one at 180 to the left
        Assert.Equal("straight: view 0, east 0.0 -0.3, south 0.7 0.4, arrow 90, N -1 0", lines[0]);
        Assert.Equal("stick right: view -90, east -0.7 0.4, south 0.0 -0.3, arrow 180, N 0 1", lines[1]);
        var back = System.Text.RegularExpressions.Regex.Match(lines[2], @"^on the way back: (\d+) frames with the arrow between, ahead of the eye off the middle by at most 0\.0\d$");
        Assert.True(back.Success && int.Parse(back.Groups[1].Value) >= 3, lines[2]);                                // it swings, and doesn't jump
        Assert.Equal("let go: view 0, east 0.0 -0.3, south 0.7 0.4, arrow 90, N -1 0", lines[3]);
    }
}
