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
    /// <summary>What keeps the rain off, see RainRoofs: the size of its blocks, how far behind a bridge or a hill it is dry, and over how much the rain begins at the edge of that. All in meters.</summary>
    public float Block = 1, Shelter, Edge = 1;
    /// <summary>Splashes on the driven car: the most at a time, the seconds and meters of one, and how fast rain must come at a place, in m/s, to hit it all the time.</summary>
    public int Hits;
    public float HitTime = 1, HitHigh, HitSpeed = 1;
    /// <summary>How much of the car's speed the lines of the drops show: 0 none, 1 all.</summary>
    public float Rides;
    /// <summary>The rain in the lee of houses: how much of it there is, how fine it is, and how much is left of the wind along the street, each as a share of the rain in the open.</summary>
    public float LeeDrops, LeeWide = 1, LeeWind;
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
    const int Spray = 3, MostSpray = 5;                // on the road, and at the most on the car
    const float Eases = .4f, Follows = .15f, Rises = 1.2f;            // seconds in which the drops take a new wind, in which their lines and the splashes on the car take its speed, and in which the hardest rain begins or ends
    readonly double[] _moved = new double[3], _leeMoved = new double[3];          // since the start, within the cube
    double _time;
    Vector3 _speed, _lee, _rides;
    Vector3[] _places = [];                            // in the cube, 0 to 1

    /// <summary>How hard it rains now, 0 to 1. It follows the slider.</summary>
    public float Falls { get; private set; }

    /// <summary>In m/s: with the wind at the ground, and down.</summary>
    public Vector3 Speed => _speed;

    /// <summary>The speed of the car, in m/s, without the jerks.</summary>
    public Vector3 Rides => _rides;

    static float Cube(RainPlan plan) => plan.Reach * 1.5f;
    static Vector3 Goes(RainPlan plan, float falls, Vector2 wind) => new(wind, -float.Lerp(plan.Fall.From, plan.Fall.To, falls));

    /// <summary>As at the start of the game.</summary>
    public void Begin(float rain, Vector2 wind, RainPlan plan)
    {
        Array.Clear(_moved);
        Array.Clear(_leeMoved);
        (_time, Falls, _speed, _lee, _rides) = (0, rain, Goes(plan, rain, wind), Goes(plan, rain, default), default);
    }

    /// <summary>Every step of the car. wind: at the ground, in m/s. along: what there is of it along the street. rides: the speed of the car.</summary>
    public void Step(float seconds, float rain, Vector2 wind, RainPlan plan, Vector2 along = default, Vector3 rides = default)
    {
        Falls = Toward(Falls, rain, seconds);
        _speed += (Goes(plan, Falls, wind) - _speed) * (1 - MathF.Exp(-seconds / Eases));
        _rides += (rides - _rides) * (1 - MathF.Exp(-seconds / Follows));
        // in the lee it stays steep in any wind
        var lee = Goes(plan, Falls, along * plan.LeeWind);
        float level = along.Length() * plan.LeeWind, most = -lee.Z * .5f;
        if (level > most) lee = Goes(plan, Falls, along * plan.LeeWind * (most / level));
        _lee += (lee - _lee) * (1 - MathF.Exp(-seconds / (Eases * 2)));
        for (int i = 0; i < 3; i++) (_moved[i], _leeMoved[i]) = ((_moved[i] + _speed[i] * (double)seconds) % Cube(plan), (_leeMoved[i] + _lee[i] * (double)seconds) % Cube(plan));
        _time += seconds;
    }

    /// <summary>How hard it falls a step later, when it is to fall that hard.</summary>
    internal static float Toward(float falls, float to, float seconds) => to > falls ? Math.Min(falls + seconds / Rises, to) : Math.Max(falls - seconds / Rises, to);

    /// <summary>The most lines that Write and OnCar make.</summary>
    public static int Most(RainPlan plan) => plan.Drops + (int)MathF.Ceiling(plan.Drops * plan.LeeDrops) + (plan.Splashes * Spray + plan.Hits * MostSpray) * 2;

    /// <summary>
    /// The drops and splashes to draw now. eye: from origin. ahead: where it looks to, 1 long. late: seconds that the picture is behind the last step. rides: the speed of the eye.
    /// Returns how many there are.
    /// </summary>
    public int Write(Span<RainLine> to, RainPlan plan, Vector3 eye, Vector3 ahead, Vector2 origin, RainRoofs roofs, DryBox car, float late = 0, Vector3 rides = default)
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
        roofs.Falls(_speed, _lee, plan);
        float High(Vector3 p) => roofs.Top(eye.X + p.X, eye.Y + p.Y) - eye.Z;
        float shown = plan.Shows(Falls);
        int n = 0;
        bool sheltered = false;                       // anywhere here
        Fall(to, false);
        if (sheltered) Fall(to, true);
        double time = (_time - late) / plan.SplashTime;
        int splashes = (int)MathF.Ceiling(plan.Splashes * shown);
        for (int i = 0; i < splashes; i++)
        {
            double turn = time + i * .618;
            float t = (float)(turn - Math.Floor(turn));
            uint random = Mixed((uint)i * 7919u + (uint)(long)Math.Floor(turn) * 104729u);
            // a place on the land, so that it stays there while the eye moves on
            var p = new Vector3(Close((random & 0xFFFF) / 65536f * cube, (double)at.X + origin.X), Close((random >> 16) / 65536f * cube, (double)at.Y + origin.Y), 0) + middle;
            p.Z = roofs.Top(eye.X + p.X, eye.Y + p.Y, out var slope, out _) - eye.Z + .01f;
            float far = p.Length(), shows = Math.Clamp((plan.Reach - far) / (plan.Reach * .5f), 0, 1);
            if (shows <= 0 || car.Has(p + new Vector3(0, 0, .1f))) continue;
            var (driven, steep) = roofs.Reaches(eye + p);
            if (driven > 0) Splash(to, _speed, plan.Wide, driven * shows);
            if (steep > 0 && i < splashes * plan.LeeDrops) Splash(to, _lee, plan.Wide * plan.LeeWide, steep * shows);

            // the wind throws a splash ahead, and the stronger it is the flatter: first a crown that leans, at last a streak on the road
            void Splash(Span<RainLine> to, Vector3 speed, float wide, float shows)
            {
                Vector2 wind = new(speed.X, speed.Y), thrown = wind * plan.StreakLong, slides = wind * plan.StreakSlides;
                float flat = Math.Clamp((wind.Length() - plan.Streaks.From) / (plan.Streaks.To - plan.Streaks.From), 0, 1);
                flat *= flat * (3 - 2 * flat);
                var aside = flat > 0 ? new Vector2(-wind.Y, wind.X) / wind.Length() * plan.SplashHigh : default;
                Vector3 Lies(Vector2 v) => new(v, Vector2.Dot(v, slope));
                // none over an edge, against a wall or under the car
                var end = p + Lies(thrown + slides);
                if (MathF.Abs(High(end) + .01f - end.Z) > .1f || car.Has(end + new Vector3(0, 0, .1f))) return;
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
                    to[n++] = new(p + from, wide * (1 + flat), way, float.Lerp(plan.Strength, 1.6f * (1 - t * t * t), flat) * shows);
                }
            }
        }
        return n;

        // the drops of one kind of rain. They have a cube of their own, so that none ever changes its way
        void Fall(Span<RainLine> to, bool lee)
        {
            var (speed, moved) = lee ? (_lee, _leeMoved) : (_speed, _moved);
            Vector3 first = new(First(speed, moved, 0, (double)at.X + origin.X), First(speed, moved, 1, (double)at.Y + origin.Y), First(speed, moved, 2, at.Z));
            // a drop draws the way that it takes for the eye, longer the faster it is, but not as much longer
            var comes = speed - rides * plan.Rides;
            var up = comes * (-float.Lerp(plan.Long.From, plan.Long.To, Falls) / speed.Length() * MathF.Sqrt(speed.Length() / Math.Max(comes.Length(), 1)));
            float wide = lee ? plan.Wide * plan.LeeWide : plan.Wide;
            int drops = (int)MathF.Ceiling(_places.Length * shown * (lee ? plan.LeeDrops : 1));
            for (int i = 0; i < drops; i++)
            {
                var p = _places[i] * cube + first;
                p = middle + new Vector3(p.X >= half ? p.X - cube : p.X, p.Y >= half ? p.Y - cube : p.Y, p.Z >= half ? p.Z - cube : p.Z);
                float far = p.Length(), shows = Math.Clamp((plan.Reach - far) / (plan.Reach * .5f), 0, 1) * Math.Clamp((Math.Min(far, (p + up).Length()) - 1.5f) / 2.5f, 0, 1);           // none right before the eye, where one would be a beam
                // far beside the picture none is looked up, however wide the lens is
                if (shows <= 0 || Vector3.Dot(p, ahead) < far * .6f - 2 || p.Z < High(p) || p.Z + up.Z < High(p + up) || car.Has(p) || car.Has(p + up)) continue;
                var (driven, steep) = roofs.Reaches(eye + p, lee);
                sheltered |= driven < 1;
                if ((shows *= lee ? steep : driven) <= 0) continue;
                to[n++] = new(p, wide, up, plan.Strength * shows);
            }
        }

        // where the cube's own 0 is, from its middle: -half to half
        float First(Vector3 speed, double[] moved, int k, double middle)
        {
            double x = (moved[k] - speed[k] * (double)late - middle) / cube;
            return (float)((x - Math.Round(x)) * cube);
        }
        float Close(float place, double middle)
        {
            double x = (place - middle) / cube;
            return (float)((x - Math.Round(x)) * cube);
        }
    }

    /// <summary>
    /// The splashes on the driven car, as those on the road. How often a place gets hit depends on how fast the rain comes at it: standing in calm air that is the roof and the hood, and
    /// driving fast the windshield and the front. body: from the car to the eye.
    /// </summary>
    public int OnCar(Span<RainLine> to, RainPlan plan, Vector3 eye, RainSkin skin, Matrix4x4 body, RainRoofs roofs, float late = 0)
    {
        if (Falls <= 0) return 0;
        double time = (_time - late) / plan.HitTime;
        int n = 0, hits = (int)MathF.Ceiling(plan.Hits * plan.Shows(Falls));
        for (int i = 0; i < hits; i++)
        {
            double turn = time + i * .618;
            uint random = Mixed((uint)i * 7919u + (uint)(long)Math.Floor(turn) * 104729u);
            // each is another one: its place, when it begins and how long it takes, its size, its lines and how they turn
            float life = .5f + .5f * Chance(random, 0), t = ((float)(turn - Math.Floor(turn)) - (1 - life) * Chance(random, 1)) / life;
            if (t is < 0 or > 1) continue;
            var place = skin.Place(Chance(random, 2), Chance(random, 3), Chance(random, 4));
            var faces = Vector3.TransformNormal(place.Faces, body);
            var p = Vector3.Transform(place.At, body) + faces * .01f;
            float hit = Chance(random, 5), size = .6f + .8f * Chance(random, 6), turned = Chance(random, 7) * MathF.Tau;
            int spray = 2 + (int)(Chance(random, 8) * (MostSpray - 1));
            var side = Vector3.Normalize(Vector3.Cross(faces, MathF.Abs(faces.Z) < .7f ? Vector3.UnitZ : Vector3.UnitX));
            var other = Vector3.Cross(faces, side);
            float driven = -Vector3.Dot(_speed - _rides, faces), steep = -Vector3.Dot(_lee - _rides, faces);
            if (Math.Max(driven, steep) <= 0 || roofs.Top(eye.X + p.X, eye.Y + p.Y) > eye.Z + p.Z + .5f) continue;
            var reaches = roofs.Reaches(eye + p);
            Splash(to, _speed - _rides, driven, reaches.Driven, plan.Wide);
            Splash(to, _lee - _rides, steep, reaches.Steep * plan.LeeDrops, plan.Wide * plan.LeeWide);

            void Splash(Span<RainLine> to, Vector3 comes, float hard, float share, float wide)
            {
                float shows = Math.Clamp((hard / plan.HitSpeed - hit) * 6, 0, 1) * share * (1 - t * t);
                if (shows <= 0) return;
                // the water goes with the air along the car, flatter the faster that is
                var thrown = (comes + faces * hard) * (plan.StreakLong * 1.5f * size);
                float high = plan.HitHigh * size / (1 + thrown.Length() * 2.5f);
                for (int k = 0; k < spray; k++)
                {
                    // not evenly around, and not all as far
                    var (sin, cos) = MathF.SinCos(turned + (k + .6f * Chance(random, 9 + k)) * (MathF.Tau / spray));
                    float goes = .6f + .8f * Chance(random, 9 + MostSpray + k);
                    Vector3 Flies(float s) => ((side * cos + other * sin) * s + faces * (4 * s * (1 - s))) * (high * goes) + thrown * (s * goes);
                    var low = Flies(t * .7f);
                    to[n++] = new(p + low, wide, Flies(t * .7f + .3f) - low, shows);
                }
            }
        }
        return n;
    }

    /// <summary>One of the numbers that belong to a random one, 0 to 1. They have nothing to do with each other.</summary>
    internal static float Chance(uint random, int which) => (Mixed(random + (uint)(which + 1) * 0x9E3779B9u) >> 8) / 16777216f;

    internal static uint Mixed(uint x)
    {
        x = (x ^ x >> 16) * 0x45d9f3b;
        x = (x ^ x >> 16) * 0x45d9f3b;
        return x ^ x >> 16;
    }
}
