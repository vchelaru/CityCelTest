using Xunit;

namespace CityCli.Tests;

[Collection("pictures")]
public class NightPictureTests
{
    /// <summary>
    /// The light on the ground is a picture. A car whose own light began too close to it looked that up on its front, which flickered as it drove.
    /// With half a meter to a pixel of it near the eye, the edge of that light was wavy and crawled.
    /// </summary>
    [Theory]
    [InlineData("carbody")]
    [InlineData("taxibody")]
    [InlineData("truckbody")]
    public void A_driving_car_does_not_flicker_in_its_own_light_and_the_light_keeps_its_shape(string model)
    {
        using var f = new Folder(File.ReadAllText(Path.Combine(Folder.Real, "Tests", "tiny_town.txt")), here: false);
        var (text, code) = f.Draw("oncoming", model);
        Assert.True(code == 0 && text != "no car", text);
        var n = text.Split(' ').Select(float.Parse).ToArray();
        Assert.True(n[2] == 0, text);                      // the second drive went as the first
        Assert.True(n[0] < 100, text);                     // up to 20, and 588 to 8523 with the light that began at the nose
        Assert.True(n[1] == 0, text);
        Assert.True(n[3] < 250, text);                    // up to 110, and 520 to 710 with half a meter to a pixel
    }

    /// <summary>
    /// The light of the lamps on the ground is a picture of 512 m around the eye. Ground outside of it took the pixel at its edge, so a lamp that stood there lit a streak
    /// of land to the horizon, which came and went as a plane flew on (marks 122 to 126, 132, 133).
    /// </summary>
    [Fact]
    public void A_lamp_at_the_edge_of_the_picture_of_the_light_lights_nothing_farther_out()
    {
        using var f = new Folder(File.ReadAllText(Path.Combine(Folder.Real, "Tests", "tiny_town.txt")), here: false);
        var (text, code) = f.Draw("lamp-edge");
        Assert.True(code == 0 && text.Split(' ').Max(int.Parse) < 5, text);                // up to 1, and 32 to 38 in four of the five views with the pixel at the edge
    }

    /// <summary>
    /// The picture of the lamp light held no ground more than 64 m below the eye: from a plane about 74 m above a town, the light under all its lamps went out at once (issue 103).
    /// From any height it lies on as much of the town as from 50 m, so on fewer pixels only as the town gets smaller.
    /// </summary>
    [Fact]
    public void Lamps_light_the_ground_below_a_plane_at_any_height()
    {
        using var f = new Folder(File.ReadAllText(Path.Combine(Folder.Real, "Tests", "tiny_town.txt")), here: false);
        var (text, code) = f.Draw("lamp-high");
        Assert.True(code == 0, text);
        var lit = text.Split(' ').Select(int.Parse).ToArray();
        Assert.True(lit[0] > 2000, text);
        float[] high = [50, 70, 150, 600];                                                 // as in LampHigh
        for (int i = 1; i < lit.Length; i++) Assert.True(lit[i] * MathF.Pow(high[i] / high[0], 2) > lit[0] * .5f, text);
    }

    /// <summary>The faces of the rock beside a road only look turned. Each of them was lit or dark as if it were, in cut-off pieces.</summary>
    [Fact]
    public void Headlights_lie_on_broken_rock_as_on_a_flat_wall()
    {
        using var f = new Folder(Folder.Plan[..Folder.Plan.IndexOf("hub Beta")], here: false);
        var (text, code) = f.Draw("rock-light");
        Assert.True(code == 0, text);
        var n = text.Split(' ').Select(int.Parse).ToArray();
        Assert.True(n[0] == 0 && n[1] > 5000, text);
    }

    /// <summary>The light ended in a straight line at one height, so on a wall it was a rectangle (mark 104). A beam has a rounded top.</summary>
    [Fact]
    public void The_light_of_the_headlights_on_a_wall_has_a_rounded_top()
    {
        using var f = new Folder(Folder.Plan[..Folder.Plan.IndexOf("hub Beta")], here: false);
        var (text, code) = f.Draw("beam-top");
        Assert.True(code == 0, text);
        var n = text.Split(' ').Select(int.Parse).ToArray();
        var sunk = n[1..];
        Assert.True(n[0] > 150, text);
        Assert.True(sunk[9] <= 1 && sunk[10] <= 1, text);                               // highest in the middle
        Assert.True(sunk[1] > sunk[4] && sunk[18] > sunk[15] && Math.Min(sunk[0], sunk[19]) > n[0] / 20, text);
    }

