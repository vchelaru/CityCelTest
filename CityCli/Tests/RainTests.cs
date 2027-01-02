using System.Numerics;
using CarPhysics;
using CityCelTest;
using Xunit;

namespace CityCli.Tests;

public class RainTests
{
    static readonly CloudPlan Plan = CloudPlan.Parse(File.ReadAllText(Path.Combine(Folder.Real, "clouds.txt")));
    static readonly Vector2 Way = Vector2.Normalize(new(1, .4f));
    const float Step = 1 / 120f;

    /// <summary>Level ground at 0, and a roof 6 m over it from x 0 to 10.</summary>
    sealed class Roofed : IWorld
    {
        public Vector2 PushOut(Vector2 c, float r) => default;
        public (float, Surface) GroundAt(Vector2 p) => (0, Surface.Road);
        public GroundPoint GroundAt(Vector2 p, float below) => new(p.X is >= 0 and < 10 && below > 6 ? 6 : 0, Surface.Road);
    }

    sealed class Bare : IWorld
    {
        public Vector2 PushOut(Vector2 c, float r) => default;
        public (float, Surface) GroundAt(Vector2 p) => (-1000, Surface.Road);
    }

    static RainLine[] Seen(Rain rain, IWorld world, Vector3 eye, Vector3 ahead, DryBox car = default, Vector2 origin = default, RainPlan? plan = null, IRainHouses? houses = null)
    {
        plan ??= Plan.Rain;
        var to = new RainLine[Rain.Most(plan)];
        var roofs = new RainRoofs();
        roofs.Use(world, origin, world, houses);
        return to[..rain.Write(to, plan, eye, ahead, origin, roofs, car)];
    }

    static Rain After(float falls, Vector2 wind, int steps = 600)
    {
        var rain = new Rain();
        rain.Begin(falls, wind, Plan.Rain);
        for (int i = 0; i < steps; i++) rain.Step(Step, falls, wind, Plan.Rain);
        return rain;
    }

    /// <summary>Every drop leans to where the wind comes from, by as much as the wind is faster than its fall.</summary>
    [Theory]
    [InlineData(0, 0, 1), InlineData(3.6f, 15, 30), InlineData(38, 70, 85)]
    public void Drops_slant_with_the_wind_and_fly_almost_flat_in_a_storm(float wind, float least, float most)
    {
        var drops = Seen(After(1, Way * wind), new Bare(), default, Vector3.UnitX);
        Assert.InRange(drops.Length, 1000, Plan.Rain.Drops);
        foreach (var d in drops)
        {
            Assert.True(d.Way.Z > 0);
            Vector2 aside = new(d.Way.X, d.Way.Y);
            Assert.InRange(MathF.Atan2(aside.Length(), d.Way.Z) * 180 / MathF.PI, least, most);
            if (wind > 0) Assert.InRange(Vector2.Dot(Vector2.Normalize(aside), Way), -1.001f, -.999f);
        }
    }

    [Fact]
    public void More_rain_has_more_drops_and_none_has_none()
    {
        int Many(float falls) => Seen(After(falls, default), new Bare(), default, Vector3.UnitX).Length;
        Assert.Equal(0, Many(0));
        Assert.True(Many(.01f) > 20 && Many(.01f) * 2 < Many(.3f) && Many(.3f) * 1.2f < Many(1));
    }

    /// <summary>The sliders and the dial go from one end to the other: no drop goes farther in a step than the wind of that moment carries it.</summary>
    [Fact]
    public void Drops_do_not_jump_when_the_rain_the_wind_or_its_direction_change()
    {
        var plan = new RainPlan { Drops = 300, Reach = 20, Fall = (5, 9), Long = (.3f, .9f), Wide = .01f, Strength = 1, SplashTime = 1 };
        var rain = new Rain();
        rain.Begin(1, Way * 3.6f, plan);
        var before = Seen(rain, new Bare(), default, Vector3.UnitX, plan: plan);
        int followed = 0;
        for (int i = 0; i < 480; i++)
        {
            var wind = (i / 60 % 4) switch { 0 => Way * 100, 1 => Way * -100, 2 => new(-30, 90), _ => default };
            var was = rain.Speed;
            rain.Step(Step, i < 240 ? 1 : .5f, wind, plan);
            Assert.True((rain.Speed - was).Length() < 6, "the wind takes them bit by bit");
            var now = Seen(rain, new Bare(), default, Vector3.UnitX, plan: plan);
            float goes = rain.Speed.Length() * Step + .001f;
            Assert.InRange(goes, 0, 1);
            // the closest one of the last step is it. They come in beside the picture, far away, where they are hardly seen, or out of the empty place right before the eye
            foreach (var d in now)
                if (d.Strength > .1f && Math.Min(d.From.Length(), (d.From + d.Way).Length()) > 3 && MathF.Abs(d.From.Y) < d.From.X * CameraAim.Lens && MathF.Abs(d.From.Z) < d.From.X * CameraAim.Lens) { Assert.Contains(before, b => Vector3.Distance(b.From, d.From) <= goes); followed++; }
            before = now;
        }
        Assert.True(followed > 5000);
    }

