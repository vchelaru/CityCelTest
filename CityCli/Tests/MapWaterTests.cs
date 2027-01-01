using CityCelTest;
using CityGen;
using Microsoft.Xna.Framework;
using Xunit;

namespace CityCli.Tests;

/// <summary>The map that M opens shows the lakes and rivers that one sees, and none under the ground of a town.</summary>
public class MapWaterTests
{
    /// <summary>A town at 50 m with one lake under it and one beside it. Its streets reach past what land.txt makes level, and there a river runs under them.</summary>
    static readonly Region Small = LandKeptTests.Read("hub Home H at 1000,1500\nroad Main main -300,0 -> 300,0\nroad Side street 0,-200 -> 0,200",
        """
        coast 5000,-6600 5000,8600
        plain 3 30
        ravines 3000 1500 1500
        range Ridge x -4000,-3000,600,2500 -4000,3000,600,2500
        river Water x 20-20 -2000,1560,60,20 1250,1560,30,20 1260,3500,20,20 5000,3500,0,60
        lake Under x 20 900,1400 1100,1400 1100,1600 900,1600
        lake Open x 20 900,2100 1200,2100 1200,2400 900,2400
        town Home x 1000,1500 50 -60,-60 60,60
        """);

    static HillShade Hills(Region region, double x0, double y0, int n)
    {
        var ground = new LandGround(region);
        var all = Enumerable.Range(0, n * n).Select(i => ground.Natural(x0 + i % n * 32, y0 + i / n * 32, false)).ToArray();
        return new(x0, y0, 32, n, [.. all.Select(a => (float)a.Z)]) { Water = [.. all.Select(a => (float)a.Bank / 32)] };
    }

    [Fact]
    public void A_lake_under_a_town_is_not_on_the_map_and_one_beside_it_is()
    {
        var hills = Hills(Small, 200, 700, 64);
        var view = new MapView(300, 2600, .25);
        var size = new Point(375, 450);
        var pixels = MapRelief.Paint(hills, view, size, new MapWater(Small, hills));
        bool Blue(double x, double y) => view.ToPicture(x, y) is var p && pixels[(int)p.Y * size.X + (int)p.X] is var c && c.B > c.G;
        Assert.False(Blue(1000, 1500));
        Assert.False(Blue(950, 1420));
        Assert.True(Blue(1050, 2250));
    }

    [Fact]
    public void A_river_is_on_the_map_except_under_a_town()
    {
        var (land, town) = (Small.Plan.Land!.Land, Small.Hubs[0].Bounds);
        Assert.Contains(land.Streams.SelectMany(s => s.Points), p => town.Contains(p.At.X, p.At.Y));
        var drawn = new List<Vector2>();
        MapRelief.Rivers((a, b, _, _) => drawn.Add((a + b) / 2), land, new(0, 0, 1), 1, new MapWater(Small, null));
        Assert.DoesNotContain(drawn, p => town.Grow(-1).Contains(p.X, -p.Y));
        int away = MapRelief.Courses(land).Sum(c => c.Zip(c.Skip(1)).Count(p => !town.Grow(LandGround.Around).Contains((p.First.At.X + p.Second.At.X) / 2, (p.First.At.Y + p.Second.At.Y) / 2)));
        Assert.True(away > 50 && drawn.Count >= away, $"{drawn.Count} of {away}");
    }
}
