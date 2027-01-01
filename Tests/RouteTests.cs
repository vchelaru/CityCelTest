using System.Diagnostics;
using System.Numerics;
using CityGen;
using Traffic;
using Xunit;
using Xunit.Abstractions;

/// <summary>The line on the maps from the car to where a quest leads, in the town of tiny_town.txt.</summary>
public class RouteTests(ITestOutputHelper output)
{
    static readonly RoadMap Map = new(TinyTown.Region);
    static readonly Link[] Links = Enumerable.Range(0, Map.Hubs).Select(Map.Hub).Append(Map.Freeway(0)).SelectMany(n => n.Links).Where(l => l.Kind is LinkKind.Lane or LinkKind.Turn).ToArray();
    static readonly Vector2 Far = new(760, 65);              // on Oku, at the other end of the freeway
    const float East = 0, North = MathF.PI / 2, West = MathF.PI, South = -MathF.PI / 2;

    static Route To(Vector2? goal, Vector2 car, float heading)
    {
        var route = new Route(Map);
        route.Follow(goal, car, 0, heading, true);
        return route;
    }

    static List<Vector2> Line(Route route) => route.Leads ? [route.Start, .. route.Points.Skip(route.First)] : [];
    static float Length(List<Vector2> line) => line.Zip(line.Skip(1), Vector2.Distance).Sum();
    static string Text(IEnumerable<Vector2> line) => string.Join(" ", line.Select(p => $"{p.X:0},{p.Y:0}"));

    /// <summary>Without gaps, on the left side of the road all the way, and up to the goal.</summary>
    [Theory]
    [InlineData(20, 1.6f, East)]
    [InlineData(110, 5, West)]
    [InlineData(63.4f, 90, South)]
    [InlineData(1.6f, 100, South)]
    [InlineData(100, 110.9f, West)]
    public void The_line_runs_along_the_lanes_up_to_the_goal(float x, float y, float heading)
    {
        var line = Line(To(Far, new(x, y), heading));
        Assert.True(line.Count > 10);
        Assert.True(Vector2.Distance(line[^1], Far) < 3, Text(line));
        for (int i = 2; i < line.Count; i++)
        {
            Assert.InRange(Vector2.Distance(line[i - 1], line[i]), 0, 30);
            Vector2 way = Vector2.Normalize(line[i] - line[i - 1]), at = (line[i] + line[i - 1]) / 2;
            Assert.True(Array.Exists(Links, l => l.Closest(at.X, at.Y) is var c && c.Far < 2 && Vector2.Dot(l.Way(c.S), way) > .8f), $"no lane leads from {line[i - 1]} to {line[i]}\n{Text(line)}");
        }
    }

    /// <summary>From one side of the town to the other over the street between them, which is 60 m less than over the one above or the one below it.</summary>
    [Theory]
    [InlineData(-1.6f, 30, North, 131.6f, 80, 180)]
    [InlineData(63.4f, 40, South, 90, 0, 65)]
    public void It_is_the_shortest_one(float x, float y, float heading, float toX, float toY, float meters)
    {
        var line = Line(To(new(toX, toY), new(x, y), heading));
        Assert.True(MathF.Abs(Length(line) - meters) < 15, $"{Length(line)} m: {Text(line)}");
    }

    /// <summary>
    /// Made-up lanes: from a main road straight on along 600 m of street at 30 km/h, or up a ramp to the left, over 640 m of a road overhead in a wide arc at 50 km/h and down again. The
    /// way over the deck is longer and has two turns, and it takes half the time. way: 1 from west to east, -1 the same lanes turned around.
    /// </summary>
    [Theory]
    [InlineData(1, false)]
    [InlineData(-1, false)]
    [InlineData(1, true)]
    [InlineData(-1, true)]
    public void It_takes_the_faster_road_overhead_though_the_street_below_is_shorter_unless_the_shortest_is_asked_for_as_for_a_race(int way, bool shortest)
    {
        const float kmh = 1 / 3.6f;
        var net = new Network("made up", 0, -1);
        Link Add(LinkKind kind, string road, float fastest, int side, Link? from, params (float X, float Y, float Z)[] points)
        {
            var l = new Link(kind, road, fastest * kmh, 0, 0, points.Select(p => new Vector3(p.X * way, p.Y * way, p.Z)).ToArray()) { Side = side, From = from };
            from?.Next.Add(l);
            net.Links.Add(l);
            return l;
        }
        var start = Add(LinkKind.Lane, "Nishi", 40, 0, null, (-60, 0, 0), (0, 0, 0));
        var below = Add(LinkKind.Lane, "Shita", 30, 0, Add(LinkKind.Turn, "Nishi", 30, 0, start, (0, 0, 0), (10, 0, 0)), (10, 0, 0), (610, 0, 0));
        var deck = Add(LinkKind.Lane, "Kosoku", 50, 0, Add(LinkKind.Turn, "Nishi", 40, 1, start, (0, 0, 0), (5, 2, 0), (10, 8, 0)), Enumerable.Range(0, 61).Select(i => (10f + i * 10, 8 + 100 * MathF.Sin(MathF.PI * i / 60), 6f)).ToArray());          // a wide arc: a corner would slow it down
        var end = Add(LinkKind.Lane, "Higashi", 40, 0, Add(LinkKind.Turn, "Shita", 30, 0, below, (610, 0, 0), (620, 0, 0)), (620, 0, 0), (680, 0, 0));
        Add(LinkKind.Turn, "Kosoku", 40, -1, deck, (610, 8, 0), (615, 2, 0), (620, 0, 0)).Next.Add(end);
        Assert.True(deck.Length > below.Length + 30);

        var lanes = Lanes.Steps([net], l => l).Last()!;
        var line = new List<Vector2>();
        Assert.True(WaysTo.Steps(lanes, new Vector2(670, 0) * way, shortest).Last()!.From(new Vector2(-50, 0) * way, 0, way > 0 ? East : West, line));
        if (shortest)
        {
            Assert.DoesNotContain(line, p => MathF.Abs(p.Y) > 15);
            Assert.InRange(Length(line), 715, 725);
            return;
        }
        Assert.Contains(line, p => MathF.Abs(p.Y) > 15);
        Assert.InRange(Length(line), 740, 780);
    }