    /// <summary>The camera moves through the rain: a drop stays where it is on the land, also 20 km from 0,0 and when all begins to count from another point.</summary>
    [Fact]
    public void Drops_stay_on_the_land_when_the_eye_moves_or_the_origin_changes()
    {
        var rain = After(1, Way * 3.6f);
        Vector2 far = new(20480, -10240);
        var here = Seen(rain, new Bare(), new(3, 4, 2), Vector3.UnitX, origin: far);
        var there = Seen(rain, new Bare(), new(-509 + .5f, 4, 2), Vector3.UnitX, origin: far + new Vector2(512, 0));
        var places = there.Where(d => d.Strength > .1f).Select(d => d.From + new Vector3(.5f, 0, 0)).ToArray();
        Assert.True(places.Length > 500);
        Assert.All(places, p => Assert.Contains(here, d => Vector3.Distance(d.From, p) < .005f));
    }

    [Theory]
    [InlineData(0), InlineData(3.6f), InlineData(38)]
    public void Nothing_falls_or_splashes_under_a_roof(float wind)
    {
        var rain = After(1, Way * wind);
        var eye = new Vector3(-4, 0, 2);                                       // from the open, half under it
        var all = Seen(rain, new Roofed(), eye, Vector3.UnitX);
        bool Under(Vector3 p) => p.X is > .1f and < 9.9f && p.Z < 5.95f;               // a splash beside it is that wide
        Assert.DoesNotContain(all, d => Under(d.From + eye) || Under(d.From + d.Way + eye));
        Assert.Contains(all, d => (d.From + eye).X < 0);
        Assert.Contains(all, d => (d.From + eye) is { X: > 1 and < 9, Z: > 6 });
        Assert.DoesNotContain(all, d => (d.From + eye).Z < -.001f);
    }

    /// <summary>A canal 2.4 m below the ground, from y -10 to 10, and a road with its sidewalks over it. The ground that keeps cars out of the canal is as high as beside it.</summary>
    static readonly World Canal = new(CityGen.RegionBuilder.Build(CityGen.RegionPlan.Parse("hub Alpha A at 0,0\nroad Main main 0,-60 -> 0,60\ncanal -60,-10 -> 60,10 -2.4\n")));

    [Theory]
    [InlineData(1), InlineData(.1f)]
    public void Rain_splashes_on_a_canal_and_not_under_its_bridge(float falls)
    {
        var plan = CloudPlan.Parse(File.ReadAllText(Path.Combine(Folder.Real, "clouds.txt"))).Rain;
        plan.Drops = 0;
        var eye = new Vector3(14, 0, 1);
        var all = Seen(After(falls, default), Canal, eye, -Vector3.UnitX, plan: plan).Select(l => l.From + eye).ToArray();
        var wet = all.Where(p => p.Z < -1).ToArray();
        Assert.InRange(wet.Length, plan.Splashes * plan.Shows(falls) * .3f, plan.Splashes * 3);
        Assert.All(wet, p => Assert.InRange(p.Z, -2.4f, -2.4f + .011f + plan.SplashHigh));
        float edge = Enumerable.Range(0, 200).Select(i => i * .1f).First(x => Canal.Wet(new(x, 0)));
        Assert.InRange(edge, 4, 11);
        Assert.All(wet, p => Assert.True(MathF.Abs(p.Y) < 10.2f && MathF.Abs(p.X) > edge - .2f, $"{p}"));
        // on the bridge they are on its road, and none is in the air over the water
        Assert.Contains(all, p => MathF.Abs(p.X) < 3 && MathF.Abs(p.Y) < 9 && p.Z > -.01f);
        Assert.DoesNotContain(all, p => p.X > edge + .6f && MathF.Abs(p.Y) < 9 && p.Z > -1);
    }

    /// <summary>A road that climbs along x, falls along y, and has nothing over it.</summary>
    sealed class Slope(Vector2 up) : IWorld
    {
        public Vector2 PushOut(Vector2 c, float r) => default;
        public (float, Surface) GroundAt(Vector2 p) => (Vector2.Dot(p, up), Surface.Road);
        public GroundPoint GroundAt(Vector2 p, float below) => new(Vector2.Dot(p, up), Surface.Road, up);
    }

    /// <summary>Only the splashes, the three lines of each together.</summary>
    static RainLine[][] Splashes(Rain rain, IWorld world, float? time = null)
    {
        var plan = CloudPlan.Parse(File.ReadAllText(Path.Combine(Folder.Real, "clouds.txt"))).Rain;
        (plan.Drops, plan.SplashTime) = (0, time ?? plan.SplashTime);
        var all = Seen(rain, world, new(0, 0, 2), Vector3.UnitX, plan: plan).Chunk(3).ToArray();
        Assert.InRange(all.Length, 50, plan.Splashes);
        return all;
    }

