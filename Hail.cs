using System.Numerics;

namespace CityCelTest;

/// <summary>What clouds.txt says about hail. What isn't here is as for rain: how far it is seen, what keeps it off, and what falls in the lee of houses.</summary>
public sealed class HailPlan
{
    /// <summary>Grains in the air at the hardest hail, how fast one of 1 cm falls in m/s, how many times as large as they are they get drawn, and the seconds of their way that show.</summary>
    public int Grains;
    public float Falls = 1, Large = 1, Long;
    /// <summary>The share of the rain's haze that hail has.</summary>
    public float Haze;
    /// <summary>In cm, how many there are beside the others, and from how hard a hail on.</summary>
    public readonly List<(float Size, float Share, float From)> Sizes = [];
    /// <summary>Grains that bounce and lie on the ground, for how many seconds, and how fast they jump up in m/s.</summary>
    public int Lies;
    public float Stays = 1, Jumps;
    /// <summary>The same on the driven car.</summary>
    public int OnCar;
    public float CarStays = 1;

    /// <summary>A grain gets as fast as its weight pushes it through the air, so with the root of its size. For it, as for a drop, the wind slants its way by as much as it is faster than the fall.</summary>
    public float Speed(float size) => Falls * MathF.Sqrt(size);
}

/// <summary>
/// The hail around the eye, as Rain: always the same grains in a cube that repeats, with a cube for each size, since the large ones fall faster. Those that bounce, roll and lie on the ground
/// or on the car follow from their number and the time. Steps with the car. No graphics.
/// </summary>
public sealed class Hail
{
    const float Eases = .4f, Follows = .15f, Gravity = 9.81f, Rolls = .5f, Again = .45f;        // Again: how fast the second jump is beside the first
    /// <summary>m/s of the air along the car from which on nothing stays on it.</summary>
    const float Blows = 7;
    const int Tenths = 128;
    readonly float[] _fell = new float[Tenths];         // how hard it fell in each tenth of a second, as what lies fell before now
    double[,] _moved = new double[0, 3];                // of each size, then of each in the lee
    Vector3[] _places = [];
    Vector2 _wind, _lee;
    Vector3 _rides;
    double _time;
    float _dry, _blown, _calm;                          // seconds since the last grain fell, and since the air began to blow them off the car, and stopped

    /// <summary>How hard it hails now, 0 to 1. It follows the slider.</summary>
    public float Falls { get; private set; }

    /// <summary>Whether there is anything to draw: also what still lies there.</summary>
    public bool Shows(HailPlan plan) => _dry < Math.Max(plan.Stays, plan.CarStays);

    static float Cube(RainPlan rain) => rain.Reach * 1.5f;

    /// <summary>As at the start of the game.</summary>
    public void Begin(float hail, Vector2 wind)
    {
        Array.Clear(_moved);
        Array.Fill(_fell, hail);
        (Falls, _wind, _lee, _rides, _time, _dry, _blown, _calm) = (hail, wind, default, default, 1000, hail > 0 ? 0f : 1000f, wind.Length() > Blows ? 1000f : 0f, wind.Length() > Blows ? 0f : 1000f);
    }

    /// <summary>Every step of the car, as Rain.Step.</summary>
    public void Step(float seconds, float hail, Vector2 wind, HailPlan plan, RainPlan rain, Vector2 along = default, Vector3 rides = default)
    {
        Falls = Rain.Toward(Falls, hail, seconds);
        _dry = Falls > 0 ? 0 : _dry + seconds;
        float eases = 1 - MathF.Exp(-seconds / Eases);
        _wind += (wind - _wind) * eases;
        var lee = along * rain.LeeWind;
        float most = Slowest(plan) * .5f;
        _lee += ((lee.Length() > most ? lee * (most / lee.Length()) : lee) - _lee) * (eases / 2);
        _rides += (rides - _rides) * (1 - MathF.Exp(-seconds / Follows));
        (_blown, _calm) = Air.Length() > Blows ? (_blown + seconds, 0f) : (0f, _calm + seconds);
        Fit(plan);
        int sizes = plan.Sizes.Count;
        for (int k = 0; k < sizes * 2; k++)
        {
            var speed = Speed(plan, k % sizes, k >= sizes);
            for (int i = 0; i < 3; i++) _moved[k, i] = (_moved[k, i] + speed[i] * (double)seconds) % Cube(rain);
        }
        _time += seconds;
        _fell[(int)(_time * 10) % Tenths] = Falls;
    }

