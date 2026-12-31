using System.Numerics;
using CarPhysics;

namespace Effects;

/// <summary>What flies in the wind.</summary>
public enum BitKind { Leaf, Petal, Needle, Twig, Paper, Dust }

/// <summary>The crown of a tree: its middle, half its width and half its height, what falls from it, and the colors of that and of its twigs, in the sun and in the shade, as RGBA.</summary>
public readonly record struct Crown(Vector3 At, float Wide, float High, BitKind Falls, uint Light, uint Shade, uint WoodLight, uint WoodShade);

/// <summary>What the wind can take up at a place: how much dust there is, 0 to 1, with its colors, and whether paper lies around.</summary>
public readonly record struct Loose(float Dust, uint Light, uint Shade, bool Paper);

/// <summary>The world as leaves know it. Points count from the car's origin.</summary>
public interface ILeafWorld
{
    /// <summary>below: the height of what falls there, for ground on more than one level.</summary>
    GroundPoint GroundAt(Vector2 p, float below);
    /// <summary>Inside a building or a wall.</summary>
    bool IsSolid(Vector3 p);
    Loose LooseAt(Vector2 p);
    /// <summary>The crowns around a point.</summary>
    void Crowns(Vector2 around, float reach, List<Crown> into);
    /// <summary>The same for the bushes that a car can drive through.</summary>
    void Bushes(Vector2 around, float reach, List<Crown> into) { }
}

/// <summary>What to draw. Place: the middle, and half the length. Turn: how it is turned, or for dust the way that it flies and how thick it is. Light: its last byte is the kind.</summary>
public struct BitCopy
{
    public Vector4 Place, Turn;
    public uint Light, Shade;
}

/// <summary>
/// Leaves, petals, needles, twigs, paper and dust that the wind takes along, near the eye. Each comes from a crown or from loose ground, and is remembered with its own speed, which only
/// follows the wind, so nothing jumps when that changes. A car that hits a tree or drives through a bush throws some too. In light wind they come one by one, in more wind in gusts with quiet between them, and in strong wind all the time. No graphics.
/// </summary>
public sealed class Leaves(int capacity)
{
    struct Bit
    {
        public Vector3 At, Velocity;
        public Vector4 Ground;                              // its plane: height at 0,0 of the next two, slope east and north, from GroundFrom
        public Vector2 GroundFrom;
        public float P, Q, Own;                             // what makes it differ from the others: two angles, and 0 to 1
        public BitKind Kind;
        public uint Light, Shade, Seed;
        public float Age, Size, Turned, Lies, Going, Life;          // seconds; m; rad; how long it has been on the ground, how long it has been shrinking
        public float Runs, Pace, Heads, Yaw, Flat;          // on the ground: seconds left of a run, its share of the wind and its angle to it; how it is turned; 1 is flat on the ground, 0 tumbling
        public bool Alive, Stays;                           // stays: was there before anybody came, and goes only when nobody is near
    }

    public const float Step = 1 / 30f;
    const float Reach = 75;                                 // m from the eye to the crowns that shed
    const float FadeFrom = 60, Farthest = 85;               // m from the eye: there a leaf is about two pixels
    const float Grow = .3f, Shrink = 1.1f;                  // seconds. What is solid can't fade, so it gets smaller
    const float Rests = 25;                                 // seconds on the ground, for one that fell while we were here. Less where many lie
    const float Strewn = 78;                                // m from the eye to the trees that have leaves around them already. They get there while they are too far away to be seen
    const float Curb = .06f;                                // m: a step up that stops what slides
    const float Few = 4;                                    // crowns, with which half of the most leaves fly
    const int Look = 8;                                     // of the steps: so often each looks for its ground, and one far away half as often
    /// <summary>For each kind: how fast it sinks, in m/s, and which part of the way to the speed of the air it gets in a step.</summary>
    static readonly (float Sinks, float Follows)[] Ways = new[] { (1.15f, 3), (.7f, 4), (1.8f, 3), (3.2f, 1.6f), (1.15f, 3), (-.25f, 2.5f) }.Select(k => (k.Item1, 1 - MathF.Exp(-k.Item2 * Step))).ToArray();
    const float Lead = 1.2f;                                // seconds that the eye is ahead of itself where leaves begin