    /// <summary>In calm air a crown, thrown evenly to all sides. The more wind, the longer and the flatter it lies in the way of the wind.</summary>
    [Theory]
    [InlineData(0, 0, .03f, .09f), InlineData(10, .1f, .17f, .09f), InlineData(30, .2f, .35f, .001f), InlineData(60, .45f, .7f, .001f)]
    public void A_splash_is_thrown_with_the_wind_and_is_a_streak_on_the_road_in_a_storm(float wind, float least, float most, float high)
    {
        var all = Splashes(After(1, Way * wind), new Slope(default));
        Vector2 Ahead(RainLine[] s) => new Vector2(s.Sum(l => l.Way.X), s.Sum(l => l.Way.Y)) / 3;
        Assert.InRange(all.Max(s => s.Max(l => new Vector2(l.Way.X, l.Way.Y).Length())), least, most);
        if (wind == 0) Assert.All(all, s => Assert.InRange(Ahead(s).Length(), 0, 1e-5f));
        else Assert.All(all, s => { if (Ahead(s).Length() > .005f) Assert.InRange(Vector2.Dot(Vector2.Normalize(Ahead(s)), Way), .999f, 1.001f); });
        float top = all.Max(s => s.Max(l => Math.Max(l.From.Z, l.From.Z + l.Way.Z))) + 2 - .01f;
        Assert.InRange(top, high > .01f ? high * .7f : -.001f, high + .001f);
    }

    [Fact]
    public void A_streak_lies_on_the_slope_of_the_road()
    {
        Vector2 up = new(.12f, -.06f);
        foreach (var l in Splashes(After(1, Way * 40), new Slope(up)).SelectMany(s => s))
            foreach (var p in new[] { l.From, l.From + l.Way })
                Assert.InRange(p.Z + 2 - Vector2.Dot(new(p.X, p.Y), up), .005f, .015f);
    }

    /// <summary>The dial is turned round and the slider pulled in a storm: a splash turns with the wind, bit by bit.</summary>
    [Fact]
    public void Splashes_do_not_jump_when_the_wind_changes()
    {
        var rain = After(1, Way * 40);
        var before = Splashes(rain, new Slope(default), 1e6f);                   // so slow that only the wind moves them, and none ends
        for (int i = 0; i < 480; i++)
        {
            rain.Step(Step, 1, (i / 120) switch { 0 => -Way * 40, 1 => new(-30, 50), 2 => default, _ => Way * 25 }, Plan.Rain);
            var now = Splashes(rain, new Slope(default), 1e6f);
            Assert.Equal(before.Length, now.Length);
            foreach (var (a, b) in before.SelectMany(l => l).Zip(now.SelectMany(l => l)))
                Assert.InRange(Math.Max(Vector3.Distance(a.From, b.From), Vector3.Distance(a.From + a.Way, b.From + b.Way)), 0, .05f);
            before = now;
        }
    }

    /// <summary>A wall of 12 m from x 0 to 2, and a bridge 5 to 6 m over the ground from x 40 to 50.</summary>
    sealed class Built : IWorld, IRainHouses
    {
        public Vector2 PushOut(Vector2 c, float r) => default;
        public (float, Surface) GroundAt(Vector2 p) => (0, Surface.Road);
        public GroundPoint GroundAt(Vector2 p, float below) => new(p.X is >= 40 and < 50 && below > 6 ? 6 : 0, Surface.Road);
        public void Around(Vector2 at, Vector2 origin) { }
        public float Top(Vector2 at, Vector2 origin) => at.X + origin.X is >= 0 and < 2 ? 12 : float.MinValue;
        public float Far(Vector2 at, Vector2 origin) => at.X + origin.X is > -2 and < 4 ? 12 : float.MinValue;
        public float Highest => 12;
        public (float Top, float Bottom)? Deck(Vector2 at, Vector2 origin) => at.X + origin.X is >= 40 and < 50 ? (6, 5) : null;
    }

    static RainLine[] Beside(Rain rain, Vector3 eye, Vector2 origin = default)
    {
        var world = new Built();
        return [.. Seen(rain, world, eye - new Vector3(origin, 0), Vector3.UnitY, origin: origin, houses: world).Where(d => d.Strength > .02f).Select(d => d with { From = d.From + eye })];
    }

    static bool Slants(RainLine d) => MathF.Abs(d.Way.X) > d.Way.Z;

