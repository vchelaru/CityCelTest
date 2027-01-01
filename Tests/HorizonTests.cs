using CityGen;
using Xunit;

/// <summary>The skyline around a town.</summary>
public class HorizonTests
{
    /// <summary>It stood on an ellipse around the town, and the corners of a large town reach past that: in Shinto a tower stood on a street (mark 96).</summary>
    [Fact]
    public void No_tower_stands_on_a_street_or_in_a_house_of_a_large_town()
    {
        var hub = RegionPlan.Parse("""
            hub Big B at 0,0
            road South main -400,-400 -> 400,-400
            road North main -400,400 -> 400,400
            road West street -400,-400 -> -400,400
            road Inner street -330,-400 -> -330,400
            road East street 400,-400 -> 400,400
            road Near street 330,-400 -> 330,400
            """).Hubs[0];
        var town = CityBuilder.Build(hub);
        var towers = town.Pieces.Where(p => p.Name.StartsWith("tower_")).ToList();
        Assert.Equal(12, towers.Count);
        var roads = new GroundMap(town);
        var others = town.Pieces.Where(p => Catalog.IsBuilding(p.Name)).SelectMany(p => p.Solids()).ToList();
        Assert.Empty(towers.Where(t => Enumerable.Range(-7, 15).Any(i => Enumerable.Range(-7, 15).Any(j => roads.IsRoad(t.X + i, t.Y + j))) || t.Solids().Any(s => others.Exists(o => o.Overlaps(s))))
            .Select(t => $"{t.Name} at {t.X:0},{t.Y:0}"));
    }
}