    readonly Bit[] _all = new Bit[capacity];
    readonly List<Crown> _crowns = [];
    Vector2 _crownsAt = new(float.NaN);
    Vector3 _eye, _eyeMoves;
    bool _seen;
    int _next, _steps, _lying, _lay;
    readonly HashSet<(int, int)> _strewn = [];              // trees that have had theirs, by their place in the world
    readonly List<Crown> _around = [], _bushes = [];
    Vector2 _bushesAt = new(float.NaN);
    float _bushDue;
    Vector2 _strewnAt = new(float.NaN), _shift;
    uint _made;
    float _beat, _leavesDue, _dustDue, _paperDue, _last;
    public Vector2 Wind { get; private set; }
    /// <summary>What they fly around, the driven car: its middle on the ground, half its length, width and height, and its heading.</summary>
    public (Vector3 At, Vector3 Half, float Heading) Body { get; set; } = (new(0, 0, -5000), Vector3.One, 0);

    public int Capacity => _all.Length;
    public int Count { get { int n = 0; foreach (ref readonly var b in _all.AsSpan()) if (b.Alive) n++; return n; } }
    /// <summary>How many there have been so far.</summary>
    public uint Made => _made;
    /// <summary>For tests: where each is, by its number.</summary>
    public IEnumerable<(uint Number, BitKind Kind, Vector3 At, Vector3 Velocity)> All => _all.Where(b => b.Alive).Select(b => (b.Seed, b.Kind, b.At, b.Velocity));

    public void Clear()
    {
        Array.Clear(_all);
        _strewn.Clear();
        (_strewnAt, _bushesAt, _bushDue, _lying) = (new(float.NaN), new(float.NaN), 0, 0);
        (_seen, _steps, _next, _made, _beat, _leavesDue, _dustDue, _paperDue, _crownsAt) = (false, 0, 0, 0, 0, 0, 0, 0, new(float.NaN));
    }

    /// <summary>The trees around may be others now.</summary>
    public void LookAgain() => _crownsAt = _strewnAt = _bushesAt = new(float.NaN);

    /// <summary>As Marks.MoveOrigin.</summary>
    public void MoveOrigin(Vector2 by)
    {
        foreach (ref var b in _all.AsSpan())
        {
            b.At -= new Vector3(by, 0);
            b.GroundFrom -= by;
        }
        _eye -= new Vector3(by, 0);
        _shift += by;
        LookAgain();
    }

    // ------------------------------------------------------------ how many
    /// <summary>0 to 1: how strong the gust is that blows at a beat, one in each. share: how much of the time it takes.</summary>
    public static float Gust(float beat, float share)
    {
        float k = MathF.Floor(beat), begins = Chance((uint)(int)k, 77) * (1 - share), t = (beat - k - begins) / share;
        return t is <= 0 or >= 1 ? 0 : MathF.Pow(MathF.Sin(t * MathF.PI), 2);
    }

    /// <summary>What flies in a second, for a wind in m/s: singles are there all the time, and gusty only as much as Blows says.</summary>
    public static (float Singles, float Gusty) Rates(EffectSettings s, float wind)
    {
        if (wind <= .3f) return default;
        float singles = s.LeavesSingle * Math.Min(wind / 3.6f, 2);
        // it begins over a few m/s, so that a slider that moves does not switch it on
        float begins = Share(wind, s.GustsFrom * .8f, s.GustsFrom);
        float much = wind < s.SteadyFrom ? float.Lerp(s.LeavesGust, s.LeavesSteady, Share(wind, s.GustsFrom, s.SteadyFrom)) : float.Lerp(s.LeavesSteady, s.LeavesStorm, MathF.Pow(Share(wind, s.SteadyFrom, s.StormFrom), 2));
        return (singles, begins * much * Math.Max(wind / s.StormFrom, 1));              // faster ones are gone sooner, so it takes more of them
    }

    /// <summary>0 to 1: how much of the gusty part flies now. Gaps in medium wind, none in strong wind, and there gusts only make it thicker.</summary>
    public static float Blows(EffectSettings s, float wind, float gust)
    {
        float steady = Share(wind, float.Lerp(s.GustsFrom, s.SteadyFrom, .7f), s.SteadyFrom);
        return float.Lerp(gust, .6f + .4f * gust, steady);
    }

    /// <summary>The wind that something feels in a gust, or between two. Strong wind has no gaps.</summary>
    static float Felt(float wind, float gust) => wind * float.Lerp(.45f + .75f * gust, 1, Share(wind, 15, 20));

