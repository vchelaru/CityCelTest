using CityCli.Tests;
using CityCelTest;
using Xunit;

public class AlongsideTests
{
    /// <summary>Every 480 m of rails, bridges and tunnels were a model with a draw of their own: 60 of the 437 draws at Yatsuda north.</summary>
    [Fact]
    public void What_stands_along_a_road_is_a_model_for_four_pieces_with_a_section_each()
    {
        var region = TunnelMouthTests.Real.Value;
        var made = new CityMesh(region, Folder.Materials).Alongside(null).OfType<CelModel>().ToArray();
        var solid = made.Where(m => m.Triangles > 0).ToArray();
        Assert.InRange(solid.Length, 1, (int)region.Freeways.Sum(f => Math.Ceiling(f.Line.Length / 1920) + 1));
        Assert.All(solid, m => Assert.NotEmpty(m.Sections));
        Assert.Equal(solid.Sum(m => m.Triangles), solid.Sum(m => m.Sections.Sum(s => s.Count)));
        // a model's lines get fewer by the distance of the whole model, so each piece keeps its own
        Assert.All(solid, m => Assert.Equal(0, m.Outlines));
        Assert.True(made.Count(m => m.Triangles == 0 && m.Outlines > 0) > solid.Length);
    }
}
