using System.Numerics;
using CarPhysics;

namespace Effects;

/// <summary>
/// A corner of a track or of a splash. At: the point, and how much it covers, 0 to 1. Look: -1 to 1 across; 0 at the ground to 1 at the top; for a track how much of its width is still open, and for a splash
/// 2 and a number of its own; meters that it reaches to each side of At, across the view, which is 0 for a track.
/// </summary>
public struct WaterVertex
{
    public Vector4 At, Look;
}

/// <summary>
/// What the tires of the driven car do to the water on the road: each leaves a track that closes again, and throws up a splash. Only on a road under the open sky, and all of it depends on how wet that is.
/// Steps with the car, so a recorded drive has the same. No graphics.
/// </summary>
public sealed class TireWater
{
    const float Soaks = 15, Dries = 60;             // seconds in which a downpour makes a dry road wet, and in which a wet one dries
    const float Rolls = 5.5f, Full = 28;            // m/s from which a rolling tire throws up water, and at which it throws the most: 20 and 100 km/h
    const float SlideFull = 6;                      // m/s of a tire that slides sideways or along, at which that adds the most
    const float Least = .03f;                       // a weaker splash is none
    const float Drag = 3;                           // 1/s, as Puffs
    const float Lives = .42f;                       // seconds of a splash
    const float Roof = 1;                           // m: what is higher than this over the tire keeps the rain off the road

    struct Splash
    {
        public Vector3 At, Velocity;
        public Vector2 Wind, Lean;
        public float Born, Life, High, Wide, Covers;
        public int Number;
    }

    readonly Marks _tracks = new(2048, 4, .5f);
    readonly Splash[] _all = new Splash[160];
    readonly float[] _due = new float[4];
    int _made;

    /// <summary>How wet the roads are under the open sky, 0 to 1.</summary>
    public float Wet { get; private set; }
    /// <summary>How hard it rains, 0 to 1. Set before a step.</summary>
    public float Rain;

    /// <summary>The most corners that Write makes.</summary>
    public int Most => (_tracks.Capacity + _all.Length) * 4;
    /// <summary>Splashes so far.</summary>
    public int Made => _made;

    /// <summary>A light rain leaves the road less wet than a downpour, however long it lasts.</summary>
    static float Soaked(float rain) => MathF.Sqrt(rain);

    /// <summary>As after a long time of the rain of now.</summary>
    public void Settle() => Wet = Soaked(Rain);

    /// <summary>What the tires left is gone. The road stays wet.</summary>
    public void Clear()
    {
        _tracks.Clear();
        Array.Clear(_all);
        Array.Clear(_due);
        _made = 0;
    }

    public void MoveOrigin(Vector2 by)
    {
        _tracks.MoveOrigin(by);
        foreach (ref var s in _all.AsSpan()) s.At -= new Vector3(by, 0);
    }

    /// <summary>0 to 1.5: how much water a tire throws up on a wet road. speed: of the car, m/s.</summary>
    public static float Throws(in WheelContact w, float speed)
    {
        if (!w.Touches || w.Surface != Surface.Road) return 0;
        float rolls = Share(speed, Rolls, Full), slides = Share(w.Slide, .5f, SlideFull);
        return Math.Min((rolls * MathF.Sqrt(rolls) + .7f * slides) * Math.Clamp(w.Load, .5f, 1.4f), 1.5f);
    }

    static float Share(float x, float from, float full) => Math.Clamp((x - from) / (full - from), 0, 1);

    /// <summary>One step of the car, with its tires.</summary>
    public void Step(Car car, EffectSettings settings, float time)
    {
        const float dt = (float)Car.Step;
        float most = Soaked(Rain);
        Wet = Wet < most ? Math.Min(Wet + Rain * dt / Soaks, most) : Math.Max(Wet - dt / Dries, most);
        if (Wet <= 0) return;
        var wheels = car.Contacts;
        var (sin, cos) = MathF.SinCos(car.Latest.Heading);
        for (int i = 0; i < wheels.Length; i++)
        {
            ref readonly var w = ref wheels[i];
            bool open = w.Touches && w.Surface == Surface.Road && car.World.GroundAt(car.Latest.Origin + w.Position, float.MaxValue).Height < w.Height + Roof;
            if (settings.StreakStrength > 0) _tracks.Add(i, w, car.Values.TireWidth, open ? Wet : 0, time);
            float throws = open ? Throws(w, MathF.Abs(car.Latest.Speed)) * Wet * settings.SprayAmount : 0;
            if (throws < Least) { _due[i] = 0; continue; }
            _due[i] += (8 + 12 * Math.Min(throws, 1)) * dt;
            if (_due[i] < 1) continue;
            _due[i]--;
            Throw(w, new Vector2(cos, sin) * car.Latest.Speed, Math.Min(throws, 1.5f), car.Values.TireWidth, car.Wind, time);
        }
    }

