using System.Numerics;
using System.Runtime.InteropServices;
using CarPhysics;

namespace CityCelTest;

/// <summary>What clouds.txt says about rain. Reach: meters from the eye to where the last drops fade out. Fall, Long: at the lightest and at the hardest rain.</summary>
public sealed class RainPlan
{
    public int Drops, Splashes;
    public float Reach, Wide, Strength, SplashTime, SplashHigh;
    /// <summary>The winds in m/s between which a splash turns into a streak along the road, and in how many seconds the wind goes as far as a streak is long, and as far as it slides on.</summary>
    public (float From, float To) Streaks;
    public float StreakLong, StreakSlides;
    public (float From, float To) Fall, Long;
    public Vector3 Color;
    /// <summary>The haze of the hardest rain, see Haze, and how gray the sky gets, 0 to 1.</summary>
    public Haze Haze;
    public float Gray;
    /// <summary>Seconds in which that comes and goes. Then how much clearer than usual the air is after rain, 0 to 1, and for how many seconds.</summary>
    public float Comes, Clears, Stays;
    /// <summary>How soon a light rain shows: 1 evenly, and closer to 0 the sooner.</summary>
    public float Light = 1;

    /// <summary>The share of the drops and of the haze of a downpour. rain: 0 to 1.</summary>
    public float Shows(float rain) => rain <= 0 ? 0 : MathF.Pow(rain, Light);
}

/// <summary>A short line of water. From: from the eye to its lower end. Way: from there to its upper end. Wide: in meters. Strength: 0 to 1, and above that it is brighter at night.</summary>
[StructLayout(LayoutKind.Sequential)]
public readonly record struct RainLine(Vector3 From, float Wide, Vector3 Way, float Strength);

/// <summary>A box without rain in it, such as the driven car: the middle of its floor from the eye, the way of its nose, and half its length, half its width and its height.</summary>
public readonly record struct DryBox(Vector3 At, Vector2 Nose, Vector3 Size)
{
    public bool Has(Vector3 p)
    {
        p -= At;
        return p.Z > 0 && p.Z < Size.Z && MathF.Abs(p.X * Nose.X + p.Y * Nose.Y) < Size.X && MathF.Abs(p.Y * Nose.X - p.X * Nose.Y) < Size.Y;
    }
}

/// <summary>
/// The rain around the eye. There are always the same drops: each has its place in a cube that repeats, and all move on together, so whatever changes the wind or the rain changes
/// only where they go from there. A drop is there while it rains harder than its share. Steps with the car, so a recorded drive has the same rain. No graphics.
/// </summary>
public sealed class Rain
{
    /// <summary>Lines of one splash.</summary>
    const int Spray = 3;
    const float Eases = .4f, Rises = 1.2f;            // seconds in which the drops take a new wind, and in which the hardest rain begins or ends
    readonly double[] _moved = new double[3];          // since the start, within the cube
    double _time;
    Vector3 _speed;
    Vector3[] _places = [];                            // in the cube, 0 to 1

    /// <summary>How hard it rains now, 0 to 1. It follows the slider.</summary>
    public float Falls { get; private set; }

    /// <summary>In m/s: with the wind at the ground, and down.</summary>
    public Vector3 Speed => _speed;

    static float Cube(RainPlan plan) => plan.Reach * 1.5f;
    static Vector3 Goes(RainPlan plan, float falls, Vector2 wind) => new(wind, -float.Lerp(plan.Fall.From, plan.Fall.To, falls));

    /// <summary>As at the start of the game.</summary>
    public void Begin(float rain, Vector2 wind, RainPlan plan)
    {
        Array.Clear(_moved);
        (_time, Falls, _speed) = (0, rain, Goes(plan, rain, wind));
    }

    /// <summary>Every step of the car. wind: at the ground, in m/s.</summary>
    public void Step(float seconds, float rain, Vector2 wind, RainPlan plan)
    {
        Falls = rain > Falls ? Math.Min(Falls + seconds / Rises, rain) : Math.Max(Falls - seconds / Rises, rain);
        _speed += (Goes(plan, Falls, wind) - _speed) * (1 - MathF.Exp(-seconds / Eases));
        for (int i = 0; i < 3; i++) _moved[i] = (_moved[i] + _speed[i] * (double)seconds) % Cube(plan);
        _time += seconds;
    }

