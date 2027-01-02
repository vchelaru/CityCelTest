using CityCelTest;
using Microsoft.Xna.Framework;
using Xunit;
using Flat = System.Numerics.Vector2;

namespace CityCli.Tests;

/// <summary>Models with the same outlines share the draws of them (LineKin). No graphics.</summary>
public class LineKinTests
{
    static CelModel Model(string name) => new(null, CityFiles.Model(name), Folder.Materials);
    static Batch Standing(string name, float x, bool moves = false, int copies = 3) =>
        new(Model(name), Enumerable.Range(0, copies).Select(i => new Copy(new Vector4(x + 4 * i, 3 + i % 5, 0, 0))).ToArray(), true, moves, part: true) { Far = CityFiles.HasFar(name) ? Model("far_" + name) : null };

    /// <summary>Into Watase every word of the blade signs took a draw of outlines, 12 in a view and 16 in the mirror, though letters have no outlines.</summary>
    [Fact]
    public void Signs_that_differ_in_their_letters_and_machines_that_differ_in_their_color_are_one_draw_of_outlines()
    {
        CityFiles.FindRoot();
        Batch[] all = [Standing("blade_歯科", 0), Standing("pole_a", 5), Standing("blade_カラオケ", 10), Standing("vending_red", 15), Standing("vending_blue", 20), Standing("blade_寿司", 25), Standing("blade_内科", 30, moves: true)];
        Assert.Equal(all[0].Model.LineShape, all[2].Model.LineShape);
        Assert.NotEqual(all[0].Model.LineShape, all[1].Model.LineShape);
        FarKin.Join(all);
        Assert.Equal(3, LineKin.Join(all));
        Assert.Equal([all[0], all[2], all[5]], all.Single(b => b.Model.Name.StartsWith("blade") && b.Outlined is { Length: > 0 }).Outlined!.OrderBy(b => Array.IndexOf(all, b)));
        Assert.Equal(2, all.Count(b => b.Model.Name.StartsWith("blade") && b.Outlined is { Length: 0 }));
        Assert.Equal(2, all[3].Outlined!.Length + all[4].Outlined!.Length);
        Assert.Null(all[1].Outlined);
        Assert.Null(all[6].Outlined);                                       // what moves may get another model at any time
    }

    /// <summary>The yellow lamp came from Blender with corners that lay .00005 mm beside those of the red and the blue one, and took its own draws of outlines and shadows. Remade, it gets the numbers of light_blue again.</summary>
    [Theory, InlineData("24"), InlineData("36")]
    public void The_three_lamps_of_a_traffic_light_have_one_shape(string size)
    {
        CityFiles.FindRoot();
        var all = Array.ConvertAll(new[] { "red", "yellow", "blue" }, c => Model($"light_{c}_{size}"));
        Assert.Single(all.Select(m => (m.LineShape, m.CasterShape)).Distinct());
    }

    /// <summary>The one that draws for all has the copies of all in view, level by level, also when none of its own is in view. The solid parts stay with each batch.</summary>
    [Fact]
    public void The_first_of_them_draws_the_outlines_of_the_copies_of_all_in_view()
    {
        CityFiles.FindRoot();
        Batch[] Made() => [Standing("vending_red", 30), Standing("pole_a", 5), Standing("vending_blue", -4000, copies: 2), Standing("vending_blue", 20, copies: 40)];
        var origin = new Flat(2048, 1024);
        var look = DrawCount.Look(new Vector3(-20, 0, 2), new Vector3(100, 0, 1), origin);
        List<string> Lines(Batch[] batches, out int draws)
        {
            foreach (var b in batches) b.From = origin;
            var culling = new Culling();
            culling.MakeRoom(batches.Sum(b => b.Places.Length));
            culling.Find(batches, look, null, null);
            draws = DrawCount.Of(batches, look);
            var lines = new List<string>();
            foreach (var b in batches)
            {
                if (b.Outlined is { Length: 0 }) continue;
                var (starts, copies) = b.Outlined == null ? (b.ViewStart, b.ViewCount) : (b.LineStart, b.LineCount);
                for (int k = 0; k < CelRenderer.LineBands.Length; k++)
                    foreach (var c in culling.Places.AsSpan(starts[k], copies[k])) lines.Add($"{b.At(k).LineShape} {b.LodEdges[k]} level {k}: {c.Place} {c.Paint} {c.Lean}");
            }
            lines.Sort(StringComparer.Ordinal);
            return lines;
        }
        var apart = Lines(Made(), out int before);
        var joined = Made();
        Assert.Equal(2, LineKin.Join(joined));
        var together = Lines(joined, out int after);

        Assert.NotEmpty(apart);
        Assert.Equal(apart, together);                                      // the same edges at the same places
        Assert.Equal(before - 1, after);                                    // the red ones and the blue ones had a draw of outlines each
        // the one with the first name draws, and none of its own two copies is in view
        var first = joined.Single(b => b.Outlined is { Length: > 0 });
        Assert.Equal("vending_blue", first.Model.Name);
        Assert.Equal(2, first.Places.Length);
        Assert.Equal(0, first.ViewCount.Sum());
        Assert.True(first.LineCount.Sum() > 20, $"{first.LineCount.Sum()}");
    }
}