    /// <summary>
    /// Whether a window is lit is drawn from its number and that of its building, which an RTX 5060 gave each pixel a little differently: whole panes were
    /// speckled and flickered. A Radeon shows none of it, so there this passes either way.
    /// </summary>
    [Fact]
    public void Each_window_is_lit_or_dark_as_a_whole()
    {
        using var f = new Folder(File.ReadAllText(Path.Combine(Folder.Real, "Tests", "tiny_town.txt")), here: false);
        var (text, code) = f.Draw("windows", "Machi.Omote at 100 north", "--hour", "22:00");
        Assert.True(code == 0, text);
        Assert.True(int.Parse(text.Split(' ')[0]) < 300, text);
    }

    /// <summary>Glass and splinters of a crash stayed blue in every light.</summary>
    [Fact]
    public void Headlights_light_the_small_bits_on_the_road()
    {
        using var f = new Folder(Folder.Plan[..Folder.Plan.IndexOf("hub Beta")], here: false);
        var (text, code) = f.Draw("glass-light");
        Assert.True(code == 0, text);
        var n = text.Split(' ').Select(int.Parse).ToArray();
        Assert.True(n[0] > 300 && n[1] < n[0] * .3, text);
    }

    /// <summary>
    /// Which windows are lit is drawn from the number of the building, and that from where it stands. A train had a new number every half meter of its way, so
    /// its windows went on and off as it drove. It holds for all that can move: trains, what a car knocks over, the props of a story.
    /// </summary>
    [Fact]
    public void The_windows_of_a_train_stay_lit_or_dark_as_it_drives()
    {
        using var f = new Folder("hub Eki 駅 at 0,0\nroad Hon main 0,0 -> 200,0\nroad Tate street 40,0 -> 40,-130\nrailway 0,-60 -> 200,-60", here: false);
        var (text, code) = f.Draw("train-windows");
        Assert.True(code == 0, text);
        var n = text.Split(' ').Select(int.Parse).ToArray();
        Assert.True(n.Min() > 1500, text);                               // the train is in the picture, with lit windows
        Assert.True(n.Max() - n.Min() < n.Max() * .03, text);             // 12089 to 21940 with a number from where it is
    }

    /// <summary>The headlamps lit the road however smashed they were. One that is out leaves its side of the road dark, both leave all of it dark, and a repair brings them back.</summary>
    [Fact]
    public void A_smashed_headlamp_lights_nothing_and_the_other_one_still_does()
    {
        using var f = new Folder(Folder.Plan[..Folder.Plan.IndexOf("hub Beta")], here: false);
        var (text, code) = f.Draw("car-lamps", Environment.GetEnvironmentVariable("LAMP_PICTURES") ?? "out");
        Assert.True(code == 0, text);
        var lines = text.Split('\n');
        (int Out, int Left, int Right) Of(string what)
        {
            var w = lines.Single(l => l.StartsWith(what + ":")).Split(' ', ',');
            return (int.Parse(w[2]), int.Parse(w[6]), int.Parse(w[8]));
        }
        var (both, left, right, none, repaired) = (Of("both"), Of("left-out"), Of("right-out"), Of("none"), Of("repaired"));
        Assert.True((both.Out, left.Out, right.Out, none.Out, repaired.Out) == (0, 1, 2, 3, 0), text);
        Assert.True(none.Left + none.Right == 0, text);
        Assert.True(both.Left > 5000 && both.Right > 5000, text);
        Assert.True(left.Right > both.Right * .5f && left.Left < both.Left * .4f, text);
        Assert.True(right.Left > both.Left * .5f && right.Right < both.Right * .4f, text);
        Assert.True(Math.Abs(repaired.Left - both.Left) < 300 && Math.Abs(repaired.Right - both.Right) < 300, text);      // the hits moved the car a little
    }

    /// <summary>The tail lamps of the driven car stayed dark on its own screen while it braked. The camera is behind them all the time.</summary>
    [Fact]
    public void The_driven_car_shows_its_brake_lamps_by_day_and_at_night()
    {
        using var f = new Folder(Folder.Plan[..Folder.Plan.IndexOf("hub Beta")], here: false);
        var (text, code) = f.Draw("brake-lamps", Environment.GetEnvironmentVariable("LAMP_PICTURES") ?? "out");
        Assert.True(code == 0, text);
        var lines = text.Split('\n');
        int Red(string line) => int.Parse(line.Split(' ')[^1]);
        foreach (string time in new[] { "day", "night" })
        {
            var (rolling, braking) = (lines.Single(l => l.StartsWith(time + " rolling")), lines.Single(l => l.StartsWith(time + " braking")));
            Assert.True(rolling.Contains("lit False") && braking.Contains("lit True"), text);
            Assert.True(Red(braking) > 300 && Red(rolling) < Red(braking) * .05f, text);      // 0 against 892 on a Mac
        }
    }
}