    /// <summary>Rain that comes from the left over the wall is there before it and over it. Behind it there is none, as far as the wall stands in its way, but some that falls steeply.</summary>
    [Theory]
    [InlineData(38, 0), InlineData(61, 0), InlineData(38, 20480)]
    public void Slanting_rain_does_not_come_out_of_a_wall(float wind, float origin)
    {
        var all = Beside(After(1, Vector2.UnitX * wind), new(origin + 4, -8, 2), new(origin, 0));
        int In(float from, float to, float low, float high, bool slants = true) => all.Count(d => Slants(d) == slants && d.From.X - origin >= from && d.From.X - origin < to && d.From.Z > low && d.From.Z < high);
        if (origin > 0) { Assert.True(In(2, 5, 0, 9) > 20); return; }                // far from 0,0 there is no wall
        Assert.Equal(0, In(2, 20, .2f, 7));
        Assert.True(In(2, 12, .2f, 7, false) > 50 && In(-8, -1, 0, 9) > 50 && In(2, 5, 13, 20) > 5);
        Assert.Equal(0, In(-12, -3, .2f, 9, false));
    }

    /// <summary>Two rows of houses beside a lane from x 0 to 5, one 12 m high and one 9, with a gap in each, and a tower of 60 m farther off to the left.</summary>
    sealed class Lane : IWorld, IRainHouses
    {
        static readonly (float X0, float X1, float Y0, float Y1, float High)[] Houses = [(-8, 0, -60, 10, 12), (-8, 0, 16, 60, 12), (5, 12, -60, 20, 9), (5, 12, 24, 60, 9), (-70, -50, -10, 14, 60)];
        public Vector2 PushOut(Vector2 c, float r) => default;
        public (float, Surface) GroundAt(Vector2 p) => (0, Surface.Road);
        public GroundPoint GroundAt(Vector2 p, float below) => new(0, Surface.Road);
        public void Around(Vector2 at, Vector2 origin) { }
        static float High(Vector2 p, float more) => Houses.Where(h => p.X > h.X0 - more && p.X < h.X1 + more && p.Y > h.Y0 - more && p.Y < h.Y1 + more).Select(h => h.High).DefaultIfEmpty(float.MinValue).Max();
        public float Top(Vector2 at, Vector2 origin) => High(at + origin, 0);
        public float Far(Vector2 at, Vector2 origin) => High(at + origin, 2);
        public float Highest => 60;
        public (float Top, float Bottom)? Deck(Vector2 at, Vector2 origin) => null;
        public float Sight(Vector2 from, Vector2 to) => Enumerable.Range(0, 97).Select(k => k / 96f).FirstOrDefault(t => High(Vector2.Lerp(from, to, t), 0) > 0, 1);

        /// <summary>Whether a way from p meets a house. A block is a meter wide, so it may touch one.</summary>
        public static bool Meets(Vector3 p, Vector3 way)
        {
            for (var at = p; at.Z < 60; at += way * (.25f / way.Length())) if (High(new(at.X, at.Y), -.6f) > at.Z + .6f) return true;
            return false;
        }
    }

    /// <summary>In a lane across the wind, seen from its middle: whatever flies there comes from the sky, and the lane still has rain.</summary>
    [Theory]
    [InlineData(20, 8), InlineData(38, 8), InlineData(65, 8), InlineData(65, -9), InlineData(38, 70)]
    public void No_drop_comes_from_a_house(float wind, float across)
    {
        var way = new Vector2(wind, across);
        var world = new Lane();
        var roofs = new RainRoofs();
        roofs.Use(world, default, world, world);
        var eye = new Vector3(2.5f, 0, 2);
        var rain = new Rain();
        rain.Begin(1, way, Plan.Rain);
        for (int i = 0; i < 600; i++) rain.Step(Step, 1, way, Plan.Rain, new Shelter().At(world, default, new(eye.X, eye.Y), way).Along);
        var to = new RainLine[Rain.Most(Plan.Rain)];
        var all = to[..rain.Write(to, Plan.Rain, eye, Vector3.UnitY, default, roofs, default)];
        var drops = all.Where(d => d.Way.Length() > .8f && d.From.Z + eye.Z > .3f).ToArray();
        Assert.DoesNotContain(drops, d => Lane.Meets(d.From + eye, d.Way));
        Assert.True(drops.Count(d => (d.From + eye).X is > 0 and < 5 && (d.From + eye).Z < 6) > 40);
    }

    /// <summary>Under a bridge none falls. Behind it only what flies through under it, and before it all.</summary>
    [Fact]
    public void Slanting_rain_blows_through_under_a_bridge()
    {
        var all = Beside(After(1, Vector2.UnitX * 61), new(52, -8, 2));
        int In(float from, float to, float low, float high) => all.Count(d => Slants(d) && d.From.X >= from && d.From.X < to && d.From.Z > low && d.From.Z < high);
        Assert.DoesNotContain(all, d => d.From.X is > 40.5f and < 49.5f && d.From.Z < 5.9f);
        Assert.Equal(0, In(40, 49.9f, -1, 5.9f));
        Assert.True(In(51, 53, 0, 2.5f) > 5);
        Assert.Equal(0, In(50.6f, 52, 4.9f, 5.4f));
        Assert.True(In(50.6f, 52, 7, 12) > 5);
        Assert.True(In(36, 39, 0, 6) > 20);
    }

