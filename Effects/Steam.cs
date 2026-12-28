using System.Numerics;

namespace Effects;

/// <summary>
/// A place where steam comes out. Strength 1 is a chimney. Area: how wide and how deep it is, along its own axes, when it rises from a
/// surface, and 0 for a pipe. Turn in radians. Seed: gives each outlet its own rhythm.
/// </summary>
public readonly record struct SteamOutlet(Vector3 At, float Strength, Vector2 Area, float Turn, uint Seed);

/// <summary>Steam of buildings. Nothing is remembered: where every puff is follows from the time and its outlet.</summary>
public static class Steam
{
    const float Life = 7, WideLife = 6;                     // seconds
    const float Rate = 2.6f, WideRate = .016f;              // puffs per second, of a wide outlet per square meter
    const float Rise = 12, WideRise = 3.2f, Drift = 6, WideDrift = 3;       // meters in a life, at strength 1
    const float FadeFrom = 220, Farthest = 320;             // meters from the eye
    static readonly Vector2 Wind = Vector2.Normalize(new(1, .35f));

    /// <summary>A ball around all that an outlet can put in the air.</summary>
    public static (Vector3 Center, float Radius) Around(in SteamOutlet o)
    {
        bool wide = o.Area.X > 0;
        float rise = (wide ? WideRise : Rise) * o.Strength, drift = (wide ? WideDrift : Drift) * o.Strength;
        return (o.At + new Vector3(Wind * drift / 2, rise / 2), new Vector3(o.Area.X, o.Area.Y, 0).Length() / 2 + new Vector2(rise, drift).Length() / 2 + 4.4f * o.Strength);
    }

    /// <summary>
    /// Writes the puffs of every outlet that is close enough and that sees() lets through, from copies[0] on, and returns how many. amount: how many puffs
    /// there are, 1 is normal.
    /// </summary>
    public static int Write(ReadOnlySpan<SteamOutlet> outlets, Span<PuffCopy> copies, float time, float amount, Vector3 eye, Func<Vector3, float, bool> sees)
    {
        int n = 0;
        if (amount <= 0) return 0;
        foreach (ref readonly var o in outlets)
        {
            var (center, reach) = Around(o);
            float near = Math.Clamp((Farthest - Vector3.Distance(center, eye)) / (Farthest - FadeFrom), 0, 1);
            if (near <= 0 || !sees(center, reach)) continue;
            bool wide = o.Area.X > 0;
            float life = wide ? WideLife : Life, pace = amount * (wide ? WideRate * o.Area.X * o.Area.Y : Rate), beat = time * pace + Chance(o.Seed, 0, 0) * 64;
            var (sin, cos) = MathF.SinCos(o.Turn);
            for (int k = (int)MathF.Floor(beat - life * pace) - 1; k <= beat; k++)
            {
                float age = (beat - k - .8f * Chance(o.Seed, k, 1)) / pace / life;
                if (age is < 0 or >= 1) continue;
                if (n == copies.Length) return n;
                float a = Chance(o.Seed, k, 2), b = Chance(o.Seed, k, 3), c = Chance(o.Seed, k, 4), s = o.Strength * (.8f + .4f * c);
                Vector3 at = o.At;
                float radius, shows;
                if (wide)
                {
                    float x = (a - .5f) * o.Area.X, y = (b - .5f) * o.Area.Y;
                    at += new Vector3(new Vector2(x * cos - y * sin, x * sin + y * cos) + Wind * (WideDrift * o.Strength * age), WideRise * s * age);
                    radius = (1.7f + 2.1f * age) * s;
                    shows = Math.Min(age * 3, 1) * (1 - age);
                }
                else
                {
                    // fast at first, and then the wind takes it
                    float up = 1 - (1 - age) * (1 - age), side = (MathF.Sin(time * .6f - age * 4 + o.Seed % 7) * .7f + (a - .5f) * 1.2f) * age;
                    at += new Vector3((Wind * (Drift * MathF.Pow(age, 1.4f)) + new Vector2(-Wind.Y, Wind.X) * side) * o.Strength, Rise * o.Strength * (.35f * age + .65f * up) * (.9f + .1f * b));
                    radius = (.6f + 2.6f * MathF.Pow(age, .8f)) * s;
                    shows = Math.Min(age * 9, 1) * MathF.Pow(1 - age, 1.3f);
                }
                shows *= near * Math.Clamp((Vector3.Distance(at, eye) - radius * .7f) / (radius + 1), 0, 1);        // never fills the picture
                copies[n++] = new() { Place = new(at, radius), Info = new(shows, (float)(wide ? PuffKind.LowSteam : PuffKind.Steam), c * 97, o.At.Z) };
            }
        }
        return n;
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
