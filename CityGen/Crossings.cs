namespace CityGen;

/// <summary>
/// Where another road meets a road, seen from that one: at U along it and at V along the other. Plus and Minus: the other one leaves on the
/// side of larger or smaller offsets. Half: from U to the end of the other's carriageway, over the whole width of this one's. Edge: the same with both
/// sidewalks. NorthSouth: this one counts as the one from north to south there, for the traffic lights.
/// </summary>
public sealed record Meeting(double U, Road Other, double V, bool Plus, bool Minus, double Half, double Edge, bool NorthSouth);

/// <summary>Two roads that go on in each other: the end of one is an end of the other, and they run nearly the same way.</summary>
public sealed record Joint(Road A, double U, Road B, double V);

/// <summary>Every place where two roads of a town meet. The town, its traffic, its sidewalks and its map all ask here.</summary>
public sealed class Crossings
{
    /// <summary>Degrees between two roads: up to the first they go on in each other, and from the second on they cross. Between these there is no good way to build it.</summary>
    public const double GoesOn = 29, Sharpest = 40;
    readonly Dictionary<Road, List<Meeting>> _on = new();
    public readonly List<Joint> Joints = new();
    /// <summary>What can't be built: the later one of two roads, where it meets the other one, and why.</summary>
    public readonly List<(Road Road, double U, Road Other, double V, string Why)> Wrong = new();
    /// <summary>In the order of U.</summary>
    public List<Meeting> this[Road r] => _on[r];

    /// <summary>Whether there are traffic lights where two roads meet.</summary>
    public static bool Lit(Road a, Road b) => a.Zebras && b.Zebras && (a.Rank == 0 || b.Rank == 0);

    readonly Plan _plan;

    public Crossings(Plan plan)
    {
        _plan = plan;
        foreach (var r in plan.Roads)
            _on[r] = plan.Roads.Where(o => !Apart(r, o) && r.Course == null && o.Course == null && o.Vertical != r.Vertical && o.C >= r.A - 1 && o.C <= r.B + 1 && r.C >= o.A - 1 && r.C <= o.B + 1)
                .Select(o => new Meeting(o.C, o, r.C, o.B > r.C + 1, o.A < r.C - 1, o.Half, o.Half + o.Walk, r.Vertical)).ToList();
        for (int i = 0; i < plan.Roads.Count; i++)
            for (int k = 0; k < i; k++)
            {
                var (r, o) = (plan.Roads[k], plan.Roads[i]);
                if (r.Course != null || o.Course != null || Apart(r, o)) Find(r, o);
                else if (r.Vertical == o.Vertical && Math.Abs(r.C - o.C) <= 1)
                {
                    if (Math.Abs(r.B - o.A) <= 1) Joints.Add(new(r, r.B, o, o.A));
                    else if (Math.Abs(r.A - o.B) <= 1) Joints.Add(new(r, r.A, o, o.B));
                }
            }
        foreach (var r in plan.Roads) _on[r] = _on[r].OrderBy(c => c.U).ToList();
    }

    void Find(Road r, Road o)
    {
        foreach (var (u, v) in Places(r, o))
            if (!Apart(r, o)) Meet(r, u, o, v);
            else if (r.At(u, 0) is var (x, y) && !Across(r, u, o, v))
                Wrong.Add((o, v, r, u, FormattableString.Invariant($"{o.Name} meets {r.Name} of {r.Section} at {x:0},{y:0}. Streets of two sections meet only from both sides of a street that they share: end it before, or write one of the two in city.txt")));
    }

