using CityCelTest;
using Microsoft.Xna.Framework;
using Xunit;

namespace CityCli.Tests;

/// <summary>Buildings of all heights are drawn with the model of the highest. Each has a model of its own height too, which says how it should look.</summary>
public class TallTests
{
    /// <summary>With the color of every corner, and for the night the number of its window and the kind of its light.</summary>
    static List<string> Triangles(CelModel m) => Enumerable.Range(0, m.Triangles).Select(t => string.Join(" | ", Enumerable.Range(0, 3).Select(k => m.Corners[m.Corner(t, k)])
        .Select(c => FormattableString.Invariant($"{c.Position.X:F2} {c.Position.Y:F2} {c.Position.Z:F2} {c.Light} {c.Mid} {c.Shade}")).Order())).Order().ToList();

    [Theory, InlineData("zakkyo_48"), InlineData("zakkyo_56"), InlineData("zakkyo_66")]
    public void Each_height_has_the_shape_the_colors_and_the_windows_of_its_own_model(string width)
    {
        CityFiles.FindRoot();
        var tall = new CelModel(null, CityFiles.Model(Tall.Model(width + "x2")), Folder.Materials);
        foreach (int floors in Enumerable.Range(2, 8))
        {
            string name = width + "x" + floors;
            var own = new CelModel(null, CityFiles.Model(name), Folder.Materials);
            var copy = new Copy(default, new(1, 0, Tall.Lower(name), 0));
            var lower = tall.Of(copy);
            Assert.Equal(name, lower.Name);
            Assert.True(Vector3.Distance(own.Box.Min, lower.Box.Min) + Vector3.Distance(own.Box.Max, lower.Box.Max) < .001f, name);
            Assert.Equal(own.Reflections, lower.Reflections);
            Assert.Equal(Triangles(own), Triangles(lower));
            Assert.Equal(own.Walls.Length, lower.Walls.Length);
        }
    }
}

[Collection("pictures")]
public class TallPictureTests
{
    /// <summary>The shader takes the floors out, which only a picture shows.</summary>
    [Fact]
    public void A_lower_building_looks_as_with_a_model_of_its_own()
    {
        using var f = new Folder(Folder.Plan[..Folder.Plan.IndexOf("hub Beta")], here: false);
        var (text, code) = f.Draw("tall");
        Assert.True(code == 0, text);
        foreach (var l in text.Split('\n').Select(l => l.Split(' '))) Assert.True(int.Parse(l[0]) < 3 && int.Parse(l[1]) > 100, text);
    }
}
