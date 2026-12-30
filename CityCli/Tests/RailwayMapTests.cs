using CityCelTest;
using CityGen;
using Xunit;

namespace CityCli.Tests;

public class RailwayMapTests
{
    /// <summary>On the map that M opens and on the small one, rails lie over the green and over the streets that cross them.</summary>
    [Fact]
    public void Rails_are_on_the_map()
    {
        var region = RegionBuilder.Build(RegionPlan.Parse("hub Eki 駅 at 0,0\nroad Hon main 0,0 -> 200,0\nroad Tate street 40,0 -> 40,-130\nrailway 0,-60 -> 200,-60"));
        var shapes = CityMap.Shapes(region).ToArray();
        CityMap.Shape Top(double x, double y) => shapes.Last(s => Math.Abs((x - s.X) * s.Way.X + (y - s.Y) * s.Way.Y) <= s.Length / 2 && Math.Abs((y - s.Y) * s.Way.X - (x - s.X) * s.Way.Y) <= s.Width / 2);
        Assert.Equal(Top(120, -60).Color, Top(40, -60).Color);
        Assert.NotEqual(Top(120, -60).Color, Top(120, -70).Color);
        Assert.NotEqual(Top(40, -60).Color, Top(40, -70).Color);
    }

    /// <summary>The game with --plan begins in the town of that plan and draws what moves on its rails. H reads the same file again, and without rails nothing of it is drawn.</summary>
    [Fact]
    public void The_game_plays_another_plan_with_its_railway()
    {
        using var f = new Folder();
        const string town = "hub Eki 駅 at 2000,700\nroad Hon main -60,0 -> 200,0\nroad Tate street 40,0 -> 40,-130\n";
        f.Write("towns/other.txt", town + "railway -60,-60 -> 200,-60");
        f.Write("next.txt", town);
        var (text, code) = f.Draw("plan", Path.Combine("towns", "other.txt"), "next.txt");
        Assert.Equal(0, code);
        var lines = text.Split('\n');
        var at = lines[0].Split(' ');
        Assert.Equal("Eki", at[0]);
        Assert.InRange(Math.Abs(int.Parse(at[1]) - 2000) + Math.Abs(int.Parse(at[2]) - 700), 0, 60);
        Assert.Equal("traincar_front,traincar,railboom,raillamp", at[3]);
        Assert.Equal("Eki", lines[1].Split(' ')[0]);
        Assert.Equal("", string.Join("", lines[1].Split(' ').Skip(3)));
    }
}