    /// <summary>Straight down it is as if there were no blocks, except in houses.</summary>
    [Fact]
    public void Rain_in_calm_air_falls_right_beside_a_wall()
    {
        var all = Beside(After(1, default), new(4, -8, 2));
        Assert.True(all.Count(d => d.From.X is > 3 and < 4) > 10);
        Assert.DoesNotContain(all, d => d.From.X is > .6f and < 1.4f && d.From.Z < 10.9f);
    }

    /// <summary>Parts of the land come and go every second or two in flight, and at 30 pictures a second more comes into view than there is time to look up. Neither may empty the air.</summary>
    [Theory]
    [InlineData(15, 2, false), InlineData(50, 60, false), InlineData(70, 60, false), InlineData(70, 2, true)]
    public void Rain_and_hail_go_on_at_any_speed_while_the_land_changes(float speed, float high, bool hails)
    {
        var world = new Built();
        var roofs = new RainRoofs();
        var (rain, hail, wind) = (After(1, Way * 5), new Hail(), Way * 5);
        hail.Begin(1, wind);
        var to = new RainLine[Math.Max(Rain.Most(Plan.Rain), Hail.Most(Plan.Hail, Plan.Rain))];
        var rides = Vector3.UnitY * speed;
        object land = new();
        List<int> counts = [];
        for (int i = 0; i < 120; i++)
        {
            if (i % 40 == 39) land = new();
            for (int k = 0; k < 4; k++) { rain.Step(Step, 1, wind, Plan.Rain, default, rides); hail.Step(Step, 1, wind, Plan.Hail, Plan.Rain, default, rides); }
            var eye = new Vector3(-20, i * speed / 30, high);
            roofs.Use(world, default, land, world);
            roofs.Around(eye);
            counts.Add(hails ? hail.Write(to, Plan.Hail, Plan.Rain, eye, Vector3.UnitY, default, roofs, default, 0, rides) : rain.Write(to, Plan.Rain, eye, Vector3.UnitY, default, roofs, default, 0, rides));
        }
        var usual = counts.Order().ElementAt(60);
        Assert.True(usual > 500 && counts.Skip(10).Min() > usual * .7f, $"usual {usual}: {string.Join(' ', counts)}");
    }

    /// <summary>Blocks are found out bit by bit, and again only when the wind has turned enough.</summary>
    [Fact]
    public void Blocks_are_found_out_over_some_pictures_and_kept()
    {
        var plan = Plan.Rain;
        var world = new Built();
        var roofs = new RainRoofs();
        var to = new RainLine[Rain.Most(plan)];
        var rain = After(1, Vector2.UnitX * 38);
        List<int> Draw(int pictures)
        {
            List<int> found = [];
            for (int i = 0; i < pictures; i++)
            {
                int before = roofs.Found;
                roofs.Use(world, default, world, world);
                roofs.Around(new(4, -8, 2));
                rain.Write(to, plan, new(4, -8, 2), Vector3.UnitY, default, roofs, default);
                found.Add(roofs.Found - before);
            }
            return found;
        }
        var first = Draw(60);
        Assert.InRange(first.Max(), 1, 200);
        Assert.True(first.Sum() > 500);
        Assert.InRange(Draw(5).Sum(), 0, 100);                                       // a few that no drop was in yet
        for (int i = 0; i < 200; i++) rain.Step(Step, 1, new(38, 1), plan);
        Assert.InRange(Draw(5).Sum(), 0, 100);
        for (int i = 0; i < 200; i++) rain.Step(Step, 1, new(38, 8), plan);
        Assert.InRange(Draw(1)[0], 100, 200);
    }

    [Fact]
    public void The_haze_of_the_rain_begins_where_the_tunnel_ends()
    {
        Assert.Equal(0, RainRoofs.Covered(new Built(), new(30, 0, 2), Vector2.UnitX, 200));
        Assert.InRange(RainRoofs.Covered(new Built(), new(41, 0, 2), Vector2.UnitX, 200), 8, 13);
        var haze = new HazeNow();
        haze.Settle(1, Plan.Rain);
        float open = haze.Shown.Begins;
        haze.Covered = 60;
        Assert.Equal(open + 60, haze.Shown.Begins);
        haze.Settle(0, Plan.Rain);
        Assert.Equal(haze.Now.Begins, haze.Shown.Begins);
    }

    [Fact]
    public void It_does_not_rain_into_the_car()
    {
        var rain = After(1, Way * 3.6f);
        var car = new DryBox(new(6, 0, -1), Vector2.Normalize(new(1, 1)), new(3, 1.5f, 3));
        int Within(DryBox box) => Seen(rain, new Bare(), default, Vector3.UnitX, box).Count(d => car.Has(d.From));
        Assert.True(Within(default) > 3);
        Assert.Equal(0, Within(car));
    }