    /// <summary>A cube for each size, before anything asks for them.</summary>
    void Fit(HailPlan plan)
    {
        if (_moved.GetLength(0) != plan.Sizes.Count * 2) _moved = new double[plan.Sizes.Count * 2, 3];
    }

    /// <summary>The air along the car.</summary>
    Vector3 Air => new Vector3(_wind, 0) - _rides;

    static float Slowest(HailPlan plan) => plan.Speed(plan.Sizes.Min(s => s.Size));

    /// <summary>In m/s: with the wind at the ground, and down.</summary>
    public Vector3 Speed(HailPlan plan, int size, bool lee = false) => new(lee ? _lee : _wind, -plan.Speed(plan.Sizes[size].Size));

    /// <summary>How many grains of a size there are, beside the others: the small ones come first, and the large ones only when it hails hard.</summary>
    static float Many(HailPlan plan, RainPlan rain, int size, float falls)
    {
        var (_, share, from) = plan.Sizes[size];
        return from == 0 ? share * rain.Shows(falls) : share * Math.Max((falls - from) / (1 - from), 0);
    }

    /// <summary>The size of a grain in cm that fell when it hailed that hard, for a number from 0 to 1.</summary>
    static float Size(HailPlan plan, RainPlan rain, float falls, float chance)
    {
        float sum = 0;
        for (int k = 0; k < plan.Sizes.Count; k++) sum += Many(plan, rain, k, falls);
        chance *= sum;
        int at = 0;
        while (at < plan.Sizes.Count - 1 && (chance -= Many(plan, rain, at, falls)) > 0) at++;
        return plan.Sizes[at].Size;
    }

    /// <summary>The most grains that Write and OnCar make.</summary>
    public static int Most(HailPlan plan, RainPlan rain) => 2 * (plan.Grains + plan.Sizes.Count) + plan.Lies + plan.OnCar;

    /// <summary>How hard it hailed so many seconds ago.</summary>
    float Fell(double ago) => _fell[(int)((_time - ago) * 10) % Tenths];

    /// <summary>How much of the most hail lies on the ground, 0 to 1: what fell in the seconds that a grain stays.</summary>
    public float Lying(HailPlan plan, RainPlan rain)
    {
        if (!Shows(plan)) return 0;
        int tenths = (int)(plan.Stays * 10);
        float sum = 0;
        for (int i = 0; i < tenths; i++) sum += rain.Shows(Fell(i * .1));
        return sum / tenths;
    }

    /// <summary>Meters of a square of the ground on which one grain lies when it hails the hardest.</summary>
    internal static float Room(HailPlan plan, RainPlan rain) => Cube(rain) / MathF.Sqrt(Math.Max(plan.Lies, 1));

    /// <summary>The ways of what falls now, for what keeps it off. The smallest grains slant the most, so none comes through a wall.</summary>
    void Shelters(RainRoofs roofs, HailPlan plan, RainPlan rain) => roofs.Falls(new(_wind, -Slowest(plan)), new(_lee, -Slowest(plan)), rain);

