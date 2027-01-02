using Traffic;
using Flat = System.Numerics.Vector2;

namespace CityCelTest;

/// <summary>
/// MOCK, for the three looks of TurnMock.cs. The next turn on the line to where the player is led: where it is, how far along the line, and by how much the way turns there.
/// A turn is where the line changes its direction by 30 degrees or more within 24 m; a road that bends more slowly than that needs no arrow. No graphics.
/// </summary>
sealed class TurnAhead
{
    /// <summary>At: its corner. Meters: along the line from the car. Angle: radians, left is positive. Out: the direction after it.</summary>
    public readonly record struct Turn(Flat At, float Meters, float Angle, Flat Out);

    const float Arm = 12, Least = MathF.PI / 6, Look = 500, Fine = 2;
    /// <summary>Seconds before the corner from which it shows, and the meters that it shows from at least and at most.</summary>
    public const float Seconds = 8, AtLeast = 80, AtMost = 250;

    readonly List<Flat> _path = new(512);
    readonly List<float> _far = new(512);
    Turn? _held;
    bool _shown;
    float _from;

    /// <summary>The turn to show now. Null on a straight way, far before a turn and after it.</summary>
    public Turn? Shown => _shown ? _held : null;
    /// <summary>The next turn, also while it is too far to show.</summary>
    public Turn? Next => _held;
    /// <summary>0 where the turn began to show, 1 at its corner.</summary>
    public float Near { get; private set; }
    /// <summary>Places on the line through the corner, with the direction of the line at each: for paint on the road. They stay as long as the turn does.</summary>
    public readonly List<(Flat At, Flat Way)> Marks = new();

    public void Follow(Route? route, Flat car, float speed)
    {
        _path.Clear();
        _far.Clear();
        if (route is { Leads: true })
        {
            Add(car);
            if (Flat.Distance(route.Start, car) > .5f) Add(route.Start);
            for (int i = route.First; i < route.Points.Count && _far[^1] < Look; i++) if (Flat.DistanceSquared(route.Points[i], _path[^1]) > .01f) Add(route.Points[i]);
        }
        if (_path.Count < 2) { (_held, _shown, Near) = (null, false, 0); return; }
        if (_held is { } turn)
        {
            var (along, off) = Closest(turn.At);
            float past = Flat.Dot(car - turn.At, turn.Out);
            if (off > 6) _held = Flat.Distance(car, turn.At) < 14 && past < 6 ? turn with { Meters = 0 } : null;      // the line begins behind it, or leads elsewhere now
            else _held = along < 1 && past > 6 ? null : turn with { Meters = along };
        }
        if (_held == null)
        {
            _shown = false;
            Marks.Clear();
            _held = Find();
        }
        if (_held is not { } now) { Near = 0; return; }
        if (!_shown && now.Meters <= Math.Clamp(speed * Seconds, AtLeast, AtMost)) (_shown, _from) = (true, MathF.Max(now.Meters, 30));
        Near = _shown ? 1 - Math.Clamp((now.Meters - 8) / (_from - 8), 0, 1) : 0;
    }

    void Add(Flat p)
    {
        _far.Add(_path.Count == 0 ? 0 : _far[^1] + Flat.Distance(_path[^1], p));
        _path.Add(p);
    }

    Flat At(float along)
    {
        along = Math.Clamp(along, 0, _far[^1]);
        int i = _far.BinarySearch(along);
        if (i < 0) i = ~i;
        i = Math.Clamp(i, 1, _path.Count - 1);
        float part = _far[i] - _far[i - 1];
        return Flat.Lerp(_path[i - 1], _path[i], part > 0 ? (along - _far[i - 1]) / part : 0);
    }

    Flat Way(float along) => Flat.Normalize(At(MathF.Min(along + 1.5f, _far[^1])) - At(MathF.Max(MathF.Min(along + 1.5f, _far[^1]) - 3, 0)));

    static float Between(Flat a, Flat b) => MathF.Atan2(a.X * b.Y - a.Y * b.X, Flat.Dot(a, b));

    /// <summary>How far the way turns around a place on it, from one arm before it to one after.</summary>
    float Bend(float along) => Between(At(along) - At(along - Arm), At(along + Arm) - At(along));

    (float Along, float Off) Closest(Flat place)
    {
        (float along, float off) = (0, float.MaxValue);
        for (int i = 1; i < _path.Count; i++)
        {
            Flat a = _path[i - 1], d = _path[i] - a;
            float t = d.LengthSquared() > 0 ? Math.Clamp(Flat.Dot(place - a, d) / d.LengthSquared(), 0, 1) : 0, away = Flat.Distance(place, a + d * t);
            if (away < off) (along, off) = (_far[i - 1] + t * d.Length(), away);
        }
        return (along, off);
    }

    Turn? Find()
    {
        float end = _far[^1] - Arm - 2;                       // further on the line isn't known yet, or it ends
        for (float s = 6; s < end; s += Fine)
        {
            float bend = Bend(s);
            if (MathF.Abs(bend) < Least) continue;
            float best = s;
            for (float t = s + Fine; t < MathF.Min(end, s + 2 * Arm); t += Fine)
                if (Bend(t) is var b && b * bend > 0 && MathF.Abs(b) > MathF.Abs(bend)) (best, bend) = (t, b);
            // a corner that is rounded over more than one arm turns further than the arms see
            float whole = Between(Way(MathF.Max(best - Arm, 0)), Way(best + Arm));
            if (whole * bend > 0 && MathF.Abs(whole) > MathF.Abs(bend)) bend = whole;
            Marks.Clear();
            for (float m = -20; m <= 15; m += 5) if (best + m > 0 && best + m < _far[^1]) Marks.Add((At(best + m), Way(best + m)));
            return new(At(best), best, bend, Way(best + Arm));
        }
        return null;
    }
}
