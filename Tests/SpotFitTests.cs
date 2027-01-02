using System.Numerics;
using CityCelTest;
using CityGen;
using Stories;
using Xunit;

/// <summary>How large the circle of a spot is painted, in the town of tiny_town.txt: Kita is a lane and Omote a main road.</summary>
public class SpotFitTests
{
    static readonly Plan Town = TinyTown.Region.Plan.Hubs[0];
    static Road Road(string name) => Town.Roads.Find(r => r.Name == name)!;

    static SpotMesh Make(Vector2 at, float radius)
    {
        var mesh = new SpotMesh(TinyTown.Ground, StoryBook.Parse([("t", $"talk t\nA: Hi\nspot s\nplace x\nradius {radius}\nstarts t")], _ => at).Spots[0]);
        foreach (bool _ in mesh.Steps()) { }
        return mesh;
    }

    [Fact]
    public void A_circle_on_a_road_ends_where_the_lots_begin_and_reaches_into_no_building()
    {
        Vector2 lane = new(30, 110), main = new(100, 0);
        SpotMesh narrow = Make(lane, 10), wide = Make(main, 10);
        Assert.Equal(Road("Kita").Front, narrow.Radius, 3);
        Assert.True(wide.Radius > narrow.Radius + 3 && wide.Radius <= Road("Omote").Front, $"{wide.Radius}");
        var buildings = TinyTown.Region.Hubs[0].Pieces.Where(p => Catalog.IsBuilding(p.Name)).Select(p => p.ToWorld(Catalog.Footprint(p.Name))).ToArray();
        foreach (var (at, mesh) in new[] { (lane, narrow), (main, wide) })
        {
            Assert.Contains(buildings, b => b.Grow(10).Contains(at.X, at.Y));                          // some stand within the radius that the spot asks for
            Assert.True(mesh.Ground > 0);
            Assert.DoesNotContain(buildings, b => b.Grow(mesh.Radius).Contains(at.X, at.Y));           // and none where it is painted
            Assert.All(mesh.Vertices.Where(v => v.W >= 0), v => Assert.Equal(mesh.Radius, new Vector2(v.X, v.Y).Length(), .01f));
            Assert.NotNull(mesh.Floor(new(9, 0)));                                                     // along the road a car is there as far away as before
        }
    }

    [Fact]
    public void Beside_the_roadway_and_off_the_middle()
    {
        Assert.Equal(10, SpotFit.Radius([Town], new(30, 110 + 30), 10));                               // on a lot: as it says
        Assert.Equal((float)Road("Kita").Front - 1, SpotFit.Radius([Town], new(30, 111), 10), 3);      // to the closer side
        Assert.Equal(2, SpotFit.Radius([Town], new(30, 110), 2));                                      // never larger than it says
        Assert.Equal((float)Road("Omote").Front, SpotFit.Radius([Town], new(65, 0), 20), 3);           // where a street meets it: the wider of the two
    }
}
