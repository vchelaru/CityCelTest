using System.Globalization;

namespace CityGen;

public readonly record struct Spot(double X, double Y)
{
    public static Spot operator +(Spot a, Spot b) => new(a.X + b.X, a.Y + b.Y);
    public static Spot operator -(Spot a, Spot b) => new(a.X - b.X, a.Y - b.Y);
    public static Spot operator *(Spot a, double s) => new(a.X * s, a.Y * s);
    public override string ToString() => FormattableString.Invariant($"{X:0},{Y:0}");
    public double Length => Math.Sqrt(X * X + Y * Y);
    public Spot Unit => this * (1 / Math.Max(Length, 1e-9));
}

/// <summary>
/// The height of the whole land, from land.txt. Ranges lift it, then rivers cut it: a place is as high as the ranges make it, or as low as the
/// nearest river and its valley sides let it be. Small side valleys follow from the slopes. A formula for every point, from any thread. No graphics.
/// </summary>
public sealed class Land
{
    public readonly record struct Node(Spot At, double Z, double Wide, double Side = 0);
    /// <summary>Running water, from its source down. Level: 1 the main rivers, 2 the valleys, 3 and 4 the ravines, which follow from the others.</summary>
    public sealed record River(string Name, string Title, int Level, double From, double To, Node[] Nodes);
    /// <summary>A crest line. Wide of a node: how far from it the slopes end. Power: how hollow they are.</summary>
    public sealed record Range(string Name, string Title, double Power, Node[] Nodes);
    public sealed record Town(string Name, string Title, Spot At, double Z, Rect Level);
    /// <summary>Within: how far a road may go to either side of the straight way to that point.</summary>
    public sealed record RoadPlan(string Name, string Title, string Kind, double Grade, (Spot At, string How, double Within)[] Through);
    public sealed record Mark(string Kind, string Name, string Title, Spot At, Spot To);

    public readonly List<River> Rivers = new();
    public readonly List<Range> Ranges = new();
    public readonly List<Town> Towns = new();
    public readonly List<RoadPlan> Roads = new();
    public readonly List<Mark> Marks = new();
    public readonly List<Spot[]> Coasts = new();                       // rings of land
    public readonly Rect Bounds = new(-9500, -6500, 7500, 8500);
    readonly double _low, _inland;
    double _ravines, _shortest;

    /// <summary>One piece of a river's course, or of the coast, with what it does to the ground beside it.</summary>
    readonly record struct Cut(int River, Spot A, Spot Way, double Per, double Z, double Dz, double Wide, double Dwide, double Side, double Dside, double Soft, double Bed, double Dbed);
    readonly List<Cut> _cuts = new();
    const double Cell = 100;
    Cut[][] _near = [];
    (Spot A, Spot B)[][] _shore = [];
    int _nx, _ny;
    readonly int _most;

