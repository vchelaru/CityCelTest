using CityCelTest;
using Xunit;

namespace CityCli.Tests;

/// <summary>Grass has the normal of the ground, so the headlights can't ask which way a blade faces: above the lamps all of it stayed dark.</summary>
[Collection("pictures")]
public class GrassLightTests
{
    [Theory]
    [InlineData("pampas", true)]
    [InlineData("far_pampas", true)]
    [InlineData("reeds", true)]
    [InlineData("konbini", false)]          // a wall keeps its dark side
    public void Only_blades_take_the_headlights_from_every_side(string model, bool all)
    {
        CityFiles.FindRoot();
        var file = new MeshFile(CityFiles.Model(model), Folder.Materials);
        NightPaint.Tag(model, file);
        int flat = file.Corners.Count(c => c.Shade.A == NightPaint.Flat);
        Assert.Equal(all ? file.Corners.Length : 0, flat);
    }
}
