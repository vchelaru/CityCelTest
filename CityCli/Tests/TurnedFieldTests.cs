using CityCelTest;
using CityGen;
using Xunit;

namespace CityCli.Tests;

public class TurnedFieldTests
{
    /// <summary>The colors of the ground with one field on it.</summary>
    static HashSet<uint> Colors(string kind, double turn)
    {
        var hub = new Layout { Bounds = new(-50, -50, 50, 50) };
        hub.Add("field").Marks.Add(Mark.On(kind, Plot.At(new(-20, -10, 20, 10), 0, 0, turn)));
        var city = new CityMesh(new Region { Plan = new(), Land = new Layout { Bounds = new(0, 0, 1, 1) } }, Folder.Materials);
        return city.Ground(null, hub).Where(m => m != null).SelectMany(m => m!.Corners).Select(c => c.Mid.PackedValue).ToHashSet();
    }

    /// <summary>Beside a street that bends, a field has the crop and the rows of a straight one.</summary>
    [Theory]
    [InlineData("field_rice")]
    [InlineData("field_green")]
    [InlineData("field_wheat")]
    [InlineData("field_soil")]
    public void A_turned_field_has_the_colors_of_a_straight_one(string kind)
    {
        Assert.True(Colors(kind, 0).Count >= 3);
        Assert.Equal(Colors(kind, 0).Order(), Colors(kind, 25).Order());
    }
}