    /// <summary>A box of a car, 4 x 1.6 x 1.4 m, with its nose along x: its roof, front, back and both sides.</summary>
    static readonly RainSkin Box = new(new[] { Vector3.UnitZ, Vector3.UnitX, -Vector3.UnitX, Vector3.UnitY, -Vector3.UnitY }.SelectMany(f =>
    {
        var side = f.Z != 0 ? Vector3.UnitX : Vector3.UnitZ;
        Vector3 Corner(float u, float v) => (f + side * u + Vector3.Cross(f, side) * v) * new Vector3(2, .8f, .7f) + new Vector3(0, 0, .7f);
        return new[] { (Corner(-1, -1), Corner(1, -1), Corner(1, 1)), (Corner(-1, -1), Corner(1, 1), Corner(-1, 1)) };
    }));

    /// <summary>With splashes on the car that are only the point where each begins.</summary>
    static RainPlan Points()
    {
        var plan = CloudPlan.Parse(File.ReadAllText(Path.Combine(Folder.Real, "clouds.txt"))).Rain;
        (plan.HitHigh, plan.StreakLong) = (0, 0);
        return plan;
    }

    /// <summary>No place sprays again and again: in 3 seconds on the roof no more splashes begin within 2 cm of another than by chance.</summary>
    [Fact]
    public void Each_splash_on_the_car_is_at_another_place()
    {
        var plan = Points();
        var rain = new Rain();
        rain.Begin(1, default, plan);
        var roofs = new RainRoofs();
        roofs.Use(new Bare(), default, rain);
        var to = new RainLine[Rain.Most(plan)];
        List<Vector3> starts = [];
        HashSet<Vector3> before = [];
        for (int i = 0; i < 360; i++)
        {
            rain.Step(Step, 1, default, plan);
            roofs.Falls(rain.Speed, rain.Speed, plan);
            HashSet<Vector3> now = [.. to[..rain.OnCar(to, plan, new(0, 0, 3), Box, Matrix4x4.CreateTranslation(0, 0, -3), roofs)].Select(l => l.From)];
            starts.AddRange(now.Except(before));
            before = now;
        }
        int close = 0;
        for (int i = 0; i < starts.Count; i++) for (int j = 0; j < i; j++) if (Vector3.Distance(starts[i], starts[j]) < .02f) close++;
        float chance = starts.Count * (starts.Count - 1f) / 2 * MathF.PI * .02f * .02f / (4 * 1.6f);
        Assert.True(starts.Count > 300 && close < chance * 1.5f + 5, $"{starts.Count} splashes, {close} pairs, {chance:0} by chance");
    }

    /// <summary>How many there are at a time changes only by chance: the car doesn't pulse.</summary>
    [Fact]
    public void Splashes_on_a_driving_car_do_not_come_in_waves()
    {
        var plan = Points();
        var rain = new Rain();
        rain.Begin(1, default, plan);
        for (int i = 0; i < 300; i++) rain.Step(Step, 1, default, plan, default, new(28, 0, 0));
        var roofs = new RainRoofs();
        roofs.Use(new Bare(), default, rain);
        var to = new RainLine[Rain.Most(plan)];
        List<float> many = [];
        for (int i = 0; i < 360; i++)
        {
            rain.Step(Step, 1, default, plan, default, new(28, 0, 0));
            roofs.Falls(rain.Speed, rain.Speed, plan);
            many.Add(to[..rain.OnCar(to, plan, new(0, 0, 3), Box, Matrix4x4.CreateTranslation(0, 0, -3), roofs)].DistinctBy(l => l.From).Count());
        }
        float middle = many.Average(), wide = MathF.Sqrt(many.Average(m => (m - middle) * (m - middle)));
        Assert.True(wide < MathF.Sqrt(middle) * 1.2f, $"{many.Min()} to {many.Max()} at a time, on average {middle:0} and {wide:0.0} off, by chance {MathF.Sqrt(middle):0.0}");
    }

    /// <summary>The splashes on the roof, the front, the back, the left and the right of a car at a place, over some seconds.</summary>
    static int[] Hits(Vector3 drives, Vector2 wind, Vector3 at, IWorld world, float falls = 1)
    {
        var plan = Points();
        var rain = new Rain();
        rain.Begin(falls, wind, plan);
        for (int i = 0; i < 300; i++) rain.Step(Step, falls, wind, plan, default, drives);
        var roofs = new RainRoofs();
        roofs.Use(world, default, world, world as IRainHouses);
        var to = new RainLine[Rain.Most(plan)];
        var eye = at + new Vector3(-6, 0, 2);
        var sides = new int[5];
        for (int s = 0; s < 40; s++)
        {
            for (int i = 0; i < 6; i++) rain.Step(Step, falls, wind, plan, default, drives);
            roofs.Falls(rain.Speed, rain.Speed, plan);
            foreach (var d in to[..rain.OnCar(to, plan, eye, Box, Matrix4x4.CreateTranslation(at - eye), roofs)].DistinctBy(l => l.From))
            {
                var p = d.From + eye - at - new Vector3(0, 0, .7f);
                sides[MathF.Abs(p.Z) > .7f ? 0 : p.X > 2 ? 1 : p.X < -2 ? 2 : p.Y > 0 ? 3 : 4]++;
            }
        }
        return sides;
    }

