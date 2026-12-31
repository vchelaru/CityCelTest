using System.Numerics;
using CarPhysics;
using CityCelTest;
using CityGen;
using Traffic;
using Xunit;
using Xunit.Abstractions;

/// <summary>Roads without a raised sidewalk: quiet, old and narrow. A block with one of each, between ordinary streets.</summary>
public class FlushRoadTests(ITestOutputHelper say)
{
    const string Text = """
        hub Shin 新町 at 0,0 seed=3
        road Omote main 0,0 -> 160,0
        road Nishi street 0,0 -> 0,120
        road Higashi street 160,0 -> 160,120
        road Kita street 0,120 -> 160,120
        road Shizuka quiet 0,40 -> 160,40
        road Furui old 0,80 -> 160,80
        road Hoso narrow 80,80 -> 80,120
        area oldtown -20,60 -> 180,100
        area houses -20,22 -> 180,39 homes=suburb
        """;
    static readonly Region Region = RegionBuilder.Build(RegionPlan.Parse(Text));
    static readonly Layout Town = Region.Hubs[0];
    static readonly World Ground = new(Region);
    static readonly Lazy<RoadMap> Map = new(() => new RoadMap(Region));
    static Network Lanes => Map.Value.Hub(0);
    static readonly Lazy<List<Walkway>> Walks = new(() => Walkways.Steps(Map.Value.Plan(0), Map.Value.Layout(0), Lanes).Last()!.All);
    static readonly (string Name, double Y)[] Flush = [("Shizuka", 40), ("Furui", 80)];

    static IEnumerable<Mark> Paint(string road, params string[] kinds) => Town.Sections.Where(s => s.Title == $"road {road}" || s.Title.StartsWith("lot ") && s.On?.Road.Name == road).SelectMany(s => s.Marks).Where(m => kinds.Contains(m.Kind));

    [Fact]
    public void Asphalt_runs_from_house_to_house_and_each_kind_has_its_edge()
    {
        foreach (var (name, y) in Flush)
        {
            Assert.True(Ground.GroundAt(new(60, (float)y + 3.3f)).Surface == Surface.Road, $"{name}: the edge where people walk is no road");
            Assert.Empty(Paint(name, "walk", "dash", "pave_stone").Where(m => Math.Abs((m.Area.Y0 + m.Area.Y1) / 2 - y) < 3.5));
        }
        // quiet: one white line on each side, a meter from the edge
        Assert.All(Paint("Shizuka", "line").Where(m => m.Area.X1 - m.Area.X0 > 2), m => Assert.InRange(Math.Abs((m.Area.Y0 + m.Area.Y1) / 2 - 40), 2.4, 2.6));
        Assert.True(Paint("Shizuka", "line").Sum(m => m.Area.X1 - m.Area.X0) > 200);
        Assert.Empty(Paint("Shizuka", "gutter", "slab"));
        // old: a gutter along each side with a stone edge, no paint, and slabs over it at the doors
        Assert.Empty(Paint("Furui", "line").Where(m => m.Area.X1 - m.Area.X0 > 2));
        // no zebra where it meets a street, on neither of the two: only the line to stop at
        Assert.Contains(Town.Marks, m => m.Kind.StartsWith("zebra") && m.Area.Y1 < 20);
        Assert.DoesNotContain(Town.Marks, m => m.Kind.StartsWith("zebra") && m.Area.Y1 > 60 && m.Area.Y0 < 100);
        Assert.Equal(2, Paint("Furui", "line").Count());
        Assert.True(Paint("Furui", "gutter").Sum(m => m.Area.X1 - m.Area.X0) > 200);
        Assert.All(Paint("Furui", "gutter", "gutter_edge"), m => Assert.InRange(Math.Abs((m.Area.Y0 + m.Area.Y1) / 2 - 80), 3, 3.5));
        var homes = Town.Sections.Where(s => s.Title.StartsWith("lot ") && s.On?.Road.Name == "Furui" && s.Pieces.Exists(p => Catalog.IsBuilding(p.Name))).ToList();
        Assert.True(homes.Count > 10);
        Assert.All(homes, h => Assert.InRange(h.Marks.Count(m => m.Kind == "slab"), 2, 3));
        // narrow: 3 m and nothing on it
        Assert.Empty(Paint("Hoso", "gutter", "slab", "walk", "dash"));
        // its line to stop at lies before all the asphalt of the old road, not on the meter where people walk
        var stop = Assert.Single(Paint("Hoso", "line"), m => m.Area.Y0 < 90);
        Assert.InRange(stop.Area.Y0, 83.5, 84.2);
        Assert.Empty(Town.Sections.Single(s => s.Title == "road Hoso").Pieces);                 // no railing before a door, and no tree in a house
        Assert.True(Ground.GroundAt(new(81.3f, 100)).Surface == Surface.Road && Ground.GroundAt(new(82f, 100)).Surface != Surface.Road);
    }

