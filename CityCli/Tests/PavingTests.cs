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
        string[] kinds = { "pave_sidewalk", "pave_sand", "pave_concrete", "pave_stone" };
        var walk = new Strip("pave_sidewalk", new CityGen.Curve([(-30, 0), (30, 0)], (1, 0), (1, 0)), 0, 60, -2, 2, -2, 2);
        foreach (double turn in new[] { 0, 25 })
            foreach (var kind in kinds)
            {
                Assert.False(Ground(s => s.Strips.Add(walk), Lot(kind, 0, turn)).Overlaps(.0025f), $"{kind} on a sidewalk that bends, turned by {turn}");
                foreach (var other in kinds) Assert.False(Ground(Lot(other, 5, 0), Lot(kind, 0, turn)).Overlaps(.0025f), $"{kind} on {other}, turned by {turn}");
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
}
