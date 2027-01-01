using System.Numerics;
using CarPhysics;
using CityCelTest;
using CityGen;
using Traffic;
using Xunit;

/// <summary>Streets that bend and run at any angle, in the town of bent_town.txt.</summary>
public class BentTownTests
{
    static readonly string Text = Recording.Read("bent_town.txt");
    static readonly Region Region = RegionBuilder.Build(RegionPlan.Parse(Text));
    static readonly Plan Plan = Region.Plan.Hubs[0];
    static readonly Layout Town = Region.Hubs[0];
    static readonly World Ground = new(Region);
    static readonly Network Lanes = new RoadMap(Region).Hub(0);

    static Vector2 At(double x, double y) => new((float)x, (float)y);
    static IEnumerable<Plot> Footprints(Layout town) => town.Pieces.Where(p => Catalog.IsBuilding(p.Name)).Select(p => Plot.At(Catalog.Footprint(p.Name), p.X, p.Y, p.Turn));

    /// <summary>The ground finds its roads by squares. What it says must be what going through all of them says, also at the edges and outside of the town.</summary>
    [Fact]
    public void The_ground_finds_every_road_and_walk()
    {
        foreach (var town in new[] { Town, TinyTown.Region.Hubs[0] })
        {
            var map = new GroundMap(town);
            var strips = town.Strips.GroupBy(s => s.Line).ToArray();
            bool Any(string[] kinds, double x, double y) => town.Marks.Any(m => kinds.Contains(m.Kind) && m.Area.Contains(x, y)) || strips.Any(g => g.Key.Locate(x, y, out double s, out double off) && g.Any(t =>
                kinds.Contains(t.Kind) && s >= t.S0 && s <= t.S1 && (s - t.S0) / (t.S1 - t.S0) is var f && off >= t.Right0 + (t.Right1 - t.Right0) * f && off <= t.Left0 + (t.Left1 - t.Left0) * f));
            var r = map.Reach.Grow(20);
            int roads = 0;
            for (double x = r.X0; x < r.X1; x += 2.3)
                for (double y = r.Y0; y < r.Y1; y += 2.3)
                {
                    bool road = Any(["road"], x, y);
                    roads += road ? 1 : 0;
                    Assert.True(road == map.IsRoad(x, y), $"road at {x:0.0},{y:0.0}");
                    Assert.True(Any(["walk"], x, y) == map.IsWalk(x, y), $"walk at {x:0.0},{y:0.0}");
                }
            Assert.True(roads > 200);
        }
    }

    // ---- the plan
    [Fact]
    public void A_road_goes_through_all_its_points()
    {
        var road = Plan.Roads.Find(r => r.Name == "Magari")!;
        Assert.Equal(6, road.Points.Count);
        Assert.All(road.Points, p => Assert.True(road.Locate(p.X, p.Y, out _, out double off) && Math.Abs(off) < .05, $"{off:0.00} m beside {p}"));
        Assert.True(road.Tightest().Radius > road.LeastRadius);
        // two points that share a coordinate are a straight road as ever, whichever comes first
        var straight = Plan.Parse("road A street 40,0 -> 0,0").Roads[0];
        Assert.Equal((null, false, 0, 0, 40), (straight.Course, straight.Vertical, straight.C, straight.A, straight.B));
    }

    [Theory]
    [InlineData("road B street 0,0 -> 20,2 -> 22,20", "bends too tightly")]
    [InlineData("road A street 0,0 -> 100,0\nroad B street 0,-20 -> 100,20", "at an angle of 22 degrees")]
    [InlineData("road A street 0,0 -> 100,0\nroad B street 50,5.5 -> 60,60", "doesn't join it: end it at 50,0")]
    [InlineData("road A street 0,0 -> 100,0\nroad B street 0,0 -> 50,7 -> 100,7", "too close beside")]
    [InlineData("road A street 0,0 -> 50,20 -> 100,0\nheights x 0 100\nheights y 0 0 0\nheights y 50 2 2", "this hub has heights")]
    [InlineData("road A street 0,0 -> 50,20 -> 100,0\ncanal 40,-20 -> 50,60 -2", "a canal lies in its way")]
    [InlineData("road A main 0,0 -> 20,90 -> 0,180\nlandmark station on A at 90 left", "the rails behind the station")]
    public void Check_says_plainly_what_cannot_be_built(string roads, string says)
    {
        var mistakes = PlanCheck.Run("hub A A at 0,0\n" + roads, null, out _);
        Assert.Contains(mistakes, m => m.Message.Contains(says));
    }

