using System.Numerics;
using CarPhysics;
using CityCelTest;
using PlanePhysics;
using Xunit;
using Xunit.Abstractions;

/// <summary>Where the plane stands again after a crash. Over made-up ground.</summary>
public class PlaneAgainTests(ITestOutputHelper output)
{
    static readonly PlaneValues Plane = PlaneValues.Cessna172;

    sealed class Ground : IWorld
    {
        public Func<Vector2, float> Height = _ => 0;
        public Func<Vector2, float?> Water = _ => null;
        public Func<Vector2, Surface> Kind = _ => Surface.Grass;
        public readonly List<(Vector2 From, Vector2 To, float Top)> Solids = [];
        public (float Height, Surface Surface) GroundAt(Vector2 p) => (Height(p), Kind(p));
        public GroundPoint GroundAt(Vector2 p, float below) =>
            new(Height(p), Kind(p), new((Height(p + new Vector2(.5f, 0)) - Height(p - new Vector2(.5f, 0))), (Height(p + new Vector2(0, .5f)) - Height(p - new Vector2(0, .5f)))));
        public (float Height, Vector2 Slope)? WaterAt(Vector2 p) => Water(p) is { } w && w > Height(p) ? (w, default) : null;
        public Vector2 PushOut(Vector2 c, float r) => PushOut(c, r, 0);
        public Vector2 PushOut(Vector2 c, float r, float height)
        {
            foreach (var (from, to, top) in Solids)
            {
                if (height > top + Height((from + to) / 2)) continue;
                var d = c - Vector2.Clamp(c, from, to);
                if (d == Vector2.Zero) return new(from.X - r - c.X, 0);
                if (d.Length() < r) return d / d.Length() * (r - d.Length());
            }
            return default;
        }
    }

    PlaneAgain.Place? Find(Ground g, Vector2 at, float heading = 0, Vector2 origin = default, Func<Vector2, bool>? land = null)
    {
        var took = System.Diagnostics.Stopwatch.StartNew();
        int steps = 0;
        PlaneAgain.Place? last = null;
        foreach (var p in PlaneAgain.Search(g, null, origin, at, heading, Plane, land: land)) (last, steps) = (p, steps + 1);
        output.WriteLine($"{at}: {last}, {took.ElapsedMilliseconds} ms in {steps} steps");
        return last;
    }

    /// <summary>Level within the run, nothing in it, and the plane flies away from there.</summary>
    static void Good(Ground g, PlaneAgain.Place p, Vector2 origin = default)
    {
        var near = ((IWorld)g).From(origin);
        Assert.NotNull(PlaneSpot.Stands(near, null, origin, p.Position, p.Heading, p.Height, Plane));
        var plane = new Airplane(Plane, g);
        plane.Place(p.Position, p.Heading, p.Height, origin);
        var pilot = new EasyPilot();
        var ahead = new PlaneAhead(Plane);
        for (int i = 0; i < 20 * 120 && EasyPilot.Clear(plane, plane.Below) < 15; i++)
        {
            plane.Next(pilot.Fly(plane, new(plane.Latest.Velocity.Length() > 28 ? 1 : 0, 0, 1, 0), plane.Below, 1 / 120f));
            Assert.False(ahead.Hit(plane.Latest, ((IWorld)g).From(plane.Latest.Origin), out _) > PlaneAhead.Hard, ahead.What);
        }
        Assert.InRange(EasyPilot.Clear(plane, plane.Below), 14, 20);
    }

    [Fact]
    public void In_a_field_it_stands_where_it_crashed_and_looks_on_as_it_flew()
    {
        var p = Find(new(), new(30, 40), 1)!.Value;
        Assert.Equal((new Vector2(30, 40), 1f, 0f, "near", false), (p.Position, p.Heading, p.Away, p.Step, p.Road));
        Good(new(), p);
    }

    /// <summary>A hill that is too steep everywhere on one side, with level land at its foot.</summary>
    [Fact]
    public void From_a_slope_it_comes_down_to_the_foot_of_the_hill()
    {
        var g = new Ground { Height = p => Math.Max(p.X, 0) * .3f };
        var p = Find(g, new(200, 0))!.Value;
        Assert.InRange(p.Position.X, -40, 5);
        Assert.InRange(p.Away, 190, 260);
        Assert.Equal("near", p.Step);
        Good(g, p);
    }

    /// <summary>Blocks of houses with streets between them that are too narrow for the wings, 300 m each way, and a field around.</summary>
    [Fact]
    public void From_a_street_between_houses_it_gets_out_of_the_town()
    {
        var g = new Ground { Kind = p => Math.Abs(p.X) < 300 && Math.Abs(p.Y) < 300 ? Surface.Road : Surface.Grass };
        for (int x = -300; x < 300; x += 30) for (int y = -300; y < 300; y += 30) g.Solids.Add((new(x + 4, y + 4), new(x + 26, y + 26), 9));
        var p = Find(g, default)!.Value;
        Assert.InRange(p.Away, 300, 360);
        Assert.False(p.Road);
        Good(g, p);
    }

