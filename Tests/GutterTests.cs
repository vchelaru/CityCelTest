using CityGen;
using Xunit;

/// <summary>The gutters of old streets where two roads without a raised sidewalk meet: at a right angle, at an angle, and where one of them ends.</summary>
public class GutterTests
{
    const string Text = """
        hub Kado 角 at 0,0 seed=3
        road Omote main 0,0 -> 200,0
        road Furui old 0,60 -> 200,60
        road Naname old 40,0 -> 160,120
        road Hasu old 150,60 -> 180,110
        road Tate old 30,0 -> 30,60
        road Shizuka quiet 185,0 -> 185,60
        """;
    static readonly Region Region = RegionBuilder.Build(RegionPlan.Parse(Text));
    static readonly Layout Town = Region.Hubs[0];
    static List<Road> Roads => Region.Plan.Hubs[0].Roads;

    /// <summary>The corners of every piece of gutter of a road.</summary>
    static List<(double X, double Y)> Gutter(Road r)
    {
        var s = Town.Sections.Single(s => s.Title == $"road {r.Name}");
        return s.Strips.Where(t => t.Kind is "gutter" or "gutter_edge").SelectMany(t => t.Quads()).SelectMany(q => q)
            .Concat(s.Marks.Where(m => m.Kind is "gutter" or "gutter_edge").SelectMany(m => new[] { (m.Area.X0, m.Area.Y0), (m.Area.X1, m.Area.Y0), (m.Area.X1, m.Area.Y1), (m.Area.X0, m.Area.Y1) })).ToList();
    }

    /// <summary>
    /// A gutter ran on to the carriageway of the road it met, a meter into that one's asphalt and through its gutter, where stone and gutter then lay in one plane,
    /// and farther on the sharp side of a road that arrives at an angle.
    /// </summary>
    [Fact]
    public void A_gutter_ends_at_the_asphalt_of_the_road_it_meets()
    {
        var old = Roads.Where(r => r.Class == "old").ToList();
        Assert.All(old, r => Assert.True(Gutter(r).Count >= 24, $"{r.Name} has no gutter"));
        foreach (var r in old)
            foreach (var o in Roads.Where(o => o != r && o.Flush))
                foreach (var (x, y) in Gutter(r))
                    Assert.False(o.Locate(x, y, out double u, out double off) && Math.Abs(off) < o.Half + o.Walk - .02,
                        FormattableString.Invariant($"the gutter of {r.Name} lies on {o.Name} at {x:0.0},{y:0.0}, {o.Half + o.Walk - Math.Abs(off):0.00} m inside its asphalt"));
    }

    /// <summary>It is not just shorter: at each of the four corners where two old streets cross, the gutters of both come up to the corner of the block.</summary>
    [Fact]
    public void And_comes_up_to_the_corner_of_the_block()
    {
        var (r, o) = (Roads.Single(r => r.Name == "Furui"), Roads.Single(r => r.Name == "Naname"));
        var c = new Crossings(Region.Plan.Hubs[0])[r].Single(c => c.Other == o);
        foreach (int i in new[] { -1, 1 })
            foreach (int k in new[] { -1, 1 })
            {
                var (u, _) = Crossings.Where(r, i * 3.5, o, k * 3.5, c.U, c.V);
                var (x, y) = r.At(u, i * 3.5);
                foreach (var road in new[] { r, o })
                    Assert.True(Gutter(road).Min(p => Math.Abs(p.X - x) + Math.Abs(p.Y - y)) < 1, FormattableString.Invariant($"the gutter of {road.Name} ends {Gutter(road).Min(p => Math.Abs(p.X - x) + Math.Abs(p.Y - y)):0.0} m from the corner at {x:0.0},{y:0.0}"));
            }
    }
}
