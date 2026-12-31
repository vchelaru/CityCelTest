using System.Numerics;
using CarPhysics;

namespace Effects;

/// <summary>Info: strength 0 to 1, when it was laid, and the number of its piece.</summary>
public struct MarkVertex
{
    public Vector3 Position, Info;
}

/// <summary>
/// Rubber on the ground: a thin strip behind every wheel, in pieces of four corners. The buffer is a ring, so the newest piece takes the
/// place of the oldest.
/// </summary>
/// <param name="length">Length of a piece in meters.</param>
public sealed class Marks(int capacity, int wheels = 4, float length = .25f)
{
    const float Tip = .25f;                     // meters
    const float Fading = 1.4f;                  // how much strength a line may lose in a meter: a hit of one step still leaves a smooth streak

    struct Strip
    {
        public bool Open, Grounded;
        public Vector2 At, A, B;                // where the piece began: middle and edges
        public Vector2 Last, Way;               // the wheel in the step before, and where the line was going
        public float LastHeight, HalfWidth;
        public Vector2 Slope;                   // of the ground under the wheel in the step before
        public float Height, Strength, Time;    // where the piece began
        public float Shown;                     // strength where the wheel is
        public int Slot;
    }

    public readonly int Capacity = capacity;
    public readonly MarkVertex[] Vertices = new MarkVertex[capacity * 4];
    /// <summary>How many pieces were ever laid.</summary>
    public int Laid { get; private set; }
    readonly Strip[] _strips = new Strip[wheels];
    int _first = int.MaxValue, _last = -1;      // numbers of the pieces that changed since the last Changed

    public void Clear()
    {
        Array.Clear(_strips);
        Laid = 0;
        (_first, _last) = (int.MaxValue, -1);
    }

    /// <summary>Everything counts from another point from now on, this far from the one before.</summary>
    public void MoveOrigin(Vector2 by)
    {
        for (int i = 0; i < Vertices.Length; i++) Vertices[i].Position -= new Vector3(by, 0);
        foreach (ref var s in _strips.AsSpan()) (s.At, s.A, s.B, s.Last) = (s.At - by, s.A - by, s.B - by, s.Last - by);
        if (Laid > 0) (_first, _last) = (0, Laid - 1);
    }

    /// <summary>The numbers of the first and last piece that changed since the last call. A piece lies at its number % Capacity.</summary>
    public (int First, int Last)? Changed()
    {
        var changed = _last < 0 ? ((int, int)?)null : (Math.Max(_first, Laid - Capacity), _last);
        (_first, _last) = (int.MaxValue, -1);
        return changed;
    }

    /// <summary>One step of a wheel.</summary>
    public void Add(int wheel, in WheelContact w, float width, float strength, float time)
    {
        ref var s = ref _strips[wheel];
        s.HalfWidth = width / 2;
        var step = w.Position - s.Last;
        if (s.Open && (!w.Touches || step.LengthSquared() > 1))
        {
            // in the air the line ends, in a tip: a blunt end would show where the rear wheels roll over the marks of the front ones
            Begin(ref s, s.Last, s.LastHeight, s.Shown, time, s.Way);
            Write(s, s.Last + s.Way * Tip, s.LastHeight + Vector2.Dot(s.Slope, s.Way) * Tip, 0, time);
            s.Open = false;
        }
        else if (s.Open && MathF.Abs(w.Height - s.LastHeight - Vector2.Dot(w.Slope, step)) > .03f + .3f * step.Length())
        {
            // at a step in the ground it goes on at the new height
            var edge = (s.Last + w.Position) / 2;
            Write(s, edge, s.LastHeight, s.Shown, time);
            Begin(ref s, edge, w.Height, s.Shown, time, s.Way);
        }
        bool follows = s.Grounded && step.LengthSquared() < 1;
        (s.Last, s.LastHeight, s.Slope) = (w.Position, w.Height, w.Slope);
        s.Grounded = w.Touches;
        if (!w.Touches) return;
        strength = Math.Max(strength, follows ? s.Shown - Fading * step.Length() : 0);
        s.Shown = Math.Max(strength, 0);
        if (!s.Open)
        {
            if (strength <= 0) return;
            var along = step.LengthSquared() is > 1e-6f and < 1 ? Vector2.Normalize(step) : w.Rolls;
            Begin(ref s, w.Position - along * Tip, w.Height - Vector2.Dot(w.Slope, along) * Tip, 0, time, along);
            s.Open = true;
        }
        var way = w.Position - s.At;
        float far = way.Length();
        way = far > .02f ? way / far : w.Rolls;
        s.Way = way;
        Write(s, w.Position, w.Height, s.Shown, time);
        if (strength <= 0) s.Open = false;
        else if (far >= length || MathF.Abs(s.Shown - s.Strength) > .1f) Begin(ref s, w.Position, w.Height, s.Shown, time, way);
    }

    /// <summary>The piece from where it began to a point.</summary>
    void Write(in Strip s, Vector2 to, float height, float strength, float time)
    {
        var side = new Vector2(-s.Way.Y, s.Way.X) * s.HalfWidth;
        int o = s.Slot % Capacity * 4;
        float across = Vector2.Dot(s.Slope, side);         // on a bank one edge is higher
        Vertices[o] = Corner(s.A, s.Height + across, s.Strength, s.Time, s.Slot);
        Vertices[o + 1] = Corner(s.B, s.Height - across, s.Strength, s.Time, s.Slot);
        Vertices[o + 2] = Corner(to + side, height + across, strength, time, s.Slot);
        Vertices[o + 3] = Corner(to - side, height - across, strength, time, s.Slot);
        (_first, _last) = (Math.Min(_first, s.Slot), Math.Max(_last, s.Slot));
    }

    void Begin(ref Strip s, Vector2 at, float height, float strength, float time, Vector2 way)
    {
        var side = new Vector2(-way.Y, way.X) * s.HalfWidth;
        (s.At, s.A, s.B, s.Height, s.Strength, s.Time, s.Slot) = (at, at + side, at - side, height, strength, time, Laid++);
    }

    static MarkVertex Corner(Vector2 p, float height, float strength, float time, int slot) => new() { Position = new(p, height), Info = new(strength, time, slot) };
}