    static float Share(float x, float from, float full) => Math.Clamp((x - from) / Math.Max(full - from, .001f), 0, 1);

    // ------------------------------------------------------------ a step
    /// <summary>One step of all of them, Step seconds long. eye: what they fly around. Nothing here says anything to the physics.</summary>
    public void Move(ILeafWorld world, EffectSettings s, Vector2 wind, Vector3 eye, float time)
    {
        Wind = wind;
        _last = time;
        _steps++;
        var moved = _seen ? (eye - _eye) / Step : default;
        _eyeMoves = moved.Length() < 120 ? Vector3.Lerp(_eyeMoves, moved, .15f) : default;        // a jump is no speed
        (_eye, _seen) = (eye, true);
        float speed = wind.Length();
        Strew(world, s, speed);
        Fly(world, s, wind, speed);
        _beat += Step / Math.Max(s.GustEvery, .1f);
        Begin(world, s, wind, speed);
    }

    void Begin(ILeafWorld world, EffectSettings s, Vector2 wind, float speed)
    {
        var (singles, gusty) = Rates(s, speed);
        if (singles == 0) { _leavesDue = _dustDue = _paperDue = 0; return; }
        float blows = gusty * Blows(s, speed, Gust(_beat, Math.Clamp(s.GustLasts / Math.Max(s.GustEvery, .1f), .05f, 1)));
        // so far upwind that they come past the eye, and where that will be
        var from = new Vector2(_eye.X + _eyeMoves.X * Lead, _eye.Y + _eyeMoves.Y * Lead) - wind / speed * Math.Min(speed * 1.2f, 40);
        if (!(Vector2.Distance(from, _crownsAt) < 8))
        {
            _crowns.Clear();
            world.Crowns(from, Reach, _crowns);
            _crownsAt = from;
        }
        float storm = Share(speed, s.SteadyFrom, s.StormFrom);
        _leavesDue += (singles + blows) * s.LeavesAmount * _crowns.Count / (_crowns.Count + Few) * 1.2f * Step;
        for (; _leavesDue >= 1; _leavesDue--)
        {
            uint n = _made + 1;
            var c = Upwind(n, from, wind / speed, storm);
            if (c.Falls == BitKind.Needle && Chance(n, 2) > .3f) { _made++; continue; }          // what a cedar loses is hardly seen
            bool twig = Chance(n, 3) < s.TwigsShare * storm;
            float size = twig ? .16f + .3f * Chance(n, 6) * Chance(n, 7) : SizeOf(c.Falls, n);
            // blossoms come off by the handful in a gust
            for (int k = c.Falls == BitKind.Petal && !twig && speed > s.GustsFrom ? 4 : 1; k > 0; k--)
            {
                uint m = _made + 1;
                float turn = Chance(m, 4) * MathF.Tau, up = Chance(m, 5) * 2 - 1, wide = c.Wide * MathF.Sqrt(1 - up * up) * .9f;
                New(world, twig ? BitKind.Twig : c.Falls, c.At + new Vector3(MathF.Cos(turn) * wide, MathF.Sin(turn) * wide, up * c.High * .9f), default, size * s.LeavesSize, twig ? c.WoodLight : c.Light, twig ? c.WoodShade : c.Shade, 14);
            }
        }
        // dust comes in clouds of a few puffs
        _dustDue += blows * s.DustAmount * .25f * Step;
        for (; _dustDue >= 1; _dustDue--)
        {
            var at = Around(from);
            var loose = world.LooseAt(at);
            if (Chance(++_made, 12) >= loose.Dust || world.GroundAt(at, _eye.Z + 3) is var g && world.IsSolid(new(at, g.Height + .3f))) continue;
            var way = wind / speed;
            for (int k = 0; k < 5; k++)
            {
                uint n = _made + 1;
                var beside = way * (k - 2) * 1.1f + new Vector2(-way.Y, way.X) * (Chance(n, 13) - .5f) * 2;
                if (world.LooseAt(at + beside).Dust == 0) { _made++; continue; }              // the cloud reaches over the edge of a road
                New(world, BitKind.Dust, new(at + beside, g.Height + .1f + .3f * Chance(n, 14)), new(wind * .5f, 0), .5f + .7f * Chance(n, 15), loose.Light, loose.Shade, 1.3f + .9f * Chance(n, 16));
            }
        }
        _paperDue += blows > 0 ? s.PaperAmount * blows / gusty / 60 * Step : 0;
        if (_paperDue < 1) return;
        var spot = Around(from);
        if (!world.LooseAt(spot).Paper) return;                                                   // it waits until there is some
        _paperDue = 0;
        New(world, BitKind.Paper, new(spot, world.GroundAt(spot, _eye.Z + 3).Height + .05f), new(wind * .3f, 1.5f), .16f, 0xFFF0F6F8, 0xFFC8B4A8, 14);
    }

