using System.Numerics;

namespace Effects;

/// <summary>Wisp: steam from a hood, so small that a full outline would make a bubble of every puff. Flame and Soot: of a wreck that burns. The wind takes only the soot: flames stay in front of the windshield.</summary>
public enum PuffKind { Smoke, Exhaust, Steam, LowSteam, Wisp, Flame, Soot }

/// <summary>What to draw: Place is the middle and the radius. Info: kind, and a number to tell them apart. Light, Shade: its own colors as RGBA, 0 for those of its kind.</summary>
public struct PuffCopy
{
    public Vector4 Place;
    public Vector2 Info;
    public uint Light, Shade;
}

/// <summary>Puffs that slow down where they were made, drift with the wind, swell and shrink to nothing. A ring: a new one takes the place of the oldest.</summary>
/// <param name="others">Room for those of other cars. They have a ring of their own, so that they never take the place of the driven car's.</param>
/// <param name="fires">And for fires, which go on for long and would take the places of all others.</param>
public sealed class Puffs(int capacity, int others = 0, int fires = 0)
{
    struct Puff
    {
        public Vector3 At, Velocity;
        public PuffKind Kind;
        public float Born, Life, Radius;
        public Vector2 Wind;
        public uint Light, Shade;
    }

    const float Drag = 3;                       // 1/s
    readonly Puff[] _all = new Puff[capacity];
    int _made;

    public readonly Puffs? Others = others > 0 ? new(others) : null;
    public readonly Puffs? Fires = fires > 0 ? new(fires) : null;
    public int Capacity => _all.Length + (Others?.Capacity ?? 0) + (Fires?.Capacity ?? 0);
    /// <summary>How many there have been so far.</summary>
    public int Made => _made;

    /// <summary>What blows on the puffs from now on, in m/s: Car.Wind. One keeps the wind that it was made in, since it lives for a second or so.</summary>
    public Vector2 Wind { get => _wind; set { _wind = value; if (Others != null) Others.Wind = value; if (Fires != null) Fires.Wind = value; } }
    Vector2 _wind;

    public void Clear()
    {
        Array.Clear(_all);
        _made = 0;
        Others?.Clear();
        Fires?.Clear();
    }

    /// <summary>As Marks.MoveOrigin.</summary>
    public void MoveOrigin(Vector2 by)
    {
        foreach (ref var p in _all.AsSpan()) p.At -= new Vector3(by, 0);
        Others?.MoveOrigin(by);
        Fires?.MoveOrigin(by);
    }

    /// <summary>radius: in meters, when it is biggest. No two puffs in a row come out the same.</summary>
    public void Add(Vector3 at, Vector3 velocity, PuffKind kind, float life, float radius, float time, uint light = 0, uint shade = 0)
    {
        float a = Vary(.618f), b = Vary(.755f), c = Vary(.570f);
        _all[_made++ % _all.Length] = new()
        {
            At = kind == PuffKind.Smoke ? at + new Vector3(b, c, 0) * radius : at, Velocity = velocity * (1 + (kind == PuffKind.Wisp ? .06f : .4f) * c) + new Vector3(a, b, 0) * .35f, Kind = kind, Born = time, Life = life * (1 + .25f * b), Radius = radius * (1 + .35f * a), Wind = kind == PuffKind.Flame ? default : _wind, Light = light, Shade = shade,
        };
        float Vary(float pace) => _made * pace % 1 * 2 - 1;
    }

    /// <summary>In m/s: how fast the heat of a fire takes a puff up.</summary>
    static float Climb(PuffKind kind) => kind switch { PuffKind.Flame => 1f, PuffKind.Soot => 1.7f, _ => 0 };

    /// <summary>Writes every puff that shows at a time, oldest first, and returns how many. Those right in front of the eye are smaller.</summary>
    /// <param name="smoke">Only tire smoke, or all but that.</param>
    public int Write(Span<PuffCopy> copies, float time, Vector3 eye, bool? smoke = null)
    {
        int n = 0;
        for (int i = Math.Max(_made - _all.Length, 0); i < _made; i++)
        {
            ref readonly var p = ref _all[i % _all.Length];
            if (smoke is { } only && only != (p.Kind == PuffKind.Smoke)) continue;
            float t = time - p.Born, age = t / p.Life;
            if (age is < 0 or >= 1) continue;
            // the air stops it, and takes it along where it blows
            float own = (1 - MathF.Exp(-Drag * t)) / Drag;
            var at = p.At + p.Velocity * own + new Vector3(p.Wind * (t - own), Climb(p.Kind) * t);
            float radius = p.Radius * Steam.Bulk(age);
            if (p.Kind == PuffKind.Smoke) at.Z += radius * .7f;             // it sits on the ground
            radius *= Steam.NearEye(at, eye, p.Radius);
            if (radius < .005f) continue;
            copies[n++] = new() { Place = new(at, radius), Info = new((float)p.Kind, i % 97), Light = p.Light, Shade = p.Shade };
        }
        n += Others?.Write(copies[n..], time, eye, smoke) ?? 0;
        return n + (Fires?.Write(copies[n..], time, eye, smoke) ?? 0);
    }
}