    /// <summary>In a street a driver can turn around, across a barrier not.</summary>
    [Fact]
    public void It_leads_back_in_a_street_but_not_across_a_barrier()
    {
        var street = Line(To(new(65, 20), new(63.4f, 45), North));
        Assert.True(Length(street) < 45, Text(street));
        var (x, y) = TinyTown.Region.Freeways[0].Line.At(300, 4);
        var line = Line(To(new(20, 0), new((float)x, (float)y), East));
        Assert.True(line[3].X > line[1].X && Length(line) > 700, Text(line));
    }

    /// <summary>The lanes of both directions are so close that the old line would still count as the way that the car is on.</summary>
    [Fact]
    public void After_a_car_has_turned_around_in_an_opening_of_a_freeway_the_line_leads_the_way_it_drives()
    {
        var region = RegionTests.Fixed;
        var f = region.Freeways[0];
        var goal = f.Line.At(0) is var (gx, gy) ? new Vector2((float)gx, (float)gy) : default;
        double middle = (f.Openings[0].From + f.Openings[0].To) / 2;
        Vector2 At(double s, double off) => f.Line.At(s, off) is var (x, y) ? new((float)x, (float)y) : default;
        float Way(double s) => (float)(f.Line.Degrees(s) * Math.PI / 180);
        var route = new Route(new RoadMap(region));
        route.Follow(goal, At(middle - 100, f.Lane(0, middle)), 0, Way(middle - 100), true);
        for (double s = middle - 100; s <= middle; s++) route.Follow(goal, At(s, f.Lane(0, s)), 0, Way(s));
        Assert.True(Length(Line(route)) > f.Line.Length, "it leads on, away from the goal");
        for (int i = 0; i <= 10; i++) route.Follow(goal, At(middle, f.Lane(0, middle) * (1 - i / 5.0)), 0, Way(middle) - MathF.PI * i / 10);
        for (double s = middle - 4; s > middle - 300; s--)
        {
            route.Follow(goal, At(s, -f.Lane(0, s)), 0, Way(s) + MathF.PI);
            var line = Line(route);
            Assert.InRange(Length(line), s - 40, s + 40);
            Assert.True(Vector2.Dot(line[1] - line[0], At(s - 5, 0) - At(s, 0)) > 0, $"it leads back at {s:0}");
        }
    }

    [Fact]
    public void What_the_car_has_passed_is_gone_and_a_drive_along_it_makes_no_garbage()
    {
        var route = To(Far, new(20, 1.6f), East);
        var way = Line(route);
        float whole = Length(way), before = whole;
        for (int i = 1; i < way.Count; i++)
        {
            route.Follow(Far, way[i], 0, East);
            float now = Length(Line(route));
            Assert.True(now < before + .1f && route.Start == way[i], $"{before} m, then {now} m");
            before = now;
        }
        Assert.InRange(before, 0, 1);
        Assert.Equal(0, Allocations.Least(() => { for (int i = 1; i < way.Count; i++) route.Follow(Far, way[i], 0, East); },
            before: () => route = To(Far, new(20, 1.6f), East)));
    }

