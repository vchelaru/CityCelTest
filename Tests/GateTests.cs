using CityGen;
using Xunit;

/// <summary>The arch where a town begins, on made-up ground.</summary>
public class GateTests
{
    static Piece Gate(string road, string way) => CityBuilder.Build(Plan.Parse($"hub Alpha A at 0,0\nroad Main main {road}\ngate Main at 20 {way} = ようこそ")).Sections.Single(s => s.Title == "gate Main/20").Pieces.Single();

    /// <summary>Its front faces those who come, on a road of any direction.</summary>
    [Theory]
    [InlineData("0,0 -> 0,200", "north"), InlineData("0,0 -> 200,0", "west"), InlineData("0,0 -> 90,60 -> 200,80", "ahead"), InlineData("0,0 -> 90,60 -> 200,80", "back")]
    public void It_faces_those_who_read_it(string points, string way)
    {
        var road = Plan.Parse($"hub Alpha A at 0,0\nroad Main main {points}").Roads[0];
        var gate = Gate(points, way);
        var (x, y) = road.At(20, 0);
        Assert.Equal((x, y), (gate.X, gate.Y));
        var (fx, fy) = Piece.Rotate(0, -1, gate.Turn);                      // its front
        var (wx, wy) = road.Way(20);
        Assert.InRange((fx * wx + fy * wy) * (way is "north" or "ahead" ? -1 : 1), .99, 1.01);
        Assert.True(gate.Solids().All(post => new[] { -6.0, 0, 6 }.All(off => road.At(20, off) is var (px, py) && !post.Contains(px, py))), "a post stands on the road");
    }

    [Theory]
    [InlineData("gate Main at 300 north = ようこそ", "no gate can stand at 300"), InlineData("gate Main at 20 left = ようこそ", "is not one of"), InlineData("gate Main at 20 north", "write it as")]
    public void A_wrong_line_says_what_to_change(string line, string why) =>
        Assert.Contains(why, Assert.Throws<PlanException>(() => Plan.Parse($"hub Alpha A at 0,0\nroad Main main 0,0 -> 0,200\n{line}")).Message);
}
