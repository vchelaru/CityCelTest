using System.Diagnostics;
using System.Numerics;
using CarPhysics;
using PlanePhysics;
using Xunit;
using Xunit.Abstractions;

/// <summary>When a flight ends before a hit: only when nothing avoids it any more, and as late as the picture needs to get dark. Over made-up ground.</summary>
public class PlaneAheadTests(ITestOutputHelper output)
{
    const float Step = (float)Airplane.Step;

    /// <summary>Ground with a slope, and houses on it.</summary>
    sealed class Ground(Vector2 slope, params (Vector2 From, Vector2 To, float Top)[] houses) : IWorld
    {
        public (float, Surface) GroundAt(Vector2 p) => (Vector2.Dot(p, slope), Surface.Grass);
        public GroundPoint GroundAt(Vector2 p, float below) => new(Vector2.Dot(p, slope), Surface.Grass, slope);
        public Vector2 PushOut(Vector2 c, float r) => PushOut(c, r, 0);
        public Vector2 PushOut(Vector2 c, float r, float height)
        {
            foreach (var (from, to, top) in houses)
            {
                if (height > top) continue;
                var d = c - Vector2.Clamp(c, from, to);
                if (d == Vector2.Zero) return new(from.X - r - c.X, 0);
                if (d.Length() < r) return d / d.Length() * (r - d.Length());
            }
            return default;
        }
        /// <summary>m from the plane to the closest house that is as high as it.</summary>
        public float Beside(PlaneState s)
        {
            float least = 999;
            foreach (var (at, radius) in PlaneAhead.Covers)
            {
                var p = Vector3.Transform(at, s.Attitude) + new Vector3(s.Position, s.Height);
                foreach (var (from, to, top) in houses)
                    if (p.Z <= top) least = Math.Min(least, Vector2.Distance(new(p.X, p.Y), Vector2.Clamp(new(p.X, p.Y), from, to)) - radius);
            }
            return least;
        }
    }

    /// <summary>What came of a flight. Ends: the time that it was ended, with what was seen. Hit: the time of the hard hit if nobody ends it. Left: m to the closest house then. Beside: the least m to a house on the way.</summary>
    record Flown(float? Ends, PlaneAhead.Coming Comes, float EndsAt, float? Hit, float Beside, float Sank);

    static Flown Fly(Ground world, float speed, float height, float seconds, Func<float, Airplane, Stick> stick, float bank = 0)
    {
        var plane = new Airplane(PlaneValues.Cessna172, world);
        var level = plane.Level(speed, height);
        plane.Place(level, default, height, 0);
        if (bank != 0) plane.Place(plane.Latest with { Attitude = PlaneState.Facing(0, plane.Latest.NoseUp, bank) });
        var pilot = EasyPilot.Flying(level.Throttle);
        var ahead = new PlaneAhead(plane.Values);
        float? ends = null;
        PlaneAhead.Coming comes = default;
        float endsAt = 0, beside = 999, sank = 0;
        for (int i = 0; i * Step < seconds; i++)
        {
            var does = stick(i * Step, plane);
            if (ends == null && i % 4 == 0 && ahead.Crash(plane, pilot, does, world) is { } c) (ends, comes, endsAt) = (i * Step, c, world.Beside(plane.Latest));
            plane.Next(pilot.Fly(plane, does, plane.Below, Step));
            beside = Math.Min(beside, world.Beside(plane.Latest));
            float sinks = 0;
            foreach (var w in plane.Wheels) sinks = Math.Max(sinks, w.Sinks);
            sank = Math.Max(sank, sinks);
            if (ahead.Hit(plane.Latest, world, out _) > PlaneAhead.Hard || sinks > PlaneAhead.Hard) return new(ends, comes, endsAt, (i + 1) * Step, beside, sank);
        }
        return new(ends, comes, endsAt, null, beside, sank);
    }

    static readonly (Vector2, Vector2, float) Wall = (new(300, -200), new(330, 200), 90);

