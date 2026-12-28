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
    const float SolidRate = 2.4f, WideSolidRate = .9f, Billow = 3.4f;       // solid puffs: how many more there are, and seconds from one thick part of a stack to the next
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
    /// there are, 1 is normal. solid: puffs that swell, merge into a stack and shrink to nothing, instead of ones that spread and fade.
    /// </summary>
    public static int Write(ReadOnlySpan<SteamOutlet> outlets, Span<PuffCopy> copies, float time, float amount, Vector3 eye, Func<Vector3, float, bool> sees, bool solid = false)
    {
        int n = 0;
        if (amount <= 0) return 0;
        foreach (ref readonly var o in outlets)
        {
            var (center, reach) = Around(o);
            float near = Math.Clamp((Farthest - Vector3.Distance(center, eye)) / (Farthest - FadeFrom), 0, 1);
            if (near <= 0 || !sees(center, reach)) continue;
            bool wide = o.Area.X > 0;
            float life = wide ? WideLife : Life, pace = amount * (wide ? WideRate * o.Area.X * o.Area.Y : Rate) * (solid ? wide ? WideSolidRate : SolidRate : 1), beat = time * pace + Chance(o.Seed, 0, 0) * 64;
            var (sin, cos) = MathF.SinCos(o.Turn);
            for (int k = (int)MathF.Floor(beat - life * pace) - 1; k <= beat; k++)
            {
                float age = (beat - k - .8f * Chance(o.Seed, k, 1)) / pace / life;
                if (age is < 0 or >= 1) continue;
                if (n == copies.Length) return n;
                float a = Chance(o.Seed, k, 2), b = Chance(o.Seed, k, 3), c = Chance(o.Seed, k, 4), s = o.Strength * (.8f + .4f * c);
                Vector3 at = o.At;
                float radius, shows;
                if (solid)
                {
                    float full = SolidPuff(o, k, age, k / pace, wide, a, b, out var offset);
                    at += offset;
                    // solid can't fade, so far away and right in front of the eye it is smaller instead
                    radius = full * (.5f + .9f * c) * near * Math.Clamp((Vector3.Distance(at, eye) - 1.5f) / (full + 2), 0, 1);
                    if (radius < .01f) continue;
                    copies[n++] = new() { Place = new(at, radius), Info = new(1, (float)(wide ? PuffKind.LowSteam : PuffKind.Steam), c * 97, o.At.Z) };
                    continue;
                }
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

    /// <summary>Where a solid puff is, from its outlet, and returns its radius before its own variation. born: seconds.</summary>
    static float SolidPuff(in SteamOutlet o, int k, float age, float born, bool wide, float a, float b, out Vector3 offset)
    {
        float grown = Math.Min(age / .34f, 1), gone = Math.Max(age - .34f, 0) / .66f;
        float bulk = grown * (2 - grown) * (1 - MathF.Pow(gone, 1.4f));
        if (wide)
        {
            // four in a row come up at the same spot and merge there
            int spot = (int)MathF.Floor(k / 4f);
            float x = (Chance(o.Seed, spot, 5) - .5f) * o.Area.X + (a - .5f) * 3, y = (Chance(o.Seed, spot, 6) - .5f) * Math.Max(o.Area.Y - 2, 0) + (b - .5f) * 2;
            var (sin, cos) = MathF.SinCos(o.Turn);
            offset = new(new Vector2(x * cos - y * sin, x * sin + y * cos) + Wind * (WideDrift * o.Strength * age), WideRise * o.Strength * age * (.7f + .3f * b));
            return .8f * o.Strength * bulk;
        }
        // thick and thin parts climb with the puffs they are made of
        float billow = .68f + .32f * MathF.Sin(born * MathF.Tau / Billow + o.Seed % 7);
        float loose = .5f + 2.2f * MathF.Sqrt(age);
        var flat = Wind * (Drift * MathF.Pow(age, 1.5f) + (b - .5f) * loose) + new Vector2(-Wind.Y, Wind.X) * ((a - .5f) * 2 * loose);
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