    // ---- what stands there
    /// <summary>In the town, and along a street that comes back beside itself, where the lots from both sides meet.</summary>
    [Theory]
    [InlineData("")]
    [InlineData("hub A A at 0,0\nroad A street 0,0 -> 40,0 -> 60,0 -> 75.6,6.4 -> 82,22 -> 75.6,37.6 -> 60,44 -> 40,44 -> 0,44\nroad B street 0,0 -> 0,44")]
    public void Buildings_along_a_bend_overlap_nothing(string plan)
    {
        var town = plan == "" ? Town : RegionBuilder.Build(RegionPlan.Parse(plan)).Hubs[0];
        var all = Footprints(town).ToArray();
        for (int i = 0; i < all.Length; i++)
            for (int k = 0; k < i; k++) Assert.False(all[i].Overlaps(all[k], .02), $"two buildings at {all[i].X:0},{all[i].Y:0}");
        var streets = town.Lands("road", "walk").ToArray();
        Assert.True(all.Length > 20);
        Assert.All(all, b => Assert.DoesNotContain(streets, s => s.Overlaps(b, .02)));
    }

    /// <summary>On both sides, the inside and the outside of the bend, nearly as many as along a straight street.</summary>
    [Theory]
    [InlineData("left")]
    [InlineData("right")]
    public void Both_sides_of_a_bent_street_are_full(string side)
    {
        double front = Town.Sections.Where(s => s.Title.StartsWith($"lot Magari/{side}/")).Sum(s => s.Along.To - s.Along.From);
        double free = Town.Stretches.Where(t => t.Road.Name == "Magari" && CityBuilder.SideName(t.Road, t.Side) == side).Sum(t => t.B - t.A);
        Assert.True(free > 100 && front > free * .85, $"{front:0} of {free:0} m");
    }

    [Fact]
    public void Every_building_faces_a_street_that_a_car_gets_to()
    {
        Assert.Empty(CityChecks.Faceless(Region));
        Assert.Empty(CityChecks.Blocked(Region, Ground));
        Assert.Empty(CityChecks.Unreachable(Region, Ground));
    }

    // ---- what stops a car
    [Fact]
    public void A_car_hits_the_wall_of_a_turned_building_and_not_the_box_around_it()
    {
        int found = 0;
        foreach (var p in Town.Pieces.Where(p => Catalog.IsBuilding(p.Name) && p.Turn % 90 is > 25 and < 65))
            foreach (var solid in Catalog.Solids(p.Name).Select(r => Plot.At(r, p.X, p.Y, p.Turn)))
            {
                var (around, box) = (solid.Around, solid.Box);
                // half a meter into each wall: out by as much, straight away from it
                foreach (var (x, y, nx, ny) in new[] { ((box.X0 + box.X1) / 2, box.Y0, 0.0, -1.0), (box.X0, (box.Y0 + box.Y1) / 2, -1, 0) })
                {
                    if (Math.Min(box.X1 - box.X0, box.Y1 - box.Y0) < 3) continue;
                    var from = solid.ToLand(x + nx * .3, y + ny * .3);
                    if (Town.Pieces.SelectMany(q => q.Solids()).Any(q => q != solid && q.Grow(2).Contains(from.X, from.Y))) continue;
                    var push = Ground.PushOut(At(from.X, from.Y), .8f);
                    var way = At(nx * solid.Cos - ny * solid.Sin, nx * solid.Sin + ny * solid.Cos) * .5f;
                    Assert.True(Vector2.Distance(push, way) < .01f, $"{p.Name}: {push}, not {way}");
                    found++;
                }
                // the corner of the box around it is free
                if (!Town.Pieces.SelectMany(q => q.Solids()).Any(q => q.Grow(.5).Contains(around.X0, around.Y0))) Assert.Equal(Vector2.Zero, Ground.PushOut(At(around.X0, around.Y0), .3f));
            }
        Assert.True(found > 5);
    }