    /// <summary>Of every flight that hits: it was ended before, so early that the picture is dark by then, and no earlier than that.</summary>
    void EndsLate(Flown f, float speed)
    {
        output.WriteLine($"{speed} m/s: ended {f.Hit - f.Ends:F3} s and {f.EndsAt:F1} m before, {f.Comes}");
        Assert.NotNull(f.Hit);
        Assert.NotNull(f.Ends);
        Assert.InRange(f.Hit.Value - f.Ends.Value, .1f, PlaneAhead.Darkens + .03f);
        Assert.InRange(f.Comes.Left, .08f, f.Hit.Value - f.Ends.Value + .001f);                  // it is dark by Left, so that has to be before the hit
    }

    [Theory, InlineData(40), InlineData(65), InlineData(90)]
    public void Straight_at_a_wall_it_ends_no_earlier_than_the_dark_needs(float speed)
    {
        var f = Fly(new(default, Wall), speed, 40, 9, (_, _) => default);
        EndsLate(f, speed);
        Assert.InRange(f.EndsAt, speed * .1f, speed * PlaneAhead.Darkens + 1);
        EndsLate(Fly(new(default, Wall), speed, 40, 9, (_, p) => p.Latest.Position.X > 300 - speed ? new(-.7f, 1, 0, 0) : default), speed);        // as it was recorded: in a turn, too late, and the stick held over
    }

    /// <summary>A house at the right wing tip, and a turn to the left that begins when the plane is so close that flying on would be a hit. A flight that ended .75 s before the hit ended here.</summary>
    [Theory]
    [InlineData(65, .6f, 1, 0)]
    [InlineData(65, .6f, 1, 1)]
    [InlineData(40, .6f, 1, 1)]
    public void A_turn_that_clears_the_wall_is_no_crash(float speed, float before, float turn, float climb)
    {
        var world = new Ground(default, (new(300, -200), new(330, -4.9f), 90));
        float begins = (300 - 2) / speed - before;
        var held = Fly(world, speed, 40, 330 / speed + 1, (_, _) => default);
        Assert.NotNull(held.Hit);
        var f = Fly(world, speed, 40, 330 / speed + 1, (t, _) => t < begins ? default : new(climb, turn, 0, 0));
        output.WriteLine($"{speed} m/s: passes at {f.Beside:F2} m; hit {f.Hit}, ended {f.Ends} {f.Comes}");
        Assert.Null(f.Hit);
        Assert.Null(f.Ends);
        Assert.InRange(f.Beside, .3f, 5);
    }

    /// <summary>Between two houses with 2 m beside each wing tip: with level wings, and steered a little to and fro.</summary>
    [Theory, InlineData(40), InlineData(65)]
    public void A_narrow_gap_is_no_crash(float speed)
    {
        var world = new Ground(default, (new(200, -80), new(260, -7.5f), 60), (new(200, 7.5f), new(260, 80), 60));
        foreach (float steers in new[] { 0, .1f })
        {
            var f = Fly(world, speed, 30, 300 / speed, (t, _) => new(0, steers * MathF.Sin(t * 4), 0, 0));
            output.WriteLine($"{speed} m/s, steers {steers}: {f.Beside:F2} m; hit {f.Hit}, ended {f.Ends} {f.Comes}");
            Assert.Null(f.Hit);
            Assert.Null(f.Ends);
            Assert.InRange(f.Beside, .2f, 2.1f);
        }
    }

    /// <summary>A wing that goes into the corner of a house with level wings: seen before, as a hit of the nose is.</summary>
    [Theory, InlineData(40), InlineData(65)]
    public void A_wing_into_a_corner_is_seen_before(float speed)
    {
        // half a meter of it, and 10 cm, which are in the corner for less than a step or two
        foreach (float reaches in new[] { -5, -5.35f }) EndsLate(Fly(new(default, (new(300, -200), new(330, reaches), 90)), speed, 40, 9, (_, _) => default), speed);
    }

