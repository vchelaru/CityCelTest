using CityGen;
using Xunit;

/// <summary>What stands beside the last house where two streets meet at an angle, on made-up ground.</summary>
public class CornerTests
{
    static Layout Town(string end, int seed = 4, string more = "") => CityBuilder.Build(Plan.Parse($"hub Alpha A at 0,0 seed={seed}\nroad Main street 0,-150 -> 0,150\nroad Side street 0,0 -> {end}\ncenter 0,0 dense=300 reach=400\narea shopping -200,-200 -> 200,200 zakkyo=1\n{more}"));
    static readonly Layout Angled = Town("120,95");
    static IEnumerable<Layout.Section> Corners(Layout town) => town.Sections.Where(s => s.Title.StartsWith("corner "));

    [Fact]
    public void An_angled_corner_is_filled()
    {
        var corners = Corners(Angled).ToList();
        Assert.InRange(corners.Count, 2, 4);
        // one where the wall reaches the sidewalk has room for paving only
        Assert.All(corners, s => Assert.True(s.Marks.Exists(m => m.Kind == "pave_sidewalk") || s.Pieces.Exists(p => p.Name == "hokora"), s.Title));
        Assert.Contains(corners, s => s.Pieces.Exists(p => p.Name.StartsWith("shop_") || p.Name.StartsWith("vending_") || p.Name == "hokora"));
    }

    [Fact]
    public void A_right_angle_keeps_its_corner_building() => Assert.Empty(Corners(Town("150,0")));

    [Fact]
    public void Nothing_in_the_triangle_stands_on_a_street()
    {
        var streets = Plan.Parse("hub Alpha A at 0,0\nroad Main street 0,-150 -> 0,150\nroad Side street 0,0 -> 120,95").Roads.SelectMany(r => r.Plots(r.A, r.B, -r.Half, r.Half)).ToList();
        foreach (var piece in Corners(Angled).SelectMany(s => s.Pieces))
            Assert.DoesNotContain(piece.Solids(), solid => streets.Any(s => s.Overlaps(solid)));
    }

    /// <summary>A round tree hid the lit entrance of the largest inn of Watase from the street that leads to it.</summary>
    [Fact]
    public void No_tree_in_the_triangle_hides_a_landmark_across_the_street()
    {
        int Trees(string more) => Enumerable.Range(1, 3).Sum(seed => Corners(Town("110,115", seed, more)).Sum(s => s.Pieces.Count(p => p.Name.StartsWith("tree_"))));
        Assert.True(Trees("") > 0);
        Assert.Equal(0, Trees("landmark shrine on Main at 8 west"));
    }
}
