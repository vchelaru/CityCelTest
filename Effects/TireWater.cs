using System.Numerics;
using CarPhysics;

namespace Effects;

/// <summary>
/// A corner of a track, of a piece of a sheet of water, or of a drop. At: the point, and how much it covers, 0 to 1. Look, for a track: -1 or 1 across, 0, 0, 0. For a sheet: 0 to 1 along it, 0 at its foot to 1
/// at its rim, 1 to 2 for how far the scallops of its end have moved, and the share of its height that the bright rim takes. For a drop: -1 or 1 to the right and up from At, the middle, -1, and its radius in meters.
/// </summary>
public struct WaterVertex
{
    public Vector4 At, Look;
}

/// <summary>
/// What the tires of the driven car do to the water on the road: each leaves a track that fades, and throws up a sheet at its outer edge. That is one shape that stays with the wheel: it rises, goes outward
/// and back in an arch, curls over at its rim and breaks up into drops at its wide end. Only its rim moves, in waves that run outward, and a few drops come loose there. Only on a road under the open sky, and only while it
/// rains. Steps with the car, so a recorded drive has the same. No graphics.
/// </summary>
public sealed class TireWater
{
    const float Rolls = 5.5f, Full = 28, Fastest = 70;       // m/s from which a rolling tire throws up water, and at which it throws as much as is usual, 20 and 100 km/h, and from which on it is no more
    const float SlideFull = 5;                      // m/s of a tire that slides to its outer side, at which that adds the most
    const float Eases = .12f;                       // seconds in which a sheet takes a new size
    const float Least = .015f;                      // a smaller one is none
    const int Along = 24, Up = 5, Loose = 9;        // pieces of a sheet along it and up, and its drops
    const float Runs = 7;                           // radians a second of the waves along the rim
    const float Roof = 1;                           // m: what is higher than this over the tire keeps the rain off the road

    struct Sheet
    {
        public Vector3 At, Velocity;                // where the outer edge of the tire meets the road
        public Vector2 Back, Out, Wind, Slope;
        public float Strong, Phase;
    }

    /// <summary>At full strength where a tire rolled over water. How much of that shows is up to Write.</summary>
    public readonly Marks Tracks = new(2048, 4, .5f);
    readonly Sheet[] _sheets = new Sheet[4];

    /// <summary>How hard it rains now, 0 to 1. Set before a step.</summary>
    public float Rain;
    /// <summary>How wet the roads are under the open sky, 0 to 1. The road doesn't look wet, so it is only while it rains. A light rain counts for more than its share.</summary>
    public float Wet => MathF.Sqrt(Rain);

    /// <summary>The most corners that Write makes.</summary>
    public int Most => (Tracks.Capacity + 4 * (Along * Up + Loose)) * 4;
    /// <summary>How large the sheet of a wheel is now: 0 none, 1 as at 100 km/h in a downpour.</summary>
    public float Strong(int wheel) => _sheets[wheel].Strong;

    /// <summary>What the tires left is gone.</summary>
    public void Clear()
    {
        Tracks.Clear();
        Array.Clear(_sheets);
    }

    public void MoveOrigin(Vector2 by)
    {
        Tracks.MoveOrigin(by);
        foreach (ref var s in _sheets.AsSpan()) s.At -= new Vector3(by, 0);
    }

    /// <summary>How large a sheet a tire throws up to one side in a downpour: 1 at 100 km/h, up to 1.8. speed: of the car, m/s. outer: 1 for a wheel on the left of the car, -1 on the right.</summary>
    public static float Throws(in WheelContact w, float speed, float outer)
    {
        if (!w.Touches || w.Surface != Surface.Road) return 0;
        // it pushes the water to where it slides, and leaves less to the other side
        float slides = w.Sideways * outer, rolls = Share(speed, Rolls, Full) + .35f * Share(speed, Full, Fastest);
        return Math.Min(rolls * (1 + .35f * Math.Clamp(slides / 2, -1, 1)) + .6f * Share(slides, .5f, SlideFull), 1.8f);
    }

    static float Share(float x, float from, float full) => Math.Clamp((x - from) / (full - from), 0, 1);

    /// <summary>One step of the car, with its tires.</summary>
    public void Step(Car car, EffectSettings settings, float time)
    {
        const float dt = (float)Car.Step;
        if (Wet <= 0 && Tracks.Laid > 0) Tracks.Clear();
        if (Wet <= 0 && !Array.Exists(_sheets, s => s.Strong > 0)) return;
        var wheels = car.Contacts;
        var (sin, cos) = MathF.SinCos(car.Latest.Heading);
        for (int i = 0; i < wheels.Length; i++)
        {
            ref readonly var w = ref wheels[i];
            bool open = w.Touches && w.Surface == Surface.Road && car.World.GroundAt(car.Latest.Origin + w.Position, float.MaxValue).Height < w.Height + Roof;
            if (settings.StreakStrength > 0 && Wet > 0) Tracks.Add(i, w, car.Values.TireWidth, open ? 1 : 0, time);
            ref var s = ref _sheets[i];
            float speed = car.Latest.Speed, outer = (i & 1) == 0 ? 1 : -1;
            float strong = open ? Throws(w, MathF.Abs(speed), outer) * Wet * settings.SprayAmount : 0;
            s.Strong += (strong - s.Strong) * (1 - MathF.Exp(-dt / Eases));
            if (s.Strong < Least && strong < Least) { s = default; continue; }
            var left = new Vector2(-sin, cos);
            var at = new Vector3(w.Position + left * (outer * car.Values.TireWidth / 2), w.Height);
            s.Velocity = s.At == default ? default : (at - s.At) / dt;
            (s.At, s.Out, s.Wind, s.Slope) = (at, left * outer, car.Wind, w.Slope);
            s.Back = new Vector2(cos, sin) * -Math.Clamp(speed / 4, -1, 1);
            s.Phase += Runs * dt;
        }
    }

