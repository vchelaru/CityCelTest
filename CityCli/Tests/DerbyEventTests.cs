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
        f.Write("talks/shops.txt", "spot shop0\nplace Alpha.Main at 40\nradius 5\naction Paint\nname Yuki's\nopens paint_shop\nspot shop1\nplace Alpha.Main at 80\nradius 5\naction Repair\nname Yuki's\nopens repair_shop");
        var (text, code) = f.Draw(Environment.GetEnvironmentVariable("PICTURES") is { Length: > 0 } pictures ? ["derby-event", pictures] : ["derby-event"]);
        Assert.True(code == 0, text);
        File.WriteAllText(Path.Combine(Path.GetTempPath(), "derby-event.txt"), text);                  // every line of the run, for when something below fails
        var said = text.Split('\n').Select(l => l.Split(": ", 2)).ToDictionary(l => l[0], l => l[1]);
        float Number(string line, string after) => float.Parse(said[line].Split(after)[1].Split(',', ' ')[1], System.Globalization.CultureInfo.InvariantCulture);
        // everybody has a ram bar as long as the round lasts, and a bought one is seen by the others too
        Assert.Equal("own False 0, guest 0", said["noses before"]);
        Assert.Equal("own False 0, guest 1084", said["noses, the guest bought one"]);
        Assert.Equal("own True 1084, guest 1084", said["noses in the round"]);
        Assert.Equal("own False 0, guest 0", said["noses afterwards"]);
        // alone the circle shows its key, and Enter only says why not
        Assert.Equal("start: Enter", said["alone"]);
        Assert.Equal("start: Enter, round none, says The demolition derby needs 2 players. Esc: play together", said["alone Enter"]);
        // with two: a question, that Esc and B take back without opening the menu, with the keys and with the gamepad
        Assert.Equal("asked: Enter, Esc, round none", said["Enter"]);
        Assert.Equal("start: Enter, round none, menu closed", said["Esc"]);
        Assert.Equal("asked: A, B, round none", said["A"]);
        Assert.Equal("start: A, round none", said["B"]);
        Assert.Equal("round Ready, in 11, wall stands", said["A A"]);
        // at its place along the oval, whole, and held while it counts down
        Assert.StartsWith("0.0 m and 0 degrees off, the guest 67 m away, whole, stage Ready, with W 0.0 m/s", said["placed"]);
        Assert.Equal("stage On, hints M, J, Space, Q E, T, C, Arrow + Home End, V, K, I, P, Esc", said["go"]);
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
        Assert.Equal("round none, 0.0 m and 0 degrees off, whole, the guest is whole, hints M, J, G, F, Space, Q E, R, T, C, Arrow + Home End, V, K, I, P, Esc", said["after"]);
        Assert.Equal("whole", said["F afterwards"]);
        // a guest starts one from the circle only, and everybody is whole at their places again; who leaves the game has lost
        Assert.Equal("round none", said["the guest asks from afar"]);
        Assert.Equal("round Ready", said["the guest asks in the circle"]);
        Assert.Equal("0.0 m and 0 degrees off, health 1.0 1.0, whole", said["placed again"]);
        // the shops and the map's jump do nothing and say why, for somebody in the round and for somebody who is out
        const string not = "says Not during the demolition derby";
        Assert.Equal($"closed, {not}", said["in it, the repair of a quest"]);
        foreach (string who in new[] { "in it", "out" })
        {
            Assert.Equal($"closed, {not}", said[$"{who}, repair shop"]);
            Assert.Equal($"closed, {not}", said[$"{who}, paint shop"]);
        }
        Assert.Equal($"no jump, moved 0.0 m, {not}, stage On, out False", said["in it, map jump"]);
        Assert.Equal($"no jump, moved 0.0 m, {not}", said["out, map jump"]);
        // the wall reaches the bank on both sides: nobody drives around its ends on the ground
        foreach (string way in new[] { "over the bank's low end", "into the corner" })
        {
            Assert.InRange(float.Parse(said[way].Split(' ')[0], System.Globalization.CultureInfo.InvariantCulture), 1.5f, 12);
            Assert.EndsWith("plays", said[way]);
            Assert.InRange(Number(way, "far"), 0, .95f);
        }
        Assert.Equal("stage Over, winner the guest, why Left", said["left the bowl"]);
        Assert.Equal("round none, 0.0 m and 0 degrees off, whole", said["after the second"]);
        Assert.Equal("stage Over, winner 0, why Gone", said["the guest left"]);
        Assert.InRange(int.Parse(said["plate"].Split(' ')[1]), 60, 120);                  // under a notice
        Assert.Equal("top 192, gear -1", said["plate in reverse"]);                       // under the mirror, which ends there
    }
}
