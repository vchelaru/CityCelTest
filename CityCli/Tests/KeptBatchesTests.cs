using CityCelTest;
using CityGen;
using Xunit;

namespace CityCli.Tests;

public class KeptBatchesTests
{
    /// <summary>
    /// On a drive the ground of some area comes or goes every 50 m, and each time all copies of all models around the car were put into new batches: 94,000 copies
    /// and 4.5 MB in the city, followed by a collection that stopped a frame. While no copy and no tree has changed, the batches of the models are the ones from before.
    /// </summary>
    [Fact]
    public void The_batches_of_the_models_stay_while_only_ground_comes_and_goes()
    {
        CityFiles.FindRoot();
        // no road between the towns: its gantries have no models
        var region = RegionBuilder.Build(RegionPlan.Parse(string.Join('\n', File.ReadAllLines(Path.Combine(Folder.Real, "Tests", "tiny_town.txt")).Where(l => !l.StartsWith("freeway ")))));
        using var around = new Surroundings(new CitySource(region), new Palette(Path.Combine(Folder.Real, "materials.txt")), true, null, null, _ => { });
        Around At(float x)
        {
            around.Need(new(x, 0, 0), new(x, 0, 0), true);
            return around.Now!;
        }

        // east of both towns their ground is gone, and only the land between them still has its own
        Around with = At(3000), without = At(3500);
        Assert.Equal((true, false), (with.Regions[0].Complete[^1], without.Regions[0].Complete[^1]));
        Assert.NotEmpty(without.Batches);
        Assert.True(without.Batches.Length < with.Batches.Length, "the ground is no batch any more");
        Assert.All(without.Batches, b => Assert.Contains(b, with.Batches));

        // one town is too far away for its copies: new batches, without them
        var one = At(4500);
        Assert.Equal((2, 1), (without.Towns.Count, one.Towns.Count));
        Assert.NotEmpty(one.Batches);
        Assert.All(one.Batches, b => Assert.DoesNotContain(b, without.Batches));
        Assert.True(one.Batches.Sum(b => b.Places.Length) < without.Batches.Sum(b => b.Places.Length));
    }
}