    void Throw(in WheelContact w, Vector2 moves, float strong, float tire, Vector2 wind, float time)
    {
        float a = Vary(.618f), b = Vary(.755f), c = Vary(.570f), side = _made % 2 == 0 ? 1 : -1;
        var left = new Vector2(-w.Rolls.Y, w.Rolls.X) * side;
        // it stays behind the car, goes out to both sides, and to where the rubber throws it
        var way = moves * (.35f + .08f * a) + left * (.5f + 1.5f * strong) * (1 + .3f * b) + (w.Rolls * -w.Lengthwise + new Vector2(-w.Rolls.Y, w.Rolls.X) * w.Sideways) * .3f;
        _all[_made % _all.Length] = new()
        {
            At = new(w.Position + left * tire * .5f, w.Height), Velocity = new(way, Vector2.Dot(way, w.Slope)), Wind = wind, Lean = left * .8f, Born = time, Life = Lives * (1 + .2f * c),
            High = (.10f + .36f * strong) * (1 + .25f * b), Wide = (.12f + .30f * strong) * (1 + .2f * a), Covers = Math.Min(.45f + .4f * strong, .8f), Number = _made % 89,
        };
        _made++;
        float Vary(float pace) => _made * pace % 1 * 2 - 1;
    }

    /// <summary>How long a track stays open now: rain fills it sooner.</summary>
    public float Lasts(EffectSettings settings) => settings.StreakLasts * (1 - .5f * Rain);

    /// <summary>All that shows at a time, four corners for each track piece and splash: the tracks first, since splashes stand over them. Returns how many corners.</summary>
    public int Write(Span<WaterVertex> to, EffectSettings settings, float time)
    {
        int n = 0;
        float lasts = Lasts(settings);
        if (settings.StreakStrength > 0 && lasts > 0)
            for (int i = Math.Max(_tracks.Laid - _tracks.Capacity, 0); i < _tracks.Laid; i++)
            {
                var piece = _tracks.Vertices.AsSpan(i % _tracks.Capacity * 4, 4);
                if (time - piece[2].Info.Y >= lasts) continue;
                for (int k = 0; k < 4; k++)
                {
                    float age = Math.Clamp((time - piece[k].Info.Y) / lasts, 0, 1);
                    // the water comes back from both sides, and what is left of the track gets faint
                    to[n++] = new() { At = new(piece[k].Position, piece[k].Info.X * settings.StreakStrength * Math.Min((1 - age) * 2, 1)), Look = new(k % 2 == 0 ? 1 : -1, 0, 1 - .75f * age * age, 0) };
                }
            }
        if (settings.SprayAmount <= 0) return n;
        for (int i = Math.Max(_made - _all.Length, 0); i < _made; i++)
        {
            ref readonly var s = ref _all[i % _all.Length];
            float t = time - s.Born, age = t / s.Life;
            if (age is < 0 or >= 1) continue;
            // the air stops it, and takes it along where it blows
            float own = (1 - MathF.Exp(-Drag * t)) / Drag;
            var foot = s.At + s.Velocity * own + new Vector3(s.Wind * (t - own), 0);
            float high = s.High * MathF.Sin(MathF.PI * MathF.Pow(age, .6f)), wide = s.Wide * (.7f + .8f * age);
            var top = foot + new Vector3(s.Lean * high, high);
            for (int k = 0; k < 4; k++)
                to[n++] = new() { At = new(k < 2 ? foot : top, s.Covers), Look = new(k % 2 == 0 ? 1 : -1, k < 2 ? 0 : 1, 2 + s.Number, wide) };
        }
        return n;
    }
}
