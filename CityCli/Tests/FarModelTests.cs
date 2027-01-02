using CityCelTest;
using CityGen;
using Microsoft.Xna.Framework;
using Xunit;

namespace CityCli.Tests;

public class FarModelTests
{
    /// <summary>The panes of a model at night: for each corner that looks to a side where it is, the number that says whether its room is lit, and what kind of pane it is.</summary>
    static (Vector3 At, byte Room, byte Kind)[] Panes(string model)
    {
        var file = new MeshFile(CityFiles.Model(model), Folder.Materials);
        NightPaint.Tag(model, file);
        bool[] panes = file.Are("glassdark", "glass", "towerglass");
        // corner by corner: a tower has more panes than numbers, so that two of them far apart share one
        return file.Corners.Where((c, i) => panes[file.Of[i]] && !Palette.IsReflection(c) && MathF.Round(c.Normal.ToVector4().Z) == 0).Select(c => (c.Position, c.Mid.A, c.Shade.A)).Distinct().ToArray();
    }

    /// <summary>A window that is lit at night stays lit when its building changes to the far model at 250 m, and a dark one dark: both number their rooms in the same way.</summary>
    [Theory]
    [InlineData("zakkyo_56x9")]
    [InlineData("ramen")]
    [InlineData("pencil")]
    [InlineData("shop_book_56")]
    [InlineData("shop_fish_48")]
    [InlineData("office_120x16a")]
    [InlineData("office_160x16b")]
    [InlineData("office_120x16c")]
    [InlineData("machiya_64")]
    [InlineData("sangai")]
    [InlineData("kurashop")]
    [InlineData("tsumairi")]
    [InlineData("hiraya")]
    [InlineData("apartment_120x4")]
    [InlineData("house_74")]
    [InlineData("townhouse")]
    [InlineData("home_74")]                  // made in code from the house, and so is its far model from the far house
    [InlineData("rowhome")]
    public void A_window_has_the_same_room_from_afar(string model)
    {
        CityFiles.FindRoot();
        var (near, far) = (Panes(model), Panes("far_" + model));
        Assert.NotEmpty(far);
        var other = far.Select(f => (Far: f, Near: near.Where(n => Vector3.DistanceSquared(n.At, f.At) < .25f * .25f).ToArray())).ToArray();
        Assert.Empty(other.Where(o => !o.Near.Any(n => n.Room == o.Far.Room && n.Kind == o.Far.Kind)).Select(o => $"{o.Far.At}: room {o.Far.Room} kind {o.Far.Kind}, near {string.Join(" ", o.Near.Select(n => $"{n.Room}/{n.Kind}"))}"));
    }

    /// <summary>The same for every building of the buildings folder that has a far model, so that a new one is looked at too.</summary>
    [Fact]
    public void A_window_of_each_of_our_own_buildings_has_the_same_room_from_afar()
    {
        CityFiles.FindRoot();
        Catalog.Use(BuildingType.Load(CityFiles.Buildings));
        var wrong = new List<string>();
        foreach (var type in Catalog.Own.Where(t => t.Far && File.Exists(CityFiles.Model("far_" + t.Name))).Select(t => t.Name).Order(StringComparer.Ordinal))
        {
            var (near, far) = (Panes(type), Panes("far_" + type));
            int off = far.Count(f => !near.Any(n => Vector3.DistanceSquared(n.At, f.At) < .25f * .25f && n.Room == f.Room && n.Kind == f.Kind));
            if (off > 0) wrong.Add($"{type}: {off} of {far.Length} corners of panes");
        }
        // these two join or halve their windows from afar, so some of their rooms go on or off at 250 m: few copies, and theirs to change
        Assert.Equal(["grandinn", "terraces"], wrong.Select(w => w.Split(':')[0]));
    }

    /// <summary>A large town far away drew its shop fronts, zakkyo, ramen and blade signs in full, 15 million triangles from the road into it (issue 53). Loaded as the game does, and counted as a picture does.</summary>
    [Theory]
    [InlineData("zakkyo_56x9", 2)]
    [InlineData("zakkyo_66x9", 2)]
    [InlineData("ramen", 4)]
    [InlineData("blade_歯科", 10)]
    [InlineData("blade_カラオケ", 10)]
    [InlineData("shop_book_56", 3)]
    public void What_a_large_town_has_hundreds_of_is_drawn_lighter_from_250_m(string piece, int times)
    {
        CityFiles.FindRoot();
        using var models = new PieceModels(null, Folder.Materials);
        foreach (var _ in models.Load(piece)) { }
        var (model, far, _, _) = models[piece];
        if (Fronts.Is(piece)) (model, far) = models.Fronts().Last(f => f != null)![0] is var all ? (all.Model, all.Far) : default;       // all fronts share one model
        var batch = new Batch(model, [new Copy(new Vector4(1, 2, 0, 0))], true) { Far = far };
        batch.FindLevels(1000);
        for (int level = CelRenderer.FarBand; level < CelRenderer.LineBands.Length; level++)
            Assert.True(batch.LodTriangles[level] > 0 && batch.LodTriangles[level] * times <= model.Triangles, $"level {level}: {batch.LodTriangles[level]} of {model.Triangles} triangles");
    }

    /// <summary>Why a kind of building that fills streets has no far model. Every other kind has one, so a town of thousands of houses draws them in full only within 250 m.</summary>
    static readonly Dictionary<string, string> LeftOut = new()
    {
        ["konbini"] = "one or two in a town",
        ["warehouse"] = "only at a harbor, some dozens",
        ["yard"] = "no model",
        ["farm"] = "no model of its own: its house and its storehouse have theirs",
        ["bathhouse"] = "one or two in a town",
        ["ryokan"] = "a few in a street of inns",
        ["hotspring"] = "one in a town",
    };

    /// <summary>Row houses and homes had no far models, and the largest town drew 15 million triangles from the road into it.</summary>
    [Fact]
    public void Every_kind_of_house_that_fills_streets_has_a_far_model()
    {
        CityFiles.FindRoot();
        Catalog.Use(BuildingType.Load(CityFiles.Buildings));
        var without = Plan.LotTypes.Select(t => t.Name).Concat(["home_74", "rowhome", "trade_そば_手打そば"]).Where(t => !CityFiles.HasFar(t)).ToArray();
        Assert.Equal(LeftOut.Keys.Order(), without.Order());
    }

    /// <summary>The homes of a street are made in code, from the files of house and townhouse: a town that has only such homes needs those files, near and far.</summary>
    [Fact]
    public void A_town_of_homes_alone_has_the_models_that_its_far_homes_are_made_from()
    {
        using var f = new Folder("hub Alpha A町 at 100,50\nroad Main main 0,0 -> 120,0\nroad Side street 60,0 -> 60,80\narea houses 0,0 -> 120,80 homes=suburb house=1 townhouse=1");
        var pieces = CityFiles.Pieces(City.Build());
        Assert.Contains(pieces, p => p.StartsWith("home_"));
        Assert.Contains("rowhome", pieces);
        foreach (var home in pieces.Where(p => Catalog.Kind(p) is "home" or "rowhome"))
        {
            Assert.Contains("far_" + home, pieces);
            Assert.Contains(home == "rowhome" ? "far_townhouse" : "far_house" + home[4..], pieces);
            Assert.Empty(CityFiles.ToExport(["far_" + home]));                  // no file, and none is asked for
            var (near, far) = (new MeshFile(CityFiles.Model(home), Folder.Materials), new MeshFile(CityFiles.Model("far_" + home), Folder.Materials));
            Assert.InRange(far.Index.Length, 300, near.Index.Length / 3);
        }
    }
}