    /// <summary>For the dashboard: as long as the line from the car on, with the dots from the last road to a goal beside it.</summary>
    [Fact]
    public void What_is_left_of_the_way_is_the_length_of_the_line_and_gets_less_along_it()
    {
        var goal = Far + new Vector2(0, 40);                      // in a field beside Oku
        var route = To(goal, new(20, 1.6f), East);
        var way = Line(route);
        Assert.InRange(Vector2.Distance(way[^1], goal), 30, 45);
        Assert.InRange(Length(way), 700, 900);
        for (int i = 0; i < way.Count; i += 7)
        {
            route.Follow(goal, way[i], 0, East);
            var line = Line(route);
            Assert.Equal(way[i], line[0]);
            Assert.InRange(route.Left - (Length(line) + Vector2.Distance(line[^1], goal)), -.05f, .05f);
            Assert.InRange(route.Left - (Length(way.Skip(i).ToList()) + Vector2.Distance(way[^1], goal)), -.5f, .5f);
        }
        Assert.Equal(0, To(null, new(20, 1.6f), East).Left);
    }

    /// <summary>In the very frame, and without garbage: a driver who misses a turn sees the next way at once.</summary>
    [Fact]
    public void A_car_that_leaves_the_way_has_another_one_right_away()
    {
        var goal = new Vector2(128, 80);
        var route = To(goal, new(20, 1.6f), East);
        Assert.Contains(Line(route), p => p.Y < 10 && p.X > 80);
        Assert.Equal(0, Allocations.Least(() => { for (float y = 5; y < 50; y++) route.Follow(goal, new(63.4f, y), 0, North); },          // up Naka instead of straight on
            before: () => route = To(goal, new(20, 1.6f), East)));
        var line = Line(route);
        Assert.Equal(new(63.4f, 49), line[0]);
        Assert.DoesNotContain(line, p => p.Y < 45);
        Assert.InRange(Vector2.Distance(line[^1], goal), 0, 4);
    }

    /// <summary>Away from all roads it begins on the closest one, and it is the car again that it begins at when that is back on a road.</summary>
    [Fact]
    public void From_a_field_it_begins_at_the_closest_road()
    {
        var route = To(Far, new(100, -60), East);
        Assert.InRange(route.Start.Y, -8, 8);
        Assert.InRange(route.Start.X, 95, 105);
        for (float y = -60; y <= -4; y++) route.Follow(Far, new(100, y), 0, North);
        Assert.Equal(new(100, -4), route.Start);
    }

    [Fact]
    public void Without_a_goal_there_is_no_line_and_a_new_goal_has_its_own()
    {
        var car = new Vector2(20, 1.6f);
        var route = To(null, car, East);
        Assert.False(route.Leads);
        route.Follow(Far, car, 0, East, true);
        Assert.True(route.Leads);
        var next = new Vector2(65, 80);
        route.Follow(next, car, 0, East, true);
        Assert.InRange(Vector2.Distance(Line(route)[^1], next), 0, 4);
        route.Follow(null, car, 0, East);
        Assert.False(route.Leads);
    }

    /// <summary>Across the whole land from every town to every other. Writes how long the steps take that a browser does between two frames, and the look for a new way within one.</summary>
    [Fact]
    public void On_the_land_every_town_leads_to_every_other()
    {
        var map = RoadMapTests.Map;
        var hubs = Enumerable.Range(0, map.Hubs).Where(i => map.Plan(i).Roads.Count > 0).ToArray();
        var places = hubs.Select(i => map.Hub(i).Links.First(l => l.Kind == LinkKind.Lane)).Select(l => Lanes.Place(l, l.Length / 2)).ToArray();
        var clock = new Stopwatch();
        double longest = 0, search = 0, find = 0;
        T Run<T>(IEnumerable<T?> steps) where T : class
        {
            T? last = null;
            using var at = steps.GetEnumerator();
            search = 0;
            while (true)
            {
                clock.Restart();
                bool more = at.MoveNext();
                search += clock.Elapsed.TotalMilliseconds;
                longest = Math.Max(longest, clock.Elapsed.TotalMilliseconds);
                if (!more) return last!;
                last = at.Current;
            }
        }
        var lanes = Run(Lanes.Steps(map.There(0)!, map.Over));
        output.WriteLine($"{lanes.All.Length} links, made in {search:0.0} ms, longest step {longest:0.00} ms");
        var way = new List<Vector2>();
        foreach (var goal in places)
        {
            longest = find = 0;
            var ways = Run(WaysTo.Steps(lanes, goal));
            foreach (var car in places)
            {
                if (car == goal) continue;
                clock.Restart();
                bool there = ways.From(car, 0, 0, way);
                find = Math.Max(find, clock.Elapsed.TotalMilliseconds);
                Assert.True(there && Vector2.Distance(way[^1], goal) < 25, $"no way from {car} to {goal}");
            }
            output.WriteLine($"search {search:0.0} ms, longest step {longest:0.00} ms, longest look for a way {find:0.00} ms, {way.Count} points");
        }
    }
}
