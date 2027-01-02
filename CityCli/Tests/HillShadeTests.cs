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
        Assert.True(lit[4] > 20 && lit[5] == 0, text);        // and no rays of the sun come through it
        Assert.True(lit[2] > lit[0] * .95 && lit[3] < lit[0] / 50, $"a part of the sun, then none: {text}");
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

    /// <summary>The user saw stripes of light on a road below a hill that stood right beside it. The shade of far mountains begins 64 m behind them.</summary>
    [Fact]
    public void A_hill_shades_the_ground_right_beside_it()
    {
        using var f = new Folder("hub Alpha A町 at 2000,50\nroad Main main 0,0 -> 120,0\n");
        f.Write("land.txt", """
            coast 5000,-6600 5000,8600
            plain 3 5
            table Dai 台地 600,-400,40,60 600,400,40,60
            ravines 1500 330 170
            town Alpha A町 2000,50 4 -60,-60 180,60
            town Yatsuda 谷津田 -1660,-3560 5 -200,-200 200,200
            town Playground 練習場 2450,-1850 5 -80,-255 190,230
            """);
        var (text, code) = f.Draw("land-shade");
        Assert.True(code == 0, text);
        var lit = text.Split(' ').Select(int.Parse).ToArray();
        Assert.True(lit[0] > 95 && lit[1] > 90 && lit[2] < 5 && lit[3] > 90, text);
        Assert.True(lit[4] == 0, $"its own shade on its sunny side: {text}");
    }

    /// <summary>
    /// The user saw a dark band in the sea along a beach that grew as a plane flew on (mark 134). Sand knows how far the shore is, where a decal has how far it floats, and decals
    /// throw no shadow: sand from 6.4 m inland on went to one point of the shadow map, and each triangle across that line reached there from the beach, over the water.
    /// </summary>
    [Fact]
    public void The_sand_of_a_flat_beach_throws_no_shadow()
    {
        using var f = new Folder("hub Alpha A町 at 2000,50\nroad Main main 0,0 -> 120,0\n");
        f.Write("land.txt", """
            coast 5000,-6600 5000,8600
            plain 3 5
            ravines 1500 330 170
            town Alpha A町 2000,50 4 -60,-60 180,60
            town Yatsuda 谷津田 -1660,-3560 5 -200,-200 200,200
            town Playground 練習場 2450,-1850 5 -80,-255 190,230
            """);
        var (text, code) = f.Draw("beach-shade");
        Assert.True(code == 0 && int.Parse(text) < 500, text);                 // 14, and 6952 with the sand that went to that point
    }

    /// <summary>The user saw a sunny stripe between the dark bank of a road and its shadow (mark 85): the land lies 1 m down the beam in the shadow maps, so its shadow began behind the foot.</summary>
    [Fact]
    public void The_shadow_of_a_bank_begins_at_its_foot()
    {
        using var f = new Folder(Folder.Plan[..Folder.Plan.IndexOf("hub Beta")]);
        var (text, code) = f.Draw("bank-shade");
        Assert.True(code == 0, text);
        var n = text.Split(' ').Select(int.Parse).ToArray();
        Assert.True(n[1] > 5000 && n[0] < n[1] / 50, text);
    }
}
