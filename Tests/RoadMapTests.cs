using System.Numerics;
using CarPhysics;
using CityCelTest;
using CityGen;
using Traffic;
using Xunit;
using Xunit.Abstractions;

/// <summary>The lanes that traffic drives on, of every hub and freeway in city.txt.</summary>
public class RoadMapTests(ITestOutputHelper output)
{
    /// <summary>In a browser the first step after a jump stood still for 0.8 s, until the roads of the traffic were made. A jump asks whether they are there, in each of its turns.</summary>
    [Fact]
    public async Task Whether_the_roads_of_a_place_are_there_never_waits_and_begins_only_those()
    {
        await Alone.Run(() =>
        {
            int asked = 0;
            var region = TinyTown.Region;
            var map = new RoadMap([(region.Plan, new(0, 0, 1000, 1000))], _ => { asked++; return Task.FromResult(region); });
            Assert.True(map.Has(9000, 500, 400));
            Assert.Equal(0, asked);
            Assert.False(map.Has(1500, 500, 400));
            int steps = 0;
            while (!map.Has(1500, 500, 400)) { Assert.True(Beside.Step()); steps++; }
            Assert.True(steps > 1);
            map.Near(1500, 500, 400, []);
            Assert.False(Beside.Step());
            Assert.Equal(1, asked);
            return 0;
        });
    }

    static readonly Region City = RegionTests.Region;
    internal static readonly RoadMap Map = new(City);
    static readonly Network[] Hubs = Enumerable.Range(0, Map.Hubs).Where(i => Map.Plan(i).Roads.Count > 0).Select(Map.Hub).ToArray();
    static readonly Network[] All = Hubs.Concat(Enumerable.Range(0, Map.Freeways).Select(Map.Freeway)).ToArray();

    static readonly World Ground = new(City);

    static IEnumerable<Link> On(Link l) => l.Leaves == null ? l.Next : [Map.Over(l)];
    static string Name(Link l) => $"{l.Network.Name}.{l.Road} {l.Kind} {l.Number} from {l.X + l.At(0).X:0.0},{l.Y + l.At(0).Y:0.0} to {l.X + l.At(l.Length).X:0.0},{l.Y + l.At(l.Length).Y:0.0}";

    /// <summary>A car that ends up where nothing leads on would have to vanish or turn around.</summary>
    [Fact]
    public void EveryLaneLeadsToEveryOther()
    {
        var before = All.SelectMany(n => n.Links).ToDictionary(l => l, _ => new List<Link>());
        foreach (var l in before.Keys) foreach (var o in On(l)) before[o].Add(l);
        HashSet<Link> Reach(Func<Link, IEnumerable<Link>> next)
        {
            var first = before.Keys.First();
            var seen = new HashSet<Link> { first };
            var open = new Stack<Link>(seen);
            while (open.TryPop(out var l)) foreach (var o in next(l)) if (seen.Add(o)) open.Push(o);
            return seen;
        }
        var bad = before.Keys.Except(Reach(On)).Concat(before.Keys.Except(Reach(l => before[l]))).Select(Name).ToList();
        foreach (var n in All) output.WriteLine($"{n.Name}: {n.Links.Count} links, {n.Crossings.Count} crossings, {n.Crossings.Count(c => c.Lights)} with lights, {n.Spaces.Count} spaces, {n.Lanes:0} m");
        Assert.True(bad.Count == 0, string.Join("\n", bad));
    }

    /// <summary>
    /// A route inside a hub never has to leave it: a gap here would send a car over the freeway and back to get across town. Of a freeway's two
    /// lanes one is enough, since cars take the right one before they arrive.
    /// </summary>
    [Fact]
    public void EveryHubIsJoinedInItself() => Assert.Empty(CityChecks.CutOff(Map));

