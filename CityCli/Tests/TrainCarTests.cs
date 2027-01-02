using CityCelTest;
using CityGen;
using Xunit;

/// <summary>The models of the trains.</summary>
public class TrainCarTests
{
    public static TheoryData<string> Models => new(TrainKind.All.SelectMany(k => k.Cars).Select(c => c.Model).Distinct());

    /// <summary>A car without a model is a gray box. One that is too long runs into the next, and one at another height floats over the rails.</summary>
    [Theory, MemberData(nameof(Models))]
    public void A_car_has_a_model_that_fits_into_its_train(string name)
    {
        var car = TrainKind.All.SelectMany(k => k.Cars).First(c => c.Model == name);
        Assert.True(File.Exists(CityFiles.Model(name)), $"no model of {name}");
        var at = new MeshFile(CityFiles.Model(name), new Palette(CityFiles.Materials)).Corners.Select(c => c.Position).ToArray();
        Assert.InRange(Math.Max(-at.Min(p => p.X), at.Max(p => p.X)), car.Half - .8, car.Half);
        Assert.InRange(at.Max(p => Math.Abs(p.Y)), 1.2, 1.5);
        Assert.InRange(at.Min(p => p.Z), .2, .3);
        // wheels are where it stands on the rails
        Assert.Contains(at, p => p.Z < .3 && Math.Abs(p.X - car.Axle) < 1.5);
        Assert.Contains(at, p => p.Z < .3 && Math.Abs(p.X + car.Axle) < 1.5);
    }

    /// <summary>A freight train is solid as long as it looks, whatever its wagons carry.</summary>
    [Fact]
    public void Wagons_with_other_loads_are_one_kind_of_body()
    {
        var wagons = TrainKind.All.Single(k => k.Name == "freight").Cars.Where(c => Catalog.Kind(c.Model) == "flatcar").ToArray();
        Assert.True(wagons.Select(c => c.Model).Distinct().Count() > 1);
        Assert.Single(Traffic.TrainBodies.Kinds, k => k.Name == "flatcar");
        Assert.DoesNotContain(Traffic.TrainBodies.Kinds, k => k.Name.StartsWith("flatcar_"));
    }

    /// <summary>A train over the land is seen from both sides.</summary>
    [Theory]
    [InlineData("traincar"), InlineData("traincar_front"), InlineData("locomotive"), InlineData("flatcar_1"), InlineData("flatcar_2"), InlineData("flatcar_3")]
    public void A_car_looks_the_same_from_both_sides(string name)
    {
        var mesh = new MeshFile(CityFiles.Model(name), new Palette(CityFiles.Materials));
        // what lies farther out than its plain walls: doors, windows and the like
        float beyond = Catalog.Kind(name) switch { "traincar" => 1.3f, "locomotive" => 1.01f, _ => 1.19f };
        int On(int side) => Enumerable.Range(0, mesh.Index.Length / 3).Count(t => Enumerable.Range(t * 3, 3).All(k => mesh.Corners[mesh.Index[k]].Position.Y * side > beyond));
        Assert.True(On(-1) > 200);
        // the plain wall is there on both sides, and can be cut into triangles another way
        Assert.InRange(On(1) - On(-1), 0, 4);
    }
}
