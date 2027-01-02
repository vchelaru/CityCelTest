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

    /// <summary>The blue lamp stayed on until the red one came. As in Japan the yellow one in the middle is lit between them, for both roads.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_light_goes_from_blue_over_yellow_to_red(bool vertical)
    {
        var x = new Traffic.Crossing(130, -70, true, false, 0);
        var seen = new List<(Traffic.Lamp Lamp, double Since)>();
        for (double t = 0; t < 120; t += .25) if (seen.Count == 0 || seen[^1].Lamp != x.Lamp(t, vertical)) seen.Add((x.Lamp(t, vertical), t));
        Assert.True(seen.Count > 6);
        for (int i = 1; i < seen.Count; i++)
            Assert.Equal(seen[i - 1].Lamp switch { Traffic.Lamp.Blue => Traffic.Lamp.Yellow, Traffic.Lamp.Yellow => Traffic.Lamp.Red, _ => Traffic.Lamp.Blue }, seen[i].Lamp);
        for (int i = 2; i < seen.Count; i++) if (seen[i - 1].Lamp == Traffic.Lamp.Yellow) Assert.Equal(5, seen[i].Since - seen[i - 1].Since);
        // cars may start only at blue, and nobody has to have stopped before red
        for (double t = 0; t < 120; t += .25) Assert.Equal((x.Green(t, vertical), x.Blue(t, vertical)), (x.Lamp(t, vertical) == Traffic.Lamp.Blue, x.Lamp(t, vertical) != Traffic.Lamp.Red));
    }
}
