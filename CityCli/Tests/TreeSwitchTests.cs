using Xunit;

namespace CityCli.Tests;

[Collection("pictures")]
public class TreeSwitchTests
{
    static string[][] Lines(string command)
    {
        using var f = new Folder(Folder.Plan[..Folder.Plan.IndexOf("hub Beta")], here: false);
        var (text, code) = f.Draw(command);
        Assert.True(code == 0, text);
        return text.Split('\n').Select(l => l.Split(' ')).ToArray();
    }

    /// <summary>Far away a tree gets a lighter model. The user saw it happen: the light one had another shape, other light and no trunk, and it came at once.</summary>
    [Fact]
    public void A_tree_changes_its_model_in_small_steps()
    {
        foreach (var l in Lines("tree-switch"))
        {
            int most = int.Parse(l[3]), all = int.Parse(l[5]), full = int.Parse(l[6]), both = int.Parse(l[7]), light = int.Parse(l[8]);
            Assert.True(full > light && light > 0 && both > light, string.Join(' ', l));                      // it did change there
            // up to 8% with 4 samples of MSAA and 10.0% with the 2 of Sharpness 2x, and 12 to 24% at once. A crown has many small clumps in several greens: up to 28%, and 34 to 50% at once
            // from 1000 m away a tree has no more than 100 pixels: up to 24% on a Mac and 27.8% on Intel Arc (the mean of 16 places within a pixel), 32.3% there with 2 samples (21 of 65 pixels, 16 of 61 with 4), and 112% there without the fade
            bool distant = l[2] == "1000";
            Assert.True(all > (distant ? 10 : 100) && most < all * (distant ? .35 : l[0].StartsWith("crown") ? .31 : .11), string.Join(' ', l));
        }
    }

    /// <summary>On slopes that are turned away from the sun, far trees were speckled with light and close ones were not: the tips of the light models faced up.</summary>
    [Fact]
    public void Far_trees_are_as_dark_on_their_shaded_side_as_close_ones()
    {
        foreach (var l in Lines("tree-light"))
            for (int i = 1; i < 7; i += 2) Assert.InRange(double.Parse(l[i]) / double.Parse(l[i + 1]), .93, 1.05);         // cedars were 1.10 and 1.36, the farthest woods 1.06
    }

    /// <summary>The light models throw the shadows of trees that are not close. Where they stood out of the full one it had dark patches with straight edges.</summary>
    [Fact]
    public void No_tree_is_in_the_shade_of_its_own_light_model()
    {
        // up to 14 for woods and cedars, 663 to 851 for woods and 121 for cedars as they were. Crowns, which have many small clumps: up to 103, and 322 without Batch.Set
        foreach (var l in Lines("tree-shade")) Assert.True(Math.Max(int.Parse(l[2]), int.Parse(l[3])) < (l[0].StartsWith("crown") ? 130 : 30), string.Join(' ', l));
    }
}