    /// <summary>most: how deep into the levels, 1 to 3.</summary>
    public Land(string text, int most = 3)
    {
        _most = most;
        int n = 0;
        foreach (var raw in text.Split('\n'))
        {
            n++;
            var w = raw.Split('#')[0].Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (w.Length == 0) continue;
            try
            {
                switch (w[0])
                {
                    case "coast": Coasts.Add(Wind(w.Skip(1).Select(p => new Node(At(p), 0, 0)).ToArray(), .1, 0, 260).Select(p => p.At).Append(new(-30000, 30000)).Append(new(-30000, -30000)).ToArray()); break;
                    case "island": Coasts.Add(w.Skip(1).Select(At).ToArray()); break;
                    case "plain": (_low, _inland) = (Number(w[1]), Number(w[2])); break;
                    case "range": Ranges.Add(new(w[1], w[2], 1.45, Wind(w.Skip(3).Select(Point).ToArray(), .13, .07, 280))); break;
                    case "swell": Ranges.Add(new(w[1], w[2], .7, w.Skip(3).Select(Point).ToArray())); break;
                    case "volcano": Ranges.Add(new(w[1], w[2], 3.1, w.Skip(3).Select(Point).ToArray())); break;
                    case "river" or "stream":
                        var wide = w[3].Split('-');
                        var nodes = w.Skip(4).Select(Point).ToArray();
                        for (int i = 1; i < nodes.Length; i++) if (nodes[i].Z > nodes[i - 1].Z) throw new FormatException($"{w[1]} runs uphill at its point {i + 1}");
                        if (w[0] == "river" || most > 1) Rivers.Add(new(w[1], w[2], w[0] == "river" ? 1 : 2, Number(wide[0]), Number(wide[1]), Round(Wind(nodes, .09, 0, 260))));
                        break;
                    case "ravines": (_ravines, _shortest) = (Number(w[1]), Number(w[2])); break;
                    case "town":
                        var (a, b) = (At(w[5]), At(w[6]));
                        var at = At(w[3]);
                        Towns.Add(new(w[1], w[2], at, Number(w[4]), new(at.X + a.X, at.Y + a.Y, at.X + b.X, at.Y + b.Y)));
                        break;
                    case "road":
                        var through = new List<(Spot, string, double)>();
                        double within = 900;
                        string how = "";
                        foreach (var p in w.Skip(5))
                            if (p is "bridge" or "tunnel") how = p;
                            else if (p.StartsWith("within=")) within = Number(p[7..]);
                            else if (p != "->") { through.Add((At(p), how, within)); how = ""; }
                        Roads.Add(new(w[1], w[2], w[3], Number(w[4]) / 100, through.ToArray()));
                        break;
                    case "view": Marks.Add(new(w[0], w[1], w[2], At(w[3]), At(w[4]))); break;
                    case "peak" or "pass": Marks.Add(new(w[0], w[1], w[2], At(w[3]), default)); break;
                    case "onward": Marks.Add(new(w[0], w[1].Replace('_', ' '), "", At(w[2]), new(Number(w[3]), 0))); break;
                    default: throw new FormatException($"'{w[0]}' is not a kind of line");
                }
            }
            catch (Exception e) when (e is FormatException or IndexOutOfRangeException) { throw new FormatException($"land.txt, line {n}: {e.Message}"); }
        }
        for (int i = 0; i < Rivers.Count; i++) Add(i);
        Index();
        Lift();
        if (most > 1) { Gullies(_ravines); Index(); Ravines(_ravines * 1.3, _shortest, 3); Index(); Ravines(_ravines * .62, _shortest * .5, 4); Index(); }
    }

    static double Number(string s) => double.Parse(s, CultureInfo.InvariantCulture);
    static Spot At(string s) { var p = s.Split(','); return new(Number(p[0]), Number(p[1])); }
    static Node Point(string s) { var p = s.Split(','); return new(new(Number(p[0]), Number(p[1])), Number(p[2]), Number(p[3]), p.Length > 4 ? Number(p[4]) : 0); }

    /// <summary>More points on a line, each a little to one side of the straight way, so that it winds. rough: the same for heights.</summary>
    static Node[] Wind(Node[] line, double aside, double rough, double shortest)
    {
        for (bool more = true; more;)
        {
            more = false;
            var next = new List<Node> { line[0] };
            for (int i = 1; i < line.Length; i++)
            {
                Node a = line[i - 1], b = line[i];
                var way = b.At - a.At;
                if (way.Length > shortest * 2)
                {
                    more = true;
                    var m = a.At + way * .5;
                    double by = Noise(m.X * .37, m.Y * .37), up = Noise(m.X * .41 + 3, m.Y * .41);
                    double z = (a.Z + b.Z) / 2;
                    next.Add(new(m + new Spot(-way.Y, way.X) * (aside * by), z * (1 + rough * Math.Min(up, .4)), (a.Wide + b.Wide) / 2, a.Side > 0 && b.Side > 0 ? (a.Side + b.Side) / 2 : 0));
                }
                next.Add(b);
            }
            line = next.ToArray();
        }
        return line;
    }