    /// <summary>The most lines that Write makes.</summary>
    public static int Most(RainPlan plan) => plan.Drops + plan.Splashes * Spray;

    /// <summary>
    /// The drops and splashes to draw now. eye: from origin. ahead: where it looks to, 1 long. late: seconds that the picture is behind the last step.
    /// Returns how many there are.
    /// </summary>
    public int Write(Span<RainLine> to, RainPlan plan, Vector3 eye, Vector3 ahead, Vector2 origin, RainRoofs roofs, DryBox car, float late = 0)
    {
        if (Falls <= 0) return 0;
        if (_places.Length != plan.Drops)
        {
            var rnd = new Random(7);
            _places = new Vector3[plan.Drops];
            for (int i = 0; i < _places.Length; i++) _places[i] = new(rnd.NextSingle(), rnd.NextSingle(), rnd.NextSingle());
        }
        // the cube lies ahead of the eye, where the drops are seen. Its own places stay where they are in the world
        float cube = Cube(plan), half = cube / 2;
        Vector3 middle = ahead * (plan.Reach * .7f), at = eye + middle;
        Vector3 first = new(First(0, (double)at.X + origin.X), First(1, (double)at.Y + origin.Y), First(2, at.Z));
        var up = _speed * (-float.Lerp(plan.Long.From, plan.Long.To, Falls) / _speed.Length());
        float High(Vector3 p) => roofs.Top(eye.X + p.X, eye.Y + p.Y) - eye.Z;
        float shown = plan.Shows(Falls);
        int n = 0, drops = (int)MathF.Ceiling(_places.Length * shown);
        for (int i = 0; i < drops; i++)
        {
            var p = _places[i] * cube + first;
            p = middle + new Vector3(p.X >= half ? p.X - cube : p.X, p.Y >= half ? p.Y - cube : p.Y, p.Z >= half ? p.Z - cube : p.Z);
            float far = p.Length(), shows = Math.Clamp((plan.Reach - far) / (plan.Reach * .5f), 0, 1) * Math.Clamp((far - 1) / 1.5f, 0, 1);           // none right before the eye, where one would be a beam
            if (shows <= 0 || p.Z < High(p) || p.Z + up.Z < High(p + up) || car.Has(p) || car.Has(p + up)) continue;
            to[n++] = new(p, plan.Wide, up, plan.Strength * shows);
        }
        // the wind throws a splash ahead, and the stronger it is the flatter: first a crown that leans, at last a streak on the road
        Vector2 wind = new(_speed.X, _speed.Y), thrown = wind * plan.StreakLong, slides = wind * plan.StreakSlides;
        float flat = Math.Clamp((wind.Length() - plan.Streaks.From) / (plan.Streaks.To - plan.Streaks.From), 0, 1);
        flat *= flat * (3 - 2 * flat);
        var aside = flat > 0 ? new Vector2(-wind.Y, wind.X) / wind.Length() * plan.SplashHigh : default;
        double time = (_time - late) / plan.SplashTime;
        int splashes = (int)MathF.Ceiling(plan.Splashes * shown);
        for (int i = 0; i < splashes; i++)
        {
            double turn = time + i * .618;
            float t = (float)(turn - Math.Floor(turn));
            uint random = Mixed((uint)i * 7919u + (uint)(long)Math.Floor(turn) * 104729u);
            // a place on the land, so that it stays there while the eye moves on
            var p = new Vector3(Close((random & 0xFFFF) / 65536f * cube, (double)at.X + origin.X), Close((random >> 16) / 65536f * cube, (double)at.Y + origin.Y), 0) + middle;
            p.Z = roofs.Top(eye.X + p.X, eye.Y + p.Y, out var slope) - eye.Z + .01f;
            float far = p.Length(), shows = Math.Clamp((plan.Reach - far) / (plan.Reach * .5f), 0, 1);
            if (shows <= 0 || car.Has(p + new Vector3(0, 0, .1f))) continue;
            Vector3 Lies(Vector2 v) => new(v, Vector2.Dot(v, slope));
            // none over an edge, against a wall or under the car
            var end = p + Lies(thrown + slides);
            if (MathF.Abs(High(end) + .01f - end.Z) > .1f || car.Has(end + new Vector3(0, 0, .1f))) continue;
            for (int k = 0; k < Spray; k++)
            {
                var (sin, cos) = MathF.SinCos((random & 63) * .1f + k * (MathF.Tau / Spray));
                Vector3 Flies(float s) => new(cos * s * plan.SplashHigh, sin * s * plan.SplashHigh, 4 * s * (1 - s) * plan.SplashHigh);
                var low = Flies(t * .8f);
                Vector3 from = low + Lies(thrown * (t * .8f)), way = Flies(t * .8f + .2f) - low + Lies(thrown);
                if (flat > 0)
                {
                    // three streaks side by side, the middle one the longest. They shoot out, slide on and fade
                    float grows = 1 - (1 - t) * (1 - t) * (1 - t);
                    from = Vector3.Lerp(from, Lies(slides * t + aside * ((k - 1) * .5f) + thrown * (k * .15f)), flat);
                    way = Vector3.Lerp(way, Lies(thrown * (grows * (k == 1 ? .85f : .5f))), flat);
                }
                to[n++] = new(p + from, plan.Wide * (1 + flat), way, float.Lerp(plan.Strength, 1.6f * (1 - t * t * t), flat) * shows);
            }
        }
        return n;

        // where the cube's own 0 is, from its middle: -half to half
        float First(int k, double middle)
        {
            double x = (_moved[k] - _speed[k] * (double)late - middle) / cube;
            return (float)((x - Math.Round(x)) * cube);
        }
        float Close(float place, double middle)
        {
            double x = (place - middle) / cube;
            return (float)((x - Math.Round(x)) * cube);
        }
    }

