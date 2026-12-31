using System.Numerics;

namespace Effects;

/// <summary>
/// A place where steam comes out. Strength 1 is a chimney. Area: how wide and how deep it is, along its own axes, when it rises from a
/// surface, and 0 for a pipe. Turn in radians. Seed: gives each outlet its own rhythm.
/// </summary>
public readonly record struct SteamOutlet(Vector3 At, float Strength, Vector2 Area, float Turn, uint Seed);

/// <summary>
/// The wind that the steam has now, and its clock. A puff's place follows from both, so a sudden wind would move all puffs at once: this one comes, goes and turns slowly.
/// A storm makes the clock run faster. Then a puff lives shorter, and as many more come out, so there are never more in the air.
/// </summary>
public sealed class SteamAir
{
    const float Slow = .75f;                                // seconds. Twice that until most of a change is there
    double _clock;
    float _time;
    Vector2 _early, _late;                                  // speed, and way in radians. The late one follows the early one, so that a change also begins slowly

    public Vector2 Wind { get; private set; }
    public float Clock => (float)_clock;

    /// <summary>Call before drawing. time: seconds of driving. When they begin anew, the wind is there at once.</summary>
    public void Blow(Vector2 wind, float time)
    {
        float dt = time - _time;
        float left = dt < 0 || _time == 0 ? 0 : MathF.Exp(-dt / Slow);
        // it turns the short way round at full speed. Halfway between two winds that blow against each other there is none, and the steam would stand up straight
        float way = wind == Vector2.Zero ? _early.Y : MathF.Atan2(wind.Y, wind.X);
        var to = new Vector2(wind.Length(), _early.Y + MathF.IEEERemainder(way - _early.Y, MathF.Tau));
        _early = Vector2.Lerp(to, _early, left);
        _late = Vector2.Lerp(_early, _late, left);
        Wind = _late.X * new Vector2(MathF.Cos(_late.Y), MathF.Sin(_late.Y));
        _clock = left == 0 ? time : _clock + dt * Steam.Pace(Wind);
        _time = time;
    }
}

/// <summary>Steam of buildings: puffs that swell, merge into a stack, climb and shrink to nothing. They never fade. Nothing is remembered: where every puff is follows from the clock and the wind of SteamAir and its outlet.</summary>
public static class Steam
{
    const float Life = 7, WideLife = 6;                     // seconds
    const float Rate = 6.24f, WideRate = .0144f;            // puffs per second, of a wide outlet per square meter
    const float Rise = 12, WideRise = 3.2f, Drift = 6, WideDrift = 3;       // meters in a life, at strength 1
    const float Step = .7f;                                 // meters from one puff of a streak to the next
    const float Billow = 3.4f;                              // seconds from one thick part of a stack to the next
    const float FadeFrom = 220, Farthest = 320;             // meters from the eye
    const float Usual = 3.6f;                               // m/s of wind at which it drifts that far

    /// <summary>How much more wind there is than usual: 0 up to the usual one, 1 at twice as much.</summary>
    static float Over(Vector2 wind) => Math.Max(wind.Length() / Usual - 1, 0);

    /// <summary>How fast the clock of the steam runs: 1 up to the usual wind.</summary>
    internal static float Pace(Vector2 wind) => 1 + .25f * Over(wind);

    /// <summary>
    /// Which way the wind blows, how much farther than usual it takes the steam, and how much of its usual height is left. Far grows slower than the wind, or a storm
    /// would tear a stack into single puffs. That a storm is fast shows in Pace.
    /// </summary>
    static (Vector2 Way, float Far, float High) Blown(Vector2 wind) => wind.Length() is > 0 and var speed ? (wind / speed, MathF.Sqrt(speed / Usual), 1 / (1 + .2f * Over(wind))) : (Vector2.UnitX, 0, 1);

    /// <summary>How much farther a storm takes the steam of a surface, which stays low.</summary>
    static float Gust(float high) => 2 - high;

    /// <summary>0 to 1: how far the wind has made streaks of the steam of a surface. From about 8 m/s on, and all of it at 90.</summary>
    static float Torn(float high) => Math.Clamp(1.6f * (.8f - high), 0, 1);

    /// <summary>What makes a puff larger or smaller than others.</summary>
    static float Varied(float c) => .5f + .9f * c;

    /// <summary>A ball around all that an outlet can put in the air.</summary>
    public static (Vector3 Center, float Radius) Around(in SteamOutlet o, Vector2 wind)
    {
        var (way, far, high) = Blown(wind);
        bool wide = o.Area.X > 0;
        float rise = (wide ? WideRise : Rise) * high * o.Strength, drift = (wide ? WideDrift * Gust(high) : Drift) * far * o.Strength;
        return (o.At + new Vector3(way * drift / 2, rise / 2), new Vector3(o.Area.X, o.Area.Y, 0).Length() / 2 + new Vector2(rise, drift).Length() / 2 + 4.4f * o.Strength);
    }

