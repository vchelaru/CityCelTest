using Xunit;

namespace CityCli.Tests;

[Collection("pictures")]
public class TurnSignTests
{
    /// <summary>Main with Side off it, Mid off Side, Up off Mid 34 m further, and Back, which begins where Side ends: a bend without a crossing.</summary>
    const string Town = "hub Alpha A町 at 100,50\nroad Main main 0,0 -> 400,0\nroad Side street 100,0 -> 100,120\nroad Mid street 100,60 -> 400,60\nroad Up street 134,60 -> 134,120\nroad Back street 100,120 -> 400,120\nroad East street 400,0 -> 400,120";

    // only in a game do the line, the sign, the mirror and the plates meet, so all of it is one run with a car that drives by itself. PICTURES: a folder for pictures of it
    [Fact]
    public void The_arrow_shows_before_each_turn_of_the_line_at_a_crossing_straightens_through_it_and_the_plates_go_under_it()
    {
        using var f = new Folder(Town, here: false);
        var (text, code) = f.Draw(Environment.GetEnvironmentVariable("PICTURES") is { Length: > 0 } pictures ? ["turn-sign", "town", pictures] : ["turn-sign", "town"]);
        Assert.True(code == 0, text);
        File.WriteAllText(Path.Combine(Path.GetTempPath(), "turn-sign.txt"), text);                    // every line of the run, for when something below fails
        var said = text.Split('\n').Select(l => l.Split(": ", 2)).ToDictionary(l => l[0], l => l[1]);
        System.Text.RegularExpressions.Match Is(string line, string pattern)
        {
            var found = System.Text.RegularExpressions.Regex.Match(said[line], pattern);
            Assert.True(found.Success, $"{line}: {said[line]}");
            return found;
        }
        int Number(System.Text.RegularExpressions.Match found, int group) => int.Parse(found.Groups[group].Value);
        // a left turn and a right one: each shows from 80 m or from where the one before ended, counts down to where it begins, and goes 6 m after its end
        var both = Is("left and right", @"^left (\d+) degrees from (\d+) m at \d+ km/h, says (\d+) m to nothing, 0 m (\d+) m before it begins, gone (\d+) m after its end, points (-?\d+) where it begins and (-?\d+) at last; right (\d+) degrees from (\d+) m at \d+ km/h, says (\d+) m to nothing, 0 m (\d+) m before it begins, gone (\d+) m after its end, points (-?\d+) where it begins and (-?\d+) at last; never without a sign between two; arrived$");
        Assert.InRange(Number(both, 1), 80, 100);
        Assert.InRange(Number(both, 2), 60, 80);
        Assert.InRange(Number(both, 4), 0, 1);
        Assert.InRange(Number(both, 5), 5, 8);
        Assert.InRange(Number(both, 8), 80, 100);
        Assert.InRange(Number(both, 9), 20, 50);
        Assert.InRange(Number(both, 11), 0, 1);
        // the arrow points to the side of the turn where it begins, and straight ahead once the car is around it
        Assert.InRange(Number(both, 6), 60, 100);
        Assert.InRange(Number(both, 7), -12, 12);
        Assert.InRange(Number(both, 13), -100, -60);
        Assert.InRange(Number(both, 14), -12, 12);
        // two turns 20 m apart: the second shows in the picture in which the first goes
        var close = Is("close together", @"^right \d+ degrees from \d+ m .* gone (\d+) m after its end, points .*; left \d+ degrees from (\d+) m at .*; never without a sign between two; arrived$");
        Assert.InRange(Number(close, 2), 8, 22);
        // a road that bends by 90 degrees where it has another name, and the goal itself
        Assert.Equal("no turn; never without a sign between two; arrived", said["bend without a crossing"]);
        Assert.Equal("no turn; never without a sign between two; arrived", said["straight to the goal"]);
        // the mirror of the reverse gear takes its place
        Is("reverse", @"^forward the sign says \d+ m, with the mirror no sign$");
        // a notice begins 6 under the meters of the sign, at 136 + 6, and the plate of an event 6 under the notice
        Is("race", @"^sign left \d+ m, notice at 142, plate of the event at 200$");
    }
}
