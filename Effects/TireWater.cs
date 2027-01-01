using System.Numerics;
using CarPhysics;

namespace Effects;

/// <summary>
/// A corner of a track, of a piece of a sheet of water, or of a drop. At: the point, and how much it covers, 0 to 1. Look, for a track: -1 or 1 across, 0, 0, 0. For a sheet: how much of its life the water there has left, 0 at its foot to 1
/// at its rim, 1 to 2 for where its end has fingers, and the share of its height that the bright rim takes. For a drop: -1 or 1 to the right and up from At, the middle, -1, and its radius in meters.
/// </summary>
public struct WaterVertex
{
    public Vector4 At, Look;
}

/// <summary>
/// What the tires of the driven car do to the water on the road: each leaves a track that fades, and throws water up at its outer edge. That water is in flight: what left the tire at one moment goes on
/// outward and up by itself, stays behind the car and falls, and a sheet is what was thrown within the last third of a second. A tire throws more and less many times a second. More goes farther and lasts
/// longer, so the sheet has lobes that fly along with the water, come apart at the end and leave drops. Only on a road under the open sky, and only while it rains. Steps with the car, so a recorded drive has
/// the same. No graphics.
/// </summary>
public sealed class TireWater
{
    const float Rolls = 5.5f, Full = 28, Fastest = 70;       // m/s from which a rolling tire throws up water, and at which it throws as much as is usual, 20 and 100 km/h, and from which on it is no more
    const float SlideFull = 5;                      // m/s of a tire that slides to its outer side, at which that adds the most
    const float Eases = .05f;                       // seconds in which a tire throws as much as it should now
    const float Least = .015f;                      // a smaller one is none
    const int Kept = 60, Up = 3;                    // throws that a tire remembers, one for each step, and pieces from the foot of the sheet to its rim
    const float Falls = 14;                         // m/s²: more than the real one, as air also stops small drops
    const float Uneven = 15;                        // how many times a second a tire throws more and less
    const float Roof = 1;                           // m: what is higher than this over the tire keeps the rain off the road

    /// <summary>What a tire throws at one moment, from the outer edge where it meets the road. Way: of the water at the rim. Foot: of that at the foot, level.</summary>
    struct Throw
    {
        public Vector3 At, Way;
        public Vector2 Foot, Wind, Slope;
        public float Strong, Much;                  // much: 0 to 1, by chance
        public int Step;
    }

    struct Tire
    {
        public Vector3 At, Velocity;
        public float Strong;
        public int Threw;                           // so many so far
        public Throw Now;
    }

    /// <summary>At full strength where a tire rolled over water. How much of that shows is up to Write.</summary>
    public readonly Marks Tracks = new(2048, 4, .5f);
    readonly Tire[] _tires = new Tire[4];
    readonly Throw[] _throws = new Throw[4 * Kept];
    int _step;

    /// <summary>How hard it rains now, 0 to 1. Set before a step.</summary>
    public float Rain;
    /// <summary>How wet the roads are under the open sky, 0 to 1. The road doesn't look wet, so it is only while it rains. A light rain counts for more than its share.</summary>
    public float Wet => MathF.Sqrt(Rain);

    /// <summary>The most corners that Write makes.</summary>
    public int Most => (Tracks.Capacity + 4 * Kept * (Up + 1)) * 4;
    /// <summary>How much a tire throws now: 0 none, 1 as at 100 km/h in a downpour.</summary>
    public float Strong(int wheel) => _tires[wheel].Strong;

    /// <summary>What the tires left is gone.</summary>
    public void Clear()
    {
        Tracks.Clear();
        Array.Clear(_tires);
        Array.Clear(_throws);
        _step = 0;
    }

    public void MoveOrigin(Vector2 by)
    {
        Tracks.MoveOrigin(by);
        foreach (ref var t in _tires.AsSpan()) (t.At, t.Now.At) = (t.At - new Vector3(by, 0), t.Now.At - new Vector3(by, 0));
        foreach (ref var t in _throws.AsSpan()) t.At -= new Vector3(by, 0);
    }