    /// <summary>Only what would stand out on the road is left away, such as a vending machine before a house.</summary>
    [Fact]
    public void Homes_keep_their_edges_and_gardens()
    {
        var lots = Town.Sections.Where(s => s.Title.StartsWith("lot ") && s.On?.Road.Name == "Shizuka" && s.Pieces.Exists(p => p.Y < 40)).ToList();
        Assert.True(lots.Count(l => l.Pieces.Exists(p => p.Name.StartsWith("edge_"))) > lots.Count / 3, "homes without edges");
        Assert.Contains(lots.SelectMany(l => l.Pieces), p => p.Name is "shrub" or "tuft");
    }

    [Fact]
    public void Lanes_leave_the_edge_to_people_and_room_between_two_cars()
    {
        foreach (var (name, y) in Flush)
        {
            var lanes = Lanes.Links.Where(l => l.Kind == LinkKind.Lane && l.Road == name).ToList();
            Assert.True(lanes.Count >= 2, $"{name} has {lanes.Count} lanes");
            foreach (var l in lanes)
            {
                double off = Math.Abs(l.Y + l.At(l.Length / 2).Y - y);
                // the widest car is 1.8 m: half a meter between two that meet, and none over the edge where people walk
                Assert.InRange(off, .9 + .25, 2.5 - .9);
            }
        }
        Assert.DoesNotContain(Lanes.Links, l => l.Road == "Hoso");
    }

    [Fact]
    public void Nobody_parks_on_them()
    {
        Assert.Contains(Lanes.Spaces, s => s.In.Road is "Nishi" or "Kita" or "Higashi");
        Assert.DoesNotContain(Lanes.Spaces, s => s.In.Road is "Shizuka" or "Furui" or "Hoso");
        Assert.DoesNotContain(Town.Sections.Where(s => s.Title is "road Shizuka" or "road Furui" or "road Hoso").SelectMany(s => s.Pieces), p => p.Name is "car" or "truck");
    }

    [Fact]
    public void A_way_for_people_runs_along_both_sides_past_every_pole()
    {
        foreach (var (name, y) in Flush)
        {
            var poles = Town.Sections.Where(s => s.Title == $"road {name}").SelectMany(s => s.Pieces).Where(p => p.Name.StartsWith("pole_")).ToList();
            if (name == "Shizuka") Assert.True(poles.Count > 3, $"{name} has {poles.Count} poles");         // none stand in an old town
            foreach (int side in new[] { -1, 1 })
            {
                var ways = Walks.Value.Where(w => w.Road == name && w.Over == null && Math.Sign(w.A.Y - y) == side).ToList();
                Assert.True(ways.Sum(w => w.Length) > 130, $"{name}, side {side}: {ways.Sum(w => w.Length):0} m of way");
                foreach (var w in ways)
                    for (float s = 0; s <= w.Length; s += .5f)
                        foreach (bool back in new[] { false, true })
                        {
                            var at = new Vector2((float)w.A.X, (float)w.A.Y) + w.At(back, s);
                            Assert.InRange(Math.Abs(at.Y - y), 2.5, 3.5);
                            Assert.True(Ground.PushOut(at, .2f, .3f).Length() < .05f, $"{name}: the way leads into something at {at}");
                        }
            }
        }
        Assert.DoesNotContain(Walks.Value, w => w.Road == "Hoso" && w.Over == null);
    }

    /// <summary>Three minutes of the town's traffic and its people together.</summary>
    [Fact]
    public void Cars_drive_and_people_walk_there_and_leave_each_other_alone()
    {
        var set = TinyTown.Settings(24, 1);
        var run = new TrafficRun(Region, Ground, set, 80, 60, null, Map.Value);
        var s = PeopleSettings.Parse(Recording.Read("people.txt"));
        (s.People, s.Seed) = (60, 1);
        var people = new People(run.Cars.Map, s, run.Cars.All) { World = Ground };
        var drove = new Dictionary<string, HashSet<int>>();
        var walked = new Dictionary<string, HashSet<int>>();
        int step = 0;
        run.Run(180, now =>
        {
            people.Move(new(80, 60, 500, 0, 3, 1.5f, default), now);
            if (step++ % 30 != 0) return;
            foreach (var c in run.Cars.All) if (c.Doing == Doing.Driving && c.On is { Kind: LinkKind.Lane } l && c.Speed > 2) (drove.TryGetValue(l.Road, out var set) ? set : drove[l.Road] = new()).Add(c.Number);
            foreach (var p in people.All.Where(p => p.Does == Does.Walks && p.Way!.Over == null)) (walked.TryGetValue(p.Way!.Road, out var set) ? set : walked[p.Way.Road] = new()).Add(p.Number);
        });
        say.WriteLine("drove: " + string.Join(", ", drove.Select(d => $"{d.Key} {d.Value.Count}")));
        say.WriteLine("walked: " + string.Join(", ", walked.Select(d => $"{d.Key} {d.Value.Count}")));
        foreach (var (name, _) in Flush)
        {
            Assert.True(drove.GetValueOrDefault(name)?.Count >= 1, $"no cars on {name}");
            Assert.True(walked.GetValueOrDefault(name)?.Count >= 2, $"nobody walks on {name}");
        }
        Assert.False(drove.ContainsKey("Hoso"));
        Assert.Empty(run.Touched);
        Assert.Empty(run.Off);
        Assert.Empty(run.Stands);
        Assert.All(people.All, p => Assert.Equal(0, p.Frights));
    }

