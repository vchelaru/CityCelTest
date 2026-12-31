using CityCelTest;
using CityGen;
using Xunit;

namespace CityCli.Tests;

/// <summary>The made-up town of Tests/bent_town.txt in the maps and the commands.</summary>
public class BentStreetTests
{
    static readonly Region Region = RegionBuilder.Build(RegionPlan.Parse(File.ReadAllText(Path.Combine(Folder.Real, "Tests", "bent_town.txt"))));

    /// <summary>The map on M paints its shapes one over the other, so what comes last at a place is seen there.</summary>
    [Fact]
    public void On_the_map_no_sidewalk_lies_over_a_road()
    {
        var shapes = CityMap.Shapes(Region).Where(s => s.On is CityMap.On.Ground or CityMap.On.Road or CityMap.On.Line).ToArray();
        foreach (var l in new Traffic.RoadMap(Region).Hub(0).Links)
        {
            var p = l.At(l.Length / 2);
            var (x, y) = (l.X + p.X, l.Y + p.Y);
            var top = shapes.Last(s => Math.Abs((x - s.X) * s.Way.X + (y - s.Y) * s.Way.Y) <= s.Length / 2 && Math.Abs((y - s.Y) * s.Way.X - (x - s.X) * s.Way.Y) <= s.Width / 2);
            Assert.True(top.On != CityMap.On.Ground, $"{l.Road} {l.Kind} at {x:0},{y:0} {top}");
        }
    }

    /// <summary>On a street that bends, a car put at a spot by its name is at the spot of that name.</summary>
    [Theory]
    [InlineData("Magari.Magari at 60 ahead")]
    [InlineData("Magari.Magari at 100 back")]
    [InlineData("Magari.Kado at 40 back")]
    public void A_spot_on_a_bent_street_reads_as_it_is_written(string spot)
    {
        var shot = Spot.Read(spot, Region);
        Assert.Equal(spot, Spot.Name(Region, new(shot.X, shot.Y), shot.Degrees * MathF.PI / 180));
    }

    [Fact]
    public void A_spot_on_a_bent_street_has_no_north() => Assert.Contains("ahead, back, left, right", Assert.ThrowsAny<Exception>(() => Spot.Read("Magari.Magari at 60 north", Region)).Message);

    [Fact]
    public void The_list_of_changes_shows_every_point_of_a_bent_street() => Assert.Equal("street 50,0 -> 52,45 -> 80,95 -> 135,120 -> 150,170 -> 145,215", Changes.Text(Region.Plan.Hubs[0].Roads.Find(r => r.Name == "Magari")!));

    /// <summary>The ground of Sakura had 558,000 triangles: each 2 m of a bent street cut all the grass of its square of 30 m, also the parts that it did not touch, and a street that hardly bends was cut every 2 m too.</summary>
    [Fact]
    public void The_ground_of_a_bent_town_has_few_triangles()
    {
        int triangles = new CityMesh(Region, Folder.Materials).Ground(null, Region.Hubs[0]).OfType<CelModel>().Sum(m => m.Triangles);
        Assert.True(triangles < 9500, $"{triangles} triangles");
    }
}
