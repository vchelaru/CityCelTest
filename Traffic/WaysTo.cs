using System.Numerics;

namespace Traffic;

/// <summary>
/// A crossing on a way where the driver has to choose a road. Begins, Ends: on the way. Angle: radians that the way turns by there, left is positive, and about 0
/// straight on. Height: of the road where it begins, or NaN where only the place is known.
/// </summary>
public readonly record struct WayTurn(Vector2 Begins, Vector2 Ends, float Angle, float Height);

/// <summary>A place on a lane, and how far it is from what was looked for.</summary>
public readonly record struct OnLane(int Link, float S, float Far);

/// <summary>
/// The lanes of one region as one piece, to look up what is close to a place and what leads where. A driver may change to the lane beside it
/// between two crossings, where the traffic doesn't. No spaces at the curb. Never changes, so any thread can read it.
/// </summary>
public sealed class Lanes
{
    const float Cell = 100, Beside = 7.5f, Across = 20;           // m: a square; between the lanes of one direction; from curb to curb
    public readonly Link[] All;
    internal readonly List<int>[] Before, Others;                 // the links that lead to each, and the lanes beside it
    /// <summary>Of each link: the radians that it turns by, left is positive, when it is a way through a crossing that has another way out for who comes as it does. Else NaN.</summary>
    internal readonly float[] Bends;
    readonly bool[] _in;
    readonly List<int>?[] _squares;
    readonly float _x, _y;
    readonly int _wide, _high;

    /// <summary>In short steps, see Beside.</summary>
    public static IEnumerable<Lanes?> Steps(Network[] nets, Func<Link, Link> over)
    {
        var made = new Lanes(nets);
        foreach (var _ in made.Join(over)) yield return null;
        yield return made;
    }

    static bool OfHub(Link l) => l.Network.Freeway < 0;

    Lanes(Network[] nets)
    {
        // with the last meters of a ramp, which are its only way on
        All = nets.SelectMany(n => n.Links).Where(l => l.Kind is LinkKind.Lane or LinkKind.Turn || l.Kind == LinkKind.Shift && OfHub(l)).ToArray();
        (Before, Others, _in, Bends) = (new List<int>[All.Length], new List<int>[All.Length], [], new float[All.Length]);
        (_x, _y) = (float.MaxValue, float.MaxValue);
        float x1 = float.MinValue, y1 = float.MinValue;
        foreach (var l in All)
            foreach (float s in new[] { 0, l.Length })
            {
                var p = Place(l, s);
                (_x, _y, x1, y1) = (MathF.Min(_x, p.X - Cell), MathF.Min(_y, p.Y - Cell), MathF.Max(x1, p.X + Cell), MathF.Max(y1, p.Y + Cell));
            }
        (_wide, _high) = All.Length == 0 ? (0, 0) : ((int)((x1 - _x) / Cell) + 1, (int)((y1 - _y) / Cell) + 1);
        _squares = new List<int>?[_wide * _high];
    }

    IEnumerable<object?> Join(Func<Link, Link> over)
    {
        var number = new Dictionary<Link, int>(All.Length);
        for (int i = 0; i < All.Length; i++) (number[All[i]], Before[i], Others[i]) = (i, new(3), new(0));
        yield return null;
        for (int i = 0; i < All.Length; i++)
        {
            var l = All[i];
            if (l.Leaves != null) { if (number.TryGetValue(over(l), out int o)) Before[o].Add(i); }
            else foreach (var next in l.Next) if (number.TryGetValue(next, out int o)) Before[o].Add(i);
            for (float s = 0; ; s = MathF.Min(s + 10, l.Length))
            {
                int at = Square(Place(l, s));
                var here = _squares[at] ??= new();
                if (here.Count == 0 || here[^1] != i) here.Add(i);
                if (s >= l.Length) break;
            }
            if (i % 200 == 199) yield return null;
        }
        for (int i = 0; i < All.Length; i++)
        {
            var l = All[i];
            if (l.Kind != LinkKind.Lane) continue;
            Vector2 a = Place(l, 0), b = Place(l, l.Length);
            foreach (int o in _squares[Square(a)]!)
                if (o != i && All[o] is { Kind: LinkKind.Lane } other && other.Network == l.Network && other.Road == l.Road && Vector2.Distance(a, Place(other, 0)) < Beside
                    && Vector2.Distance(b, Place(other, other.Length)) < Beside && Vector2.Dot(l.Way(0), other.Way(0)) > .9f) Others[i].Add(o);
            if (i % 200 == 199) yield return null;
        }
        for (int i = 0; i < All.Length; i++)
        {
            Bends[i] = Chosen(All[i]) ? Bend(All[i]) : float.NaN;
            if (i % 200 == 199) yield return null;
        }
    }

    /// <summary>
    /// Whether a way through a crossing is one of several for the cars on its road: another one leads from there onto another road. A bend of one road, the end
    /// of a street and rails across a road have only the one.
    /// </summary>
    static bool Chosen(Link l)
    {
        if (l is not { Kind: LinkKind.Turn, Around: false, Crossing: { } crossing, From: { } from }) return false;
        Vector2 comes = from.Way(from.Length), goes = l.Way(l.Length);
        foreach (var other in crossing.Turns)
            if (other is { Around: false, From: { } lane } && Vector2.Dot(lane.Way(lane.Length), comes) > .9f && Vector2.Dot(other.Way(other.Length), goes) < .9f) return true;
        return false;
    }