    /// <summary>Puts leaves around the trees that came near since the last time.</summary>
    void Strew(ILeafWorld world, EffectSettings s, float speed)
    {
        if (s.GroundLeaves * s.LeavesAmount <= 0) return;
        var eye = new Vector2(_eye.X, _eye.Y);
        if (Vector2.Distance(eye, _strewnAt) < 4) return;
        _strewnAt = eye;
        _around.Clear();
        world.Crowns(eye, Strewn, _around);
        _strewn.RemoveWhere(k => Vector2.Distance(new Vector2(k.Item1, k.Item2) - _shift, eye) > Farthest + 10);
        float each = s.GroundLeaves * s.LeavesAmount * Math.Min(100f / Math.Max(_around.Count, 1), 1) * (1 - .85f * Share(speed, 15, 22));
        foreach (var c in _around)
        {
            if (Vector3.Distance(c.At, _eye) > Strewn || !_strewn.Add(((int)MathF.Round(c.At.X + _shift.X), (int)MathF.Round(c.At.Y + _shift.Y)))) continue;
            float many = each * c.Falls switch { BitKind.Petal => 1.5f, BitKind.Needle => .3f, _ => 1 };
            for (int k = (int)(many + Chance(_made + 1, 60)); k > 0; k--)
            {
                uint n = _made + 1;
                for (uint t = 0; t < 8; t++)
                {
                    var (sin, cos) = MathF.SinCos(Chance(n, 61 + t) * MathF.Tau);
                    var p = new Vector2(c.At.X, c.At.Y) + new Vector2(cos, sin) * (c.Wide * .3f + (c.Wide * .7f + 8) * Chance(n, 70 + t));
                    var g = world.GroundAt(p, c.At.Z);
                    // they are seen on the road, and hardly on grass
                    if (g.Surface != Surface.Road && (t < 7 || Chance(n, 80) > .4f)) continue;
                    var at = new Vector3(p, g.Height + .03f);
                    if (world.IsSolid(at)) continue;
                    New(world, c.Falls, at, default, SizeOf(c.Falls, n) * s.LeavesSize, c.Light, c.Shade, 14, true);
                    break;
                }
                if (_made < n) _made++;
            }
        }
    }

    // ------------------------------------------------------------ thrown by cars
    const float ShakesFrom = 2, ShakesMost = 18;            // m/s that a hit takes from a car: the least that shakes a tree, and the most that counts
    const float Loosen = .7f;                               // seconds until the last leaf of a hit has come off
    const float BushesWithin = 60;                          // m from the driven car
    const float KicksFrom = 1.5f, KicksMost = 14;           // m/s of a car in a bush

    /// <summary>A car hit something at a place and lost this speed. A tree whose trunk stands within so many m of it loses leaves out of its crown.</summary>
    public void Shake(ILeafWorld world, EffectSettings s, Vector3 at, float within, float speed)
    {
        float hard = Share(speed, ShakesFrom, ShakesMost);
        if (hard == 0 || s.HitLeaves * s.LeavesAmount <= 0) return;
        _around.Clear();
        var place = new Vector2(at.X, at.Y);
        world.Crowns(place, within, _around);
        if (_around.Count == 0) return;
        var c = _around[0];
        foreach (var o in _around) if (Vector2.DistanceSquared(new(o.At.X, o.At.Y), place) < Vector2.DistanceSquared(new(c.At.X, c.At.Y), place)) c = o;
        // needles are so thin that it takes more of them, and the branches of a cedar reach farther down
        var (many, low) = c.Falls switch { BitKind.Petal => (1.5f, 1), BitKind.Needle => (2, 1.6f), _ => (1f, 1f) };
        for (int k = (int)(s.HitLeaves * s.LeavesAmount * hard * many); k > 0; k--)
        {
            uint n = _made + 1;
            var (sin, cos) = MathF.SinCos(Chance(n, 4) * MathF.Tau);
            float up = Chance(n, 5) * 1.3f - 1, wide = MathF.Sqrt(1 - up * up);
            var way = new Vector3(cos * wide, sin * wide, up);
            New(world, c.Falls, c.At + way * new Vector3(c.Wide, c.Wide, up < 0 ? c.High * low : c.High) * (.6f + .4f * Chance(n, 8)), way * (.5f + 2.5f * hard * Chance(n, 9)) - Vector3.UnitZ * (.4f + .6f * hard) * (1 + 9 * Chance(n, 10)), SizeOf(c.Falls, n) * s.LeavesSize, c.Light, c.Shade, 14, wait: Loosen * Chance(n, 17) * Chance(n, 18));
        }
    }