    /// <summary>
    /// Writes the puffs of every outlet that is close enough and that sees() lets through, from copies[0] on, and returns how many. amount: how many puffs
    /// there are, 1 is normal. time: the clock of SteamAir. wind: its wind, at the ground, in m/s.
    /// </summary>
    public static int Write(ReadOnlySpan<SteamOutlet> outlets, Span<PuffCopy> copies, float time, float amount, Vector2 wind, Vector3 eye, Func<Vector3, float, bool> sees)
    {
        int n = 0;
        if (amount <= 0) return 0;
        var blown = Blown(wind);
        float uneven = .4f + .4f * blown.High;               // the pauses between puffs. In a storm long ones would be gaps
        foreach (ref readonly var o in outlets)
        {
            var (center, reach) = Around(o, wind);
            float near = Math.Clamp((Farthest - Vector3.Distance(center, eye)) / (Farthest - FadeFrom), 0, 1);
            if (near <= 0 || !sees(center, reach)) continue;
            bool wide = o.Area.X > 0;
            float life = wide ? WideLife : Life, pace = amount * (wide ? WideRate * o.Area.X * o.Area.Y : Rate), beat = time * pace + Chance(o.Seed, 0, 0) * 64, torn = wide ? Torn(blown.High) : 0;
            for (int k = (int)MathF.Floor(beat - life * pace - 4 * torn) - 1; k <= beat + 4 * torn; k++)
            {
                float age = (beat - k - uneven * (1 - torn) * Chance(o.Seed, k, 1) + torn * ((k & 7) - 3.5f)) / pace / life;      // those of a streak come at once
                if (age is < 0 or >= 1) continue;
                if (n == copies.Length) return n;
                float a = Chance(o.Seed, k, 2), b = Chance(o.Seed, k, 3), c = Chance(o.Seed, k, 4);
                float full = Puff(o, blown, k, age, k / pace, wide, a, b, c, out var offset);
                var at = o.At + offset;
                // solid can't fade, so far away and right in front of the eye it is smaller instead
                float radius = full * Varied(c) * near * NearEye(at, eye, full);
                if (radius < .01f) continue;
                copies[n++] = new() { Place = new(at, radius), Info = new((float)(wide ? PuffKind.LowSteam : PuffKind.Steam), c * 97) };
            }
        }
        return n;
    }

    /// <summary>How big a puff is at an age of 0 to 1: it swells quickly and shrinks to nothing.</summary>
    internal static float Bulk(float age)
    {
        float grown = Math.Min(age / .34f, 1), gone = Math.Max(age - .34f, 0) / .66f;
        return grown * (2 - grown) * (1 - MathF.Pow(gone, 1.4f));
    }

    /// <summary>0 to 1: what is left of a puff's radius so close to the eye.</summary>
    internal static float NearEye(Vector3 at, Vector3 eye, float radius) => Math.Clamp((Vector3.Distance(at, eye) - 1.5f) / (radius + 2), 0, 1);

    /// <summary>Where a puff is, from its outlet, and returns its radius before its own variation. born: seconds.</summary>
    static float Puff(in SteamOutlet o, (Vector2 Way, float Far, float High) blown, int k, float age, float born, bool wide, float a, float b, float c, out Vector3 offset)
    {
        float bulk = Bulk(age);
        var (way, far, high) = blown;
        if (wide)
        {
            // four in a row come up at the same spot and merge there. In a storm it is a streak of eight
            float torn = Torn(high), scattered = 1 - .9f * torn;
            int spot = (int)MathF.Floor(k / 4f), first = spot & ~1, place = k & 7;
            float x = (Spot(o.Seed, 5) - .5f) * o.Area.X + (a - .5f) * 3 * scattered, y = (Spot(o.Seed, 6) - .5f) * Math.Max(o.Area.Y - 2, 0) + (b - .5f) * 2 * scattered;
            var (sin, cos) = MathF.SinCos(o.Turn);
            var blows = way * ((WideDrift * Gust(high) * far * age + torn * Step * (3.5f - place) * bulk) * o.Strength);
            offset = new(new Vector2(x * cos - y * sin, x * sin + y * cos) + blows, WideRise * high * o.Strength * age * (.7f + .3f * b));
            // the ends of a streak are thin, and beyond the surface it is soon gone
            var beyond = new Vector2(Math.Abs(offset.X * cos + offset.Y * sin) - o.Area.X / 2, Math.Abs(offset.Y * cos - offset.X * sin) - o.Area.Y / 2);
            float thick = .62f * MathF.Sqrt(MathF.Sin((place + 1) * MathF.PI / 9)) * Math.Clamp(1 - Math.Max(beyond.X, beyond.Y) / 4, 0, 1);
            return .8f * o.Strength * bulk * float.Lerp(1, thick / Varied(c), torn);
            float Spot(uint seed, uint what) => float.Lerp(Chance(seed, spot, what), Chance(seed, first, what), torn);
        }
        // thick and thin parts climb with the puffs they are made of. In a storm the thin ones would be gaps
        float billow = .68f + .32f * high * MathF.Sin(born * MathF.Tau / Billow + o.Seed % 7);
        float loose = .5f + 2.2f * MathF.Sqrt(age);
        var flat = way * (Drift * far * MathF.Pow(age, 1 + .5f * high) + (b - .5f) * loose) + new Vector2(-way.Y, way.X) * ((a - .5f) * 2 * loose);
        offset = new Vector3(flat * Math.Min(age * 6, 1), Rise * high * (.55f * age + .45f * age * (2 - age))) * o.Strength;
        return (.2f + 1.3f * billow * bulk) * Math.Min((1 - age) * 5, 1) * o.Strength;
    }

    /// <summary>0 to 1, always the same for the same three numbers.</summary>
    static float Chance(uint seed, int puff, uint what)
    {
        uint h = seed ^ (uint)puff * 0x9E3779B1 ^ what * 0x85EBCA77;
        h = (h ^ h >> 15) * 0x2C1B3C6D;
        h = (h ^ h >> 12) * 0x297A2D39;
        return ((h ^ h >> 15) & 0xFFFFFF) / (float)0x1000000;
    }
}
