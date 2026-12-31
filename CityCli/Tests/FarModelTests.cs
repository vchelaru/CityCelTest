using CityCelTest;
using Microsoft.Xna.Framework;
using Xunit;

namespace CityCli.Tests;

public class FarModelTests
{
    /// <summary>The panes of a model at night: for each its middle, the number that says whether its room is lit, and what kind of pane it is.</summary>
    static (Vector3 At, byte Room, byte Kind)[] Panes(string model)
    {
        var file = new MeshFile(CityFiles.Model(model), Folder.Materials);
        NightPaint.Tag(model, file);
        bool[] panes = file.Are("glassdark", "glass", "towerglass");
        return file.Corners.Select((c, i) => (c, i)).Where(c => panes[file.Of[c.i]] && !Palette.IsReflection(c.c)).GroupBy(c => (c.c.Mid.A, c.c.Shade.A))
            .SelectMany(g => g.GroupBy(c => (MathF.Round(c.c.Normal.ToVector4().X), MathF.Round(c.c.Normal.ToVector4().Y), MathF.Round(c.c.Normal.ToVector4().Z))).Where(side => side.Key.Item3 == 0))
            .Select(side => (BoundingBox.CreateFromPoints(side.Select(c => c.c.Position)) is var box ? (box.Min + box.Max) / 2 : default, side.First().c.Mid.A, side.First().c.Shade.A)).ToArray();
    }

    /// <summary>A window that is lit at night stays lit when its building changes to the far model at 250 m, and a dark one dark: both number their rooms in the same way.</summary>
    [Theory]
    [InlineData("zakkyo_56x9")]
    [InlineData("ramen")]
    [InlineData("pencil")]
    [InlineData("shop_book_56")]
    [InlineData("shop_fish_48")]
    public void A_window_has_the_same_room_from_afar(string model)
    {
        CityFiles.FindRoot();
        var (near, far) = (Panes(model), Panes("far_" + model));
        Assert.NotEmpty(far);
        var other = far.Select(f => (Far: f, Near: near.Where(n => Vector3.Distance(n.At, f.At) < .25f).ToArray())).ToArray();
        Assert.Empty(other.Where(o => !o.Near.Any(n => n.Room == o.Far.Room && n.Kind == o.Far.Kind)).Select(o => $"{o.Far.At}: room {o.Far.Room} kind {o.Far.Kind}, near {string.Join(" ", o.Near.Select(n => $"{n.Room}/{n.Kind}"))}"));
    }
}