    /// <summary>A step of a car, Step seconds long: what it leaves behind in the bushes that it drives through. at: its middle on the ground. half: of its length, width and height.</summary>
    public void Brush(ILeafWorld world, EffectSettings s, Vector3 at, Vector3 half, float heading, Vector2 velocity)
    {
        float speed = velocity.Length();
        if (speed < KicksFrom || s.BushLeaves * s.LeavesAmount <= 0) return;
        var around = new Vector2(Body.At.X, Body.At.Y);
        if (!(Vector2.Distance(around, _bushesAt) < 8))
        {
            _bushes.Clear();
            world.Bushes(around, BushesWithin, _bushes);
            _bushesAt = around;
        }
        var (sin, cos) = MathF.SinCos(heading);
        float ahead = velocity.X * cos + velocity.Y * sin < 0 ? -1 : 1, hard = Share(speed, 0, KicksMost);
        foreach (var c in _bushes)
        {
            var d = c.At - at;
            // the half of the car that comes last throws them, so that they stay behind it
            float x = (d.X * cos + d.Y * sin) * ahead, y = d.Y * cos - d.X * sin;
            if (x > 0 || x < -half.X - c.Wide || MathF.Abs(y) > half.Y + c.Wide * .6f || MathF.Abs(d.Z) > half.Z * 2) continue;
            _bushDue += s.BushLeaves * s.LeavesAmount * hard * speed * Step;
            for (; _bushDue >= 1; _bushDue--)
            {
                uint n = _made + 1;
                var (sinN, cosN) = MathF.SinCos(Chance(n, 4) * MathF.Tau);
                var off = new Vector3(cosN * c.Wide, sinN * c.Wide, (Chance(n, 5) * 2 - 1) * c.High) * MathF.Sqrt(Chance(n, 8));
                New(world, c.Falls, c.At + off, new(velocity * (.35f + .5f * Chance(n, 9)) + new Vector2(cosN, sinN) * 3 * hard, 1.5f + 5 * hard * Chance(n, 17)), SizeOf(c.Falls, n) * s.LeavesSize, c.Light, c.Shade, 14);
            }
        }
    }

    static float SizeOf(BitKind kind, uint n) => kind switch { BitKind.Petal => .08f, BitKind.Needle => .09f, _ => .1f } * (.75f + .5f * Chance(n, 6));

    /// <summary>One of the crowns, more likely one whose leaves the wind takes past the eye.</summary>
    Crown Upwind(uint n, Vector2 from, Vector2 way, float storm)
    {
        Crown best = default;
        float least = float.MaxValue;
        for (uint k = 0; k < 3 + 5 * storm; k++)
        {
            var c = _crowns[(int)(Chance(n, 40 + k) * _crowns.Count)];
            float beside = MathF.Abs((c.At.X - from.X) * way.Y - (c.At.Y - from.Y) * way.X), along = (c.At.X - from.X) * way.X + (c.At.Y - from.Y) * way.Y;
            // in a street most of what a storm brings from afar ends at the houses, so more comes from the trees right here
            beside += storm * .8f * Math.Max(32 - along, 0);
            if (beside < least) (least, best) = (beside, c);
        }
        return best;
    }

    /// <summary>A place that is more likely close to a point than far from it.</summary>
    Vector2 Around(Vector2 from)
    {
        var (sin, cos) = MathF.SinCos(Chance(_made, 10) * MathF.Tau);
        return from + new Vector2(cos, sin) * (45 * Chance(_made, 11));
    }

