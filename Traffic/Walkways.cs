using System.Numerics;
using CityGen;

namespace Traffic;

/// <summary>Where two or more pieces of sidewalk meet.</summary>
public sealed class Corner(double x, double y)
{
    public readonly double X = x, Y = y;
    public readonly List<Walkway> Ways = new();
}

/// <summary>
/// A piece of sidewalk between two corners, or a way across a road. People walk on its left half, and around what stands there. S counts the
/// meters from A; whoever comes from B counts them from there, on the other line.
/// </summary>
public sealed class Walkway(Corner a, Corner b, string road)
{
    /// <summary>m between the points of a line.</summary>
    public const float Step = .5f;
    public readonly Corner A = a, B = b;
    public readonly string Road = road;
    /// <summary>The road that it leads across, and the crossing there. Null on a sidewalk.</summary>
    public Road? Over { get; init; }
    /// <summary>For the traffic lights: that road counts there as the one from north to south.</summary>
    public bool NorthSouth { get; init; }
    public Crossing? Crossing { get; internal set; }
    /// <summary>From A to B, and from B to A, counted from A.</summary>
    internal Vector2[] There = [], Back = [];
    /// <summary>Places where two can stand and talk, out of the way of the others, with the way along the sidewalk.</summary>
    internal readonly List<(Vector2 At, Vector2 Along)> Spots = new();
    public float Length => (There.Length - 1) * Step;

    public Vector2 At(bool back, float s)
    {
        var line = back ? Back : There;
        float k = Math.Clamp(s / Step, 0, line.Length - 1.001f);
        return Vector2.Lerp(line[(int)k], line[(int)k + 1], k - (int)k);
    }
}

/// <summary>The sidewalks of one hub, from its roads and from what stands beside them. No graphics.</summary>
public sealed class Walkways
{
    public readonly List<Walkway> All = new();
    /// <summary>Meters of all sidewalks.</summary>
    public float Meters { get; private set; }

    const float Body = .3f;                   // half as wide as a person with some room
    const double Wide = 2;                    // m of a sidewalk that is worth the name
    const double Cell = 10;
    static bool Walked(Road r) => r.Walk >= Wide || r.Flush && r.Walk > 0;

    readonly Dictionary<(int, int), List<Plot>> _solids = new();
    readonly Dictionary<(long, long), Corner> _corners = new();

    /// <summary>In short steps, see Beside. The layout stands in the world, and the plan counts from its own 0,0.</summary>
    public static IEnumerable<Walkways?> Steps(Plan plan, Layout layout, Network roads)
    {
        var w = new Walkways();
        foreach (var s in layout.Pieces.SelectMany(p => p.Solids())) w.Stand(s);
        yield return null;
        var paved = plan.Roads.Where(Walked).ToArray();
        var crossings = new Crossings(plan);
        foreach (var r in paved)
        {
            // what meets this road: from where to where along it, and on which sides
            double Off(int side) => side * (r.Half + r.Walk / 2);
            var meets = plan.Roads.Where(o => r.Course == null && o.Course == null && o.Vertical != r.Vertical && o.C > r.A - 1 && o.C < r.B + 1 && o.A < r.C + r.Half && o.B > r.C - r.Half)
                .Select(o => new Met(o, o.C, o.Half, o.Half + o.Walk, o.B > r.C + r.Half + 1, o.A < r.C - r.Half - 1, r.Vertical, (_, d) => Math.Round(o.C + d * (o.Half + o.Walk / 2), 2), _ => o.C))
                .Concat(crossings[r].Where(c => r.Course != null || c.Other.Course != null).Select(c =>
                {
                    // which side of the other one lies ahead
                    var (way, its) = (r.Way(c.U), c.Other.Way(c.V));
                    int ahead = way.X * -its.Y + way.Y * its.X > 0 != c.Other.Vertical ? 1 : -1;
                    double Where(int side, double off) => Crossings.Where(r, Off(side), c.Other, off, c.U, c.V).U;
                    return new Met(c.Other, c.U, c.Half, c.Edge, c.Plus, c.Minus, c.NorthSouth, (side, d) => Where(side, d * ahead * (c.Other.Half + c.Other.Walk / 2)), side => Where(side, 0));
                })).ToArray();
            foreach (int side in new[] { -1, 1 })
            {
                // the corners along this side, and where a road comes out between them
                // (not where the road ends in the middle of another)
                var stops = new SortedSet<double>(new[] { r.A + .5, r.B - .5 }.Where(u => !meets.Any(o => Math.Abs(u - o.U) < o.Edge)).Select(u => Math.Round(u, 2)));
                foreach (var o in meets.Where(o => Walked(o.Road))) foreach (int d in new[] { -1, 1 }) if (o.Corner(side, d) is var u && u > r.A && u < r.B) stops.Add(u);
                double last = double.NaN;
                foreach (double u in stops)
                {
                    if (!double.IsNaN(last) && !meets.Any(o => Walked(o.Road) && o.On(side) && o.Middle(side) > last && o.Middle(side) < u))
                    {
                        w.Add(plan, r, side, last, u, meets.FirstOrDefault(o => o.On(side) && o.Middle(side) > last && o.Middle(side) < u), roads);
                        yield return null;
                    }
                    last = u;
                }
            }
            // and the ways across it, beside each of those roads, on the zebra where there is one
            foreach (var o in meets.Where(o => Walked(o.Road)))
                foreach (int d in new[] { -1, 1 })
                {
                    if (d < 0 ? r.A > o.U - 6 : r.B < o.U + 6) continue;
                    var (ax, ay) = r.At(o.Corner(-1, d), Off(-1));
                    var (bx, by) = r.At(o.Corner(1, d), Off(1));
                    w.Cross(plan, r, (ax, ay), (bx, by), roads.Crossings.MinBy(c => Far(c, plan, r, o)), o.NorthSouth);
                }
            yield return null;
        }
        // corners that lead nowhere else are the end of a street: people turn around there
        w.All.RemoveAll(a => a.Over != null && (a.A.Ways.Count < 2 || a.B.Ways.Count < 2));
        foreach (var c in w._corners.Values) c.Ways.RemoveAll(a => !w.All.Contains(a));
        w.Meters = w.All.Where(a => a.Over == null).Sum(a => a.Length);
        yield return w;
    }