    /// <summary>The street is wide and free, but the traffic is there: a field counts for nearer until it is 150 m farther away.</summary>
    [Theory, InlineData(100, false), InlineData(400, true)]
    public void It_stands_on_a_road_only_where_no_field_is_about_as_near(float field, bool road)
    {
        var g = new Ground { Kind = p => MathF.Abs(p.Y) < 6 ? Surface.Road : Surface.Grass };
        g.Solids.Add((new(-2000, 8), new(2000, field), 9));
        g.Solids.Add((new(-2000, -2000), new(2000, -8), 9));
        var p = Find(g, default)!.Value;
        Assert.Equal(road, p.Road);
        Good(g, p);
    }

    [Fact]
    public void From_the_water_it_gets_to_the_shore_and_may_take_off_over_the_water()
    {
        var g = new Ground { Height = p => p.X > 0 ? -8 : 1, Water = _ => 0 };
        var p = Find(g, new(300, 0))!.Value;
        Assert.InRange(p.Away, 300, 340);
        Good(g, p);
    }

    [Fact]
    public void Where_nothing_is_level_or_all_is_water_or_the_map_has_ended_it_finds_none_and_ends()
    {
        Assert.Null(Find(new() { Height = p => p.X * .25f + 12 * MathF.Sin(p.Y / 9) }, default));
        Assert.Null(Find(new() { Height = _ => -5, Water = _ => 0 }, default));
        Assert.Null(Find(new(), default, land: _ => false));
        // and back over the edge onto the map
        var p = Find(new(), new(100, 0), land: p => p.X < -12)!.Value;
        Assert.InRange(p.Position.X, -60, -12);
        Assert.InRange(MathF.Cos(p.Heading), -1, 0);
    }

    /// <summary>A trench, a wall of a garden and a wood at the end of the way: none of them is in the way that it takes.</summary>
    [Fact]
    public void It_looks_along_the_way_that_is_free()
    {
        var g = new Ground { Height = p => p.X is > 60 and < 63 ? -1.5f : 0 };
        g.Solids.Add((new(-3000, 90), new(3000, 91), 1.2f));
        g.Solids.Add((new(-3000, -2000), new(3000, -120), 14));
        var p = Find(g, default)!.Value;
        Assert.InRange(MathF.Cos(p.Heading), -1, -.9f);
        Good(g, p);
    }

    /// <summary>Crashed again right where it stands, it stands there again and not in turn somewhere else. Far from 0,0 as well.</summary>
    [Fact]
    public void A_second_crash_right_after_the_first_changes_nothing()
    {
        var g = new Ground { Height = p => MathF.Abs(p.X - 90000) < 150 ? 5 : 0 };
        var origin = Car.Near(new(90000, 40000));
        var first = Find(g, new Vector2(90150, 40000) - origin, .5f, origin)!.Value;
        Good(g, first, origin);
        var second = Find(g, first.Position, first.Heading, origin)!.Value;
        Assert.Equal((first.Position, 0f), (second.Position, second.Away));
        Assert.Equal(first.Heading, second.Heading, 3);
    }

    /// <summary>A valley between mountains, 2 km from the crash, and the sea 1 km on the other side: the plan of the land alone tells where to look.</summary>
    [Fact]
    public void Far_from_level_land_it_knows_the_closest_from_the_plan()
    {
        float? At(Vector2 p) => p.X < -1000 ? null : p.Y is > 2000 and < 2400 ? 50 : 50 + .5f * MathF.Abs(p.Y - 2000) + 30 * MathF.Sin(p.X / 60);
        var found = PlaneAgain.Fields(At, default).Last()!;
        output.WriteLine(string.Join(" ", found));
        Assert.InRange(found[0].Length(), 1950, 2200);
        Assert.All(found, f => Assert.InRange(f.Y, 1950, 2400));
        Assert.Equal(4, found.Length);
        Assert.Empty(PlaneAgain.Fields(_ => null, default).Last()!);
    }

    /// <summary>What Search leaves free is enough: the plane lifts off within Run, and then stays well over what may stand in its way. If it ever climbs worse, the numbers in PlaneAgain have to follow.</summary>
    [Theory, InlineData(0, 5), InlineData(.06f, 1)]
    public void It_lifts_off_within_the_run_and_clears_what_may_stand_behind_it(float slope, float over)
    {
        var g = new Ground { Height = p => p.X * slope };
        var plane = new Airplane(Plane, g);
        plane.Place(Vector2.Zero, 0);
        var pilot = new EasyPilot();
        float lifts = 0, least = 1e9f;
        while (plane.Latest.InWorld.X < PlaneAgain.Looks)
        {
            plane.Next(pilot.Fly(plane, new(plane.Latest.Velocity.Length() > EasyPilot.LiftsOff ? 1 : 0, 0, 1, 0), plane.Below, 1 / 120f));
            float x = plane.Latest.InWorld.X, high = plane.Latest.Height - plane.Stands;
            if (lifts == 0 && EasyPilot.Clear(plane, plane.Below) > .3f) lifts = x;
            if (x > PlaneAgain.Run + 15) least = Math.Min(least, high - PlaneAgain.Run * slope - (x - PlaneAgain.Run) * .1f);
        }
        output.WriteLine($"slope {slope}: lifts off after {lifts:F0} m, at least {least:F1} m over, {EasyPilot.Clear(plane, plane.Below):F0} m high at the end");
        Assert.InRange(lifts, 100, PlaneAgain.Run);
        Assert.InRange(least, over, 30);
    }
}