    /// <summary>The same line with its corners cut.</summary>
    static Node[] Round(Node[] line)
    {
        var next = new List<Node> { line[0] };
        for (int i = 1; i + 1 < line.Length; i++)
            foreach (var (k, t) in new[] { (i - 1, .75), (i, .25) })
            {
                Node a = line[k], b = line[k + 1];
                double M(double p, double q) => p + (q - p) * t;
                next.Add(new(a.At + (b.At - a.At) * t, M(a.Z, b.Z), M(a.Wide, b.Wide), a.Side > 0 && b.Side > 0 ? M(a.Side, b.Side) : 0));
            }
        next.Add(line[^1]);
        return next.ToArray();
    }

    // ---------------------------------------------------------------- level 1: what the ranges lift

    static double Smooth(double t) { t = Math.Clamp(t, 0, 1); return t * t * (3 - 2 * t); }
    static double Max(double a, double b, double soft) { double h = Math.Max(soft - Math.Abs(a - b), 0); return Math.Max(a, b) + h * h / soft / 4; }
    static double Min(double a, double b, double soft) => -Max(-a, -b, soft);

    static (double D, double T) To(Spot p, Spot a, Spot way, double per)
    {
        double x = p.X - a.X, y = p.Y - a.Y, t = Math.Clamp((x * way.X + y * way.Y) * per, 0, 1);
        x -= way.X * t; y -= way.Y * t;
        return (Math.Sqrt(x * x + y * y), t);
    }

    readonly record struct Crest(int Range, double Power, Spot A, Spot Way, double Per, double Z, double Dz, double Wide, double Dwide);
    Crest[] _crests = [];
    Crest[][] _over = [];

    void Lift()
    {
        _crests = Ranges.SelectMany((r, n) => Enumerable.Range(0, Math.Max(r.Nodes.Length - 1, 1)).Select(i =>
        {
            Node a = r.Nodes[i], b = r.Nodes[Math.Min(i + 1, r.Nodes.Length - 1)];
            var way = b.At - a.At;
            return new Crest(n, r.Power, a.At, way, 1 / Math.Max(way.X * way.X + way.Y * way.Y, 1e-9), a.Z, b.Z - a.Z, a.Wide, b.Wide - a.Wide);
        })).ToArray();
        _over = new Crest[_nx * _ny][];
        Parallel.For(0, _over.Length, q =>
        {
            var m = new Spot(Bounds.X0 + (q % _nx + .5) * Cell, Bounds.Y0 + (q / _nx + .5) * Cell);
            // of each range, the pieces that reach into the square and can be its highest there
            _over[q] = _crests.GroupBy(c => c.Range).SelectMany(g =>
            {
                var all = g.Select(c => (C: c, Low: Of(c, m, -Cell * .71), High: Of(c, m, Cell * .71))).ToArray();
                double low = all.Max(c => c.Low);
                return all.Where(c => c.High > 0 && c.High >= low).Select(c => c.C);
            }).ToArray();
        });
        static double Of(in Crest c, Spot p, double closer)
        {
            var (d, t) = To(p, c.A, c.Way, c.Per);
            double wide = c.Wide + c.Dwide * t, s = 1 - Math.Max(d - closer, 0) / wide;
            return s > 0 ? (c.Z + c.Dz * t) * Math.Pow(s, c.Power) * (closer > 0 ? 1.02 : .98) : 0;
        }
    }

    /// <summary>Where two ranges meet. One that ends there adds nothing.</summary>
    static double Join(double a, double b) => Max(a, b, Math.Min(70, 2 * Math.Min(a, b)) + 1e-6);

