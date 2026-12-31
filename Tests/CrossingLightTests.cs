using CityGen;
using Xunit;

/// <summary>Traffic lights where a main road goes on as a wider avenue at a crossing.</summary>
public class CrossingLightTests
{
    /// <summary>The poles for the narrower road stood in the outer lanes of the avenue, in Shinto and in Tenjin.</summary>
    [Theory]
    [InlineData("0,0 -> 0,200")]
    [InlineData("0,0 -> 0,60 -> -30,200")]
    public void No_pole_stands_on_the_avenue_that_a_main_road_becomes(string course)
    {
        var hub = RegionPlan.Parse($"""
            hub Big B at 0,0
            road Narrow main 0,-150 -> 0,0
            road Wide avenue {course}
            road Across main -150,0 -> 150,0
            """).Hubs[0];
        var wide = hub.Roads.Single(r => r.Name == "Wide");
        var lights = CityBuilder.Build(hub).Pieces.Where(p => p.Name.StartsWith("light_")).ToList();
        Assert.NotEmpty(lights);
        Assert.DoesNotContain(lights, p => p.Y > -8 && p.Y < 30 && Math.Abs(p.X) < wide.Half);
    }
}
