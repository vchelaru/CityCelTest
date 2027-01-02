using CarPhysics;
using CityCelTest;
using CityGen;
using Traffic;
using Xunit;

namespace CityCli.Tests;

public class TrafficLightsKeptTests
{
    /// <summary>
    /// Whenever what is around the car changes, every 50 m of a drive, the lights are looked up again in the batches, and those stay the same while no copy has changed.
    /// A lamp that was below the ground at that moment was taken for the place of its light: from then on all three lamps of that light were below, and it was dark.
    /// </summary>
    [Fact]
    public void Lights_that_are_looked_up_again_in_the_same_batches_stay_lit()
    {
        CityFiles.FindRoot();
        var region = RegionBuilder.Build(RegionPlan.Parse(string.Join('\n', File.ReadAllLines(Path.Combine(Folder.Real, "Tests", "tiny_town.txt")).Where(l => !l.StartsWith("freeway ")))));
        using var around = new Surroundings(new CitySource(region), new Palette(Path.Combine(Folder.Real, "materials.txt")), true, null, null, _ => { });
        around.Need(new(65, 50, 0), new(65, 50, 0), true);
        var lamps = around.Now!.Batches.Where(b => SceneRegion.IsLight(b.Model.Name)).ToArray();
        int Lit() => lamps.Sum(b => b.Places.Count(c => c.Place.Z > -1000));
        int lights = region.Hubs.Sum(h => h.Pieces.Count(p => SceneRegion.IsLight(p.Name)));
        Assert.True(lights > 0);
        Assert.Equal(lights, Lit());

        var set = TrafficSettings.Parse(File.ReadAllText(Path.Combine(Folder.Real, "traffic.txt")));
        set.Cars = 1;
        var cars = new Cars(new RoadMap(region), set, new Movables(Cars.Bodies(set), Things.Kinds)) { World = new World(region) };
        var player = new Player(65, 50, 500, 0, 3, 1.5f, default);
        var first = lamps.Select(b => b.Places.ToArray()).ToArray();
        var shown = new TrafficLights(lamps, cars);
        // until some light shows another lamp than at the start
        for (int i = 0; i < 120 * 120 && lamps.Select(b => b.Places).Zip(first).All(p => p.First.SequenceEqual(p.Second)); i++)
        {
            cars.Move(player);
            shown.Follow();
        }
        Assert.Contains(lamps.Select(b => b.Places).Zip(first), p => !p.First.SequenceEqual(p.Second));
        Assert.Equal(lights, Lit());

        shown = new TrafficLights(lamps, cars);
        for (int i = 0; i < 120 * 120; i++)
        {
            cars.Move(player);
            shown.Follow();
            if (i % 120 == 0) Assert.Equal(lights, Lit());
        }
    }
}