    static uint Mixed(uint x)
    {
        x = (x ^ x >> 16) * 0x45d9f3b;
        x = (x ^ x >> 16) * 0x45d9f3b;
        return x ^ x >> 16;
    }
}

/// <summary>
/// How high the world reaches at each place around the eye: the ground, or the highest deck, bridge or mountain over it. Nothing below that gets wet. In squares of half a meter, each asked for once.
/// </summary>
public sealed class RainRoofs
{
    const int Many = 128;                              // 64 m: more than the cube and the longest drop at both ends
    readonly (int X, int Y, bool Known, float High, Vector2 Slope)[] _squares = new (int, int, bool, float, Vector2)[Many * Many];
    IWorld _world = null!;
    Vector2 _origin;
    object? _of;

    /// <summary>world: counted from origin. of: when it is another one, the world has changed.</summary>
    public void Use(IWorld world, Vector2 origin, object of)
    {
        if (_of != of) Array.Clear(_squares);
        (_world, _origin, _of) = (world, origin, of);
    }

    /// <summary>x, y: from origin.</summary>
    public float Top(float x, float y) => Top(x, y, out _);

    /// <summary>slope: how much higher it is a meter on, along x and along y.</summary>
    public float Top(float x, float y, out Vector2 slope)
    {
        double u = ((double)x + _origin.X) * 2, v = ((double)y + _origin.Y) * 2;
        int i = (int)Math.Floor(u), j = (int)Math.Floor(v);
        ref var s = ref _squares[(j & Many - 1) * Many + (i & Many - 1)];
        if (!s.Known || s.X != i || s.Y != j)
        {
            var g = _world.GroundAt(new Vector2((float)((i + .5) / 2 - _origin.X), (float)((j + .5) / 2 - _origin.Y)), float.MaxValue);
            s = (i, j, true, g.Height, g.Slope);
        }
        slope = s.Slope;
        return s.High + (float)(u - i - .5) / 2 * s.Slope.X + (float)(v - j - .5) / 2 * s.Slope.Y;
    }
}