    /// <summary>Every road that two cars can use has its lanes: one that is left out would stand empty.</summary>
    [Fact]
    public void EveryRoadHasTrafficBothWays()
    {
        foreach (var hub in Hubs)
            foreach (var road in Map.Plan(hub.Hub).Roads.Where(r => r.Class is not ("alley" or "narrow")).Select(r => r.Name).Concat(Map.Plan(hub.Hub).Decks.Select(d => d.Name)))
            {
                var ways = hub.Links.Where(l => l.Kind == LinkKind.Lane && l.Road == road).Select(l => l.Way(l.Length / 2)).ToList();
                Assert.True(ways.Exists(w => w.X + w.Y > 0) && ways.Exists(w => w.X + w.Y < 0), $"{hub.Name}.{road} has {ways.Count} lanes");
            }
    }

    /// <summary>A jump or a kink between two links would show as a car that twitches.</summary>
    [Fact]
    public void LinksJoinSmoothly() => Assert.Empty(CityChecks.Jumps(City, Map).Select(j => j.What));

    /// <summary>A lane keeps away from parked cars and comes back between them. With a corner in it traffic braked to 14 km/h for each, on a road that is free.</summary>
    [Fact]
    public void Traffic_need_not_brake_for_the_lane_between_parking_places()
    {
        var slow = Hubs.SelectMany(n => n.Links).Where(l => l.Kind == LinkKind.Lane && Map.Plan(l.Network.Hub).Roads.Exists(r => r.Name == l.Road && r.Class == "street") && l.Fastest < .8f * 30 / 3.6f)
            .Select(l => $"{Name(l)}: {l.Fastest * 3.6f:0} km/h").ToList();
        Assert.True(slow.Count == 0, $"{slow.Count}\n" + string.Join("\n", slow.Take(20)));
    }

    /// <summary>A car on its lane stands on the asphalt, at the height where the player's car would, with nothing solid in its way. Trucks are the widest.</summary>
    [Fact]
    public void LanesAreFreeAndOnTheRoad() => Assert.Empty(CityChecks.Uneven(City, Map, Ground));

    /// <summary>What the host tells about a car reaches 327 m up and down from the player who hears of it. Beyond that the car would hang in the air there.</summary>
    [Fact]
    public void No_two_roads_so_close_that_players_hear_of_both_are_too_far_apart_in_height()
    {
        var places = All.SelectMany(n => n.Links).Select(l => l.At(l.Length / 2) is var p ? (X: l.X + p.X, Y: l.Y + p.Y, p.Z, Link: l) : default).ToArray();
        var near = places.ToLookup(p => ((int)Math.Floor(p.X / 1000), (int)Math.Floor(p.Y / 1000)));
        var worst = places.AsParallel().Select(p =>
        {
            var far = (Apart: 0f, What: "");
            for (int i = -1; i < 2; i++)
                for (int k = -1; k < 2; k++)
                    foreach (var o in near[((int)Math.Floor(p.X / 1000) + i, (int)Math.Floor(p.Y / 1000) + k)])
                        if (o.Z - p.Z > far.Apart && Math.Sqrt((o.X - p.X) * (o.X - p.X) + (o.Y - p.Y) * (o.Y - p.Y)) < 1000) far = (o.Z - p.Z, $"{Name(p.Link)} and {Name(o.Link)}");
            return far;
        }).MaxBy(f => f.Apart);
        output.WriteLine($"{worst.Apart:0} m: {worst.What}");
        Assert.InRange(worst.Apart, 0, 310);
    }