    /// <summary>A road that meets another, at U along that one. Corner: where the middles of their sidewalks meet, on one side of the first road, before (-1) or behind (1) the second.
    /// Middle: where the sidewalk meets the middle of the second.</summary>
    sealed record Met(Road Road, double U, double Half, double Edge, bool Plus, bool Minus, bool NorthSouth, Func<int, int, double> Corner, Func<int, double> Middle)
    {
        /// <summary>It leaves on that side.</summary>
        public bool On(int side) => side < 0 ? Minus : Plus;
    }

    static double Far(Crossing c, Plan plan, Road r, Met o)
    {
        var (x, y) = r.At(o.U, 0);
        return Math.Abs(c.X - plan.X - x) + Math.Abs(c.Y - plan.Y - y);
    }

    static int Index(double v) => (int)Math.Floor(v / Cell);

    void Stand(Plot plot)
    {
        var r = plot.Around;
        for (int x = Index(r.X0 - 1); x <= Index(r.X1 + 1); x++)
            for (int y = Index(r.Y0 - 1); y <= Index(r.Y1 + 1); y++) (_solids.TryGetValue((x, y), out var list) ? list : _solids[(x, y)] = new()).Add(plot);
    }

    bool Free(double x, double y, double room)
    {
        if (!_solids.TryGetValue((Index(x), Index(y)), out var list)) return true;
        foreach (var r in list) if (r.Grow(room).Contains(x, y)) return false;
        return true;
    }

    Corner At(Plan plan, double x, double y)
    {
        var key = ((long)Math.Round(x * 2), (long)Math.Round(y * 2));
        if (_corners.TryGetValue(key, out var c)) return c;
        // on a bend two roads work out the same corner by themselves, with a little difference
        for (int i = -1; i <= 1; i++)
            for (int k = -1; k <= 1; k++)
                if (_corners.TryGetValue((key.Item1 + i, key.Item2 + k), out c) && Math.Abs(c.X - plan.X - x) < .2 && Math.Abs(c.Y - plan.Y - y) < .2) return c;
        return _corners[key] = new(x + plan.X, y + plan.Y);
    }

    void Join(Walkway w)
    {
        All.Add(w);
        w.A.Ways.Add(w);
        w.B.Ways.Add(w);
    }