    void New(ILeafWorld world, BitKind kind, Vector3 at, Vector3 velocity, float size, uint light, uint shade, float life, bool lies = false, float wait = 0)
    {
        uint n = ++_made;
        // one that still flies never makes room
        int tries = 0;
        while (_all[_next].Alive) { _next = (_next + 1) % _all.Length; if (++tries == _all.Length) return; }
        ref var b = ref _all[_next];
        b = new() { At = at, Velocity = velocity, Kind = kind, Size = size, Light = light & 0xFFFFFF | (uint)kind << 24, Shade = shade, Seed = n, Life = life, Age = -wait, Turned = Chance(n, 20) * MathF.Tau, P = Chance(n, 23) * MathF.Tau, Q = Chance(n, 24) * MathF.Tau, Own = Chance(n, 25), Yaw = Chance(n, 30) * MathF.Tau, Alive = true };
        if (lies) (b.Stays, b.Age, b.Lies, b.Flat) = (true, 1, 1, 1);
        Ground(world, ref b);
    }

    static void Ground(ILeafWorld world, ref Bit b)
    {
        var p = new Vector2(b.At.X, b.At.Y);
        var g = world.GroundAt(p, b.At.Z + .5f);
        (b.Ground, b.GroundFrom) = (new(g.Height, g.Slope.X, g.Slope.Y, 0), p);
    }

    /// <summary>One step of one that is on the ground: it rests, runs a little way with the wind, stops, and now and then hops or is lifted.</summary>
    void Slide(ILeafWorld world, EffectSettings s, ref Bit b, int i, Vector2 wind, float speed, float far)
    {
        _lying++;
        b.Lies += Step;
        b.Flat = Math.Min(b.Flat + 5 * Step, 1);
        var way = wind / Math.Max(speed, .01f);
        // a gust runs over the land, so those upwind feel it first
        float late = ((b.At.X - _eye.X) * way.X + (b.At.Y - _eye.Y) * way.Y) / Math.Max(speed, 3) / Math.Max(s.GustEvery, .1f);
        float felt = Felt(speed, Gust(_beat - late, Math.Clamp(s.GustLasts / Math.Max(s.GustEvery, .1f), .05f, 1)));
        uint now = b.Seed + (uint)_steps * 0x1F123BB5;
        if (b.Going == 0)
        {
            float lifts = s.LiftFrom * (.85f + .3f * b.Own), starts = s.SlideFrom * (.8f + .6f * b.Own);
            // with the square, so that they rest between gusts and most of them run in one
            float over = Math.Max(felt - starts, 0);
            bool lifted = Chance(now, 50) < (felt - lifts) * .3f * Step;
            if (lifted || b.Runs <= 0 && Chance(now, 51) < Math.Min(over * over * .15f, 3) * Step)
            {
                (b.Runs, b.Pace, b.Heads) = (.3f + 1.2f * Chance(now, 52), .6f + .8f * Chance(now, 53), Chance(now, 54) - .5f);
                // now and then it only turns on the spot
                if (Chance(now, 55) < .2f) b.Pace = .05f;
                if (lifted || b.Pace > .1f && Chance(now, 56) < .18f)
                {
                    (b.Lies, b.Runs, b.Life) = (0, 0, b.Age + 14);
                    b.Velocity.Z = lifted ? 1 + 1.5f * Chance(now, 57) : .6f + .7f * Chance(now, 57);
                    return;
                }
            }
            if (!b.Stays && b.Lies > Rests * (.6f + .8f * Chance(b.Seed, 22)) * Math.Min(150f / Math.Max(_lay, 1), 1) * (far < 25 * 25 ? 2 : 1)) b.Going = Step;
        }
        var goes = Vector2.Zero;
        if (b.Runs > 0)
        {
            b.Runs -= Step;
            var (sin, cos) = MathF.SinCos(b.Heads);
            goes = new Vector2(way.X * cos - way.Y * sin, way.X * sin + way.Y * cos) * (felt * s.SlideSpeed * b.Pace);
            b.Yaw += Step * (b.Pace < .1f ? 5 : 2.5f) * (b.Own < .5f ? -1 : 1) * (.4f + b.Own);
        }
        var v = new Vector2(b.Velocity.X, b.Velocity.Y);
        v += (goes - v) * .2f;
        if (b.Runs <= 0 && v.Length() < .05f) { b.Velocity = default; return; }
        var was = b.At;
        b.At += new Vector3(v * Step, 0);
        if ((i + _steps) % (far < 30 * 30 ? 2 : Look) == 0)
        {
            var before = (b.Ground, b.GroundFrom);
            float flat = Plane(b);
            Ground(world, ref b);
            // a curb or a wall stops it
            if (Plane(b) - flat > Curb || world.IsSolid(b.At))
            {
                (b.Ground, b.GroundFrom) = before;
                (b.At, b.Velocity, b.Runs) = (was - new Vector3(v * Step, 0), default, 0);
                b.At.Z = Plane(b) + .03f;
                return;
            }
        }
        float z = Math.Max(Plane(b) + .03f, b.At.Z - 2 * Step);                 // down a curb it falls
        b.Velocity = new(v, b.Ground.Y * v.X + b.Ground.Z * v.Y);
        b.At.Z = z;
    }