    /// <summary>On its roads a delivery truck keeps its wheels on the asphalt, and touches neither parked cars nor anything at a corner, nor anything above. And it gets from most towns to the next ones.</summary>
    [Fact]
    public void Delivery_trucks_have_room_on_all_roads_that_they_use()
    {
        var truck = CarKind.All.Single(k => k.Wide);
        var bad = new List<string>();
        foreach (var n in All)
        {
            var origin = Car.Near(new((float)n.Links[0].X, (float)n.Links[0].Y));
            var world = Ground.From(origin);
            var before = n.Links.Where(l => l.Wide).SelectMany(l => l.Next.Select(o => (From: l, To: o))).ToLookup(p => p.To, p => p.From);
            foreach (var l in n.Links.Where(l => l.Wide))
            {
                // the links before and after it matter only at its ends
                Vector2 from = new((float)(l.X - origin.X), (float)(l.Y - origin.Y));
                Link[] into = [.. before[l].DefaultIfEmpty(l)], on = [.. l.Next.Where(o => o.Wide).DefaultIfEmpty(l)];
                var found = into.Select(b => Touches(world, from, l, b, on[0], 0, 4)).Append(Touches(world, from, l, into[0], on[0], 4, l.Length - 4)).Concat(on.Select(a => Touches(world, from, l, into[0], a, Math.Max(l.Length - 4, 0), l.Length)));
                bad.AddRange(found.OfType<string>().Distinct().Select(what => $"{Name(l)}: {what}"));
            }
        }
        var towns = Hubs.Where(h => h.Links.Exists(l => l.Wide)).Select(h => h.Name).ToArray();
        output.WriteLine($"{All.Sum(n => n.Links.Count(l => l.Wide))} of {All.Sum(n => n.Links.Count)} links, in {string.Join(", ", towns)}");
        Assert.True(bad.Count == 0, $"{bad.Count}\n" + string.Join("\n", bad.Take(30)));
        Assert.True(towns.Length >= Hubs.Length * 2 / 3, $"{towns.Length} of {Hubs.Length} towns");

        string? Touches(IWorld world, Vector2 from, Link l, Link b, Link a, float first, float last)
        {
            Vector3 At(float s) => s < 0 && b != l ? b.At(b.Length + s) : s > l.Length && a != l ? a.At(s - l.Length) : l.At(s);
            for (float s = first; s < Math.Min(last, l.Length); s += 1)
            {
                Vector3 front = At(s + truck.Front), rear = At(s + truck.Rear), along = Vector3.Normalize(front - rear), middle = rear - along * truck.Rear;
                Vector2 ahead = Vector2.Normalize(new(along.X, along.Y)), left = new(-ahead.Y, ahead.X), at = from + new Vector2(middle.X, middle.Y);
                foreach (var w in truck.Body.Wheels)
                    if (world.GroundAt(at + ahead * w.X + left * w.Y, middle.Z + along.Z * w.X + .5f).Surface is not Surface.Road and var on) return $"a wheel on {on} at {s:0}";
                for (float x = truck.Tail; x < truck.Nose + .1f; x += truck.Length / 6)
                    foreach (int side in new[] { 1, -1 })
                        foreach (float z in new[] { .4f, 2.8f })
                            if (world.PushOut(at + ahead * x + left * side * truck.Half, .02f, middle.Z + along.Z * x + z) != default) return $"touches something at {s:0}, {x:0.0} m ahead, side {side}, {z} m up";
            }
            return null;
        }
    }