    /// <summary>The radians that a link turns by from its beginning to its end, left is positive: the sum along it, so that half a circle has a side too.</summary>
    static float Bend(Link l)
    {
        float sum = 0;
        var before = l.Way(0);
        for (int i = 1, n = Math.Max((int)MathF.Ceiling(l.Length), 1); i <= n; i++)
        {
            var now = l.Way(l.Length * i / n);
            sum += MathF.Atan2(before.X * now.Y - before.Y * now.X, Vector2.Dot(before, now));
            before = now;
        }
        return sum;
    }

    int Square(Vector2 p) => Math.Clamp((int)((p.X - _x) / Cell), 0, _wide - 1) + _wide * Math.Clamp((int)((p.Y - _y) / Cell), 0, _high - 1);

    public static Vector2 Place(Link l, float s) => l.At(s) is var p ? new((float)(l.X + p.X), (float)(l.Y + p.Y)) : default;

    /// <summary>
    /// The lanes that a car at a place could be meant to be on: the closest one, and the others of its road, also those of the other direction where no barrier
    /// is between them. height: of the car, or null to look only from above.
    /// </summary>
    public void Near(Vector2 place, float? height, List<OnLane> found)
    {
        found.Clear();
        if (All.Length == 0) return;
        int x = (int)MathF.Floor((place.X - _x) / Cell), y = (int)MathF.Floor((place.Y - _y) / Cell);
        float least = float.MaxValue;
        for (int ring = 0; ring <= Math.Max(Math.Max(x, _wide - x), Math.Max(y, _high - y)); ring++)
        {
            if (least + Across < (ring - 1) * Cell) break;
            for (int j = Math.Max(y - ring, 0); j <= Math.Min(y + ring, _high - 1); j++)
                for (int i = Math.Max(x - ring, 0); i <= Math.Min(x + ring, _wide - 1); i += j == y - ring || j == y + ring || i == x + ring ? 1 : Math.Max(x + ring - i, 1))
                {
                    if (Math.Max(Math.Abs(i - x), Math.Abs(j - y)) != ring || _squares[j * _wide + i] is not { } here) continue;
                    foreach (int n in here)
                    {
                        if (Has(found, n)) continue;
                        var (s, far) = All[n].Closest(place.X, place.Y);
                        // on another level: a bridge above the car is not the road that it is on
                        if (height is { } z) far += MathF.Max(MathF.Abs(All[n].At(s).Z - z) - 2, 0) * 4;
                        if (far > least + Across) continue;
                        least = MathF.Min(least, far);
                        found.Add(new(n, s, far));
                    }
                }
        }
        var closest = found[0];
        foreach (var f in found) if (f.Far < closest.Far) closest = f;
        var on = All[closest.Link];
        var way = on.Way(closest.S);
        for (int i = found.Count - 1; i >= 0; i--)
        {
            var l = All[found[i].Link];
            float with = Vector2.Dot(l.Way(found[i].S), way);
            // beside the place, not a stretch of the road that ends before it or begins after it
            bool same = found[i].S > 0 && found[i].S < l.Length && l.Network == on.Network && l.Road == on.Road && l.Kind == LinkKind.Lane && (with > .9f || with < -.9f && !on.Network.Divided);
            if (found[i].Far > closest.Far + (same ? Across : .5f)) found.RemoveAt(i);
        }
    }

    static bool Has(List<OnLane> found, int link)
    {
        for (int i = 0; i < found.Count; i++) if (found[i].Link == link) return true;
        return false;
    }
}

/// <summary>
/// The quickest ways to one goal, from every lane of a region at once: whoever leaves one way finds the next without a search. They count seconds
/// as Router.Takes does for the traffic, so that a faster road wins over a shorter one with more crossings.
/// </summary>
public sealed class WaysTo
{
    const float Change = .5f;                                     // s that a change of lanes counts for, so that a way with fewer of them wins over an equal one
    readonly Lanes _lanes;
    readonly float[] _start, _end, _goal;                         // s to the goal from both ends of each link; where on it the goal is in m, or -1
    readonly int[] _next, _onto;                                  // the link after it, and the lane beside it to change to before that, or -1
    readonly List<OnLane> _near = new(64);
    bool _shortest;
    float _reach;

    /// <summary>What a stretch of a link counts for: its seconds, or its meters.</summary>
    float Counts(Link l, float meters) => _shortest ? meters : meters / l.Fastest;
    float Whole(Link l) => _shortest ? l.Length + (l.Kind == LinkKind.Turn && l.Around ? 25 * l.Fastest : 0) : Router.Takes(l);