    /// <summary>Every place where two roads touch, by the positions on both.</summary>
    internal static List<(double U, double V)> Places(Road r, Road o)
    {
        const double step = 2;
        if (!Around(r).Overlaps(Around(o))) return [];
        var found = new List<(double U, double V)>();
        // an end that lies on the other road joins it, though nobody can write the exact place on a bend
        foreach (var (a, b, turned) in new[] { (r, o, false), (o, r, true) })
            foreach (double end in new[] { a.A, a.B })
                if (a.At(end, 0) is var p && Near(b, p.X, p.Y) is var (v, far) && far <= b.Half) Add(turned ? v : end, turned ? end : v);
        int n = (int)Math.Ceiling((r.B - r.A) / step), m = (int)Math.Ceiling((o.B - o.A) / step);
        var way = Enumerable.Range(0, m + 1).Select(k => o.At(o.A + (o.B - o.A) * k / m, 0)).ToArray();
        for (int i = 0; i < n; i++)
        {
            double u0 = r.A + (r.B - r.A) * i / n, u1 = r.A + (r.B - r.A) * (i + 1) / n;
            var (p, q) = (r.At(u0, 0), r.At(u1, 0));
            for (int k = 0; k < m; k++)
            {
                var (s, t) = (way[k], way[k + 1]);
                if (Math.Max(s.X, t.X) < Math.Min(p.X, q.X) || Math.Min(s.X, t.X) > Math.Max(p.X, q.X) || Math.Max(s.Y, t.Y) < Math.Min(p.Y, q.Y) || Math.Min(s.Y, t.Y) > Math.Max(p.Y, q.Y)) continue;
                double dx = q.X - p.X, dy = q.Y - p.Y, ex = t.X - s.X, ey = t.Y - s.Y, cross = dx * ey - dy * ex;
                if (Math.Abs(cross) < 1e-9) continue;
                double f = ((s.X - p.X) * ey - (s.Y - p.Y) * ex) / cross, g = ((s.X - p.X) * dy - (s.Y - p.Y) * dx) / cross;
                if (f is >= 0 and <= 1 && g is >= 0 and <= 1) Add(u0 + (u1 - u0) * f, o.A + (o.B - o.A) * (k + g) / m);
            }
        }
        return found;

        void Add(double u, double v)
        {
            if (!found.Exists(f => Math.Abs(f.U - u) < o.Half + r.Half && Math.Abs(f.V - v) < o.Half + r.Half)) found.Add((u, v));
        }
    }

    /// <summary>Of two sections, each with a file of its own.</summary>
    public static bool Apart(Road a, Road b) => a.Section != "" && b.Section != "" && a.Section != b.Section;

    /// <summary>Whether two roads end at the same place of a street that the sections share, one on each side of it. Each then meets only that street, so neither changes with the other.</summary>
    bool Across(Road r, double u, Road o, double v)
    {
        foreach (var s in _plan.Roads.Where(s => s.Section == ""))
        {
            // the sides of it that a road is on: -1, 1, or 0 for both and for none
            int Side(Road road, double at)
            {
                var sides = new[] { at - 12, at + 12 }.Where(t => t > road.A && t < road.B).Select(t => { var (x, y) = road.At(t, 0); var (n, far) = Near(s, x, y); var (sx, sy) = s.At(n, 0); var way = s.Way(n); return far < s.Half ? 0 : Math.Sign(way.X * (y - sy) - way.Y * (x - sx)); }).Distinct().ToArray();
                return sides.Length == 1 ? sides[0] : 0;
            }
            var (px, py) = r.At(u, 0);
            if (Near(s, px, py).Far <= s.Half && Side(r, u) * Side(o, v) == -1) return true;
        }
        return false;
    }

    void Meet(Road r, double u, Road o, double v)
    {
        var (a, b) = (r.Way(u), o.Way(v));
        double angle = Math.Atan2(Math.Abs(a.X * b.Y - a.Y * b.X), Math.Abs(a.X * b.X + a.Y * b.Y)) * 180 / Math.PI;
        bool AtEnd(Road road, double at) => at < road.A + 1 || at > road.B - 1;
        if (angle < GoesOn && AtEnd(r, u) && AtEnd(o, v)) { Joints.Add(new(r, u, o, v)); return; }
        if (angle < Sharpest)
        {
            var (x, y) = r.At(u, 0);
            Wrong.Add((o, v, r, u, FormattableString.Invariant($"{o.Name} meets {r.Name} at {x:0},{y:0} at an angle of {angle:0} degrees, and it needs {Sharpest:0} or more: let it arrive more from the side")));
            return;
        }
        // one that is straight keeps its lights at all its crossings, and of two others the one that runs more from north to south has those
        bool north = r.Course == null ? r.Vertical : o.Course == null ? !o.Vertical : Math.Abs(a.Y) > Math.Abs(b.Y);
        _on[r].Add(One(r, u, o, v, north));
        _on[o].Add(One(o, v, r, u, !north));
    }