    /// <summary>The land as the ranges lift it, before any water.</summary>
    double Lifted(Spot p, double shore)
    {
        double all = 0, best = 0;
        int range = -1;
        foreach (ref readonly var c in (Bounds.Contains(p.X, p.Y) ? _over[Square(p)] : _crests).AsSpan())
        {
            if (c.Range != range) { all = Join(all, best); (range, best) = (c.Range, 0); }
            var (d, t) = To(p, c.A, c.Way, c.Per);
            double s = 1 - d / (c.Wide + c.Dwide * t);
            if (s > 0) best = Math.Max(best, (c.Z + c.Dz * t) * Math.Pow(s, c.Power));
        }
        all = Join(all, best);
        // a volcano ends in a crater
        foreach (var r in Ranges) if (r.Power > 2) { double d = (p - r.Nodes[0].At).Length; if (d < 260) all -= 110 * Smooth(1 - d / 260); }
        return all + _low + (_inland - _low) * (1 - Math.Exp(-shore / 3500));
    }

    // ---------------------------------------------------------------- level 2: what the water cuts

    void Add(int river)
    {
        var r = Rivers[river];
        int n = r.Nodes.Length;
        for (int i = 0; i + 1 < n; i++)
        {
            Node a = r.Nodes[i], b = r.Nodes[i + 1];
            double Side(Node v) => v.Side > 0 ? v.Side : .3 + .42 * Smooth(v.Z / 320);
            double Bed(int k) => (r.From + (r.To - r.From) * k / (n - 1)) / 2;
            var way = b.At - a.At;
            _cuts.Add(new(river, a.At, way, 1 / Math.Max(way.X * way.X + way.Y * way.Y, 1e-9), a.Z, b.Z - a.Z, a.Wide, b.Wide - a.Wide, Side(a), Side(b) - Side(a), r.Level > 2 ? 18 : 70 + (a.Wide + b.Wide) * .3 * (1 - Smooth(a.Z / 90)), Bed(i), Bed(i + 1) - Bed(i)));
        }
    }

    static (double Z, double D, double Bed) Under(in Cut c, Spot p)
    {
        var (d, t) = To(p, c.A, c.Way, c.Per);
        double wide = c.Wide + c.Dwide * t, u = Math.Max(d - wide, 0);
        double side = c.Side + c.Dside * t, far = Math.Max(u - 110, 0);          // gentle at first in low land, but a brook in the plain is no reason for a mountain to be low
        return (c.Z + c.Dz * t + Math.Min(d, wide) * .006 + side * u * u / (u + c.Soft) + Math.Max(Steep - side, 0) * far * far / (far + 160), d, c.Bed + c.Dbed * t);
    }

    const double Steep = .8;

    int Square(Spot p) => Math.Clamp((int)((p.Y - Bounds.Y0) / Cell), 0, _ny - 1) * _nx + Math.Clamp((int)((p.X - Bounds.X0) / Cell), 0, _nx - 1);

    /// <summary>For every square of the land, the pieces that can be the lowest anywhere in it.</summary>
    void Index()
    {
        (_nx, _ny) = ((int)Math.Ceiling((Bounds.X1 - Bounds.X0) / Cell), (int)Math.Ceiling((Bounds.Y1 - Bounds.Y0) / Cell));
        _near = new Cut[_nx * _ny][];
        _shore = new (Spot, Spot)[_nx * _ny][];
        var shore = Coasts.SelectMany(c => c.Select((a, i) => (a, c[(i + 1) % c.Length]))).ToArray();
        var cuts = _cuts.ToArray();
        const double half = Cell * .7072;
        Parallel.For(0, _near.Length, q =>
        {
            var m = new Spot(Bounds.X0 + (q % _nx + .5) * Cell, Bounds.Y0 + (q / _nx + .5) * Cell);
            var low = new (double Low, double High)[cuts.Length];
            var top = new Dictionary<int, double>();
            for (int i = 0; i < cuts.Length; i++)
            {
                double z = Under(cuts[i], m).Z, reach = (Math.Max(Steep, Math.Max(cuts[i].Side, cuts[i].Side + cuts[i].Dside)) + .08) * half;
                low[i] = (z - reach, z + reach);
                top[cuts[i].River] = Math.Min(top.GetValueOrDefault(cuts[i].River, 1e9), z + reach);
            }
            // two rivers can meet softly, so the second lowest counts too
            double second = top.Values.Order().Skip(1).FirstOrDefault(1e9);
            _near[q] = cuts.Where((_, i) => low[i].Low < second + Meet).ToArray();
            double close = shore.Min(s => Off(m, s.a, s.Item2));
            _shore[q] = shore.Where(s => Off(m, s.a, s.Item2) < close + 2 * half).ToArray();
        });
        static double Off(Spot p, Spot a, Spot b) { var w = b - a; return To(p, a, w, 1 / Math.Max(w.X * w.X + w.Y * w.Y, 1e-9)).D; }
    }
    const double Meet = 14;

