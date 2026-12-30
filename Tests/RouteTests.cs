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
        route = To(Far, new(20, 1.6f), East);
        long bytes = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 1; i < way.Count; i++) route.Follow(Far, way[i], 0, East);
        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - bytes);
    }

    /// <summary>In the very frame, and without garbage: a driver who misses a turn sees the next way at once.</summary>
    [Fact]
    public void A_car_that_leaves_the_way_has_another_one_right_away()
    {
        var goal = new Vector2(128, 80);
        var route = To(goal, new(20, 1.6f), East);
        Assert.Contains(Line(route), p => p.Y < 10 && p.X > 80);
        long bytes = GC.GetAllocatedBytesForCurrentThread();
        for (float y = 5; y < 50; y++) route.Follow(goal, new(63.4f, y), 0, North);          // up Naka instead of straight on
        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - bytes);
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
