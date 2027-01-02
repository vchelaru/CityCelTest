using CityCelTest;
using CityGen;
using Xunit;

namespace CityCli.Tests;

public class KeptAroundTests
{
    /// <summary>
    /// Every 50 m of a drive something around the car comes or goes, and each time everything was made again from all of it: the world that carries the car,
    /// 1.9 MB, the lights of the night, 1.5 MB, and the traffic lights, 1.3 MB, each followed by a collection. Now each stays while what it is made of is the same:
    /// the world while no ground came or went, the lights while no copy of a model did.
    /// </summary>
    [Fact]
    public void The_world_and_the_lights_stay_while_what_they_are_made_of_does()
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

        // east of both towns their ground is gone: another world, and the same copies of the models, so the lights are where they were
        Around with = At(3000), without = At(3500);
        Assert.Equal((true, false), (with.Regions[0].Complete[^1], without.Regions[0].Complete[^1]));
        var lit = new LitIn(with, default, null);
        Assert.True(lit.Still(with, default));
        Assert.NotSame(with, without);
        Assert.NotSame(with.World, without.World);
        Assert.Same(with.Models, without.Models);
        Assert.True(lit.Still(without, default));
        Assert.False(lit.Still(without, new(100, 0)), "places count from another point");

        // one town is too far away for its copies: the same ground, so the same world, and other lights
        var one = At(4500);
        Assert.Equal((2, 1), (without.Towns.Count, one.Towns.Count));
        Assert.Equal(without.Regions[0].Complete, one.Regions[0].Complete);
        Assert.Same(without.World, one.World);
        Assert.NotSame(without.Models, one.Models);
        Assert.False(lit.Still(one, default));
        Assert.All(one.Models, b => Assert.Contains(b, one.Batches));
    }
}
