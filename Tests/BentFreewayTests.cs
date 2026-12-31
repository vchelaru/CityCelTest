using System.Numerics;
using CarPhysics;
using CityCelTest;
using CityGen;
using Traffic;
using Xunit;

/// <summary>Freeways that begin at the ends of bent and angled roads, in the two towns of bent_freeway.txt.</summary>
public class BentFreewayTests
{
    static readonly Region Region = RegionBuilder.Build(RegionPlan.Parse(Recording.Read("bent_freeway.txt")));
    static readonly World Ground = new(Region);
    static readonly RoadMap Map = new(Region);
    static readonly Network[] All = Enumerable.Range(0, Map.Hubs).Select(Map.Hub).Concat(Enumerable.Range(0, Map.Freeways).Select(Map.Freeway)).ToArray();

    static Vector2 At((double X, double Y) p) => new((float)p.X, (float)p.Y);
    static FreewayEnd End(TownMouth m) => m.S == 0 ? m.On.Plan.From : m.On.Plan.To;
    static string Name(TownMouth m) => $"{End(m).Hub.Name} {End(m).Name}";
    static IEnumerable<Link> On(Link l) => l.Leaves == null ? l.Next : [Map.Over(l)];

    // ---- the plan
    const string Two = "hub A A at 0,0\nroad R main 0,0 -> 50,10 -> 100,0\nhub B B at 900,0\nroad S main 0,0 -> 100,0\n";

    [Theory]
    [InlineData("A.R ahead -> B.S west", "")]
    [InlineData("A.R east -> B.S west", "R has no east end, only ahead and back, since it bends or runs at an angle: ahead is the end at its last point, back the one at its first")]
    [InlineData("A.R ahead -> B.S back", "S has no back end, only east and west")]
    [InlineData("A.R ahead -> B.S west\nfreeway G G A.R ahead -> B.S east", "freeway F already begins at the ahead end of A.R")]
    public void The_end_of_a_bent_road_is_ahead_or_back(string freeway, string says)
    {
        var mistakes = PlanCheck.Run(Two + "freeway F F " + freeway, null, out _);
        if (says == "") Assert.Empty(mistakes);
        else Assert.Contains(mistakes, m => m.Message.Contains(says));
    }

    [Fact]
    public void Its_line_goes_on_from_the_road_the_same_way()
    {
        Assert.Equal(["Kaede ahead", "Momiji back", "Momiji ahead", "Kaede back"], Region.Mouths.Select(Name));
        foreach (var m in Region.Mouths)
        {
            var e = End(m);
            var way = e.Road.Way(e.Side > 0 ? e.Road.B : e.Road.A);
            var out_ = new Vector2((float)way.X, (float)way.Y) * e.Side;
            var line = m.On.Line.Way(m.S) is var w ? new Vector2((float)w.X, (float)w.Y) * (m.S == 0 ? 1 : -1) : default;
            Assert.True(Vector2.Dot(out_, line) > .9999f, Name(m));
            Assert.True(Vector2.Distance(At(m.On.Line.At(m.S)), At(e.Road.At(e.Place().U + e.Side * FreewayShape.Mouth, 0)) + new Vector2((float)e.Hub.X, (float)e.Hub.Y)) < .01f, Name(m));
        }
    }

    // ---- the ground
    /// <summary>From the last crossing in the town out to the freeway, over its whole width: asphalt at one height, and nothing on it.</summary>
    [Fact]
    public void The_surface_has_no_gap_and_no_step()
    {
        foreach (var m in Region.Mouths)
            for (double s = -20; s < FreewayShape.Mouth + 15; s += .23)
                for (double off = -5.9; off < 5.95; off += .59)
                {
                    var p = m.Area.ToLand(s, off);
                    if (s < 0 && End(m).Road.Course != null && End(m).Road.Locate(p.X - End(m).Hub.X, p.Y - End(m).Hub.Y, out _, out double aside) && Math.Abs(aside) > 5.9) continue;      // beside the bend
                    if (s > FreewayShape.Mouth && m.On.Line.Locate(p.X, p.Y, out double t, out double beside) && Math.Abs(beside) > m.On.HalfAt(t) - .1) continue;
                    if (s > FreewayShape.Mouth && Ground.PushOut(At(p), .01f) != Vector2.Zero) continue;                 // its barrier
                    var g = Ground.GroundAt(At(p));
                    Assert.True(g.Surface == Surface.Road && Math.Abs(g.Height) < .001f, $"{Name(m)}, {s:0.0} m out, {off:0.0} aside: {g.Surface} at {g.Height}");
                    Assert.True(s > FreewayShape.Mouth || Ground.PushOut(At(p), .01f) == Vector2.Zero, $"{Name(m)}, {s:0.0} m out, {off:0.0} aside: something stands there");
                }
    }

    /// <summary>The line in the middle and those at the sides run through, and no line of the street that crosses the end lies over them.</summary>
    [Fact]
    public void Its_lines_go_on_and_no_other_lies_across()
    {
        foreach (var m in Region.Mouths)
        {
            var paint = Region.Land.Strips.Where(t => t.Kind == "line").ToArray();
            foreach (double off in new[] { 0, FreewayShape.OuterLine(0), -FreewayShape.OuterLine(0) })
                for (double s = .05; s < FreewayShape.Mouth; s += .5)
                    Assert.True(paint.Any(t => t.Line == m.Line && t.Line.Locate(m.Area.ToLand(s, off).X, m.Area.ToLand(s, off).Y, out double at, out double o) && at >= t.S0 && at <= t.S1 && o >= t.Right0 && o <= t.Left0), $"{Name(m)}: no line at {s:0.0},{off:0.0}");
            var town = Region.Hubs[Region.Plan.Hubs.IndexOf(End(m).Hub)];
            foreach (var t in town.Sections.Where(s => s.Title != m.Of).SelectMany(s => s.Strips).Where(t => t.Kind is not ("road" or "walk" or "pave_sidewalk")))
                for (double s = t.S0; s <= t.S1; s += .2)
                    Assert.False(t.Line.At(s, (t.Right0 + t.Left0) / 2) is var (x, y) && m.Area.Contains(x, y), $"{Name(m)}: a {t.Kind} of another street at {x:0.0},{y:0.0}");
        }
    }