    /// <summary>Pushed down at full gas onto flat ground, and flown level into a hill: the hill is a hit. What the easy flying rounds out is none.</summary>
    [Fact]
    public void Down_onto_the_ground_and_into_a_slope()
    {
        foreach (float speed in new[] { 40f, 65, 90 })
        {
            foreach (float high in new[] { 60, 300 })
                foreach (float gas in new[] { 0, 1 })
                {
                    var flat = Fly(new(default), speed, high, 60, (_, _) => new(-1, 0, gas, 0));
                    output.WriteLine($"flat, {speed} m/s, from {high} m, gas {gas}: sinks {flat.Sank:F1}; hit {flat.Hit}, ended {flat.Ends}");
                    Assert.Null(flat.Hit);
                    Assert.Null(flat.Ends);
                }
            // down in a full turn a wing tip is there first
            var turns = Fly(new(default), speed, 100, 60, (_, _) => new(-1, 1, 1, 0));
            output.WriteLine($"turning, {speed} m/s: sinks {turns.Sank:F1}; hit {turns.Hit}, ended {turns.Ends}");
            if (turns.Hit != null) EndsLate(turns, speed);
            else Assert.Null(turns.Ends);
            foreach (float climb in new[] { 0, 1 }) EndsLate(Fly(new(new(.6f, 0)), speed, 120, 20, (_, _) => new(climb, 0, 1, 0)), speed);
        }
    }

    /// <summary>In a real town, where a place knows only what is within 1.5 m: a wing tip that is half a meter in a wall is a hit, wherever the plane is.</summary>
    [Fact]
    public void A_wing_tip_in_a_wall_is_a_hit()
    {
        var ahead = new PlaneAhead(PlaneValues.Cessna172);
        int walls = 0;
        foreach (var solid in TinyTown.Region.All.SelectMany(l => l.Pieces).Where(p => CityGen.Catalog.IsBuilding(p.Name)).SelectMany(p => p.Solids()))
            for (double x = solid.Around.X0 + 1; x < solid.Around.X1; x += 1)
            {
                var at = new Vector2((float)x, (float)solid.Around.Y0 - 4.95f);
                float ground = TinyTown.Ground.GroundAt(at, 20).Height;
                if (TinyTown.Ground.PushOutFlying(at + new Vector2(.2f, 4.7f), .75f, ground + 3) == Vector2.Zero) continue;
                walls++;
                // half to the wall, or along it the plane would only scrape
                var s = new PlaneState(at, ground + 2.3f, Quaternion.Identity, new(30, 30, 0), default);
                Assert.True(ahead.Hit(s, TinyTown.Ground, out _) > PlaneAhead.Hard, $"{at}");
            }
        output.WriteLine($"{walls} places");
        Assert.True(walls > 20);
    }

    /// <summary>It is asked 30 times in a second of flying. Beside a wall, so that nothing is left out, and when everything is tried.</summary>
    [Fact]
    public void It_takes_little_time()
    {
        foreach (var (what, world, x) in new[] { ("over the town", (IWorld)TinyTown.Ground, 0f), ("before a wall", new Ground(default, Wall), 289f) })
        {
            var plane = new Airplane(PlaneValues.Cessna172, world);
            var level = plane.Level(65, 30);
            plane.Place(level, new(x, 0), 30, 0);
            var ahead = new PlaneAhead(plane.Values);
            double best = 999;
            for (int k = 0; k < 100; k++)
            {
                long from = Stopwatch.GetTimestamp();
                for (int i = 0; i < 20; i++) ahead.Crash(plane, EasyPilot.Flying(level.Throttle), default, world.From(plane.Latest.Origin));
                best = Math.Min(best, Stopwatch.GetElapsedTime(from).TotalMilliseconds / 20);
            }
            output.WriteLine($"{what}: {best:F3} ms, {ahead.Crash(plane, EasyPilot.Flying(level.Throttle), default, world.From(plane.Latest.Origin))}");
            Assert.InRange(best, 0, 1);
        }
    }
}