    /// <summary>Standing it is the roof, driving fast most on each square meter of the front, and never the back. Wind wets one side.</summary>
    [Fact]
    public void Rain_hits_the_side_of_the_car_that_it_comes_to()
    {
        int[] standing = Hits(default, default, default, new Bare()), fast = Hits(new(28, 0, 0), default, default, new Bare()), side = Hits(default, new(0, 15), default, new Bare());
        Assert.True(standing[0] > 200 && standing[1..].Sum() == 0, string.Join(' ', standing));
        Assert.True(fast[1] / 2.24f > fast[0] / 6.4f * 1.5f && fast[2..].Sum() == 0 && fast.Sum() > standing.Sum() * 1.3f, string.Join(' ', fast));
        Assert.True(side[4] > 200 && side[0] > 200 && side[1] + side[2] + side[3] == 0, string.Join(' ', side));
        Assert.True(Hits(default, default, default, new Bare(), .1f)[0] < standing[0]);
    }

    /// <summary>Under a roof the car stays dry, right behind a wall only the wind's rain leaves it alone, and without rain there is nothing.</summary>
    [Fact]
    public void Nothing_hits_the_car_where_no_rain_falls()
    {
        Assert.True(Hits(default, default, new(-10, 0, 0), new Built()).Sum() > 100);
        Assert.Equal(0, Hits(default, default, new(45, 0, 0), new Built()).Sum());
        Assert.Equal(0, Hits(new(28, 0, 0), default, new(45, 0, 0), new Built()).Sum());
        Assert.Equal(0, Hits(new(28, 0, 0), default, default, new Bare(), 0).Sum());
    }

    /// <summary>For the eye of a driving car the drops come from ahead, by as much as it is faster than their fall, and standing they look as they did.</summary>
    [Fact]
    public void Drops_slant_toward_a_driving_car()
    {
        var rain = After(1, default);
        var to = new RainLine[Rain.Most(Plan.Rain)];
        var roofs = new RainRoofs();
        roofs.Use(new Bare(), default, rain);
        RainLine[] For(Vector3 rides) => to[..rain.Write(to, Plan.Rain, default, Vector3.UnitX, default, roofs, default, 0, rides)];
        var still = For(default);
        Assert.All(still, d => Assert.Equal(0, d.Way.X, .001f));
        var fast = For(new(27, 0, 0));
        Assert.All(fast, d => Assert.Equal(3, d.Way.X / d.Way.Z, .01f));
        Assert.InRange(fast[0].Way.Length() / still[0].Way.Length(), 1.3f, 2);
    }

    [Fact]
    public void The_same_drive_has_the_same_rain()
    {
        RainLine[] Drive()
        {
            var rain = new Rain();
            rain.Begin(0, default, Plan.Rain);
            for (int i = 0; i < 900; i++) rain.Step(Step, i < 300 ? 1 : .4f, i < 500 ? Way * 38 : default, Plan.Rain, default, new(i * .03f, 0, 0));
            var roofs = new RainRoofs();
            roofs.Use(new Roofed(), default, rain);
            var to = new RainLine[Rain.Most(Plan.Rain)];
            return [.. Seen(rain, new Roofed(), new(-4, 0, 2), Vector3.UnitX), .. to[..rain.OnCar(to, Plan.Rain, new(-4, 0, 2), Box, Matrix4x4.CreateTranslation(0, 0, -2), roofs)]];
        }
        Assert.Equal(Drive(), Drive());
    }

    /// <summary>Thicker the more it rains, clearer afterwards, and then exactly what the player has set, which itself never changes.</summary>
    [Theory]
    [InlineData(0), InlineData(1), InlineData(1.6f)]
    public void The_haze_comes_with_the_rain_and_goes_back_to_what_the_player_has_set(float level)
    {
        static float Hides(Haze h, float far) => (1 - MathF.Exp(Math.Min(h.Begins - far, 0) / h.Deep)) * h.Most;
        var haze = new HazeNow();
        haze.Set(Haze.At(level));
        void Rains(float seconds, float rain) { for (int i = 0; i < seconds * 120; i++) haze.Weather(Step, rain, Plan.Rain); }
        Rains(5, 0);
        Assert.Equal(haze.Now, haze.Shown);
        float usual = Hides(haze.Shown, 200), distant = Hides(haze.Shown, 2000);
        Rains(30, .3f);
        float light = Hides(haze.Shown, 200);
        Rains(30, 1);
        float hard = Hides(haze.Shown, 200);
        Assert.True(usual < light && light < hard && hard > .8f, $"{usual} {light} {hard}");
        Assert.InRange(haze.Shown.Begins, 0, Plan.Rain.Reach * .5f);              // where the drops begin to fade
        Rains(Plan.Rain.Comes + 1, 0);
        float washed = Hides(haze.Shown, 2000);
        if (level > 0) Assert.True(washed < distant * .8f, $"{washed} {distant}");
        Rains(Plan.Rain.Stays / 2, 0);
        if (level > 0) Assert.InRange(Hides(haze.Shown, 2000), washed + .001f, distant - .001f);
        Rains(Plan.Rain.Stays, 0);
        Assert.Equal(Haze.At(level), haze.Shown);
        Assert.Equal(Haze.At(level), haze.Now);
    }

