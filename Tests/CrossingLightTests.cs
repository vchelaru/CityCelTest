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

    /// <summary>Two streets end at a main road from both sides, 12 degrees off one line. The pole for one stood in the other.</summary>
    [Fact]
    public void No_pole_stands_in_a_street_that_goes_on_at_a_slight_angle()
    {
        var hub = RegionPlan.Parse("""
            hub Big B at 0,0
            road Across main -150,0 -> 150,0
            road South street 0,-150 -> 0,0
            road North street 0,0 -> 32,150
            """).Hubs[0];
        var lights = CityBuilder.Build(hub).Pieces.Where(p => p.Name.StartsWith("light_")).ToList();
        Assert.NotEmpty(lights);
        foreach (var street in hub.Roads.Where(r => r.Class == "street"))
            for (double u = street.A; u <= street.B; u++)
            {
                var (x, y) = street.At(u, 0);
                Assert.DoesNotContain(lights, p => (p.X - x) * (p.X - x) + (p.Y - y) * (p.Y - y) < street.Half * street.Half);
            }
    }
}
