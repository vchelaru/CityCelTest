using CityCelTest;
using Microsoft.Xna.Framework;
using Xunit;

namespace CityCli.Tests;

/// <summary>The model that all shop fronts share, unfolded as OfFront in Cel.fx does it.</summary>
public class FrontsTests
{
    static readonly Lazy<(Fronts.Joined[] Joined, CelModel[] Own, Vector4[] Paints)> All = new(() => Make());
    static (Fronts.Joined[] Joined, CelModel[] Own, Vector4[] Paints) Make(string without = "none")
    {
        CityFiles.FindRoot();
        var palette = new Palette(CityFiles.Materials);
        var own = Directory.GetFiles(CityFiles.Models, "shop_*.mesh").Where(f => !Path.GetFileName(f).StartsWith(without)).Select(f => new CelModel(null, f, palette)).ToArray();
        return (Fronts.Make(null, palette, own).OfType<Fronts.Joined>().ToArray(), own, palette.Paints);
    }

    /// <summary>Where a corner is in the front of a copy, or null when it isn't in it.</summary>
    static Vector3? Unfold(Vector3 v, Fronts.Front of)
    {
        int own = (int)of.Paint.X / 1000, part = (int)MathF.Floor((v.Z + .25f) / 4), kind = part % 9, width = part / 9 % 4, moves = part / 36;
        if (kind != 0 && kind != own % 9 || width != 0 && width != own / 9) return null;
        return new(v.X + (moves == 0 ? 0 : moves == 1 ? -.2f : -.42f) * of.Width, v.Y, v.Z - part * 4);
    }

    static string Say(Vector3 p) => FormattableString.Invariant($"{MathF.Round(p.X * 200)} {MathF.Round(p.Y * 200)} {MathF.Round(p.Z * 200)}").Replace("-0 ", "0 ");

    /// <summary>What is seen of a corner, in the paints of the copy: its colors, and what tells the shader what it is.</summary>
    static string Look(SolidVertex v, Vector4 paint, Vector4[] paints)
    {
        var (light, mid, shade) = (new Color(v.Light, 255), new Color(v.Mid, 255), new Color(v.Shade, 255));
        int slot = v.Mid.A, number = (int)(slot == 1 ? paint.X % 1000 : slot == 2 ? paint.Y : paint.Z) - 1;
        if (slot is > 0 and < 4) (light, mid, shade) = (new(paints[number * 3]), new(paints[number * 3 + 1]), new(paints[number * 3 + 2]));
        return $"{light.PackedValue:x} {mid.PackedValue:x} {shade.PackedValue:x} {v.Light.A} {(slot < 4 ? 255 : slot)} {v.Shade.A} {v.Normal.PackedValue:x}";
    }

    static void Same(string piece, IEnumerable<string> expected, IEnumerable<string> found, int rounded = 50)
    {
        List<string> e = expected.Order(StringComparer.Ordinal).ToList(), f = found.Order(StringComparer.Ordinal).ToList();
        Assert.True(e.Count > 50, $"{piece}: {e.Count}");
        // where a place lies between two steps of the rounding, either may come out
        int wrong = e.Except(f).Count() + f.Except(e).Count();
        Assert.True(e.Count == f.Count && wrong <= (rounded == 0 ? 0 : e.Count / rounded), $"{piece}: {wrong} differ of {e.Count} and {f.Count}, as {e.Except(f).FirstOrDefault()}");
    }