    [Fact]
    public void A_turned_building_hides_only_what_is_behind_it()
    {
        var p = Town.Pieces.First(p => Catalog.Kind(p.Name) == "zakkyo" && p.Turn % 90 is > 25 and < 65);
        var b = Plot.At(Catalog.Hiding(p.Name).First(), p.X, p.Y, p.Turn);
        double y = (b.Box.Y0 + b.Box.Y1) / 2;
        Vector2 Land(double u, double v) => b.ToLand(u, v) is var (a, c) ? At(a, c) : default;
        Assert.InRange(Ground.Sight(Land(b.Box.X0 - 1, b.Box.Y0 - .5), Land(b.Box.X1 + 1, b.Box.Y0 - .5), 0), .999f, 1);       // close along its front
        Assert.InRange(Ground.Sight(Land((b.Box.X0 + b.Box.X1) / 2, b.Box.Y0 - 2), Land((b.Box.X0 + b.Box.X1) / 2, y), 0), 0, 2 / (float)(y - b.Box.Y0 + 2) + .001f);
    }

    // ---- traffic
    [Fact]
    public void Lanes_stay_on_the_road_through_bends_and_crossings()
    {
        var bad = new List<string>();
        foreach (var l in Lanes.Links)
            for (float s = 0; s <= l.Length; s++)
            {
                var (p, w) = (l.At(s), l.Way(s));
                foreach (float side in new[] { -.8f, 0, .8f })
                    if (Ground.GroundAt(At(l.X + p.X - w.Y * side, l.Y + p.Y + w.X * side)).Surface != Surface.Road) { bad.Add($"{l.Road} {l.Kind} at {l.X + p.X:0.0},{l.Y + p.Y:0.0}"); break; }
                if (Ground.PushOut(At(l.X + p.X, l.Y + p.Y), .82f, .3f) != Vector2.Zero) bad.Add($"{l.Road} {l.Kind} hits something at {l.X + p.X:0.0},{l.Y + p.Y:0.0}");
            }
        // and one goes on where the last ended, the same way. A line has a point every 2 m, which is up to 8 degrees in a bend. Nobody drives along the line at an open end, see Link.Around
        foreach (var (l, o) in Lanes.Links.SelectMany(l => l.Next.Select(o => (l, o))))
            if (Vector3.Distance(l.At(l.Length), o.At(0)) > .05f || !l.Around && !o.Around && Vector2.Dot(l.Way(l.Length), o.Way(0)) < MathF.Cos(9 * MathF.PI / 180)) bad.Add($"{Vector3.Distance(l.At(l.Length), o.At(0)):0.00} m, {MathF.Acos(Math.Clamp(Vector2.Dot(l.Way(l.Length), o.Way(0)), -1, 1)) * 180 / MathF.PI:0} degrees between {l.Road} {l.Kind} and {o.Road} {o.Kind} at {o.X + o.At(0).X:0.0},{o.Y + o.At(0).Y:0.0}");
        Assert.True(bad.Count == 0, string.Join("\n", bad.Take(20)));
    }

    /// <summary>At a crossing at an angle one can go from every street into every other.</summary>
    [Theory]
    [InlineData("Magari", "Yoko", 12)]                       // a bent street over a straight one
    [InlineData("Magari", "Eda", 6)]                         // a branch at an angle
    [InlineData("Magari", "Omote", 6)]                       // out of the main road
    [InlineData("Magari", "Naname", 12)]                     // two bent ones, one of which ends in the open behind it
    public void Turns_at_an_angle(string a, string b, int ways)
    {
        var c = Lanes.Crossings.Single(c => c.Turns.Select(t => t.Road).ToHashSet().SetEquals([a, b]));
        Assert.Equal(ways, c.Turns.Select(t => (t.From!, t.Next[0])).Select(t => (Out(t.Item1, 1), Out(t.Item2, -1))).Distinct().Count());

        // the way out of the crossing that a lane lies on, by its road and direction
        static (string, bool) Out(Link l, int into) => (l.Road, into * Vector2.Dot(l.Way(into > 0 ? l.Length : 0), new(.3f, 1)) > 0);
    }

    [Fact]
    public void Traffic_drives_around_the_bends_without_trouble()
    {
        var run = new TrafficRun(Region, Ground, TinyTown.Settings(30, 1), 100, 90);
        run.Run(150);
        Assert.Empty(run.Off);
        Assert.Empty(run.Touched);
        Assert.Empty(run.Stands);
        Assert.True(run.Trips > 10, $"{run.Trips} trips");
    }

