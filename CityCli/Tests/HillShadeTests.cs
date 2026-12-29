using Xunit;

namespace CityCli.Tests;

public class HillShadeTests
{
    /// <summary>The user saw a road in full evening light behind a mountain.</summary>
    [Fact]
    public void A_mountain_before_the_low_sun_puts_the_road_in_the_shade()
    {
        using var f = new Folder(Folder.Plan[..Folder.Plan.IndexOf("hub Beta")]);
        var (text, code) = f.Draw("hill");
        Assert.True(code == 0, text);
        var lit = text.Split(' ').Select(int.Parse).ToArray();
        Assert.True(lit[0] > 50000 && lit[1] < lit[0] / 50, text);
        Assert.True(lit[2] > 20 && lit[3] == 0, text);        // and no rays of the sun come through it
    }

    /// <summary>In the evening most of a picture's triangles were shadows of trees that stand in the shade of a mountain. They are left out, and nobody can see it.</summary>
    [Fact]
    public void Trees_in_the_shade_of_a_mountain_throw_no_shadows_of_their_own()
    {
        using var f = new Folder(Folder.Plan[..Folder.Plan.IndexOf("hub Beta")]);
        var (text, code) = f.Draw("hill-trees");
        Assert.True(code == 0, text);
        var hours = text.Split('\n').Select(l => l.Split(' ').Skip(1).Select(int.Parse).ToArray()).ToArray();
        Assert.All(hours, h => Assert.True(h[0] < 20 && h[1] > 50000, text));            // 3 at most; 1992 if it counted those that stand out of the shade by 40 m
        Assert.True(hours[^1][2] < hours[^1][3] * .8, text);
    }
}