    /// <summary>without: a town loads only the fronts that it has. A kind that is missing at one width stopped the game.</summary>
    [Theory]
    [InlineData("none")]
    [InlineData("the last")]
    public void Each_front_has_its_own_triangles_colors_lights_and_lines_in_the_model_that_all_share(string without)
    {
        var (joined, own, paints) = without == "none" ? All.Value : Make(Path.GetFileNameWithoutExtension(Directory.GetFiles(CityFiles.Models, "shop_*.mesh").Order().Last()));
        Assert.Equal(own.Length, joined.Sum(j => j.Pieces.Length));
        Assert.Equal(2, joined.Length);
        foreach (var j in joined)
            for (int i = 0; i < j.Pieces.Length; i++)
            {
                var (m, of) = (own.Single(o => o.Name == j.Pieces[i]), j.Of[i]);
                Same(m.Name + " looks", Enumerable.Range(0, m.Triangles).Select(t => string.Join(", ", Enumerable.Range(0, 3).Select(k => m.Corners[m.Corner(t, k)]).Select(c => Look(c, default, paints)))),
                    Whole(j.Model).Select(t => string.Join(", ", t.Select(c => Look(c, of.Paint, paints)))), 0);
                Same(m.Name + " places", Enumerable.Range(0, m.Triangles).Select(t => string.Join(", ", Enumerable.Range(0, 3).Select(k => Say(m.Corners[m.Corner(t, k)].Position)))),
                    Whole(j.Model).Select(t => string.Join(", ", t.Select(c => Say(Unfold(c.Position, of)!.Value)))));
                Same(m.Name + " lines", m.Ink.Select(e => $"{Say(e.A)} {Say(e.B)} {e.Size:F2}"), j.Model.Ink.Where(e => Unfold(e.A, of) != null).Select(e => $"{Say(Unfold(e.A, of)!.Value)} {Say(Unfold(e.B, of)!.Value)} {e.Size:F2}"));

                IEnumerable<SolidVertex[]> Whole(CelModel all) => Enumerable.Range(0, all.Triangles).Select(t => Enumerable.Range(0, 3).Select(k => all.Corners[all.Corner(t, k)]).ToArray()).Where(t => Unfold(t[0].Position, of) != null);
            }
    }

    /// <summary>What is folded away costs the graphics card time.</summary>
    [Fact]
    public void The_shared_models_have_few_triangles_that_a_front_does_not_need()
    {
        foreach (var j in All.Value.Joined)
        {
            Assert.InRange(j.Model.Triangles, 1000, 4900);      // 3287 without the pizza front, whose letters add 1477 where a town has it. Its flag is loose, as every shop's (issue 120)
            Assert.InRange(j.Model.CastersFrom(0), 100, 2200);
            Assert.True(j.Model.EdgesFrom(0) < 2150, $"{j.Model.EdgesFrom(0)} lines");      // 2101 with the pizza front
        }
    }

    /// <summary>A town loads only the fronts that it has, and few of them leave fewer than three paints to the copies. The far models stopped the game then.</summary>
    [Theory]
    [InlineData("shop_bakery_48")]
    [InlineData("shop_bakery_")]
    [InlineData("shop_b")]
    [InlineData("shop_")]
    public void Far_fronts_are_made_of_any_fronts_that_a_town_has(string only)
    {
        CityFiles.FindRoot();
        var palette = new Palette(CityFiles.Materials);
        var own = Directory.GetFiles(CityFiles.Models, only + "*.mesh").Select(f => new CelModel(null, f, palette)).ToArray();
        var joined = Fronts.Make(null, palette, own, m => new CelModel(null, CityFiles.Model("far_" + m.Name), palette)).OfType<Fronts.Joined>().ToArray();
        Assert.Equal(own.Length, joined.Sum(j => j.Pieces.Length));
        foreach (var j in joined)
            for (int i = 0; i < j.Pieces.Length; i++)
            {
                var (m, of) = (new CelModel(null, CityFiles.Model("far_" + j.Pieces[i]), palette), j.Of[i]);
                Same(m.Name + " looks", Enumerable.Range(0, m.Triangles).Select(t => string.Join(", ", Enumerable.Range(0, 3).Select(k => Look(m.Corners[m.Corner(t, k)], default, palette.Paints)))),
                    Enumerable.Range(0, j.Far!.Triangles).Select(t => Enumerable.Range(0, 3).Select(k => j.Far.Corners[j.Far.Corner(t, k)]).ToArray()).Where(t => Unfold(t[0].Position, of) != null)
                        .Select(t => string.Join(", ", t.Select(c => Look(c, of.Paint, palette.Paints)))), 0);
            }
    }
}