    /// <summary>The grains to draw now, as Rain.Write. From: the middle of one. Wide: how large. Way: where it was a moment ago.</summary>
    public int Write(Span<RainLine> to, HailPlan plan, RainPlan rain, Vector3 eye, Vector3 ahead, Vector2 origin, RainRoofs roofs, DryBox car, float late = 0, Vector3 rides = default)
    {
        if (!Shows(plan)) return 0;
        Fit(plan);
        if (_places.Length != plan.Grains)
        {
            var rnd = new Random(9);
            _places = new Vector3[plan.Grains];
            for (int i = 0; i < _places.Length; i++) _places[i] = new(rnd.NextSingle(), rnd.NextSingle(), rnd.NextSingle());
        }
        float cube = Cube(rain), half = cube / 2, all = plan.Sizes.Sum(s => s.Share);
        Vector3 middle = ahead * (rain.Reach * .7f), at = eye + middle;
        Shelters(roofs, plan, rain);
        float High(Vector3 p) => roofs.Top(eye.X + p.X, eye.Y + p.Y) - eye.Z;
        int n = 0;
        bool sheltered = false;
        if (Falls > 0)
            for (int lee = 0; lee < (sheltered ? 2 : 1); lee++)
                for (int k = 0, first = 0; k < plan.Sizes.Count; first += (int)(plan.Grains * plan.Sizes[k++].Share / all))
                    Fall(to, k, first, lee == 1);
        for (int i = 0; i < plan.Lies; i++) Lie(to, i);
        return n;

        void Fall(Span<RainLine> to, int size, int from, bool lee)
        {
            var speed = Speed(plan, size, lee);
            int row = size + (lee ? plan.Sizes.Count : 0);
            var first = new Vector3(First(speed, row, 0, (double)at.X + origin.X), First(speed, row, 1, (double)at.Y + origin.Y), First(speed, row, 2, at.Z));
            var way = (speed - rides * rain.Rides) * -plan.Long;
            float wide = plan.Sizes[size].Size * .01f * plan.Large;
            int many = (int)MathF.Ceiling(plan.Grains * Many(plan, rain, size, Falls) / all * (lee ? rain.LeeDrops : 1));
            for (int i = from; i < Math.Min(from + many, _places.Length); i++)
            {
                var p = _places[i] * cube + first;
                p = middle + new Vector3(p.X >= half ? p.X - cube : p.X, p.Y >= half ? p.Y - cube : p.Y, p.Z >= half ? p.Z - cube : p.Z);
                float far = p.Length(), shows = Fades(far) * Math.Clamp((far - 2 - wide * 30) / 3, 0, 1);       // none right before the eye, the larger the farther
                if (shows <= 0 || Vector3.Dot(p, ahead) < far * .6f - 2 || p.Z < High(p) || car.Has(p)) continue;
                var (driven, steep) = roofs.Reaches(eye + p, lee);
                sheltered |= driven < 1;
                if ((shows *= lee ? steep : driven) > 0) to[n++] = new(p, wide, way, shows);
            }
        }

        // jumps twice, rolls, lies and melts. All of it leads to the place where it lies, which stays where it is on the land
        void Lie(Span<RainLine> to, int i)
        {
            double turn = (_time - late) / plan.Stays + i * .618;
            float s = (float)(turn - Math.Floor(turn)) * plan.Stays, fell = Fell(s);
            if (i >= plan.Lies * rain.Shows(fell)) return;
            uint random = Rain.Mixed((uint)i * 7919u + (uint)(long)Math.Floor(turn) * 104729u);
            var p = new Vector3(Close(Rain.Chance(random, 0) * cube, (double)at.X + origin.X), Close(Rain.Chance(random, 1) * cube, (double)at.Y + origin.Y), 0) + middle;
            var level = new Vector2(p.X, p.Y);
            if (level.LengthSquared() > rain.Reach * rain.Reach || Vector2.Dot(level, new(ahead.X, ahead.Y)) < level.Length() * .5f - 3) return;       // before anything is looked up
            p.Z = roofs.Top(eye.X + p.X, eye.Y + p.Y, out var slope, out bool wet) - eye.Z;
            float far = p.Length(), shows = Fades(far);
            if (shows <= 0 || Vector3.Dot(p, ahead) < far * .5f - 1) return;
            var (driven, steep) = roofs.Reaches(eye + p);
            if ((shows *= Math.Min(driven + steep * rain.LeeDrops, 1)) <= 0) return;
            float wide = Size(plan, rain, fell, Rain.Chance(random, 2)) * .01f * plan.Large * MathF.Sqrt(Math.Clamp(plan.Stays - s, 0, 1));
            var (sin, cos) = MathF.SinCos(Rain.Chance(random, 3) * MathF.Tau);
            var goes = new Vector2(cos, sin) * .5f + _wind * .1f;
            float jumps = plan.Jumps * (.5f + Rain.Chance(random, 4));
            if (wet && s > 2 * jumps / Gravity) return;                                  // it jumps off the water once and is gone
            var (back, up) = Jump(s, jumps);
            if (back > 0)
            {
                var from = p + new Vector3(-goes * back, Vector2.Dot(-goes * back, slope));
                if (MathF.Abs(High(from) - from.Z) < .1f) p = from;                     // not out of a wall or over an edge
            }
            p.Z += up + wide * .45f;
            if (!car.Has(p)) to[n++] = new(p, wide, Resting, shows);
        }

        float Fades(float far) => Math.Clamp((rain.Reach - far) / (rain.Reach * .5f), 0, 1);
        float First(Vector3 speed, int row, int k, double middle)
        {
            double x = (_moved[row, k] - speed[k] * (double)late - middle) / cube;
            return (float)((x - Math.Round(x)) * cube);
        }
        float Close(float place, double middle)
        {
            double x = (place - middle) / cube;
            return (float)((x - Math.Round(x)) * cube);
        }
    }