    /// <summary>Eda ends south of Yoko and Magari north of Naname, with no crossing there.</summary>
    [Theory]
    [InlineData("Eda")]
    [InlineData("Magari")]
    public void Cars_turn_around_where_a_street_ends_in_the_open(string street)
    {
        var turn = Lanes.Links.Single(l => l.Around && l.Road == street);
        Link into = turn.From!, back = turn.Next[0];
        Assert.All(new[] { into, back }, l => Assert.True(l.Kind == LinkKind.Lane && l.Road == street && l.Length > 20));

        var run = new TrafficRun(Region, Ground, TinyTown.Settings(1, 1), 100, 90, map: new(Region));
        var car = run.Cars.All[0];
        var (there, on) = (run.Cars.Map.Hub(0).Links.Single(l => l.Around && l.Road == street), new HashSet<string>());
        run.Cars.Put(car, there.From!.Length - 15, 5, there.From, there, there.Next[0]);
        run.Run(40, _ => { if (car.Why == "turns around") on.Add("turned"); else if (on.Contains("turned") && car.On is { } l && l.Road != street) on.Add("left"); });
        Assert.Equal(["turned", "left"], on);
        Assert.Empty(run.Off);
        Assert.Empty(run.Gone);
    }

    /// <summary>Lanes of two sections meet a bent street 4 m apart, so two ways into one of them run close past the end of the street's lane. Whoever waits there leaves them room, or the two would wait for each other.</summary>
    [Theory]
    [InlineData("Miya", 0)]
    [InlineData("Loop", -1)]
    public void A_car_waits_out_of_the_way_of_one_that_crosses_in_front_of_it(string from, int side)
    {
        var region = RegionBuilder.Build(RegionPlan.Parse("""
            hub Machi 町 at 0,0
            road Loop street 5,50 -> 100,70 -> 190,50 -> 220,-35
            road Kita street 5,240 -> 130,240
            road Minami street 5,-75 -> 220,-75
            road Nishi street 5,-75 -> 5,240
            road Higashi street 220,-75 -> 220,-35
            """, [("towns/Machi/north.txt", "road Miya lane 130,240 -> 100,160 -> 100,70"), ("towns/Machi/south.txt", "road Ura lane 110,-75 -> 105,-5 -> 104,70")]));
        var run = new TrafficRun(region, new World(region), TinyTown.Settings(2, 1), 100, 70);
        var turns = run.Cars.Map.Hub(0).Crossings.MinBy(c => Math.Abs(c.X - 100) + Math.Abs(c.Y - 70))!.Turns;
        // the street's car comes from the east when the other one is on its way over the crossing
        Put(0, turns.First(t => t.Road == from && t.Side == side && t.Next[0].Road == "Ura"), 6, 0);
        Put(1, turns.First(t => t.Road == "Loop" && t.Side == 0 && t.From!.Way(t.From.Length).X < 0), 25, 4);
        bool waited = false;
        run.Run(20, _ => waited |= run.Cars.All[1].Why == "lets car 0 cross");
        Assert.All(run.Cars.All, c => Assert.True(c.Rolled > 40, $"{c.Number} at {c.X:0.0},{c.Y:0.0}: {c.Why}"));
        Assert.True(waited);
        Assert.Empty(run.Touched);

        void Put(int car, Link turn, float before, float speed) => run.Cars.Put(run.Cars.All[car], turn.From!.Length - before, speed, turn.From, turn, turn.Next[0]);
    }

