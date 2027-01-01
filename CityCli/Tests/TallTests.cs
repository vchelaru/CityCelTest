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

    /// <summary>The name of a building lies flat on its board, so its shadow would only cost draws, and it goes where the building becomes a box.</summary>
    [Fact]
    public async Task The_name_of_a_building_throws_no_shadow_and_goes_with_it()
    {
        CityFiles.FindRoot();
        var built = await new CitySource(CityFiles.CityTexts(), new Playground(Playground.InCity), new Countryside(Countryside.InCity)).Ask(0);
        var palette = new Palette(CityFiles.Materials);
        using var models = new PieceModels(null, palette);
        var scene = new SceneRegion(built, palette, models, null);
        int tenjin = built.Region.Plan.Hubs.FindIndex(h => h.Name == "Tenjin");
        var names = scene.Copies(tenjin).OfType<(string Piece, Batch Batch)>().Where(c => Catalog.Kind(c.Piece) == "lettering").ToArray();
        Assert.Equal(5, names.Length);                                      // one for each type, however many banks there are
        Assert.All(names, n => Assert.True(!n.Batch.CastsShadow && n.Batch.Until == FarTowns.From && n.Piece.Contains("天神"), n.Piece));
    }

    /// <summary>An office keeps the name and the colors of its board and its red mast, though all heights are copies of one model: the name and the mast stand on it as models of their own.</summary>
    [Fact]
    public void An_office_has_its_name_and_its_mast_as_models_of_their_own()
    {
        CityFiles.FindRoot();
        Piece[] town = [new("office_120x9a", 10, 20, 0, 90, "wall_gray"), new("office_160x14b", 50, 20, 0, 0, "wall_gray"), new("zakkyo_56x5", 80, 20, 0, 0)];
        var on = Tall.On(town, _ => 7).ToArray();
        Assert.Equal(["firm", "firm", "mast"], on.Select(p => Catalog.Kind(p.Name)).Order());
        var mast = on.Single(p => p.Name == Tall.Mast);
        Assert.Equal((50 + 16 * .14, 20 + 14.6 * .55, 4.6 + 13 * 3.3 + 3.4, 7.0), (mast.X, mast.Y, mast.Z, mast.Base!.Value), new Close());
        var name = on.First(p => Catalog.Kind(p.Name) == "firm");
        Assert.Equal((10.0, 20.0, 0.0, 90, 7.0), (name.X, name.Y, name.Z, name.Turn, name.Base!.Value));
        Assert.Single(name.Paint);                                          // its letters, which the copy paints
        // streets of offices differ in their names and colors, as when each had a model
        var many = Enumerable.Range(5, 12).SelectMany(f => new[] { "a", "b", "c" }.Select(s => $"office_120x{f}{s}")).ToArray();
        Assert.True(many.Select(p => Tall.NameOn(p)!.Value.Model).Distinct().Count() >= 6 && many.Select(Tall.Board).Distinct().Count() == 4);
        Assert.Null(Tall.Board("zakkyo_56x5"));
        Assert.True(CityFiles.HasFar(name.Name));
        Assert.Equal([1], new MeshFile(CityFiles.Model(name.Name), Folder.Materials).Corners.Select(c => (int)c.Mid.A).Distinct());
        var office = new MeshFile(CityFiles.Model("office_120x16a"), Folder.Materials);
        bool[] blue = office.Are("blue");
        Assert.Contains(office.Corners.Where((c, i) => blue[office.Of[i]]), c => c.Mid.A == 2);                // the board: the second paint of a copy takes its place
    }

    sealed class Close : IEqualityComparer<(double, double, double, double)>
    {
        public bool Equals((double, double, double, double) a, (double, double, double, double) b) => Math.Abs(a.Item1 - b.Item1) + Math.Abs(a.Item2 - b.Item2) + Math.Abs(a.Item3 - b.Item3) + Math.Abs(a.Item4 - b.Item4) < 1e-6;
        public int GetHashCode((double, double, double, double) a) => 0;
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