    /// <summary>Japan drives on the left: the middle of the road is on the right of every lane.</summary>
    [Fact]
    public void LanesAreOnTheLeft()
    {
        foreach (var hub in Hubs)
            foreach (var l in hub.Links.Where(l => l.Kind == LinkKind.Lane))
            {
                var p = l.At(l.Length / 2);
                var w = l.Way(l.Length / 2);
                float off;
                if (Map.Plan(hub.Hub).Roads.Find(r => r.Name == l.Road) is { } r)
                {
                    if (r.Course != null)
                    {
                        double x = l.X + p.X - Map.Plan(hub.Hub).X, y = l.Y + p.Y - Map.Plan(hub.Hub).Y;
                        if (!r.Locate(x, y, out double u, out _)) u = new[] { r.A, r.B }.MinBy(e => Math.Pow(r.At(e, 0).X - x, 2) + Math.Pow(r.At(e, 0).Y - y, 2));    // it goes on straight past the end, up to a freeway
                        var (c, d) = (r.At(u, 0), r.Way(u));
                        Assert.True(Math.Abs((x - c.X) * d.X + (y - c.Y) * d.Y) < 15, $"{Name(l)} is not beside its road");
                        off = (float)((y - c.Y) * d.X - (x - c.X) * d.Y) * MathF.Sign(Vector2.Dot(w, new((float)d.X, (float)d.Y)));
                    }
                    else off = r.Vertical ? (p.X - (float)r.C) * -MathF.Sign(w.Y) : (p.Y - (float)r.C) * MathF.Sign(w.X);
                }
                else
                {
                    var line = City.Hubs[hub.Hub].Decks.First(d => d.Name == l.Road).Line;
                    Assert.True(line.Locate(l.X + p.X, l.Y + p.Y, out double s, out double o));
                    var d = line.Way(s);
                    off = (float)o * MathF.Sign(Vector2.Dot(w, new((float)d.X, (float)d.Y)));
                }
                Assert.True(off is > .5f and < 9, $"{Name(l)} is {off:0.0} m left of the middle");
            }
        foreach (var f in All.Except(Hubs))
            foreach (var l in f.Links)
            {
                var p = l.At(l.Length / 2);
                var line = City.Freeways[f.Freeway].Line;
                Assert.True(line.Locate(l.X + p.X, l.Y + p.Y, out double s, out double off));
                var d = line.Way(s);
                Assert.True(off * Vector2.Dot(l.Way(l.Length / 2), new((float)d.X, (float)d.Y)) > 1, Name(l));
            }
    }

    /// <summary>A straight street that goes on under another name, and two streets that meet the main road 25 m apart from opposite sides.</summary>
    const string Close = """
        hub A A at 0,0
        road Main main 0,0 -> 150,0
        road East street 85,0 -> 85,80
        road Top street 60,80 -> 85,80
        road West street 60,-80 -> 60,0
        road Low street 60,-80 -> 150,-80
        road End street 150,-80 -> 150,0
        road Far street 60,80 -> 0,80
        road Side street 0,0 -> 0,80
        """;

    [Fact]
    public void Lanes_go_on_where_one_straight_street_ends_in_another()
    {
        var region = RegionBuilder.Build(RegionPlan.Parse(Close));
        var net = new RoadMap(region).Hub(0);
        foreach (var r in region.Plan.Hubs[0].Roads)
            Assert.True(net.Links.Where(l => l.Kind == LinkKind.Lane && l.Road == r.Name).Select(l => l.Way(l.Length / 2) is var w && w.X + w.Y > 0).Distinct().Count() == 2, $"{r.Name} has no lanes both ways");
        Assert.DoesNotContain(net.Links, l => l.Around);
        Assert.Equal(["Far", "Top"], net.Links.Where(l => l.Kind == LinkKind.Turn && l.Next[0].Road != l.Road && l.Road is "Far" or "Top" && l.Next[0].Road is "Far" or "Top").Select(l => l.Road).Order());
        Assert.Empty(CityChecks.CloseCrossings(new(region)));
    }

    /// <summary>17.8 m is what two streets need on a main road: 3.5 m to the edge of each, 4.9 m for each zebra crossing, and 1 m of lane.</summary>
    [Theory]
    [InlineData(75, 1)]
    [InlineData(77, 1)]
    [InlineData(78, 0)]
    public void Check_names_crossings_with_no_room_for_lanes_between_them(int east, int found)
    {
        var region = RegionBuilder.Build(RegionPlan.Parse(Close.Replace("85,", $"{east},")));
        var all = CityChecks.CloseCrossings(new(region)).ToList();
        Assert.Equal(found, all.Count);
        if (found > 0) Assert.Equal((2, $"West and East meet Main in A {east - 60} m apart, and traffic has no room between them: put them 18 m apart or more"), (all[0].Line, all[0].Message));
    }

