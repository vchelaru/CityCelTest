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
}