    /// <summary>Step by step while the game runs, for rain that starts, grows, and stops again. What the haze hides at 1 km, on the land and on low clouds.</summary>
    [Fact]
    public void The_haze_on_land_and_clouds_comes_and_goes_together_without_a_jump()
    {
        var rain = new Rain();
        rain.Begin(0, default, Plan.Rain);
        var haze = new HazeNow();
        haze.Settle(0, Plan.Rain);
        (float Land, float Clouds) Hides() => (1 - MathF.Exp(Math.Min(haze.Shown.Begins - 1000, 0) / haze.Shown.Deep)) * haze.Shown.Most is var land ? (land, land * haze.OnClouds) : default;
        float dry = Hides().Land;
        var before = Hides();
        foreach (var (wanted, seconds) in new[] { (.3f, 20), (1, 20), (0, 30), (1, 5), (0, 5) })
            for (int i = 0; i < seconds * 120; i++)
            {
                rain.Step(Step, wanted, default, Plan.Rain);
                haze.Weather(Step, rain.Falls, Plan.Rain);
                var now = Hides();
                Assert.True(Math.Abs(now.Land - before.Land) < .005f && Math.Abs(now.Clouds - before.Clouds) < .005f, $"{wanted}, step {i}: {before} to {now}");
                Assert.True(haze.Wet < .5f || now.Clouds > now.Land * .9f, $"{wanted}, step {i}: {now}");
                Assert.True(haze.Wet > 0 || now.Clouds == 0 && now.Land <= dry, $"{wanted}, step {i}: {now}");
                before = now;
            }
    }

    [Fact]
    public void Rain_brings_clouds_and_leaves_the_slider_of_the_clouds_alone()
    {
        var sky = new CloudSky(.4f, 680, new(11, 4.5f), 1);
        Assert.Equal(.4f, sky.Under(0).Much);
        Assert.Equal(1, sky.Under(1).Much);
        Assert.InRange(sky.Under(.3f).Much, .45f, .9f);
        Assert.Equal(1, (sky with { Much = 1 }).Under(.3f).Much);
        Assert.Equal(.4f, sky.Much);
    }
}

[Collection("pictures")]
public class RainPictureTests
{
    /// <summary>In a process of its own, since only the first city that a game loads finds no car yet.</summary>
    [Fact]
    public void A_game_can_begin_in_a_downpour()
    {
        using var f = new Folder(Folder.Plan[..Folder.Plan.IndexOf("hub Beta")], here: false);
        f.Write("clouds.txt", System.Text.RegularExpressions.Regex.Replace(File.ReadAllText(Path.Combine(f.Root, "clouds.txt")), @"(?m)^rain\s+\S+", "rain 1"));
        var (text, code) = f.Launch("shot", "Alpha.Side at 10 north");
        Assert.True(code == 0, text);
    }

    /// <summary>K opens the panel, the last slider sets the rain, and Reset takes it back.</summary>
    [Fact]
    public void The_key_K_leads_to_the_slider_of_the_rain()
    {
        using var f = new Folder(Folder.Plan[..Folder.Plan.IndexOf("hub Beta")], here: false);
        var (text, code) = f.Draw("rain-key");
        Assert.True(code == 0, text);
        var said = text.Split('\n').Select(l => l.Trim().Split(": ", 2)).Where(l => l[0] != "clouds, marks").ToDictionary(l => l[0], l => l[1]);
        Assert.StartsWith("open True", said["clouds, open"]);
        Assert.EndsWith("Rain = 0, Hail = False }", said["clouds, open"]);
        Assert.InRange(float.Parse(said["clouds, rain"].Split("Rain = ")[1].Split(',')[0], System.Globalization.CultureInfo.InvariantCulture), .5f, .75f);
        // a click on each of the two circles
        foreach (var (name, hail) in new[] { ("rain", false), ("hail", true), ("rain again", false), ("hail again", true) }) Assert.EndsWith($"Hail = {hail} }}", said["clouds, " + name]);
        Assert.Equal(said["clouds, open"], said["clouds, reset"]);
        Assert.StartsWith("open False", said["clouds, again"]);
    }
}
