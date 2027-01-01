using CityCelTest;
using CityGen;
using Microsoft.Xna.Framework;
using Xunit;
using Flat = System.Numerics.Vector2;

namespace CityCli.Tests;

/// <summary>Freeways and roads that begin at bent and angled roads, on the map of the game and on a small made-up land. The towns are those of Tests/bent_freeway.txt.</summary>
public class BentFreewayPlaceTests
{
    static readonly string Text = File.ReadAllText(Path.Combine(Folder.Real, "Tests", "bent_freeway.txt"));
    static readonly Region Region = RegionBuilder.Build(RegionPlan.Parse(Text));

    /// <summary>Both towns on slightly different heights, a freeway between them and a country road.</summary>
    static readonly Lazy<Region> OnLand = new(() =>
    {
        var plan = RegionPlan.Parse(string.Join('\n', Text.Split('\n').Where(l => !l.StartsWith("freeway "))) + "\nfreeway Migi x Kaede.Omote ahead -> Momiji.Naname back\nfreeway Hidari x Momiji.Naname ahead -> Kaede.Omote back");
        var folder = Kept.Folder;
        Kept.Folder = null;                                          // nothing of this land belongs among the files of the real one
        try
        {
            plan.Land = new Landscape(new Land("""
                coast 3000,-3000 3000,4000
                plain 3 30
                ravines 3000 1500 1500
                range Ridge x -2500,-2000,300,1500 -2500,3000,300,1500
                town Kaede x 0,0 20 -80,-80 230,200
                town Momiji x 0,900 32 -230,-180 90,140
                road Migi x freeway 5 0,0 420,600 -> 0,900
                road Hidari x country 6 0,900 within=300 -350,450 -> 0,0
                """));
            return RegionBuilder.Build(plan);
        }
        finally { Kept.Folder = folder; }
    });

    [Fact]
    public void The_map_shows_the_road_all_the_way_out()
    {
        var roads = CityMap.Shapes(Region).Where(s => s.On is CityMap.On.Ground or CityMap.On.Road or CityMap.On.Line).ToArray();
        foreach (var m in Region.Mouths)
            for (double s = -4; s < 14; s++)
                foreach (double off in new[] { -5.0, -2, 2, 5 })
                {
                    var (x, y) = m.Area.ToLand(s, off);
                    var top = roads.LastOrDefault(r => Math.Abs((x - r.X) * r.Way.X + (y - r.Y) * r.Way.Y) <= r.Length / 2 && Math.Abs((y - r.Y) * r.Way.X - (x - r.X) * r.Way.Y) <= r.Width / 2);
                    Assert.True(top.On != CityMap.On.Ground, $"{m.On.Plan.Name}, {s} m out, {off} aside: {top}");
                }
    }

    /// <summary>Where the freeway leads over a lot, the house goes. The paving in front of it lay across the road as a gray bar at the height of a curb.</summary>
    [Fact]
    public void No_paving_lies_on_the_freeway()
    {
        static string Town(string name, string at) => $"hub {name} {name} at {at}\nroad Omote main -160,-60 -> -80,-10 -> 0,0 -> 90,10 -> 170,60\nroad Hashi street 150,130 -> 170,60 -> 175,0\nroad Ura street 0,0 -> 10,80 -> 70,130 -> 150,130\n";
        var region = RegionBuilder.Build(RegionPlan.Parse(Town("A", "0,0") + Town("B", "1500,300") + "freeway F F A.Omote ahead -> B.Omote back"));
        int seen = 0;
        foreach (var r in new[] { region, Region })
            foreach (var hub in r.Hubs)
                foreach (var m in new CityMesh(r, Folder.Materials).Ground(null, hub).Where(m => m != null))
                    for (int i = 0; i < m!.Triangles; i++)
                    {
                        var (a, b, c) = (m.Corners[m.Corner(i)].Position, m.Corners[m.Corner(i, 1)].Position, m.Corners[m.Corner(i, 2)].Position);
                        if (Math.Min(a.Z, Math.Min(b.Z, c.Z)) < .1f || Math.Abs(Vector3.Cross(b - a, c - a).Z) < .02f) continue;       // the road itself, or a hairline between two cuts
                        seen++;
                        var p = (a + b + c) / 3;
                        Assert.False(r.Mouths.Exists(q => q.Area.Grow(-.1).Contains(p.X, p.Y)), $"{hub.Sections[0].Title}: something {p.Z:0.00} m high at {p.X:0.0},{p.Y:0.0}, where a freeway begins");
                        foreach (var f in r.Freeways) Assert.False(f.Line.Locate(p.X, p.Y, out double s, out double off) && Math.Abs(off) < f.HalfAt(s) - .1, $"{hub.Sections[0].Title}: something {p.Z:0.00} m high at {p.X:0.0},{p.Y:0.0}, {s:0} m along {f.Plan.Name}, {off:0.0} aside");
                    }
        Assert.True(seen > 100);
    }

