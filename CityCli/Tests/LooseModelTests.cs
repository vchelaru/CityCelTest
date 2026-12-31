using CityCelTest;
using CityGen;
using Xunit;

namespace CityCli.Tests;

/// <summary>What stands loose before a house is a thing of its own, so the models of the house, the far one too, have nothing at that place.</summary>
public class LooseModelTests
{
    [Fact]
    public void No_house_has_a_bench_or_a_planter_in_its_model()
    {
        City.Open();
        Catalog.Use(BuildingType.Load(CityFiles.Buildings));
        var palette = new Palette(CityFiles.Materials);
        var houses = Catalog.Own.Select(t => t.Name).Concat(["machiya_54", "machiya_64", "machiya_74"]).Where(n => Catalog.Before(n).Any()).ToArray();
        Assert.True(houses.Length >= 5, string.Join(", ", houses));
        foreach (var house in houses)
            foreach (var model in CityFiles.HasFar(house) ? new[] { house, "far_" + house } : [house])
                foreach (var t in Catalog.Before(house))
                {
                    var area = Assert.Single(Catalog.Solids(t.Piece));
                    // the posts of its front stand out by up to 14 cm
                    Assert.DoesNotContain(new MeshFile(CityFiles.Model(model), palette).Corners, c => c.Position.Z < 1.2f && c.Position.Y < -.2f && Math.Abs(c.Position.X - t.X) < area.X1 + .15 && c.Position.Y > t.Y + area.Y0 - .1);
                }
    }
}
