using System.Numerics;
using Traffic;
using Xunit;

/// <summary>The crossings of the line where the driver has to choose a road, and by how much the line turns at each, in the town of tiny_town.txt.</summary>
public class RouteTurnTests
{
    const float East = 0, North = MathF.PI / 2;

    static Route To(Vector2 goal, Vector2 car, float heading, bool delivers = false)
    {
        var route = new Route(new RoadMap(TinyTown.Region));
        route.Follow(goal, car, 0, heading, true, delivers);
        return route;
    }

    static float Off(Route route, Vector2 place) => route.Points.Zip(route.Points.Skip(1), (a, b) => Vector2.Distance(place, a + (b - a) * Math.Clamp(Vector2.Dot(place - a, b - a) / (b - a).LengthSquared(), 0, 1))).Min();

    /// <summary>How far the line turns at most within 30 m, in degrees.</summary>
    static float Bends(Route route)
    {
        float most = 0;
        var p = route.Points;
        for (int i = 1; i + 1 < p.Count; i++)
            for (int k = i + 1; k + 1 < p.Count && Vector2.Distance(p[i], p[k]) < 30; k++)
                if (p[i] - p[i - 1] is var a && p[k + 1] - p[k] is var b && a.Length() > .5f && b.Length() > .5f) most = MathF.Max(most, MathF.Abs(MathF.Atan2(a.X * b.Y - a.Y * b.X, Vector2.Dot(a, b))) * 180 / MathF.PI);
        return most;
    }

    /// <summary>East on Omote, left into Naka, right into Yoko.</summary>
    [Fact]
    public void The_line_has_a_turn_at_each_crossing_where_it_turns_off()
    {
        var route = To(new(100, 61.6f), new(20, 1.6f), East);
        Assert.True(route.Leads);
        Assert.Collection(route.Turns,
            left => { Assert.InRange(left.Angle, 1.4f, 1.75f); Assert.InRange(left.Begins.X, 50, 65); Assert.InRange(left.Ends.Y, 0, 15); },
            right => { Assert.InRange(right.Angle, -1.75f, -1.4f); Assert.InRange(right.Begins.Y, 45, 60); Assert.InRange(right.Ends.X, 65, 80); });
        foreach (var turn in route.Turns)
        {
            Assert.InRange(Off(route, turn.Begins), 0, .3f);
            Assert.InRange(Off(route, turn.Ends), 0, .3f);
        }
    }

    /// <summary>East along all of Omote, past Naka: a crossing, and the line doesn't turn there.</summary>
    [Fact]
    public void Straight_on_over_a_crossing_turns_by_nothing()
    {
        var route = To(new(120, 1.6f), new(20, 1.6f), East);
        Assert.True(route.Leads);
        Assert.InRange(Assert.Single(route.Turns).Angle, -.05f, .05f);
    }

    /// <summary>In Hashi four streets go around a block, and each begins where another ends: the line bends by 90 degrees there, and nobody has to choose.</summary>
    [Fact]
    public void A_corner_where_one_street_ends_and_the_next_begins_is_none()
    {
        var route = To(new(730 + 40, 66.6f), new(730 - 1.6f, 20), North);
        Assert.True(route.Leads);
        Assert.InRange(Bends(route), 60, 120);
        Assert.Empty(route.Turns);
    }

    /// <summary>A delivery's line is looked for another way, over roads without lanes too, and has its turns as well.</summary>
    [Fact]
    public void The_line_of_a_delivery_has_them_too()
    {
        var route = To(new(100, 61.6f), new(20, 1.6f), East, true);
        Assert.True(route.Leads);
        Assert.Equal(2, route.Turns.Count);
        Assert.True(route.Turns[0].Angle > 1.4f && route.Turns[1].Angle < -1.4f);
        // from the narrow lane at the top of the town, which has no lanes, into Naka: the corner of the two
        route = To(new(66.6f, 80), new(30, 110), East, true);
        Assert.True(route.Leads);
        var turn = Assert.Single(route.Turns);
        Assert.InRange(turn.Angle, -1.75f, -1.4f);
        Assert.InRange(Vector2.Distance(turn.Begins, new(65, 110)), 0, 12);
        Assert.InRange(Off(route, turn.Begins), 0, .3f);
        Assert.InRange(Off(route, turn.Ends), 0, .3f);
    }
}