    /// <summary>No traffic drives there, so only the player finds out whether the way in, the lane and the way out are wide enough.</summary>
    [Fact]
    public void The_car_gets_into_a_narrow_lane_and_out_again_without_touching_a_house()
    {
        foreach (var (way, touched) in Through(Region, Ground, 0, "Hoso")) Assert.True(touched == "", $"{way}: {touched}");
    }

    /// <summary>From each road that the lane meets, both ways of it, through the lane and off to both sides, on the left of the wide ones. Touched: where, or "".</summary>
    internal static List<(string Way, string Touched)> Through(Region region, World world, int hub, string lane)
    {
        var (plan, all) = (region.Plan.Hubs[hub], new List<(string, string)>());
        var road = plan.Roads.Find(r => r.Name == lane)!;
        var ends = new Crossings(plan)[road];
        Vector2 At(Road r, double u, double left) => r.At(u, r.Vertical ? -left : left) is var (x, y) ? new((float)(x + plan.X), (float)(y + plan.Y)) : default;
        foreach (var (a, b) in new[] { (ends[0], ends[^1]), (ends[^1], ends[0]) })
            foreach (int from in new[] { -1, 1 })
                foreach (int to in new[] { -1, 1 })
                {
                    // a road that ends there has only one way
                    if (a.V + from * 20 < a.Other.A || a.V + from * 20 > a.Other.B || b.V + to * 16 < b.Other.A || b.V + to * 16 > b.Other.B) continue;
                    double In = Math.Sign(b.U - a.U);
                    // as people do it: a wide bend, begun and ended on the outside
                    Vector2 Beside(Meeting m, double d, double inside) { var (p, q) = (At(m.Other, m.V + d, 1.3), At(m.Other, m.V + d, -1.3)); var mid = At(road, inside, 0); return Vector2.Distance(p, mid) > Vector2.Distance(q, mid) ? p : q; }
                    var way = new List<Vector2> { At(a.Other, a.V + from * 20, -from * 1.25), Beside(a, from * 6, a.U + In * 20), At(road, a.U + In * 7, 0), At(road, b.U - In * 6, 0), Beside(b, to * 6, b.U - In * 20), At(b.Other, b.V + to * 16, to * 1.25) };
                    all.Add(($"{a.Other.Name} {(from < 0 ? "ahead" : "back")}, {lane}, {b.Other.Name} {(to > 0 ? "ahead" : "back")}", Follow(world, way)));
                }
        return all;
    }

    internal static string Follow(World world, List<Vector2> way)
    {
        var line = new List<Vector2>();
        for (int i = 1; i < way.Count; i++)
        {
            // rounded where it bends
            var (p, q) = (way[i - 1], way[i]);
            Vector2 In(int k) => Vector2.Normalize(k == 0 ? way[1] - way[0] : k == way.Count - 1 ? way[k] - way[k - 1] : k % 2 == 1 ? way[k] - way[k - 1] : way[k + 1] - way[k]) * (q - p).Length();
            for (float t = 0; t < 1; t += .25f / (q - p).Length()) line.Add(Curved(p, q, In(i - 1), In(i), t));
        }
        var car = new Car(CarValues.Parse(Recording.Read("cars", "kei.txt")), world, Handling.Parse(Recording.Read("handling.txt")));
        var start = line[4] - line[0];
        car.Place(line[0], MathF.Atan2(start.Y, start.X), world.GroundAt(line[0]).Height);
        for (int step = 0, next = 0; step < 120 * 90; step++)
        {
            var s = car.Latest;
            while (next < line.Count && Vector2.Distance(line[next], s.InWorld) < 3.2f) next++;
            if (next == line.Count) return "";
            var to = line[next] - s.InWorld;
            float off = MathF.IEEERemainder(MathF.Atan2(to.Y, to.X) - s.Heading, 2 * MathF.PI);
            car.Advance(new(Math.Clamp((2.6f - s.Speed) * .8f, -1, 1), Math.Clamp(off * 2.2f, -1, 1), true), Car.Step);
            if (car.Scrape != null || world.PushOut(s.InWorld, .6f).Length() > .01f) return FormattableString.Invariant($"touches something at {s.InWorld.X:0.0},{s.InWorld.Y:0.0}, heading {s.Heading * 180 / MathF.PI:0}");
        }
        return "never arrives";
    }

    static Vector2 Curved(Vector2 p, Vector2 q, Vector2 from, Vector2 to, float t)
    {
        float t2 = t * t, t3 = t2 * t;
        return (2 * t3 - 3 * t2 + 1) * p + (t3 - 2 * t2 + t) * from + (3 * t2 - 2 * t3) * q + (t3 - t2) * to;
    }
}