    /// <summary>Beside parked cars the two lanes are 1.7 m apart. One that stood there in the queue counted as one that comes, and so the first never turned around, and the queue never moved.</summary>
    [Fact]
    public void A_queue_beside_parking_spaces_leaves_the_first_car_its_turn_at_the_end()
    {
        var region = RegionBuilder.Build(RegionPlan.Parse("""
            hub Machi 町 at 0,0
            road Omote main 0,0 -> 130,0
            road Eda street 65,0 -> 65,69
            """));
        var run = new TrafficRun(region, new World(region), TinyTown.Settings(3, 1), 65, 30);
        var links = run.Cars.Map.Hub(0).Links;
        var end = links.Single(l => l.Around && l.Road == "Eda");
        Assert.Contains(links, l => l.Kind == LinkKind.In && l.Road == "Eda");
        float[] behind = [2.5f, 13, 19];                       // m from the end of the lane to the middle of each car
        for (int i = 0; i < behind.Length; i++)
        {
            var way = new List<Link> { end.From!, end, end.Next[0] };
            float s = way[0].Length - behind[i];
            for (; s < 0; s += way[0].Length) way.Insert(0, links.Single(l => l.Kind == LinkKind.Lane && l.Next.Contains(way[0])));
            run.Cars.Put(run.Cars.All[i], s, 0, [.. way]);
        }
        var turned = new HashSet<int>();
        run.Run(90, _ => { foreach (var c in run.Cars.All) if (c.Why == "turns around") turned.Add(c.Number); });
        Assert.True(turned.Count == behind.Length, string.Join("; ", run.Cars.All.Select(c => $"{c.Number} at {c.X:0.0},{c.Y:0.0}: {c.Why}")));
        Assert.Empty(run.Stands);
        Assert.Empty(run.Touched);
        Assert.Empty(run.Off);
    }

    /// <summary>Also with others behind them: ten minutes in which nobody gets stuck.</summary>
    [Fact]
    public void Nobody_gets_stuck_at_the_open_ends()
    {
        var run = new TrafficRun(Region, Ground, TinyTown.Settings(30, 2), 100, 90);
        run.Run(600);
        Assert.Empty(run.Off);
        Assert.Empty(run.Touched);
        Assert.Empty(run.Stands);
        Assert.True(run.TurnedAround > 5, $"{run.TurnedAround} turned around");
    }

    [Fact]
    public void People_walk_along_the_bends()
    {
        var walks = Walkways.Steps(Plan, Town, Lanes).Last()!;
        Assert.True(walks.All.Where(w => w.Over == null && w.Road == "Magari").Sum(w => w.Length) > 300);
        foreach (var w in walks.All.Where(w => w.Over == null))
            for (float s = 0; s < w.Length; s++)
            {
                var p = w.At(false, s);
                Assert.True(Ground.PushOut(At(w.A.X + p.X, w.A.Y + p.Y), .2f, .3f).Length() < .05f, $"{w.Road}: in something at {w.A.X + p.X:0.0},{w.A.Y + p.Y:0.0}");
            }
    }

    [Fact]
    public void A_car_put_on_the_bend_stands_along_its_lane()
    {
        var road = Plan.Roads.Find(r => r.Name == "Magari")!;
        var (x, y) = road.At(100, 0);
        var (at, heading) = LaneSpots.Nearest(Region, Ground, TinyTown.Read("kei"), At(x, y));
        Assert.True(road.Locate(at.X, at.Y, out double u, out double off) && Math.Abs(u - 100) < 8);
        var way = road.Way(u);
        Assert.Equal(1.7 * Math.Sign(Math.Cos(heading) * way.X + Math.Sin(heading) * way.Y), off, .05);        // on the left
        Assert.InRange(Math.Abs(Math.Cos(heading) * way.X + Math.Sin(heading) * way.Y), .999, 1);
    }

    /// <summary>All of a town moves when its hub line does, with its bends and with what is turned.</summary>
    [Fact]
    public void A_bent_town_is_the_same_anywhere()
    {
        var there = RegionBuilder.Build(RegionPlan.Parse(Text.Replace("at 0,0", "at 5000,-3000"))).Hubs[0];
        var (a, b) = (Town.Lands("road", "walk", "pave_sidewalk", "pave_stone").ToArray(), there.Lands("road", "walk", "pave_sidewalk", "pave_stone").ToArray());
        Assert.Equal(a.Length, b.Length);
        Assert.True(there.Strips.Count() > 50);
        for (int i = 0; i < a.Length; i++)
            foreach (var (p, q) in a[i].Corners.Zip(b[i].Corners)) Assert.True(Math.Abs(p.X + 5000 - q.X) + Math.Abs(p.Y - 3000 - q.Y) < .01, $"{p} is at {q}");
        Assert.Equal(Town.Pieces.Select(p => (p.Name, p.Turn)), there.Pieces.Select(p => (p.Name, p.Turn)));
    }
}
