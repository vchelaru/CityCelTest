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
}