    /// <summary>Meters to the sea: below 0 in it.</summary>
    public double Shore(double x, double y)
    {
        var p = new Spot(x, y);
        double d = 1e9;
        foreach (var (a, b) in _shore[Square(p)]) { var w = b - a; d = Math.Min(d, To(p, a, w, 1 / Math.Max(w.X * w.X + w.Y * w.Y, 1e-9)).D); }
        bool land = false;
        foreach (var c in Coasts)
        {
            bool inside = false;
            for (int i = 0, k = c.Length - 1; i < c.Length; k = i++)
                if (c[i].Y > y != c[k].Y > y && x < (c[k].X - c[i].X) * (y - c[i].Y) / (c[k].Y - c[i].Y) + c[i].X) inside = !inside;
            land |= inside;
        }
        return land ? d : -d;
    }

    /// <summary>The ground of the land at a place, in meters over the sea.</summary>
    public double Height(double x, double y) => Ground(x, y, true).Z;

    /// <summary>What makes a place as high as it is: how high the ranges lift it, and the river that cuts it lowest.</summary>
    public string Why(double x, double y)
    {
        var p = new Spot(x, y);
        var c = _near[Square(p)].MinBy(c => Under(c, p).Z);
        var r = Rivers[c.River];
        return $"{Height(x, y):0} m: lifted to {Lifted(p, Shore(x, y)):0}, cut to {Under(c, p).Z:0} by {(r.Name == "" ? $"a ravine of level {r.Level} from {r.Nodes[0].At.X:0},{r.Nodes[0].At.Y:0},{r.Nodes[0].Z:0} to {r.Nodes[^1].At.X:0},{r.Nodes[^1].At.Y:0},{r.Nodes[^1].Z:0}" : r.Name)}, {Under(c, p).D:0} m away. {_near[Square(p)].Length} pieces near";
    }

    /// <summary>Also the water there: its level where a river or the sea covers the place, else far below. detail: with the small unevenness.</summary>
    public (double Z, double Water) Ground(double x, double y, bool detail)
    {
        var p = new Spot(x, y);
        double shore = Shore(x, y);
        if (shore <= 0) return (Math.Max(shore * .06, -40) - .5, 0);
        double lifted = Lifted(p, shore);
        // the two lowest valleys, of different rivers
        double first = 1e9, second = 1e9, off = 1e9, bed = 0;
        int river = -1;
        foreach (ref readonly var c in _near[Square(p)].AsSpan())
        {
            var (z, d, b) = Under(c, p);
            if (z < first) { if (c.River != river) second = first; (first, river, off, bed) = (z, c.River, d, b); }
            else if (c.River != river && z < second) second = z;
        }
        double cut = Min(first, second, Meet);
        double sea = shore < 400 ? .5 + 1.5 * shore * shore / (shore + 40) : 1e9;         // cliffs where hills reach the sea
        double ground = Min(Min(lifted, cut, 26), sea, 8);
        double steep = Smooth((ground - first) / 60);                                      // 0 on valley floors
        if (detail && steep > 0) ground += steep * (Noise(x / 170, y / 170) * 9 + Noise(x / 61 + 9.3, y / 61) * 4);
        if (_most > 2)
            foreach (var t in Towns)
            {
                double dx = Math.Max(Math.Max(t.Level.X0 - x, x - t.Level.X1), 0), dy = Math.Max(Math.Max(t.Level.Y0 - y, y - t.Level.Y1), 0);
                if (dx < Ramp && dy < Ramp) { double s = Smooth(Math.Sqrt(dx * dx + dy * dy) / Ramp); ground = t.Z + (ground - t.Z) * s; }
            }
        ground = Math.Max(ground, .6);
        if (off < bed * 1.6) { double water = ground; ground -= 2.5 * Smooth((bed * 1.6 - off) / (bed * .6)); return (ground, off < bed ? water - .6 : -1e9); }
        return (ground, -1e9);
    }
    const double Ramp = 170;