    [Fact]
    public void The_list_of_changes_names_the_end() => Assert.Contains(Changes.Between(Region, OnLand.Value), c => c.Contains("Kaede.Omote ahead via") && c.Contains("Momiji.Naname back"));

    /// <summary>At the height of the town, out to where the road over the land begins, and from there on without a step.</summary>
    [Fact]
    public void On_a_land_the_road_leaves_the_town_without_a_step()
    {
        var region = OnLand.Value;
        var world = new World(region);
        Assert.Equal(4, region.Mouths.Count);
        foreach (var m in region.Mouths)
            foreach (double off in new[] { -5.5, -2, 0, 2, 5.5 })
            {
                float before = (float)m.Z;
                for (double s = -8; s < 25; s += .25)
                {
                    var (x, y) = m.Area.ToLand(s, off);
                    if (s > FreewayShape.Mouth && (!m.On.Line.Locate(x, y, out double t, out double aside) || Math.Abs(aside) > m.On.HalfAt(t) - .3)) continue;
                    if (s > FreewayShape.Mouth && world.PushOut(new Flat((float)x, (float)y), .01f, before + .3f) != Flat.Zero) continue;      // its barrier
                    var g = world.GroundAt(new((float)x, (float)y), before + .5f);
                    Assert.True(g.Surface == CarPhysics.Surface.Road && Math.Abs(g.Height - before) < (s <= FreewayShape.Mouth ? .01 : .04), $"{m.On.Plan.Name} at {m.S:0}, {s} m out, {off} aside: {g.Surface} at {g.Height}, before {before}");
                    before = g.Height;
                }
            }
    }

    /// <summary>
    /// The land leaves out whole squares of one meter for a town, and is dug out under the road. Where the road leaves at an angle, the ground of the town
    /// ends in a wall down to there. Otherwise the sky shows between the two.
    /// </summary>
    [Fact]
    public void On_a_land_no_sky_shows_at_the_edge_of_the_town()
    {
        var region = OnLand.Value;
        foreach (var b in region.Hubs.Select(h => h.Bounds)) Assert.All(new[] { b.X0, b.Y0, b.X1, b.Y1 }, v => Assert.Equal(Math.Round(v), v));
        var walls = new CityMesh(region, Folder.Materials).Roads(null).Where(m => m != null).SelectMany(m => m!.Corners).Select(c => c.Position).ToArray();
        var tiles = new LandTiles(region);
        int found = 0;
        foreach (var m in region.Mouths)
        {
            var b = region.Hubs.Select(h => h.Bounds).First(b => b.Contains(m.Area.X, m.Area.Y));
            foreach (var (x, y, ox, oy) in Edge(b))
            {
                double beside = m.Area.Beside(x, y);
                if (m.On.Line.Locate(x, y, out double s, out double off)) beside = Math.Min(beside, Math.Abs(off) - m.On.HalfAt(s));
                if (beside < (m.On.Narrow ? Landscape.Verge + .3 : 1.1) || beside > 4) continue;             // the strip beside a narrow road climbs to the town
                double town = m.Z + GroundMap.Curb, low = Enumerable.Range(0, tiles.Count).Where(i => tiles.At(i).Contains(x + ox, y + oy)).Select(i => (double)tiles[i].At(x + ox, y + oy)!.Value.Height).First();
                if (low > town - .02) continue;
                found++;
                var here = walls.Where(c => Math.Abs(c.X - x) + Math.Abs(c.Y - y) < .51 && (ox != 0 ? Math.Abs(c.X - x) < .01 : Math.Abs(c.Y - y) < .01)).ToArray();
                Assert.True(here.Any(c => c.Z > town - .01) && here.Any(c => c.Z < low), $"{m.On.Plan.Name}: open from {low:0.00} to {town:0.00} at {x:0.0},{y:0.0}");
            }
        }
        Assert.True(found >= 8, $"{found}");

        // each with the way out of the town
        static IEnumerable<(double, double, double, double)> Edge(Rect b)
        {
            for (double x = b.X0 + .25; x < b.X1; x += .5) { yield return (x, b.Y0, 0, -.01); yield return (x, b.Y1, 0, .01); }
            for (double y = b.Y0 + .25; y < b.Y1; y += .5) { yield return (b.X0, y, -.01, 0); yield return (b.X1, y, .01, 0); }
        }
    }
}
