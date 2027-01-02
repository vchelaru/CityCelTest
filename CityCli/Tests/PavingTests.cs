using CityCelTest;
using CityGen;
using Microsoft.Xna.Framework;
using Xunit;

namespace CityCli.Tests;

public class PavingTests
{
    static CelModel Ground(params Action<Layout.Section>[] lay)
    {
        var hub = new Layout { Bounds = new(-50, -50, 50, 50) };
        foreach (var l in lay) l(hub.Add("lot"));
        return new CityMesh(new Region { Plan = new(), Land = new Layout { Bounds = new(0, 0, 1, 1) } }, Folder.Materials).Ground(null, hub).Single(m => m != null)!;
    }

    static Action<Layout.Section> Lot(string kind, double x, double turn) => s => s.Marks.Add(Mark.On(kind, Plot.At(new(-10, -10, 10, 10), x, 0, turn)));

    /// <summary>Beside a street that bends, a lot lies over the sidewalk in front of it, and lots lie over each other's edges. With one height and one lift the two colors show through each other.</summary>
    [Fact]
    public void Paving_of_two_colors_never_lies_in_one_plane()
    {
        string[] kinds = { "pave_sidewalk", "pave_sand", "pave_concrete", "pave_stone", "pave_asphalt" };
        var walk = new Strip("pave_sidewalk", new CityGen.Curve([(-30, 0), (30, 0)], (1, 0), (1, 0)), 0, 60, -2, 2, -2, 2);
        foreach (double turn in new[] { 0, 25 })
            foreach (var kind in kinds)
            {
                Assert.False(Ground(s => s.Strips.Add(walk), Lot(kind, 0, turn)).Overlaps(.0025f), $"{kind} on a sidewalk that bends, turned by {turn}");
                foreach (var other in kinds) Assert.False(Ground(Lot(other, 5, 0), Lot(kind, 0, turn)).Overlaps(.0025f), $"{kind} on {other}, turned by {turn}");
            }
    }

    /// <summary>Paving is as high as the curb. One that isn't turned, such as a plaza, was laid whole over a road that bends through it (mark 142).</summary>
    [Fact]
    public void Paving_that_is_not_turned_leaves_a_curved_road_free()
    {
        var road = new Strip("road", new CityGen.Curve([(-30, -30), (30, 30)], (1, 1), (1, 1)), 0, 80, -4, 4, -4, 4);
        foreach (var kind in new[] { "pave_sidewalk", "pave_sand", "pave_concrete", "pave_stone", "pave_asphalt" })
        {
            var hub = new Layout { Bounds = new(-50, -50, 50, 50) };
            hub.Add("street").Strips.Add(road);
            hub.Add("plaza -20,-20").Marks.Add(new(kind, new Rect(-20, -20, 20, 20)));
            var batches = new[] { new Batch(new CityMesh(new Region { Plan = new(), Land = new Layout { Bounds = new(0, 0, 1, 1) }, Hubs = { hub } }, Folder.Materials).Ground(null, hub).Single(m => m != null)!, [default], true) };
            float Top(float x, float y) => ZMark.Find(batches, new(x, y, 5), -Vector3.UnitZ)!.At.Z;
            Assert.True(Top(3, 2) < .05f, $"{kind} lies on the road");
            Assert.True(Top(-12, 12) > .1f, $"{kind} is missing beside the road");
            Assert.Contains($"{kind} of plaza -20,-20", ZMark.Lies(new(3, 2, 0), [hub]));
            Assert.Contains("road along a curve of street", ZMark.Lies(new(3, 2, 0), [hub]));
            Assert.Equal("", ZMark.Lies(new(40, -40, 0), [hub]));
        }
    }

    /// <summary>What two surfaces fight is in the mark itself.</summary>
    [Fact]
    public void A_mark_names_all_surfaces_that_lie_there()
    {
        var batches = new[] { new Batch(Ground(Lot("pave_sidewalk", 5, 0), Lot("pave_concrete", 0, 25)), [default], true) };
        string Under(float x) => ZMark.Find(batches, new(x, 0, 5), -Vector3.UnitZ) is var hit ? ZMark.Faces(batches, new(x, 0, 5), -Vector3.UnitZ, hit, Folder.Materials) : "";
        Assert.Equal(", surfaces: concrete of ground or rail +0 mm lift 17 mm; grass of ground or rail +0 mm lift 0 mm; sidewalk of ground or rail +0 mm lift 11 mm", Under(3));
        Assert.Equal(", surfaces: grass of ground or rail +0 mm lift 0 mm", Under(30));
        Assert.Equal("", ZMark.Faces(batches, new(0, 0, 5), Vector3.UnitZ, null, Folder.Materials));
    }

    /// <summary>A face that is turned the wrong way is a hole in the picture, and the mark on it says so (mark 95).</summary>
    [Fact]
    public void A_mark_says_that_a_face_is_seen_from_its_back()
    {
        SolidVertex At(float x, float y, float z) => new() { Position = new(x, y, z), Normal = new(new(0, 0, 1, 0)) };
        // a wall whose front looks toward larger x
        var batches = new[] { new Batch(new CelModel(null, [At(2, -9, 0), At(2, 9, 0), At(2, 0, 2)], [0, 1, 2], []), [default], true) };
        string Back(float x, Vector3 way) => new Vector3(x, 0, 1) is var eye ? ZMark.Back(batches, eye, way, ZMark.Find(batches, eye, way), Folder.Materials) : "";
        Assert.Equal(", seen from its back, so not drawn: #000000 of ground or rail", Back(-3, Vector3.UnitX));
        Assert.Equal("", Back(7, -Vector3.UnitX));
        Assert.Equal("", Back(7, Vector3.UnitX));
    }

    /// <summary>A bright stripe that something shades, and a bank with the normal of a steeper one, are in the mark itself (mark 85).</summary>
    [Fact]
    public void A_mark_says_what_the_light_does_there()
    {
        SolidVertex At(float x, float y, float z) => new() { Position = new(x, y, z), Normal = new(new(0, 0, 1, 0)) };
        // level ground with a wall on it
        var model = new CelModel(null, [At(-9, -9, 0), At(9, -9, 0), At(9, 9, 0), At(2, -9, 0), At(2, 9, 0), At(2, 0, 2)], [0, 1, 2, 3, 4, 5], []);
        var batches = new[] { new Batch(model, [default], true) };
        var sun = Vector3.Normalize(new(1, 0, 1));
        string Light(float x, float y) => new Vector3(x, y, 5) is var eye ? ZMark.Light(batches, eye, -Vector3.UnitZ, ZMark.Find(batches, eye, -Vector3.UnitZ), sun) : "";
        Assert.Equal(", light: faces the sun 0.71, lies 0.71, before the sun: ground or rail after 0.71 m", Light(1.5f, 0));
        Assert.Equal(", light: faces the sun 0.71, lies 0.71, before the sun: nothing", Light(4, 0));
        Assert.Equal("", ZMark.Light(batches, new(0, 0, 5), Vector3.UnitZ, null, sun));
        var bank = new[] { new Batch(new CelModel(null, [At(-9, -9, 9), At(9, -9, -9), At(9, 9, -9)], [0, 1, 2], []), [default], true) };
        var above = new Vector3(3, -1, 9);
        Assert.StartsWith(", light: faces the sun 0.71, lies 1.00, ", ZMark.Light(bank, above, -Vector3.UnitZ, ZMark.Find(bank, above, -Vector3.UnitZ), sun));
    }
}