    static double Noise(double x, double y)
    {
        double fx = Math.Floor(x), fy = Math.Floor(y), u = x - fx, v = y - fy;
        u = u * u * (3 - 2 * u); v = v * v * (3 - 2 * v);
        static double At(double a, double b) { uint h = (uint)((int)a * 374761393 + (int)b * 668265263); h = (h ^ h >> 13) * 1274126177; return ((h ^ h >> 16) & 0xffff) / 32767.5 - 1; }
        double l = At(fx, fy) + (At(fx + 1, fy) - At(fx, fy)) * u, r = At(fx, fy + 1) + (At(fx + 1, fy + 1) - At(fx, fy + 1)) * u;
        return l + (r - l) * v;
    }

    // ---------------------------------------------------------------- the ravines: down from every crest, and up from every river

    /// <summary>
    /// Water from both sides of every crest. It runs down where the ground is steepest until it meets a river or an earlier ravine, so they join like
    /// the twigs of a tree. Its valley is deepest halfway down.
    /// </summary>
    void Gullies(double apart)
    {
        const double step = 40, meet = 55;
        var taken = new Dictionary<(int, int), List<(Spot At, double Z)>>();
        static (int, int) Key(Spot p) => ((int)Math.Floor(p.X / 100), (int)Math.Floor(p.Y / 100));
        double Lift(Spot p) => Lifted(p, Math.Max(Shore(p.X, p.Y), 0));
        (Spot At, double Z)? Meets(Spot p)
        {
            var (kx, ky) = Key(p);
            for (int a = -1; a <= 1; a++) for (int b = -1; b <= 1; b++)
                if (taken.TryGetValue((kx + a, ky + b), out var l)) foreach (var q in l) if ((q.At - p).Length < meet) return q;
            return null;
        }
        int turn = 0;
        foreach (var range in Ranges)
        {
            if (range.Power < 1) continue;                                  // a swell has no crest
            var starts = new List<(Spot At, Spot Way)>();
            if (range.Nodes.Length == 1) for (int i = 0; i < 22; i++) { var way = new Spot(Math.Cos(i * Math.Tau / 22 + .1), Math.Sin(i * Math.Tau / 22 + .1)); starts.Add((range.Nodes[0].At + way * (i % 2 * 330 + 540), way)); }
            double gone = apart * .4;
            for (int i = 0; i + 1 < range.Nodes.Length; i++)
            {
                var way = range.Nodes[i + 1].At - range.Nodes[i].At;
                for (; gone < way.Length; gone += apart * .5)
                {
                    var across = new Spot(-way.Y, way.X).Unit * (turn++ % 2 * 2 - 1);
                    starts.Add((range.Nodes[i].At + way.Unit * gone + across * (80 + turn * .618 % 1 * 90), across));
                }
                gone -= way.Length;
            }
            foreach (var (start, first) in starts)
            {
                if (!Around.Contains(start.X, start.Y) || Shore(start.X, start.Y) < 60 || Meets(start) != null) continue;
                var path = new List<Spot> { start };
                Spot p = start, heading = first;
                double end = double.NaN;
                for (int n = 0; n < 110; n++)
                {
                    const double e = 50;
                    var down = new Spot(Lift(p - new Spot(e, 0)) - Lift(p + new Spot(e, 0)), Lift(p - new Spot(0, e)) - Lift(p + new Spot(0, e)));
                    if (n > 4 && down.Length / (2 * e) < .035) break;                              // it seeps away on flat ground
                    double bend = Noise(p.X / 210 + 5.5, p.Y / 210) * .8;
                    heading = (heading * .9 + down.Unit * Math.Min(down.Length / 3, 1.2) + new Spot(-heading.Y, heading.X) * bend).Unit;
                    p += heading * step;
                    if (!Around.Contains(p.X, p.Y)) break;
                    if (Shore(p.X, p.Y) < 15) { end = 1; path.Add(p); break; }
                    if (Meets(p) is { } other) { end = other.Z; path.Add(other.At); break; }
                    path.Add(p);
                    // on the flat ground of a river
                    double z = double.NaN, low = 1e9;
                    foreach (ref readonly var c in _near[Square(p)].AsSpan()) if (Under(c, p) is var u && u.Z < low) { low = u.Z; z = To(p, c.A, c.Way, c.Per) is var o && o.D < c.Wide + c.Dwide * o.T + 25 ? u.Z : double.NaN; }
                    if (!double.IsNaN(z)) { end = z; break; }
                }
                if (path.Count < 5) continue;
                double head = Lift(start) - 10;
                if (double.IsNaN(end)) end = Math.Min(Lift(path[^1]) - 4, head);
                if (head - end < 14) continue;
                var nodes = new List<Node>();
                double last = head;
                for (int i = 0; i < path.Count; i++)
                {
                    last = i == path.Count - 1 ? Math.Min(end, last) : Math.Clamp(end + (head - end) * Math.Pow(Math.Clamp((Lift(path[i]) - end) / (head - end), 0, 1), 1.75), end, last);
                    nodes.Add(new(path[i], last, 12.0 * i / path.Count));
                    if (!taken.TryGetValue(Key(path[i]), out var l)) taken[Key(path[i])] = l = new();
                    l.Add((path[i], last));
                }
                Rivers.Add(new("", "", 3, 1.5, 5, nodes.ToArray()));
                Add(Rivers.Count - 1);
            }
        }
    }
    /// <summary>
    /// Side valleys, on both sides of every river there is so far. Each climbs where the ground is steepest until shortly before the crest, and ends
    /// where it would come close to another one. It rises slowly at first and steeply at its head, as water makes it.
    /// </summary>
    Rect Around => Bounds.Grow(1800);
    void Ravines(double apart, double shortest, int level)
    {
        double step = level == 3 ? 45 : 30, room = apart * .62;
        var taken = new Dictionary<(int, int), List<(Spot At, int River)>>();
        (int, int) Key(Spot p) => ((int)Math.Floor(p.X / 200), (int)Math.Floor(p.Y / 200));
        void Take(Spot p, int river) { if (!taken.TryGetValue(Key(p), out var l)) taken[Key(p)] = l = new(); l.Add((p, river)); }
        for (int i = 0; i < Rivers.Count; i++)
            for (int k = 0; k + 1 < Rivers[i].Nodes.Length; k++)
            {
                Spot a = Rivers[i].Nodes[k].At, way = Rivers[i].Nodes[k + 1].At - a;
                for (double s = 0; s < way.Length; s += 25) Take(a + way.Unit * s, i);
            }
        bool Free(Spot p, int parent, double reach)
        {
            var (kx, ky) = Key(p);
            for (int a = -1; a <= 1; a++) for (int b = -1; b <= 1; b++)
                if (taken.TryGetValue((kx + a, ky + b), out var l)) foreach (var (q, r) in l) if ((q - p).Length < (r == parent ? reach * .4 : reach)) return false;
            return true;
        }
        double Lift(Spot p) => Lifted(p, Math.Max(Shore(p.X, p.Y), 0));
        int parents = Rivers.Count;
        for (int i = -1; i < parents; i++)
        {
            // the first is the coast: valleys come down to it too
            var parent = i >= 0 ? Rivers[i] : new River("", "", 0, 0, 0, Coasts[0][..^2].Select(p => new Node(p, 1, 0)).ToArray());
            double gone = apart * (.35 + .5 * (i * .618 % 1));
            int side = i < 0 || i % 2 != 0 ? 1 : -1;
            for (int k = 0; k + 1 < parent.Nodes.Length; k++)
            {
                Node a = parent.Nodes[k], b = parent.Nodes[k + 1];
                var way = b.At - a.At;
                double length = way.Length;
                for (; gone < length; gone += i < 0 ? apart * 1.4 : apart / 2, side = i < 0 ? 1 : -side)
                {
                    double t = gone / length, wide = a.Wide + (b.Wide - a.Wide) * t, z0 = a.Z + (b.Z - a.Z) * t + wide * .006;
                    var across = new Spot(-way.Y, way.X).Unit * side;
                    var p = a.At + way * t + across * (wide + 20);
                    var mouth = p;
                    if (!Around.Contains(p.X, p.Y) || !Free(p, i, wide + 20 > room ? room : 0)) continue;
                    var path = new List<Spot> { p };
                    var heading = across;
                    double at = Lift(p), from = at;
                    for (int n = 0; n < 90; n++)
                    {
                        const double e = 60;
                        var up = new Spot(Lift(p + new Spot(e, 0)) - Lift(p - new Spot(e, 0)), Lift(p + new Spot(0, e)) - Lift(p - new Spot(0, e)));
                        if (up.Length / (2 * e) < .02) up = heading * .02;
                        double bend = Noise(p.X / 230 + level * 7.7, p.Y / 230) * .75;
                        heading = (heading * 1.1 + up.Unit + new Spot(-heading.Y, heading.X) * bend).Unit;
                        var q = p + heading * step;
                        double h = Lift(q);
                        if (h < at - .3 && (at > from + 25 || h < from - 12) || !Around.Contains(q.X, q.Y) || n > 4 && Shore(q.X, q.Y) < 90 || n > 2 && !Free(q, i, room)) break;
                        (p, at) = (q, h);
                        path.Add(p);
                    }
                    int keep = (int)(path.Count * .86);
                    if (keep * step < shortest) continue;
                    path = path.Take(keep).ToList();
                    double head = Lift(path[^1]) - (level == 3 ? 14 : 8);
                    if (head - z0 < (level == 3 ? 28 : 18)) continue;
                    // Deepest halfway up. From the head down, every second point.
                    double last = head;
                    var nodes = new List<Node>();
                    for (int n = path.Count - 1; ; n = Math.Max(n - 2, 0))
                    {
                        double s = (double)n / (path.Count - 1);
                        last = Math.Min(last, z0 + (head - z0) * Math.Pow(Math.Clamp((Lift(path[n]) - z0) / (head - z0), 0, 1), level == 3 ? 1.75 : 1.45));
                        nodes.Add(new(path[n], last, (1 - s) * (level == 3 ? 12 : 3)));
                        if (n == 0) break;
                    }
                    if (wide > 40 && level == 3) nodes.Add(new(a.At + way * Math.Min(t + 60 / length, 1), a.Z + (b.Z - a.Z) * t, 0));           // across the valley floor to the river
                    Rivers.Add(new("", "", level, 1.5, level == 3 ? 5 : 3, nodes.ToArray()));
                    foreach (var q in path) Take(q, Rivers.Count - 1);
                    Add(Rivers.Count - 1);
                }
                gone -= length;
            }
        }
    }
}
