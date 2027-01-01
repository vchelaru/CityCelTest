using Xunit;

namespace CityCli.Tests;

[Collection("pictures")]
public class DerbyEventTests
{
    // only in a game do the circle, the keys, the places, the wall and the round meet, so all of it is one run, which takes half a minute. PICTURES: a folder for pictures of it
    [Fact]
    public void A_derby_from_the_circle_to_the_place_afterwards_with_a_second_player()
    {
        using var f = new Folder("hub Alpha A町 at 100,50\nroad Main main 0,0 -> 120,0", here: false);
        var (text, code) = f.Draw(Environment.GetEnvironmentVariable("PICTURES") is { Length: > 0 } pictures ? ["derby-event", pictures] : ["derby-event"]);
        Assert.True(code == 0, text);
        var said = text.Split('\n').Select(l => l.Split(": ", 2)).ToDictionary(l => l[0], l => l[1]);
        float Number(string line, string after) => float.Parse(said[line].Split(after)[1].Split(',', ' ')[1], System.Globalization.CultureInfo.InvariantCulture);
        // alone the circle shows its key, and Enter only says why not
        Assert.Equal("start: Enter", said["alone"]);
        Assert.Equal("start: Enter, round none, says The demolition derby needs 2 players. Esc: play together", said["alone Enter"]);
        // with two: a question, that Esc and B take back without opening the menu, with the keys and with the gamepad
        Assert.Equal("asked: Enter, Esc, round none", said["Enter"]);
        Assert.Equal("start: Enter, round none, menu closed", said["Esc"]);
        Assert.Equal("asked: A, B, round none", said["A"]);
        Assert.Equal("start: A, round none", said["B"]);
        Assert.Equal("round Ready, in 110, wall stands", said["A A"]);
        // at its place along the oval, whole, and held while it counts down
        Assert.StartsWith("0.0 m and 0 degrees off, the guest 67 m away, whole, stage Ready, with W 0.0 m/s", said["placed"]);
        Assert.Equal("stage On, hints M, J, Q E, T, C, V, K, P, Esc", said["go"]);
        // something solid into the side takes health, and nothing mends the car or takes it away
        Assert.Equal("health 0.874, dented", said["wall"]);
        foreach (string key in new[] { "F", "R", "G", "H" }) Assert.Equal("dented, moved 0.0 m, cars closed, says Not during the demolition derby", said[key]);
        Assert.Equal("dented, cars closed", said["D-pad down, X"]);
        // the wall stops the car with its nose before it, and hurts
        Assert.InRange(Number("against the wall", "middle"), 1.7f, 2.3f);
        Assert.InRange(Number("against the wall", "health"), .4f, .85f);
        // what the guest tells comes back to it from the host, and both have a bar
        Assert.Equal(said["guest hit"].Split(' ')[1].TrimEnd(','), said["guest hit"].Split(' ')[3]);
        Assert.Equal(1 - (20 - 2) * .018f, Number("guest hit", "health"), .002f);
        Assert.EndsWith("bars 2", said["guest hit"]);
        Assert.Equal(Number("guest hit", "health"), Number("guest's nose", "a side"), .001f);
        Assert.Equal(Number("guest hit", "health") - (20 - 2) * .018f / 4, Number("guest's nose", "a nose"), .002f);
        // out: the winner is said, the bars and the wall are gone, the wreck burns outside the cabin
        Assert.Equal("stage Over, winner 0, why Hit by 0, says You win the demolition derby, bars 0, wall none", said["out"]);
        Assert.Equal("the guest is a wreck that burns ahead of the windshield, the own car whole", said["wreck"]);
        // afterwards in the middle, whole, with all keys again
        Assert.Equal("round none, 0.0 m and 0 degrees off, whole, the guest is whole, hints M, J, G, F, Q E, R, T, C, V, K, P, Esc", said["after"]);
        Assert.Equal("whole", said["F afterwards"]);
        // a guest starts one from the circle only, and everybody is whole at their places again; who leaves the game has lost
        Assert.Equal("round none", said["the guest asks from afar"]);
        Assert.Equal("round Ready", said["the guest asks in the circle"]);
        Assert.Equal("0.0 m and 0 degrees off, health 1.0 1.0, whole", said["placed again"]);
        Assert.Equal("stage Over, winner 0, why Gone", said["the guest left"]);
    }
}