    /// <summary>What all points of a sheet have in common that lie this far along it, 0 at the tire to 1 at its end: its foot and its rim, level from the tire, and how high it is.</summary>
    static (Vector2 Foot, Vector2 Rim, float High) Rib(in Sheet s, float along)
    {
        float far = (.35f + .95f * s.Strong) * along, wide = .16f + .62f * s.Strong, wave = 1 + .10f * MathF.Sin(along * 9 - s.Phase) + .05f * MathF.Sin(along * 17 - s.Phase * 1.6f);
        // the rim goes out in an arch, and the foot stays closer to the wheel. It rises late, so that it is behind the hubcap before it is as high, and ends in the air
        float rim = wide * MathF.Sin(along * MathF.PI / 2);
        return (s.Back * (far * .85f) + s.Out * (rim * .3f), s.Back * far + s.Out * rim, (.05f + .40f * s.Strong) * MathF.Sin(MathF.PI * MathF.Pow(along * .87f, 1.15f)) * wave);
    }

    /// <summary>A point on it. up: 0 at the foot to 1 at the rim: up first and then outward, and at last a little down again.</summary>
    static Vector3 Point(in Sheet s, in (Vector2 Foot, Vector2 Rim, float High) rib, float up)
    {
        float z = rib.High * MathF.Sin(up * 2) / .97f;
        var flat = Vector2.Lerp(rib.Foot, rib.Rim, up * up) + s.Wind * (.02f * z);
        return s.At + new Vector3(flat, z + Vector2.Dot(flat, s.Slope));
    }

    /// <summary>How long a track shows now: rain fills it sooner.</summary>
    public float Lasts(EffectSettings settings) => settings.StreakLasts * (1 - Rain / 3);

    /// <summary>All that shows at a time, four corners for each piece of a track or a sheet and each drop, the tracks first. Returns how many corners.</summary>
    /// <param name="late">Seconds that the picture of the car is behind the last step.</param>
    /// <param name="tracks">How many of them belong to tracks.</param>
    public int Write(Span<WaterVertex> to, EffectSettings settings, float time, out int tracks, float late = 0)
    {
        int n = 0;
        float lasts = Lasts(settings);
        if (settings.StreakStrength > 0 && lasts > 0 && Wet > 0)
            for (int i = Math.Max(Tracks.Laid - Tracks.Capacity, 0); i < Tracks.Laid; i++)
            {
                var piece = Tracks.Vertices.AsSpan(i % Tracks.Capacity * 4, 4);
                if (time - piece[2].Info.Y >= lasts) continue;
                for (int k = 0; k < 4; k++)
                {
                    float age = Math.Clamp((time - piece[k].Info.Y) / lasts, 0, 1);
                    to[n++] = new() { At = new(piece[k].Position, piece[k].Info.X * settings.StreakStrength * Wet * (1 - age)), Look = new(k % 2 == 0 ? 1 : -1, 0, 0, 0) };
                }
            }
        tracks = n;
        if (settings.SprayAmount <= 0) return n;
        foreach (var now in _sheets)
        {
            if (now.Strong < Least) continue;
            var s = now with { At = now.At - now.Velocity * late };
            float covers = Math.Min(s.Strong * 8, 1) * .75f;
            float ends = s.Phase * .12f % 1;
            Span<WaterVertex> last = stackalloc WaterVertex[Up + 1], next = stackalloc WaterVertex[Up + 1];
            for (int i = 0; i <= Along; i++)
            {
                float along = i / (float)Along, bright = .30f + .07f * MathF.Sin(along * 11 - s.Phase * 1.2f);
                var rib = Rib(s, along);
                for (int j = 0; j <= Up; j++) next[j] = new() { At = new(Point(s, rib, j / (float)Up), covers), Look = new(along, j / (float)Up, 1 + ends, bright) };
                for (int j = 0; i > 0 && j < Up; j++) (to[n++], to[n++], to[n++], to[n++]) = (last[j], last[j + 1], next[j], next[j + 1]);
                next.CopyTo(last);
            }
            for (int i = 0; i < Loose; i++)
            {
                // each comes loose at the rim, every other one where the sheet ends, flies on outward in an arc and gets small, and then another one does
                float turn = s.Phase * .2f + i * .618f, age = turn % 1, where = (MathF.Floor(turn) * .618f + i * .37f) % 1;
                bool end = i % 2 == 1;
                float along = end ? .88f : .25f + .45f * where, up = end ? .25f + .65f * where : .85f;
                var at = Point(s, Rib(s, along), up) + new Vector3(s.Out * (.30f * age) + s.Back * (.35f * age), .30f * age - .55f * age * age) * MathF.Sqrt(s.Strong);
                float radius = .042f * MathF.Sqrt(s.Strong) * MathF.Sin(MathF.PI * MathF.Sqrt(age)) * (.7f + .3f * (i / 2 % 2));
                for (int k = 0; k < 4; k++) to[n++] = new() { At = new(at, covers), Look = new(k % 2 * 2 - 1, k / 2 * 2 - 1, -1, radius) };
            }
        }
        return n;
    }
}
