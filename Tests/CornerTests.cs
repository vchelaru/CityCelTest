using CityGen;
using Xunit;

/// <summary>What stands beside the last house where two streets meet at an angle, on made-up ground.</summary>
public class CornerTests
{
    static Layout Town(string end) => CityBuilder.Build(Plan.Parse($"hub Alpha A at 0,0 seed=4\nroad Main street 0,-150 -> 0,150\nroad Side street 0,0 -> {end}\ncenter 0,0 dense=300 reach=400\narea shopping -200,-200 -> 200,200 zakkyo=1"));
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
}