    /// <summary>A grain that lies there has no way, but its upper side is up.</summary>
    static readonly Vector3 Resting = new(0, 0, 1e-4f);

    /// <summary>s seconds after a grain has hit the ground and jumped up that fast: how long it still goes on at its first speed until it lies, and how high it is.</summary>
    static (float Back, float Up) Jump(float s, float speed)
    {
        float one = 2 * speed / Gravity, two = one * Again;
        if (s < one) return (one - s + two * .6f + Rolls * .15f, s * (speed - Gravity / 2 * s));
        s -= one;
        if (s < two) return ((two - s) * .6f + Rolls * .15f, s * (speed * Again - Gravity / 2 * s));
        s = Math.Max(1 - (s - two) / Rolls, 0);
        return (s * s * Rolls * .15f, 0);
    }

    /// <summary>Grains that hit the driven car, where rain would. They jump on roof and hood and lie there, until the air along the car takes them. From the sides they jump off. As Rain.OnCar.</summary>
    public int OnCar(Span<RainLine> to, HailPlan plan, RainPlan rain, Vector3 eye, RainSkin skin, Matrix4x4 body, RainRoofs roofs, float late = 0)
    {
        if (!Shows(plan)) return 0;
        Shelters(roofs, plan, rain);
        const float off = .7f;                          // seconds until one that jumped off is gone
        int n = 0;
        var air = Air;
        for (int i = 0; i < plan.OnCar; i++)
        {
            double turn = (_time - late) / plan.CarStays + i * .618;
            float s = (float)(turn - Math.Floor(turn)) * plan.CarStays, fell = Fell(s);
            if (i >= plan.OnCar * rain.Shows(fell)) continue;
            uint random = Rain.Mixed((uint)i * 7919u + (uint)(long)Math.Floor(turn) * 104729u);
            var place = skin.Place(Rain.Chance(random, 0), Rain.Chance(random, 1), Rain.Chance(random, 5));
            var faces = Vector3.TransformNormal(place.Faces, body);
            bool level = faces.Z > .85f;
            float blown = Math.Min(s, _blown);
            // what has jumped off, was blown off, or would have been
            if (blown > off || !level && s > off || _blown == 0 && s > _calm) continue;
            float size = Size(plan, rain, fell, Rain.Chance(random, 2)), falls = plan.Speed(size);
            var p = Vector3.Transform(place.At, body);
            float hard = -Vector3.Dot(air + new Vector3(0, 0, -falls), faces);
            // one that lies there was hit from above, however the car goes by now
            if (level && blown < s) hard = falls;
            if (hard / rain.HitSpeed < Rain.Chance(random, 6) || roofs.Top(eye.X + p.X, eye.Y + p.Y) > eye.Z + p.Z + .5f) continue;
            var (driven, steep) = roofs.Reaches(eye + p);
            float shows = Math.Min(driven + steep * rain.LeeDrops, 1), wide = size * .01f * plan.Large, jumps = plan.Jumps * (.5f + Rain.Chance(random, 4));
            var side = Vector3.Normalize(Vector3.Cross(faces, MathF.Abs(faces.Z) < .7f ? Vector3.UnitZ : Vector3.UnitX));
            var (sin, cos) = MathF.SinCos(Rain.Chance(random, 3) * MathF.Tau);
            var goes = (side * cos + Vector3.Cross(faces, side) * sin) * .3f;
            p += faces * (wide * .45f);
            if (level && _blown == 0)
            {
                var (back, up) = Jump(s, jumps);
                p += faces * up - goes * back;
                wide *= MathF.Sqrt(Math.Clamp(plan.CarStays - s, 0, 1));
            }
            else
            {
                // off the car, and with the air, which pushes it as hard as it does when it falls
                float t = level ? blown : s;
                p += (faces * jumps + goes) * t + (air * (air.Length() / (falls * falls)) - Vector3.UnitZ) * (Gravity / 2 * t * t);
                shows *= 1 - t / off * (t / off);
            }
            if (shows > 0) to[n++] = new(p, wide, Resting, shows);
        }
        return n;
    }
}
