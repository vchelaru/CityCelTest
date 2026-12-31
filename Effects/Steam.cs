using System.Numerics;

namespace Effects;

/// <summary>
/// A place where steam comes out. Strength 1 is a chimney. Area: how wide and how deep it is, along its own axes, when it rises from a
/// surface, and 0 for a pipe. Turn in radians. Seed: gives each outlet its own rhythm.
/// </summary>
public readonly record struct SteamOutlet(Vector3 At, float Strength, Vector2 Area, float Turn, uint Seed);

/// <summary>Steam of buildings: puffs that swell, merge into a stack, climb and shrink to nothing. They never fade. Nothing is remembered: where every puff is follows from the time, the wind and its outlet.</summary>
public static class Steam
{
    const float Life = 7, WideLife = 6;                     // seconds
    const float Rate = 6.24f, WideRate = .0144f;            // puffs per second, of a wide outlet per square meter
    const float Rise = 12, WideRise = 3.2f, Drift = 6, WideDrift = 3;       // meters in a life, at strength 1
    const float Billow = 3.4f;                              // seconds from one thick part of a stack to the next
    const float FadeFrom = 220, Farthest = 320;             // meters from the eye
    const float Usual = 3.6f;                               // m/s of wind at which it drifts that far

    /// <summary>Which way the wind blows, and how much farther than usual it takes the steam. That grows slower than the wind, or a storm would tear a stack into single puffs.</summary>
    static (Vector2 Way, float Far) Blown(Vector2 wind) => wind.Length() is > 0 and var speed ? (wind / speed, MathF.Sqrt(speed / Usual)) : (Vector2.UnitX, 0);

    /// <summary>A ball around all that an outlet can put in the air.</summary>
    public static (Vector3 Center, float Radius) Around(in SteamOutlet o, Vector2 wind)
    {
        var (way, far) = Blown(wind);
        bool wide = o.Area.X > 0;
        float rise = (wide ? WideRise : Rise) * o.Strength, drift = (wide ? WideDrift : Drift) * far * o.Strength;
        return (o.At + new Vector3(way * drift / 2, rise / 2), new Vector3(o.Area.X, o.Area.Y, 0).Length() / 2 + new Vector2(rise, drift).Length() / 2 + 4.4f * o.Strength);
    }

    /// <summary>
    /// Writes the puffs of every outlet that is close enough and that sees() lets through, from copies[0] on, and returns how many. amount: how many puffs
    /// there are, 1 is normal. wind: at the ground, in m/s.
    /// </summary>
    public static int Write(ReadOnlySpan<SteamOutlet> outlets, Span<PuffCopy> copies, float time, float amount, Vector2 wind, Vector3 eye, Func<Vector3, float, bool> sees)
    {
        int n = 0;
        if (amount <= 0) return 0;
        var blown = Blown(wind);
        foreach (ref readonly var o in outlets)
        {
            var (center, reach) = Around(o, wind);
            float near = Math.Clamp((Farthest - Vector3.Distance(center, eye)) / (Farthest - FadeFrom), 0, 1);
            if (near <= 0 || !sees(center, reach)) continue;
            bool wide = o.Area.X > 0;
            float life = wide ? WideLife : Life, pace = amount * (wide ? WideRate * o.Area.X * o.Area.Y : Rate), beat = time * pace + Chance(o.Seed, 0, 0) * 64;
            for (int k = (int)MathF.Floor(beat - life * pace) - 1; k <= beat; k++)
            {
                float age = (beat - k - .8f * Chance(o.Seed, k, 1)) / pace / life;
                if (age is < 0 or >= 1) continue;
                if (n == copies.Length) return n;
                float a = Chance(o.Seed, k, 2), b = Chance(o.Seed, k, 3), c = Chance(o.Seed, k, 4);
                float full = Puff(o, blown, k, age, k / pace, wide, a, b, out var offset);
                var at = o.At + offset;
                // solid can't fade, so far away and right in front of the eye it is smaller instead
                float radius = full * (.5f + .9f * c) * near * NearEye(at, eye, full);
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
    static float Puff(in SteamOutlet o, (Vector2 Way, float Far) blown, int k, float age, float born, bool wide, float a, float b, out Vector3 offset)
    {
        float bulk = Bulk(age);
        var (way, far) = blown;
        if (wide)
        {
            // four in a row come up at the same spot and merge there
            int spot = (int)MathF.Floor(k / 4f);
            float x = (Chance(o.Seed, spot, 5) - .5f) * o.Area.X + (a - .5f) * 3, y = (Chance(o.Seed, spot, 6) - .5f) * Math.Max(o.Area.Y - 2, 0) + (b - .5f) * 2;
            var (sin, cos) = MathF.SinCos(o.Turn);
            offset = new(new Vector2(x * cos - y * sin, x * sin + y * cos) + way * (WideDrift * far * o.Strength * age), WideRise * o.Strength * age * (.7f + .3f * b));
            return .8f * o.Strength * bulk;
        }
        // thick and thin parts climb with the puffs they are made of
        float billow = .68f + .32f * MathF.Sin(born * MathF.Tau / Billow + o.Seed % 7);
        float loose = .5f + 2.2f * MathF.Sqrt(age);
        var flat = way * (Drift * far * MathF.Pow(age, 1.5f) + (b - .5f) * loose) + new Vector2(-way.Y, way.X) * ((a - .5f) * 2 * loose);
        offset = new Vector3(flat * Math.Min(age * 6, 1), Rise * (.55f * age + .45f * age * (2 - age))) * o.Strength;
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
