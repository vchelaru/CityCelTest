using System.Globalization;
using System.Text.RegularExpressions;
using CityCelTest;
using Xunit;

namespace CityCli.Tests;

public class FarShadowTests
{
    /// <summary>Only the last cascade casts with far models. Where another one shades them, the round full model sticks out of the coarse far one in dark patches.</summary>
    [Fact]
    public void Far_models_take_their_shadows_only_from_the_cascade_that_has_far_models()
    {
        var shader = File.ReadAllText(Path.Combine(Folder.Real, "Content", "Cel.fx"));
        var from = Regex.Match(shader, @"#define FarModels ([\d.]+)");
        Assert.True(from.Success);
        Assert.Equal(CelRenderer.LineBands[CelRenderer.FarBand - 1], float.Parse(from.Groups[1].Value, CultureInfo.InvariantCulture));
        Assert.Matches(@"if \(distance\(world, Eye\) < FarModels\) Prefer\(p\.xy, Cascades\[2\]", shader);
    }
}