    [Fact]
    public void No_car_gets_out_beside_it() => Assert.Empty(CityChecks.Escapes(Region, Ground));

    /// <summary>At full speed, both ways, from one town into the other.</summary>
    [Fact]
    public void A_car_gets_through_without_a_hit() => Assert.Empty(CityChecks.Drive(Region, Ground, TinyTown.Read("kei"), Handling.Parse(Recording.Read("handling.txt"))));

    // ---- traffic
    [Fact]
    public void Every_lane_leads_to_every_other()
    {
        var before = All.SelectMany(n => n.Links).ToDictionary(l => l, _ => new List<Link>());
        foreach (var l in before.Keys) foreach (var o in On(l)) before[o].Add(l);
        Assert.Equal(before.Count, Reach(On).Count);
        Assert.Equal(before.Count, Reach(l => before[l]).Count);

        HashSet<Link> Reach(Func<Link, IEnumerable<Link>> next)
        {
            var open = new Stack<Link>([before.Keys.First()]);
            var seen = open.ToHashSet();
            while (open.TryPop(out var l)) foreach (var o in next(l)) if (seen.Add(o)) open.Push(o);
            return seen;
        }
    }

    [Fact]
    public void Lanes_run_on_the_road_and_join_without_a_kink()
    {
        foreach (var l in All.SelectMany(n => n.Links))
        {
            for (float s = 0; s <= l.Length; s++)
            {
                var p = new Vector2((float)l.X + l.At(s).X, (float)l.Y + l.At(s).Y);
                Assert.True(Ground.GroundAt(p).Surface == Surface.Road && Ground.PushOut(p, .82f, .3f) == Vector2.Zero, $"{l.Network.Name} {l.Road} {l.Kind} at {p}");
            }
            foreach (var o in On(l))
            {
                double gap = Math.Abs(l.X + l.At(l.Length).X - o.X - o.At(0).X) + Math.Abs(l.Y + l.At(l.Length).Y - o.Y - o.At(0).Y);
                Assert.True(gap < .05 && Vector2.Dot(l.Way(l.Length), o.Way(0)) > MathF.Cos(9 * MathF.PI / 180), $"{gap:0.00} m between {l.Network.Name} {l.Road} {l.Kind} and {o.Network.Name} {o.Road} {o.Kind} at {o.X + o.At(0).X:0.0},{o.Y + o.At(0).Y:0.0}");
            }
        }
    }

    /// <summary>The towns with only this freeway, since everybody takes the shorter one.</summary>
    static Region With(string freeway) => RegionBuilder.Build(RegionPlan.Parse(string.Join('\n', Recording.Read("bent_freeway.txt").Split('\n').Where(l => !l.StartsWith("freeway ") || l.StartsWith($"freeway {freeway} ")))));

    [Theory]
    [InlineData("Migi")]
    [InlineData("Hidari")]
    public void Traffic_goes_out_and_comes_in(string freeway)
    {
        var region = With(freeway);
        var run = new TrafficRun(region, new World(region), TinyTown.Settings(40, 1), 75, 50);
        var passed = new HashSet<(string, bool)>();
        for (int i = 0; i < 300 && passed.Count < 4; i++)
        {
            run.Run(1);
            foreach (var c in run.Cars.All)
                foreach (var m in region.Mouths)
                    if (m.Area.FromLand(c.X, c.Y) is { X: > 0 and < FreewayShape.Mouth } p && Math.Abs(p.Y) < 6) passed.Add((Name(m), p.Y > 0));
        }
        Assert.Empty(run.Off);
        Assert.Empty(run.Touched);
        Assert.True(passed.Count == 4, string.Join(" ", passed));
    }

    /// <summary>The line to a goal on the maps, from the middle of one town into the other.</summary>
    [Theory]
    [InlineData("Migi")]
    [InlineData("Hidari")]
    public void The_route_leads_through_it(string freeway)
    {
        var region = With(freeway);
        var ground = new World(region);
        Vector2 In(int hub, double u) => region.Plan.Hubs[hub] is var h && h.Roads[0].At(u, 2) is var (x, y) ? new((float)(h.X + x), (float)(h.Y + y)) : default;
        var way = region.Plan.Hubs[0].Roads[0].Way(100);
        var route = new Route(new RoadMap(region));
        route.Follow(In(1, 100), In(0, 100), 0, MathF.Atan2((float)way.Y, (float)way.X), true);
        var line = route.Points.Skip(route.First).Prepend(route.Start).ToArray();
        Assert.True(Vector2.Distance(line[^1], In(1, 100)) < 5);
        Assert.All(line, p => Assert.Equal(Surface.Road, ground.GroundAt(p).Surface));
        Assert.All(line.Zip(line.Skip(1)), p => Assert.InRange(Vector2.Distance(p.First, p.Second), 0, 30));
        Assert.All(region.Mouths, m => Assert.Contains(line, p => m.Area.Grow(6).Contains(p.X, p.Y)));
    }
}