    static Meeting One(Road r, double u, Road o, double v, bool north)
    {
        double Reach(double mine, double its) => new[] { (-1, -1), (-1, 1), (1, -1), (1, 1) }.Max(k => Math.Abs(Where(r, k.Item1 * mine, o, k.Item2 * its, u, v).U - u));
        // the side of larger offsets: the left of a road that isn't from north to south, and the right of one that is
        var (a, b) = (r.Way(u), o.Way(v));
        bool ahead = a.X * b.Y - a.Y * b.X > 0 != r.Vertical;
        bool up = o.B > v + r.Half + 1, down = o.A < v - r.Half - 1;
        return new(u, o, v, ahead ? up : down, ahead ? down : up, Reach(r.Half, o.Half), Reach(r.Half + r.Walk, o.Half + o.Walk), north);
    }

    /// <summary>Where a line beside one road meets a line beside another, near a place where the roads meet.</summary>
    public static (double U, double V) Where(Road r, double offR, Road o, double offO, double u, double v)
    {
        for (int i = 0; i < 40; i++)
        {
            var ((px, py), (qx, qy), a, b) = (r.At(u, offR), o.At(v, offO), r.Way(u), o.Way(v));
            double dx = qx - px, dy = qy - py, cross = a.X * b.Y - a.Y * b.X;
            double du = (dx * b.Y - dy * b.X) / cross, dv = (dx * a.Y - dy * a.X) / cross;
            (u, v) = (u + du, v + dv);
            if (Math.Abs(du) + Math.Abs(dv) < 1e-7) break;
        }
        return (u, v);
    }

    static Rect Around(Road r)
    {
        if (r.Course is { } line) return line.Around;
        var ((ax, ay), (bx, by)) = (r.At(r.A, 0), r.At(r.B, 0));
        return Rect.Of(ax, ay, bx, by).Grow(r.Half + 1);
    }

    /// <summary>The place on a road closest to a point, and how far away it is.</summary>
    static (double U, double Far) Near(Road r, double x, double y)
    {
        double best = double.MaxValue, at = 0;
        int n = Math.Max((int)Math.Ceiling((r.B - r.A) / 2), 1);
        for (int i = 0; i <= n; i++)
        {
            double u = r.A + (r.B - r.A) * i / n;
            var (px, py) = r.At(u, 0);
            double d = (x - px) * (x - px) + (y - py) * (y - py);
            if (d < best) (best, at) = (d, u);
        }
        for (int i = 0; i < 4; i++)
        {
            var ((px, py), way) = (r.At(at, 0), r.Way(at));
            at = Math.Clamp(at + (x - px) * way.X + (y - py) * way.Y, r.A, r.B);
        }
        var (qx, qy) = r.At(at, 0);
        return (at, Math.Sqrt((x - qx) * (x - qx) + (y - qy) * (y - qy)));
    }

    /// <summary>Ends that lie beside another road without reaching it, which look joined on the map and are not.</summary>
    public IEnumerable<(Road Road, string Why)> Short(Plan plan)
    {
        foreach (var r in plan.Roads)
            foreach (double end in new[] { r.A, r.B })
                foreach (var o in plan.Roads)
                {
                    if (o == r || Apart(r, o) || r.Course == null && o.Course == null || _on[r].Exists(c => c.Other == o && Math.Abs(c.U - end) < 20) || Joints.Exists(j => j.A == r && j.B == o || j.A == o && j.B == r) || Wrong.Exists(w => w.Road == r && w.Other == o && Math.Abs(w.U - end) < 20 || w.Road == o && w.Other == r && Math.Abs(w.V - end) < 20)) continue;
                    var (x, y) = r.At(end, 0);
                    if (Near(o, x, y) is var (v, far) && far < o.Half + o.Walk + r.Half && o.At(v, 0) is var (px, py))
                        yield return (r, FormattableString.Invariant($"{r.Name} ends at {x:0.#},{y:0.#}, {far:0.#} m beside {o.Name}, and doesn't join it: end it at {px:0.#},{py:0.#}"));
                }
    }
}
