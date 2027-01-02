using CityCelTest;
using CityGen;
using Xunit;

namespace CityCli.Tests;

/// <summary>A railway whose ends lie on open land and not in a town, as in crossing_world.txt.</summary>
public class RailEndTests
{
    static string Text(string file) => File.ReadAllText(Path.Combine(CityFiles.Root, "Tests", file));

    /// <summary>Behind the last meter of its bed the land is beside nothing, and its cut has to end there without a wall that never does.</summary>
    [Fact]
    public void The_land_goes_on_behind_the_end_of_a_railway()
    {
        Assert.Empty(PlanCheck.Run(Text("crossing_world.txt"), null, out var region, land: new Landscape(new Land(Text("crossing_world_land.txt")))));
        var line = region!.Rails.Single();
        var mesh = new CityMesh(region, Folder.Materials);
        var tiles = new LandTiles(region);
        foreach (double s in new[] { 0, line.Length })
        {
            var (x, y) = line.Line.At(s);
            int made = 0;
            foreach (int i in Enumerable.Range(0, tiles.Count).Where(i => tiles.At(i).Grow(20).Contains(x, y)))
                foreach (var m in new CityMesh(mesh).Tile(null, tiles[i])) made += m?.Triangles ?? 0;
            Assert.InRange(made, 1000, 400000);
        }
    }
}