    /// <summary>From one side of the streets nobody can turn around to the other, except by way of Beta, until a street leads into the open.</summary>
    [Theory]
    [InlineData("", true)]
    [InlineData("road Open street 60,-150 -> 100,-150\n", false)]
    public void Check_names_streets_that_cars_only_get_to_by_leaving_the_town(string more, bool found)
    {
        var region = RegionBuilder.Build(RegionPlan.Parse($"""
            hub Alpha A at 100,500
            road Main main 0,0 -> 120,0
            road Side street 120,0 -> 120,90
            road Loop street 0,90 -> 120,90
            road Close street 0,0 -> 0,90
            road Out main 60,-200 -> 60,0
            {more}hub Beta B at 160,-900
            road Gate main 0,0 -> 0,120
            road Cross street -60,60 -> 60,60
            freeway Link L Alpha.Out south -> Beta.Gate north
            """));
        var all = CityChecks.CutOff(new(region)).ToList();
        Assert.Equal(found, all.Count > 0);
        if (found) Assert.Equal("city.txt:3: traffic can't get from Close, Loop and Side to Side, nor from Side to Close and Loop without leaving Alpha: lead a short street from Side into the open, where cars turn around, or one that leads back into the town", $"{Assert.Single(all)}");
    }

    /// <summary>Beta's only road is too short to turn around, so no lane leads there, over the freeway or to it. Cars drove on into lanes that had been taken away.</summary>
    [Fact]
    public void No_lane_leads_over_a_freeway_into_a_town_without_lanes()
    {
        var region = RegionBuilder.Build(RegionPlan.Parse("""
            hub Alpha A at 100,50
            road Main main 0,0 -> 120,0
            road Side street 60,0 -> 60,80
            road Loop street 60,80 -> 0,80
            road Close street 0,0 -> 0,80
            hub Beta B at 900,50
            road Gate main 0,0 -> 20,0
            freeway Link L Alpha.Main east -> Beta.Gate west
            """));
        var map = new RoadMap(region);
        Assert.Equal((true, 0, 0), (map.Hub(0).Links.Count > 0, map.Hub(1).Links.Count, map.Freeway(0).Links.Count));
        Assert.All(map.Hub(0).Links, l => Assert.Null(l.Leaves));

        var run = new TrafficRun(region, new World(region), TinyTown.Settings(12, 1), 160, 90);
        run.Run(60);
        Assert.Contains(run.Cars.All, c => c.Doing == Doing.Driving);
        Assert.Empty(run.Off);
        Assert.Empty(run.Stands);
    }

    /// <summary>Two towns whose main roads end in the open: cars turn around there, and drive over the freeway from one to the other.</summary>
    [Fact]
    public void Cars_turn_around_where_a_main_road_ends_in_the_open()
    {
        var region = RegionBuilder.Build(RegionPlan.Parse("""
            hub Alpha A at 100,50
            road Main main 0,0 -> 120,0
            road Side street 60,0 -> 60,80
            road Back street 0,80 -> 120,80
            hub Beta B at 900,50
            road Gate main 0,0 -> 120,0
            freeway Link L Alpha.Main east -> Beta.Gate west
            """));
        var world = new World(region);
        var run = new TrafficRun(region, world, TinyTown.Settings(12, 1), 160, 90);
        var map = run.Cars.Map;
        Assert.True(map.Freeway(0).Enter.Count > 0);
        foreach (var (hub, road) in new[] { (0, "Main"), (1, "Gate") })
        {
            var turn = map.Hub(hub).Links.Single(l => l.Around && l.Road == road);
            foreach (var kind in CarKind.All.Where(k => !k.Wide))
            {
                var one = new TrafficRun(region, world, TinyTown.Settings(12, 1), turn.X + turn.At(0).X, turn.Y + turn.At(0).Y, map: map);
                var car = one.Cars.All.First(c => c.Kind == kind);
                one.Cars.Put(car, turn.From!.Length - 15, 5, turn.From, turn, turn.Next[0]);
                bool turned = false, back = false;
                one.Run(30, _ => { turned |= car.Why == "turns around"; back |= turned && car.Swings.Count == 0 && car.S > 10; });
                Assert.True(back, $"{kind.Model} on {road}: {car.Why}");
                Assert.Empty(one.Off);
            }
        }
        run.Run(300);
        Assert.Empty(run.Off);
        Assert.Empty(run.Touched);
        Assert.Empty(run.Stands);
    }
}