    /// <summary>How much water a tire throws up to one side in a downpour: 1 at 100 km/h, up to 1.8. speed: of the car, m/s. outer: 1 for a wheel on the left of the car, -1 on the right.</summary>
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
        _step++;
        if (Wet <= 0 && Tracks.Laid > 0) Tracks.Clear();
        if (Wet <= 0 && !Array.Exists(_tires, s => s.Strong > 0)) return;
        var wheels = car.Contacts;
        var (sin, cos) = MathF.SinCos(car.Latest.Heading);
        for (int i = 0; i < wheels.Length; i++)
        {
            ref readonly var w = ref wheels[i];
            bool open = w.Touches && w.Surface == Surface.Road && car.World.GroundAt(car.Latest.Origin + w.Position, float.MaxValue).Height < w.Height + Roof;
            if (settings.StreakStrength > 0 && Wet > 0) Tracks.Add(i, w, car.Values.TireWidth, open ? 1 : 0, time);
            ref var s = ref _tires[i];
            float speed = car.Latest.Speed, outer = (i & 1) == 0 ? 1 : -1;
            float strong = open ? Throws(w, MathF.Abs(speed), outer) * Wet * settings.SprayAmount : 0;
            s.Strong += (strong - s.Strong) * (1 - MathF.Exp(-dt / Eases));
            if (s.Strong < Least && strong < Least) { s = new() { Threw = s.Threw }; continue; }
            var left = new Vector2(-sin, cos);
            var at = new Vector3(w.Position + left * (outer * car.Values.TireWidth / 2), w.Height);
            bool first = s.At == default;
            (s.Velocity, s.At) = (first ? default : (at - s.At) / dt, at);
            float fast = new Vector2(s.Velocity.X, s.Velocity.Y).Length();
            if (first || fast < 1) continue;
            // it keeps most of the car's speed, and stays behind by the rest
            var along = new Vector2(s.Velocity.X, s.Velocity.Y) * (1 - Math.Min(.3f, 11 / fast));
            float much = Math.Clamp((.7f * Noise(i, _step * dt * Uneven) + .3f * Noise(i + 4, _step * dt * Uneven * 2.3f) - .5f) * 1.7f + .5f, 0, 1), far = .72f + .5f * much;
            s.Now = new()
            {
                At = at, Way = new(along + left * (outer * (.9f + 2.3f * s.Strong) * far), (.7f + 2 * s.Strong) * far), Foot = along + left * (outer * (.3f + .7f * s.Strong)),
                Wind = car.WindHere, Slope = w.Slope, Strong = s.Strong, Much = much, Step = _step,
            };
            _throws[i * Kept + s.Threw++ % Kept] = s.Now;
        }
    }

    /// <summary>0 to 1 by chance, smooth in x, another one for each row.</summary>
    static float Noise(int row, float x)
    {
        int i = (int)MathF.Floor(x);
        float f = x - i;
        return float.Lerp(Chance(row, i), Chance(row, i + 1), f * f * (3 - 2 * f));
    }

    static float Chance(int row, int i)
    {
        uint h = (uint)(i * 374761393 + row * 668265263);
        h = (h ^ h >> 13) * 1274126177;
        return ((h ^ h >> 16) & 0xffff) / 65535f;
    }

    /// <summary>Seconds that thrown water shows.</summary>
    static float Flies(float strong) => .2f + .12f * Math.Min(strong, 1);

    /// <summary>Where water of a throw is after so many seconds. up: 0 at the foot to 1 at the rim. It flies by itself until it is down on the road.</summary>
    static Vector3 Flight(in Throw t, float up, float age)
    {
        var flat = Vector2.Lerp(t.Foot, new(t.Way.X, t.Way.Y), up * up) * age + t.Wind * (.5f * age * age);
        float z = t.Way.Z * up * (2 - up) * age - Falls / 2 * age * age;
        return t.At + new Vector3(flat, MathF.Max(z, MathF.Min(age, .02f)) + Vector2.Dot(flat, t.Slope));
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
        Span<WaterVertex> last = stackalloc WaterVertex[Up + 1], next = stackalloc WaterVertex[Up + 1];
        for (int wheel = 0; wheel < 4; wheel++)
        {
            ref readonly var tire = ref _tires[wheel];
            int before = 0;                         // the step of the throw before, 0 for none
            // from the tire back to the oldest
            for (int i = -1; i < Math.Min(tire.Threw, Kept); i++)
            {
                var t = i < 0 ? tire.Now : _throws[wheel * Kept + (tire.Threw - 1 - i) % Kept];
                float age = (_step - t.Step) * (float)Car.Step - late, flies = Flies(t.Strong);
                if (i < 0)
                {
                    if (tire.Strong < Least || t.Step != _step) continue;
                    (t.At, age) = (t.At - tire.Velocity * late, 0);
                }
                else if (age < 0) continue;
                if (age > flies * 1.5f) break;
                float covers = Math.Min(t.Strong * 8, 1) * .7f;
                if (age <= flies * 1.1f)
                {
                    float left = .55f + .5f * t.Much - age / flies;
                    float fingers = Noise(wheel + 12, t.Step * (float)Car.Step * 7);
                    for (int j = 0; j <= Up; j++) next[j] = new() { At = new(Flight(t, j / (float)Up, age), covers), Look = new(left, j / (float)Up, 1 + fingers, .09f + .09f * t.Much) };
                    for (int j = 0; before - t.Step == 1 && j < Up; j++) (to[n++], to[n++], to[n++], to[n++]) = (last[j], last[j + 1], next[j], next[j + 1]);
                    next.CopyTo(last);
                    before = t.Step;
                }
                // some of it comes loose as a drop that outlives the sheet around it
                float chance = Chance(wheel + 8, t.Step), old = (age / flies - .3f) / 1.2f;
                if (i < 0 || chance > .2f || old <= 0) continue;
                var drop = Flight(t, .6f + chance * 2, age);
                if (drop.Z <= .021f + t.At.Z + Vector2.Dot(new Vector2(drop.X - t.At.X, drop.Y - t.At.Y), t.Slope)) continue;
                float radius = (.018f + .11f * chance) * MathF.Sqrt(t.Strong) * MathF.Sin(MathF.PI * MathF.Sqrt(old));
                for (int k = 0; k < 4; k++) to[n++] = new() { At = new(drop, covers), Look = new(k % 2 * 2 - 1, k / 2 * 2 - 1, -1, radius) };
            }
        }
        return n;
    }
}
