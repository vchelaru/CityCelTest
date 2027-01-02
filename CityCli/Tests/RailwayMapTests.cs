using CityCelTest;
using CityGen;
using Microsoft.Xna.Framework;
using Xunit;

namespace CityCli.Tests;

public class RailwayMapTests
{
    /// <summary>On the map that M opens and on the small one, rails lie over the green and over the streets that cross them.</summary>
    [Fact]
    public void Rails_are_on_the_map()
    {
        var region = RegionBuilder.Build(RegionPlan.Parse("hub Eki 駅 at 0,0\nroad Hon main 0,0 -> 200,0\nroad Tate street 40,0 -> 40,-130\nrailway 0,-60 -> 200,-60"));
        var shapes = CityMap.Shapes(region).ToArray();
        CityMap.Shape Top(double x, double y) => shapes.Last(s => Math.Abs((x - s.X) * s.Way.X + (y - s.Y) * s.Way.Y) <= s.Length / 2 && Math.Abs((y - s.Y) * s.Way.X - (x - s.X) * s.Way.Y) <= s.Width / 2);
        Assert.Equal(Top(120, -60).Color, Top(40, -60).Color);
        Assert.NotEqual(Top(120, -60).Color, Top(120, -70).Color);
        Assert.NotEqual(Top(40, -60).Color, Top(40, -70).Color);
    }

    static string Text(string file) => File.ReadAllText(Path.Combine(CityFiles.Root, "Tests", file));
    /// <summary>The loop of rail_world.txt: three towns, two parts with two tracks, a tunnel, and two roads that it runs under.</summary>
    static readonly Lazy<Region> World = new(() => PlanCheck.Run(Text("rail_world.txt"), null, out var region, land: new Landscape(new Land(Text("rail_world_land.txt")))) is { Count: 0 } ? region! : throw new InvalidOperationException());

    static bool Holds(Vector2 middle, Vector2 way, float length, float width, double x, double y) =>
        new Vector2((float)x - middle.X, (float)y - middle.Y) is var d && Math.Abs(Vector2.Dot(d, way)) <= length / 2 && Math.Abs(d.Y * way.X - d.X * way.Y) <= width / 2;

    /// <summary>What lies on top at a place of the line, on the small map and the picture of the plan (shapes), and as lines of the map that M opens from far away and from close by.</summary>
    static IEnumerable<(string Map, Func<double, Color?> Top)> Maps(Region region)
    {
        var line = region.Rails.Single().Line;
        var shapes = CityMap.Shapes(region).Where(s => s.On is CityMap.On.Road or CityMap.On.Line).ToArray();
        yield return ("shapes", s => line.At(s) is var (x, y) && Array.FindLast(shapes, q => Holds(new((float)q.X, (float)q.Y), q.Way, q.Length, q.Width, x, y)) is { Length: > 0 } q ? q.Color : null);
        foreach (double scale in new[] { .2, 2 })
        {
            var land = MapView.Around(region);
            var view = new MapView(land.X0, land.Y1, scale);
            var strokes = new List<(Vector2 A, Vector2 B, float Wide, Color Color)>();
            WorldMap.Ways((a, b, wide, color) => strokes.Add((a, b, wide, color)), [region], view, 1, new((int)((land.X1 - land.X0) * scale), (int)((land.Y1 - land.Y0) * scale)));
            yield return ($"lines at {scale}", s =>
            {
                var p = line.At(s) is var (x, y) ? view.ToPicture(x, y) : default;
                int i = strokes.FindLastIndex(q => q.A != q.B && Holds((q.A + q.B) / 2, Vector2.Normalize(q.B - q.A), Vector2.Distance(q.A, q.B), q.Wide, p.X, p.Y));
                return i < 0 ? null : strokes[i].Color;
            });
        }
    }

