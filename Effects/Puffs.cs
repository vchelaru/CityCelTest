using System.Numerics;

namespace Effects;

public enum PuffKind { Smoke, Exhaust, Steam, LowSteam }

/// <summary>What to draw: Place is the middle and the radius. Info: opacity 0 to 1, kind, and a number that makes each look a little different.</summary>
public struct PuffCopy
{
    public Vector4 Place;
    public Vector4 Info;
}

/// <summary>Puffs that hang in the air where they were made, slow down, grow and fade. A ring: a new one takes the place of the oldest.</summary>
public sealed class Puffs(int capacity)
{
    struct Puff
    {
        public Vector3 At, Velocity;
        public PuffKind Kind;
        public float Born, Life, From, To, Opacity;
    }

    const float Drag = 3;                       // 1/s
    readonly Puff[] _all = new Puff[capacity];
    int _made;

    public int Capacity => _all.Length;

    public void Clear()
    {
        Array.Clear(_all);
        _made = 0;
    }

    /// <summary>As Marks.MoveOrigin.</summary>
    public void MoveOrigin(Vector2 by)
    {
        foreach (ref var p in _all.AsSpan()) p.At -= new Vector3(by, 0);
    }

    /// <summary>from, to: radius in meters at the start and the end of its life. No two puffs in a row come out the same.</summary>
    public void Add(Vector3 at, Vector3 velocity, PuffKind kind, float life, float from, float to, float opacity, float time)
    {
        float a = Vary(.618f), b = Vary(.755f), c = Vary(.570f);
        _all[_made++ % _all.Length] = new()
        {
            At = at, Velocity = velocity * (1 + .4f * c) + new Vector3(a, b, 0) * .35f, Kind = kind, Born = time, Life = life * (1 + .25f * b), From = from, To = to * (1 + .35f * a), Opacity = opacity,
        };
        float Vary(float pace) => _made * pace % 1 * 2 - 1;
    }

    /// <summary>Writes every puff that shows at a time, oldest first, and returns how many.</summary>
    public int Write(Span<PuffCopy> copies, float time)
    {
        int n = 0;
        for (int i = Math.Max(_made - _all.Length, 0); i < _made; i++)
        {
            ref readonly var p = ref _all[i % _all.Length];
            float t = time - p.Born, age = t / p.Life;
            if (age is < 0 or >= 1) continue;
            float radius = p.From + (p.To - p.From) * (1 - (1 - age) * (1 - age));
            var at = p.At + p.Velocity * ((1 - MathF.Exp(-Drag * t)) / Drag);
            at.Z += radius - p.From;                    // grows up from the ground, never into it
            copies[n++] = new() { Place = new(at, radius), Info = new(p.Opacity * Math.Min(age * 8, 1) * (1 - age), (float)p.Kind, i % 97, 0) };
        }
        return n;
    }
}