    /// <summary>In short steps, see Beside. Each looks at a few hundred links.</summary>
    /// <summary>shortest: the ways with the fewest meters, as for a race, and not those that take the fewest seconds. A U-turn where the road allows one still counts as far as it takes long.</summary>
    /// <summary>reach: m around the goal in which every lane is at the goal, as the circle at the end of a race takes a car on either side of the road. 0: only the road that is closest to it.</summary>
    public static IEnumerable<WaysTo?> Steps(Lanes lanes, Vector2 goal, bool shortest = false, float reach = 0)
    {
        var made = new WaysTo(lanes) { _shortest = shortest, _reach = reach };
        foreach (var _ in made.Search(goal)) yield return null;
        yield return made;
    }

    WaysTo(Lanes lanes)
    {
        _lanes = lanes;
        int n = lanes.All.Length;
        (_start, _end, _goal, _next, _onto) = (new float[n], new float[n], new float[n], new int[n], new int[n]);
        Array.Fill(_start, float.MaxValue);
        Array.Fill(_end, float.MaxValue);
        Array.Fill(_goal, -1);
        Array.Fill(_next, -1);
        Array.Fill(_onto, -1);
    }

    IEnumerable<object?> Search(Vector2 goal)
    {
        var open = new PriorityQueue<int, float>();
        _lanes.Near(goal, null, _near);
        if (_reach > 0)
            for (int n = 0; n < _lanes.All.Length; n++)
                if (_lanes.All[n].Kind == LinkKind.Lane && !_near.Exists(f => f.Link == n) && _lanes.All[n].Closest(goal.X, goal.Y) is var (s, far) && far < _reach) _near.Add(new(n, s, far));
        foreach (var g in _near) open.Enqueue(g.Link, _start[g.Link] = Counts(_lanes.All[g.Link], _goal[g.Link] = g.S));
        // backward from the goal
        for (int count = 1; open.TryDequeue(out int i, out float far); count++)
        {
            if (count % 300 == 0) yield return null;
            if (far > _start[i]) continue;
            foreach (int before in _lanes.Before[i])
            {
                Reach(before, -1, far);
                foreach (int other in _lanes.Others[before]) Reach(other, before, far + Change);
            }
            void Reach(int l, int onto, float rest)
            {
                if (rest >= _end[l]) return;
                (_end[l], _next[l], _onto[l]) = (rest, i, onto);
                float whole = rest + Whole(_lanes.All[l]);
                if (whole >= _start[l]) return;
                _start[l] = whole;
                open.Enqueue(l, whole);
            }
        }
    }

    /// <summary>
    /// The way from a place: x and y of points close enough together for a smooth line, from the closest road on. False when no road leads there.
    /// around: m at the speed of its road that it may be longer before turning around is better. turns: the crossings on it where the driver has to choose a road.
    /// </summary>
    public bool From(Vector2 place, float? height, float heading, List<Vector2> way, float around = 60, List<WayTurn>? turns = null)
    {
        way.Clear();
        turns?.Clear();
        _lanes.Near(place, height, _near);
        var (sin, cos) = MathF.SinCos(heading);
        OnLane from = default;
        float least = float.MaxValue;
        foreach (var n in _near)
        {
            var l = _lanes.All[n.Link];
            bool before = _goal[n.Link] >= n.S;
            float rest = before ? Counts(l, _goal[n.Link] - n.S) : _end[n.Link] == float.MaxValue ? float.MaxValue : _end[n.Link] + Counts(l, l.Length - n.S);
            if (rest == float.MaxValue) continue;
            rest += Vector2.Dot(l.Way(n.S), new(cos, sin)) < 0 ? Counts(l, around) : 0;
            if (rest < least) (from, least) = (n, rest);
        }
        if (least == float.MaxValue) return false;
        float s = from.S;
        for (int i = from.Link; ; i = _next[i], s = 0)
        {
            var l = _lanes.All[i];
            if (turns != null && !float.IsNaN(_lanes.Bends[i]) && _goal[i] < 0) turns.Add(new(Lanes.Place(l, s), Lanes.Place(l, l.Length), _lanes.Bends[i], l.At(s).Z));
            if (_goal[i] >= s) { Add(way, l, null, s, _goal[i]); return true; }
            Add(way, l, _onto[i] < 0 ? null : _lanes.All[_onto[i]], s, l.Length);
        }
    }

    static void Add(List<Vector2> way, Link l, Link? onto, float from, float to)
    {
        const float step = 4, straight = 24;
        int n = Math.Max((int)MathF.Ceiling((to - from) / step), 1);
        for (int i = 0; i <= n; i++)
        {
            float s = from + (to - from) * i / n;
            var p = Lanes.Place(l, s);
            if (onto != null)
            {
                float share = s / l.Length;
                p = Vector2.Lerp(p, Lanes.Place(onto, share * onto.Length), share * share * (3 - 2 * share));
            }
            if (way.Count > 0 && Vector2.DistanceSquared(p, way[^1]) < .01f) continue;
            // the last point goes when the line runs straight on through it
            if (way.Count > 1 && way[^1] - way[^2] is var a && p - way[^2] is var b && b.LengthSquared() < straight * straight && MathF.Abs(a.X * b.Y - a.Y * b.X) < .08f * b.Length() && Vector2.Dot(a, b) > 0) way[^1] = p;
            else way.Add(p);
        }
    }
}
