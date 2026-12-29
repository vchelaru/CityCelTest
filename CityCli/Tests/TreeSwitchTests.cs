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
            // up to 8%, and 12 to 24% at once. A crown has many small clumps in several greens: up to 28%, and 34 to 50% at once
            Assert.True(all > 100 && most < all * (l[0].StartsWith("crown") ? .31 : .10), string.Join(' ', l));
        }
    }

    /// <summary>The light models throw the shadows of trees that are not close. Where they stood out of the full one it had dark patches with straight edges.</summary>
    [Fact]
    public void No_tree_is_in_the_shade_of_its_own_light_model()
    {
        // up to 14 for woods and cedars, 663 to 851 for woods and 121 for cedars as they were. Crowns, which have many small clumps: up to 103, and 322 without Batch.Set
        foreach (var l in Lines("tree-shade")) Assert.True(Math.Max(int.Parse(l[2]), int.Parse(l[3])) < (l[0].StartsWith("crown") ? 130 : 30), string.Join(' ', l));
    }
}
