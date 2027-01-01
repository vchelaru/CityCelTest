using System.Numerics;
using CityCelTest;
using CityGen;
using Xunit;

namespace CityCli.Tests;

public class StartPlaceTests
{
    /// <summary>The place lines can move with the town, and the start is a number in the code: this says when the two no longer agree.</summary>
    [Fact]
    public void The_game_starts_before_the_familys_house_in_Watase_facing_down_its_street()
    {
        Catalog.Use(BuildingType.Load(CityFiles.Buildings));
        string file = Path.Combine(CityFiles.Root, "city.txt");
        var plan = RegionPlan.Parse(File.ReadAllText(file), CityFiles.Sections(CityFiles.PlanTexts(file)));
        var town = plan.Hubs.Single(h => h.Name == "Watase");
        var line = town.Places.Single(p => p.Name == "parents_house");
        var home = StoryPlaces.Named(town).Single(p => p.Name == "parents_house");
        var (ax, ay) = line.Road.At(line.At, 0);
        var (bx, by) = line.Road.At(line.At + line.Side, 0);                 // the lane on the side of the house drives this way
        float heading = MathF.Atan2((float)(by - ay), (float)(bx - ax));
        Assert.True(Vector2.Distance(home.Stop, CityGame.Start.Position) < .5f, $"parents_house stops at {home.Stop.X:0.0}, {home.Stop.Y:0.0}, and its lane heads {heading:0.000}");
        Assert.True(MathF.Abs(MathF.IEEERemainder(heading - CityGame.Start.Heading, MathF.Tau)) < .02f, $"its lane heads {heading:0.000}");
    }
}
