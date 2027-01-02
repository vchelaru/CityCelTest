using Traffic;
using Flat = System.Numerics.Vector2;

namespace CityCelTest;

/// <summary>
/// The next turn on the line to where the player is led: where it is, how far along the line, and by how much the way turns there. A turn is a crossing of the
/// line where the driver has to choose a road (Route.Turns) and the way turns by 30 degrees or more; a road that only bends has none, and neither has the goal.
/// It looks along the line once, a few points further with each frame, and otherwise only compares numbers. No graphics.
/// </summary>
/// <param name="seconds">Before the turn from which it shows, at the speed of the car.</param>
/// <param name="atLeast">Meters before the turn from which it shows at any speed.</param>
/// <param name="atMost">And the most.</param>
/// <param name="past">Meters after the end of the turn until it goes.</param>
public sealed class TurnAhead(float seconds, float atLeast, float atMost, float past)
{
    /// <summary>
    /// Begins, Ends: on the line. Meters: along the line from the car to where it begins, 0 from there on. Angle: radians, left is positive. Height: of the road
    /// there, or NaN. Out: the heading of the line after the turn, radians from the x axis as a car's heading.
    /// </summary>
    public readonly record struct Turn(Flat Begins, Flat Ends, float Meters, float Angle, float Height, float Out);

    const float Least = MathF.PI / 6, Close = 1.5f;             // a turn; m from the line within which a place is on it

    IReadOnlyList<Flat> _path = [];
    readonly List<float> _far = new(4096);                      // m along the line from its first point to each, as far as was looked
    int _laid = -1, _next, _seek;                               // the line that is known; the first turn that isn't behind; the stretch of the line that is looked at next
    bool _found, _shown;
    float _begins, _ends, _from;                                // m along the line
    Turn _held;

    /// <summary>The turn to show now. Null on a straight way, far before a turn and after it.</summary>
    public Turn? Shown => _shown ? _held : null;
    /// <summary>The next turn, also while it is too far to show. Null while none is known within the meters that one shows from.</summary>
    public Turn? Next => _found ? _held : null;
    /// <summary>0 where the turn began to show, 1 where it begins.</summary>
    public float Near { get; private set; }
    /// <summary>Counts up when Next is another turn than before.</summary>
    public int Changed { get; private set; }

    public void Follow(Route? route, float speed)
    {
        if (route is { Leads: true }) Follow(route.Points, route.First, route.Start, route.Turns, route.Laid, speed);
        else Follow([], 0, default, [], -1, speed);
    }

    /// <summary>Every frame. points, first, start: the line, as Route has it. laid: another number for another line.</summary>
    public void Follow(IReadOnlyList<Flat> points, int first, Flat start, IReadOnlyList<WayTurn> turns, int laid, float speed)
    {
        if (laid != _laid || !ReferenceEquals(points, _path))
        {
            (_laid, _path, _next, _seek, _found) = (laid, points, 0, 1, false);
            _far.Clear();
        }
        if (points.Count < 2 || first < 1 || first >= points.Count) { Lost(); return; }
        float car = Far(first) - Flat.Distance(start, points[first]);
        while (true)
        {
            if (_next >= turns.Count) { Lost(); return; }
            var turn = turns[_next];
            if (MathF.Abs(turn.Angle) < Least) { _next++; continue; }
            if (!_found)
            {
                if (Seek(turn.Begins, car) is not { } begins)
                {
                    if (_seek < points.Count) { Lost(); return; }       // further away than anything shows
                    (_next, _seek) = (_next + 1, Math.Max(first, 1));       // not on the line
                    continue;
                }
                if (Seek(turn.Ends, car) is not { } ends) { Lost(); return; }
                (_found, _begins, _ends) = (true, begins, MathF.Max(ends, begins));
                // the same turn on a new line stays as it is
                if (!(_shown && Flat.DistanceSquared(_held.Ends, turn.Ends) < 4)) { _shown = false; Changed++; }
                // the way after it: over the next meters of the line
                for (int last = _seek; last < _path.Count && Far(last) < _ends + 5; last++) { }
                Flat after = At(_ends + 4) - At(_ends + .5f);
                _held = new(turn.Begins, turn.Ends, 0, turn.Angle, turn.Height, after.LengthSquared() > .01f ? MathF.Atan2(after.Y, after.X) : float.NaN);
            }
            if (car <= _ends + past) break;
            (_next, _found, _shown) = (_next + 1, false, false);
        }
        float meters = MathF.Max(_begins - car, 0);
        _held = _held with { Meters = meters };
        if (!_shown && meters <= Math.Clamp(speed * seconds, atLeast, atMost)) (_shown, _from) = (true, MathF.Max(meters, 30));
        Near = _shown ? 1 - Math.Clamp(meters / _from, 0, 1) : 0;
    }

    void Lost()
    {
        if (_found || _shown) Changed++;
        (_found, _shown, Near) = (false, false, 0);
    }

    /// <summary>Meters along the line to one of its points.</summary>
    float Far(int point)
    {
        if (_far.Count == 0) _far.Add(0);
        for (int i = _far.Count; i <= point; i++) _far.Add(_far[i - 1] + Flat.Distance(_path[i - 1], _path[i]));
        return _far[point];
    }

    /// <summary>Meters along the line to a place on it, looking on from where the last look ended. Null: not within what shows from the car, or not on the line.</summary>
    float? Seek(Flat place, float car)
    {
        for (; _seek < _path.Count; _seek++)
        {
            if (Off(_seek, place, out float along) < Close)
            {
                // the closest of this stretch and the next ones, as long as they come closer
                float least = Off(_seek, place, out along);
                for (int i = _seek + 1; i < _path.Count && Off(i, place, out float further) is var off && off < least; i++) (least, along) = (off, further);
                return along;
            }
            if (Far(_seek - 1) > car + atMost + 50) return null;
        }
        return null;
    }

    /// <summary>How far a place is from the stretch of the line that ends at a point, and the meters along the line to the closest place on it.</summary>
    float Off(int point, Flat place, out float along)
    {
        Flat a = _path[point - 1], d = _path[point] - a;
        float length = d.Length(), t = length > 0 ? Math.Clamp(Flat.Dot(place - a, d) / (length * length), 0, 1) : 0;
        along = Far(point - 1) + t * length;
        return Flat.Distance(place, a + d * t);
    }

    Flat At(float along)
    {
        int i = _far.BinarySearch(along);
        if (i < 0) i = ~i;
        i = Math.Clamp(i, 1, _far.Count - 1);
        float part = _far[i] - _far[i - 1];
        return Flat.Lerp(_path[i - 1], _path[i], part > 0 ? Math.Clamp((along - _far[i - 1]) / part, 0, 1) : 0);
    }

    /// <summary>
    /// The radians that the arrow for a turn bends by, left is positive: what is left of the turn for a car that heads this way, so that it is straight once
    /// the car faces the new road, and points back for one that turned too far or the wrong way. Before the turn begins it shows a part of that, first from
    /// the moment it shows, so that the side is known at once, and all of it where the turn begins.
    /// </summary>
    public static float Bend(Turn turn, float near, float heading, float first)
    {
        float left = float.IsNaN(turn.Out) ? turn.Angle : MathF.IEEERemainder(turn.Out - heading, MathF.Tau);
        return left * (turn.Meters > 0 ? first + (1 - first) * near * MathF.Sqrt(near) : 1);
    }

    /// <summary>An angle on its way to another, by at most this many radians: so that the arrow swings and never jumps, also from one turn to the next.</summary>
    public static float Toward(float now, float to, float most) => now + Math.Clamp(to - now, -most, most);
}