    /// <summary>lane: a road without a sidewalk that comes out here.</summary>
    void Add(Plan plan, Road r, int side, double from, double to, Met? lane, Network roads)
    {
        if (to - from < 1.5) return;
        var (ax, ay) = r.At(from, side * (r.Half + r.Walk / 2));
        var (bx, by) = r.At(to, side * (r.Half + r.Walk / 2));
        Corner a = At(plan, ax, ay), b = At(plan, bx, by);
        double length = to - from, meters = length;
        if (r.Course != null)
        {
            meters = 0;
            for (int i = 0; i < 20; i++) if ((r.At(from + length * i / 20, side * (r.Half + r.Walk / 2)), r.At(from + length * (i + 1) / 20, side * (r.Half + r.Walk / 2))) is var ((px, py), (qx, qy))) meters += Math.Sqrt((px - qx) * (px - qx) + (py - qy) * (py - qy));
        }
        int n = (int)Math.Ceiling(meters / Walkway.Step) + 1;
        // on a road without a raised one between the lane and what stands at the edge
        double near = r.Half + (r.Flush ? .1 : .45), far = r.Half + (r.Flush ? .6 : r.Walk - .3);
        int lanes = Math.Max((int)Math.Round((far - near) / .2) + 1, 2);
        // which places are free, side by side
        var free = new bool[n, lanes];
        for (int i = 0; i < n; i++)
            for (int k = 0; k < lanes; k++)
            {
                var (x, y) = r.At(from + length * i / (n - 1), side * (near + (far - near) * k / (lanes - 1)));
                free[i, k] = Free(x + plan.X, y + plan.Y, Body);
            }
        // on the left: whoever goes toward larger x or y has the road on the right on one side of it, and on the left on the other
        bool roadLeft = r.Vertical ? side > 0 : side < 0;
        Vector2[]? Line(double want)
        {
            var cost = new double[n, lanes];
            var came = new int[n, lanes];
            for (int i = 0; i < n; i++)
                for (int k = 0; k < lanes; k++)
                {
                    cost[i, k] = double.MaxValue;
                    if (!free[i, k]) continue;
                    double off = (double)k / (lanes - 1) - want, own = off * off;
                    if (i == 0) { cost[i, k] = own; continue; }
                    for (int j = Math.Max(k - 2, 0); j <= Math.Min(k + 2, lanes - 1); j++)
                        if (cost[i - 1, j] is var c && c < double.MaxValue && c + own + .05 * Math.Abs(j - k) is var all && all < cost[i, k]) (cost[i, k], came[i, k]) = (all, j);
                }
            int at = Enumerable.Range(0, lanes).MinBy(k => cost[n - 1, k]);
            if (cost[n - 1, at] == double.MaxValue) return null;
            var line = new Vector2[n];
            for (int i = n - 1; i >= 0; at = came[i--, at])
            {
                var (x, y) = r.At(from + length * i / (n - 1), side * (near + (far - near) * at / (lanes - 1)));
                line[i] = new((float)(x + plan.X - a.X), (float)(y + plan.Y - a.Y));
            }
            return line;
        }
        // 0 is at the road
        double left = roadLeft ? .25 : .7, right = roadLeft ? .7 : .25;
        if (Line(left) is not { } there || Line(right) is not { } back) return;
        Array.Reverse(back);
        var w = new Walkway(a, b, r.Name) { There = there, Back = back, Crossing = lane == null ? null : roads.Crossings.MinBy(c => Far(c, plan, r, lane)) };
        for (int i = 6; i < n - 6; i += 5)
        {
            double u = from + length * i / (n - 1), off = side * (far + .05);
            if (lane != null && Math.Abs(u - lane.U) < lane.Half + 1.5) continue;
            if (!new[] { -.45, 0, .45 }.All(d => r.At(u + d, off) is var (x, y) && Free(x + plan.X, y + plan.Y, .22))) continue;
            var (px, py) = r.At(u, off);
            w.Spots.Add((new((float)(px + plan.X - a.X), (float)(py + plan.Y - a.Y)), r.Way(u) is var (wx, wy) ? new Vector2((float)wx, (float)wy) : default));
        }
        Join(w);
    }

    void Cross(Plan plan, Road r, (double X, double Y) from, (double X, double Y) to, Crossing? crossing, bool northSouth)
    {
        Corner a = At(plan, from.X, from.Y), b = At(plan, to.X, to.Y);
        var way = new Vector2((float)(b.X - a.X), (float)(b.Y - a.Y));
        int n = (int)MathF.Ceiling(way.Length() / Walkway.Step) + 1;
        var aside = Vector2.Normalize(new(-way.Y, way.X)) * .5f;                       // to the left
        var there = Enumerable.Range(0, n).Select(i => way * i / (n - 1) + aside).ToArray();
        var back = Enumerable.Range(0, n).Select(i => way * (n - 1 - i) / (n - 1) - aside).ToArray();
        Join(new Walkway(a, b, r.Name) { Over = r, NorthSouth = northSouth, Crossing = crossing, There = there, Back = back });
    }
}