    /// <summary>How high the ground is below it, as far as it knows.</summary>
    static float Plane(in Bit b) => b.Ground.X + b.Ground.Y * (b.At.X - b.GroundFrom.X) + b.Ground.Z * (b.At.Y - b.GroundFrom.Y);

    void Fly(ILeafWorld world, EffectSettings s, Vector2 wind, float speed)
    {
        (_lay, _lying) = (_lying, 0);
        float air = Felt(speed, Gust(_beat, Math.Clamp(s.GustLasts / Math.Max(s.GustEvery, .1f), .05f, 1)));
        for (int i = 0; i < _all.Length; i++)
        {
            ref var b = ref _all[i];
            if (!b.Alive) continue;
            b.Age += Step;
            if (b.Age < 0) continue;                        // it still hangs on
            if (b.Going > 0 && (b.Going += Step) > Shrink) { b.Alive = false; continue; }
            float far = Vector3.DistanceSquared(b.At, _eye);
            if (far > Farthest * Farthest) { b.Alive = false; continue; }
            if (b.Lies > 0) { Slide(world, s, ref b, i, wind, speed, far); continue; }
            if (b.Age > b.Life && b.Going == 0) b.Going = Step;
            b.Flat = Math.Max(b.Flat - 5 * Step, 0);
            float high = b.At.Z - Plane(b);
            float p = b.P, q = b.Q, own = b.Own, t = b.Age;
            var (sink, follows) = Ways[(int)b.Kind];
            // each has its own speed, and wavers to the sides and up and down, more in more wind
            float wavers = b.Kind == BitKind.Dust ? .03f * speed : .5f + .09f * speed;
            var goes = new Vector3(wind * (.6f + .35f * own), -sink) + new Vector3(MathF.Sin(t * 2.3f + p), MathF.Sin(t * 1.9f + q), .8f * MathF.Sin(t * 2.9f + p + q)) * wavers;
            // strong wind mixes the air from the ground up to the crowns, so each finds a height of its own
            goes.Z += Math.Clamp(.3f + (b.Kind == BitKind.Dust ? 2 : 5.5f) * Chance(b.Seed, 26) - high, -3, 3) * .09f * air * Share(air, 6, 16);
            // the wind that runs along the ground takes up what is low
            if (b.Kind != BitKind.Dust && high < 1.5f) goes.Z += (1 - high / 1.5f) * (sink + .12f * air) * Share(air, s.LiftFrom - 2, s.LiftFrom + 2);
            b.Velocity += (goes - b.Velocity) * follows;
            b.At += b.Velocity * Step;
            if (b.Kind != BitKind.Dust) b.Turned += Step * (1.5f + .35f * speed + 2 * own);
            if ((i + _steps) % (far > 40 * 40 ? Look * 2 : Look) == 0)
            {
                Ground(world, ref b);
                // it flew into a hill, a building or down onto a roof
                if (b.Going == 0 && (b.Ground.X - b.At.Z > 1 || world.IsSolid(b.At))) b.Going = Shrink * .7f;
            }
            float ground = Plane(b);
            if (b.Kind == BitKind.Dust || b.At.Z > ground + .03f || b.Going > 0) continue;
            b.At.Z = ground + .03f;
            // it slides on to a stop
            b.Velocity.Z = 0;
            b.Lies = Step;
        }
    }