    [Fact]
    public void A_railway_over_the_land_is_on_every_map()
    {
        var region = World.Value;
        var rail = region.Rails.Single();
        double Road(double s) => rail.Line.At(s) is var (x, y) ? region.Freeways.Min(f => f.Line.Locate(x, y, out _, out double off) ? Math.Abs(off) : double.PositiveInfinity) : 0;
        foreach (var (map, top) in Maps(region))
        {
            int gaps = 0, dashes = 0;
            foreach (var (from, to) in region.Open(rail))
                for (double s = from + 1; s < to; s += 9)
                {
                    // not at a road, nor at the mouth of a tunnel, where a dash reaches a little out
                    if (rail.Meets.Exists(m => Math.Abs(m.S - s) < 60) || rail.Over.Kind(s - 6) != rail.Over.Kind(s + 6)) continue;
                    if (rail.Over.Kind(s) == "tunnel") { if (top(s) == null) gaps++; else dashes++; }
                    // from far away a road is drawn wider than it is, with its edge 12.3 m from its middle, and covers what runs closer beside it
                    else if (map != "lines at 0.2" || Road(s) > 12.5) Assert.True(top(s) == CityMap.Rails, $"{map}: {top(s)} at {s:0} m, {Road(s):0.0} m from a road");
                }
            Assert.True(gaps > 5 && dashes > 5, $"{map}: {dashes} dashes and {gaps} gaps in the tunnel");
        }
        var land = MapView.Around(region);
        for (double s = 0; s < rail.Length; s += 20) Assert.True(rail.Line.At(s) is var (x, y) && land.Contains(x, y), $"{s:0} m is off the map");
    }

    /// <summary>The rail world has only roads over the line, so the other ways to meet are put in its place for the map.</summary>
    [Theory]
    [InlineData("under", false)]
    [InlineData("level", true)]
    [InlineData("over", true)]
    public void The_map_shows_what_is_on_top_where_rails_meet_a_road(string how, bool rails)
    {
        var region = World.Value;
        var meets = region.Rails.Single().Meets;
        var was = meets.ToArray();
        try
        {
            for (int i = 0; i < was.Length; i++) meets[i] = was[i] with { How = how };
            foreach (var (map, top) in Maps(region))
                foreach (var m in was.Where(m => region.Rails[0].Over.Kind(m.S) != "tunnel"))
                    Assert.True(top(m.S) == CityMap.Rails == rails, $"{map}: {top(m.S)} where {how} {m.Road.Plan.Name}");
            Assert.Contains(was, m => region.Rails[0].Over.Kind(m.S) != "tunnel");
        }
        finally { for (int i = 0; i < was.Length; i++) meets[i] = was[i]; }
    }

    [Fact]
    public void Two_tracks_are_wider_on_the_map_than_one()
    {
        var region = World.Value;
        var rail = region.Rails.Single();
        float At(double s) => rail.Line.At(rail.Within(s)) is var (x, y) ? CityMap.Shapes(region).Last(q => q.Color == CityMap.Rails && Holds(new((float)q.X, (float)q.Y), q.Way, q.Length, q.Width, x, y)).Width : 0;
        double single = region.Open(rail).Select(o => o.From + 30).First(s => rail.Aside(s) == 0 && rail.Over.Kind(s) == "");
        // the middle of one of them may be a gap in the tunnel
        var both = rail.Doubles.Select(d => (d.From + d.To) / 2).Where(s => rail.Over.Kind(s) != "tunnel").ToArray();
        Assert.NotEmpty(both);
        Assert.All(both, s => Assert.True(At(s) > At(single) + 3, $"{At(s)} m at {s:0} m, {At(single)} m with one track"));
    }

    /// <summary>A part of a large world that isn't built yet shows its railways as it does its roads: straight from one town to the next.</summary>
    [Fact]
    public void A_railway_is_on_the_map_of_a_plan()
    {
        var shapes = CityMap.Shapes(World.Value.Plan).Where(s => s.Color == CityMap.Rails).ToArray();
        Assert.Equal(3, shapes.Length);
        Assert.Contains(shapes, s => Holds(new((float)s.X, (float)s.Y), s.Way, s.Length, s.Width, 850, 150));
    }

    /// <summary>The game with --plan begins in the town of that plan and draws what moves on its rails. H reads the same file again, and without rails nothing of it is drawn.</summary>
    [Fact]
    public void The_game_plays_another_plan_with_its_railway()
    {
        using var f = new Folder();
        const string town = "hub Eki 駅 at 2000,700\nroad Hon main -60,0 -> 200,0\nroad Tate street 40,0 -> 40,-130\n";
        f.Write("towns/other.txt", town + "railway -60,-60 -> 200,-60");
        f.Write("next.txt", town);
        var (text, code) = f.Draw("plan", Path.Combine("towns", "other.txt"), "next.txt");
        Assert.Equal(0, code);
        var lines = text.Split('\n');
        var at = lines[0].Split(' ');
        Assert.Equal("Eki", at[0]);
        Assert.InRange(Math.Abs(int.Parse(at[1]) - 2000) + Math.Abs(int.Parse(at[2]) - 700), 0, 60);
        Assert.Equal("traincar_front,traincar,railboom,raillamp", at[3]);
        Assert.Equal("Eki", lines[1].Split(' ')[0]);
        Assert.Equal("", string.Join("", lines[1].Split(' ').Skip(3)));
    }
}
