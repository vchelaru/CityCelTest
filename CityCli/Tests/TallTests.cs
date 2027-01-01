using CityCelTest;
using CityGen;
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

    /// <summary>Each office of a town was a model of its own, 40 and more of a few copies each: 138 draws in the largest town. Now all heights of a width and a style are the one with 16 floors.</summary>
    [Theory, InlineData("office_120", "a"), InlineData("office_120", "b"), InlineData("office_120", "c"), InlineData("office_160", "a"), InlineData("office_160", "b"), InlineData("office_160", "c")]
    public void Offices_of_each_height_have_the_shape_the_colors_and_the_windows_of_their_own_model(string width, string style)
    {
        CityFiles.FindRoot();
        Assert.Equal($"{width}x16{style}", Tall.Model($"{width}x5{style}"));
        var tall = new CelModel(null, CityFiles.Model($"{width}x16{style}"), Folder.Materials);
        var names = Enumerable.Range(2, 14).Select(floors => $"{width}x{floors}{style}").Where(n => File.Exists(CityFiles.Model(n))).ToArray();
        Assert.NotEmpty(names);
        foreach (string name in names)
        {
            var own = new CelModel(null, CityFiles.Model(name), Folder.Materials);
            var lower = tall.Of(new Copy(default, new(1, 0, Tall.Lower(name), 0)));
            Assert.Equal(name, lower.Name);
            Assert.True(Vector3.Distance(own.Box.Min, lower.Box.Min) + Vector3.Distance(own.Box.Max, lower.Box.Max) < .001f, name);
            Assert.Equal(Triangles(own), Triangles(lower));
        }
    }

    /// <summary>All heights of a width and a style carry one firm's name, so two of them side by side read the same: check says where.</summary>
    [Fact]
    public void Offices_with_the_same_name_close_to_each_other_are_told()
    {
        Repeats.House At(string model, double x) => new(model, "", x, 0, model + " at " + x);
        Assert.NotEqual(Catalog.Firm("office_120x9a"), Catalog.Firm("office_120x9b"));
        Assert.Equal(Catalog.Firm("office_120x9a"), Catalog.Firm("office_120x14a"));
        Assert.Null(Catalog.Firm("zakkyo_56x5"));
        var pairs = Repeats.SameFirm([At("office_120x9a", 0), At("office_120x14a", 13), At("office_120x9b", 26), At("office_120x5a", 100), At("zakkyo_56x5", 20)]);
        var (a, b, firm) = Assert.Single(pairs);
        Assert.Equal(("office_120x9a at 0", "office_120x14a at 13", Catalog.Firm("office_120x9a")), (a.Spot, b.Spot, firm));
    }

    /// <summary>The board over an office's door is painted for each copy, in a color that its name draws, so that a street of them still differs.</summary>
    [Fact]
    public void Offices_of_one_model_have_boards_of_different_colors()
    {
        CityFiles.FindRoot();
        Assert.True(Enumerable.Range(5, 12).Select(floors => Tall.Board($"office_120x{floors}a")).Distinct().Count() >= 3);
        Assert.Null(Tall.Board("zakkyo_56x5"));
        var model = new MeshFile(CityFiles.Model("office_120x16a"), Folder.Materials);
        bool[] blue = model.Are("blue");
        Assert.Contains(model.Corners.Where((c, i) => blue[model.Of[i]]), c => c.Mid.A == 2);                // the second paint of a copy takes its place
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