    // ------------------------------------------------------------ to draw
    /// <summary>
    /// Writes all that show at a time, dust after the others, and returns how many of both there are. They go around the car: at its middle on the ground, with half its length, width and height, turned to its heading.
    /// </summary>
    public (int Solid, int Dust) Write(Span<BitCopy> copies, float time, Vector3 eye, Vector3 car, Vector3 half, float heading)
    {
        int n = 0, solid = 0;
        float ahead = Math.Clamp(time - _last, 0, Step * 2);
        var (sin, cos) = MathF.SinCos(heading);
        for (int turn = 0; turn < 2; turn++)
        {
            foreach (ref readonly var b in _all.AsSpan())
            {
                if (!b.Alive || b.Kind == BitKind.Dust != (turn == 1)) continue;
                var at = b.At + b.Velocity * ahead;
                float far = Vector3.Distance(at, eye), size = b.Size * Math.Min((b.Age + ahead) / Grow, 1) * Math.Clamp((Farthest - far) / (Farthest - FadeFrom), 0, 1) * Math.Clamp((far - .5f) / .9f, 0, 1);
                if (b.Going > 0) size *= Math.Max(1 - (b.Going + ahead) / Shrink, 0);
                Vector4 turned;
                if (b.Kind == BitKind.Dust)
                {
                    float age = Math.Clamp((b.Age + ahead) / b.Life, 0, 1);
                    size = b.Size * (.6f + 1.4f * age) * Math.Clamp((far - 1) / 3, 0, 1);
                    turned = new(b.Velocity, MathF.Sin(MathF.PI * MathF.Sqrt(age)) * Math.Clamp((far - 1) / 4, 0, 1) * Math.Clamp((Farthest - far) / 60, 0, 1));
                }
                else
                {
                    at = Beside(at, car, half, sin, cos);
                    // one right before the eye would look as large as a door
                    size = Math.Min(size, far * (b.Kind == BitKind.Twig ? .06f : .025f));
                    float lies = Math.Clamp(b.Flat + (b.Lies > 0 ? 5 : -5) * ahead, 0, 1), a = Chance(b.Seed, 30) * MathF.Tau, z = Chance(b.Seed, 31) * 1.4f - .7f, w = MathF.Sqrt(1 - z * z);
                    var tumbles = Quaternion.CreateFromAxisAngle(new(w * MathF.Cos(a), w * MathF.Sin(a), z), b.Turned + (b.Lies > 0 ? 0 : ahead * 3));
                    var q = lies == 0 ? tumbles : lies == 1 ? Laid(b) : Quaternion.Slerp(tumbles, Laid(b), lies);
                    turned = new(q.X, q.Y, q.Z, q.W);
                }
                if (size < .004f) continue;
                if (n == copies.Length) return (turn == 0 ? n : solid, turn == 0 ? 0 : n - solid);
                copies[n++] = new() { Place = new(at, size), Turn = turned, Light = b.Light, Shade = b.Shade };
            }
            if (turn == 0) solid = n;
        }
        return (solid, n - solid);
    }

    /// <summary>Flat on the ground there, which may be a slope.</summary>
    static Quaternion Laid(in Bit b) => Quaternion.Normalize(new Quaternion(b.Ground.Z, -b.Ground.Y, 0, 1 + MathF.Sqrt(1 + b.Ground.Y * b.Ground.Y + b.Ground.Z * b.Ground.Z))) * Quaternion.CreateFromAxisAngle(Vector3.UnitZ, b.Yaw);

    /// <summary>Where something is that the air carries around a body: right at it as far out as its side, and a few meters away hardly moved.</summary>
    public static Vector3 Beside(Vector3 at, Vector3 car, Vector3 half, float sin, float cos)
    {
        var d = at - car;
        var p = new Vector3(d.X * cos + d.Y * sin, d.Y * cos - d.X * sin, d.Z) / half;
        float r = p.Length();
        if (r is > 4 or < .001f) return at;
        // pushed out less and less, and not at all where the way around it begins
        float further = MathF.Cbrt(r * r * r + 1) / r - MathF.Cbrt(65) / 4 * MathF.Min(r / 4, 1) + MathF.Min(r / 4, 1);
        p *= Math.Max(further, 1) * half;
        return car + new Vector3(p.X * cos - p.Y * sin, p.X * sin + p.Y * cos, p.Z);
    }

    /// <summary>0 to 1, always the same for the same two numbers.</summary>
    internal static float Chance(uint seed, uint what)
    {
        uint h = seed * 0x9E3779B1 ^ what * 0x85EBCA77;
        h = (h ^ h >> 15) * 0x2C1B3C6D;
        h = (h ^ h >> 12) * 0x297A2D39;
        return ((h ^ h >> 15) & 0xFFFFFF) / (float)0x1000000;
    }
}
