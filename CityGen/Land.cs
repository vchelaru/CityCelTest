using System.Buffers;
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
public sealed partial class Land
{
    public readonly record struct Node(Spot At, double Z, double Wide, double Side = 0);
    /// <summary>Running water, from its source down. Level: 1 the main rivers, 2 the valleys, 3 and 4 the ravines, which follow from the others.</summary>
    public sealed record River(string Name, string Title, int Level, double From, double To, Node[] Nodes);
    /// <summary>A crest line. Wide of a node: how far from it the slopes end. Power: how hollow they are.</summary>
    public sealed record Range(string Name, string Title, double Power, Node[] Nodes);
    /// <summary>Slope: how far around its level ground the land goes up or down to it.</summary>
    public sealed record Town(string Name, string Title, Spot At, double Z, Rect Level, double Slope = 170);
    /// <summary>Within: how far a road may go to either side of the straight way to that point.</summary>
    /// <summary>Lanes: each way. Wide: one of them, in meters. A freeway has a shape of its own, see FreewayShape.</summary>
    public sealed record RoadPlan(string Name, string Title, string Kind, double Grade, (Spot At, string How, double Within)[] Through, int Lanes = 1, double Wide = 3.6)
    {
        /// <summary>Half the road surface.</summary>
        public double Half => Kind == "freeway" ? FreewayShape.Half : Lanes * Wide + FreewayShape.Edge;
    }
    /// <summary>Still water. Edge: a ring around it.</summary>
    public sealed record Lake(string Name, string Title, double Z, Spot[] Edge);
    public sealed record Mark(string Kind, string Name, string Title, Spot At, Spot To);

    public readonly List<River> Rivers = new();
    public readonly List<Range> Ranges = new();
    public readonly List<Lake> Lakes = new();
    /// <summary>Even slopes, as old landslides leave them: from a place and its height down to another, and half their width.</summary>
    public readonly List<(Spot A, double Za, Spot B, double Zb, double Half)> Slopes = new();
    /// <summary>What stands by itself on the land, and which way it faces, as a Piece turns. Yard: nothing else grows so near.
    /// Road: beside which one, S meters along it, on its left (1) or right (-1). Where that is, and its turn, only Region.Stands knows, because the way of a road follows from the towns too.</summary>
    public sealed record Stand(string What, Spot At, int Turn, double Yard, int Line, string Road = "", double S = 0, int Side = 0);
    /// <summary>As land.txt has them.</summary>
    public readonly List<Stand> Stands = new();
    public readonly List<Town> Towns = new();
    public readonly List<RoadPlan> Roads = new();
    public readonly List<Mark> Marks = new();
    /// <summary>The sort of the trees along a road, by its name.</summary>
    public readonly Dictionary<string, (string Sort, double From, double To)> Rows = new();
    public readonly List<Spot[]> Coasts = new();                       // rings of land
    public readonly Rect Bounds = new(-9500, -6500, 7500, 8500);
    readonly double _low, _inland;
    double[] _ravines = [];
    (Spot At, double Reach, double Flat)[] _summits = [];

    /// <summary>One piece of a river's course, or of the coast, with what it does to the ground beside it.</summary>
    readonly record struct Cut(int River, Spot A, Spot Way, double Per, double Z, double Dz, double Wide, double Dwide, double Side, double Dside, double Soft, double Bed, double Dbed);
    readonly List<Cut> _cuts = new();
    const double Cell = 50;
    // of each square, made when somebody asks for it first
    int[]?[] _near = [], _nearLarge = [];                               // numbers of _cutsNow: the same pieces are near many squares, and copies of them took 108 MB
    (Spot A, Spot B)[]?[] _shore = [], _shoreLarge = [];
    Cut[] _cutsNow = [];
    int[] _cutsAll = [];
    (Spot A, Spot B)[] _shoreAll = [];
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
                    case "island": Coasts.Add(Round(Wind(w.Skip(1).Append(w[1]).Select(p => new Node(At(p), 0, 0)).ToArray(), .16, 0, 60)).Select(p => p.At).ToArray()); break;
                    case "plain": (_low, _inland) = (Number(w[1]), Number(w[2])); break;
                    case "range": Ranges.Add(new(w[1], w[2], 1.45, Wind(w.Skip(3).Select(Point).ToArray(), .2, .17, 230))); break;
                    case "swell": Ranges.Add(new(w[1], w[2], .7, w.Skip(3).Select(Point).ToArray())); break;
                    case "table": Ranges.Add(new(w[1], w[2], .16, w.Skip(3).Select(Point).ToArray())); break;
                    case "lake": Lakes.Add(new(w[1], w[2], Number(w[3]), Round(Round(w.Skip(4).Select(p => new Node(At(p), 0, 0)).ToArray(), true), true).Select(p => p.At).ToArray())); break;
                    case "volcano": Ranges.Add(new(w[1], w[2], 2.5, w.Skip(3).Select(Point).ToArray())); break;
                    case "river" or "stream":
                        var wide = w[3].Split('-');
                        int arrow = Array.IndexOf(w, "->");
                        var nodes = w[4..(arrow < 0 ? w.Length : arrow)].Select(Point).ToArray();
                        if (arrow > 0)
                        {
                            // on to the closest place of a larger river that lies lower
                            var into = Rivers.Find(r => r.Name == w[arrow + 1]) ?? throw new FormatException($"there is no river {w[arrow + 1]} above this line");
                            var end = nodes[^1];
                            var to = into.Nodes.Where(n => n.Z <= end.Z).MinBy(n => (n.At - (end.At + (end.At - nodes[^2].At) * .3)).Length);
                            if (to.At == default) throw new FormatException($"{w[1]} ends lower than {into.Name}");
                            nodes = [.. nodes, new(to.At, to.Z, end.Wide)];
                        }
                        for (int i = 1; i < nodes.Length; i++) if (nodes[i].Z > nodes[i - 1].Z) throw new FormatException($"{w[1]} runs uphill at its point {i + 1}");
                        Rivers.Add(new(w[1], w[2], w[0] == "river" ? 1 : 2, Number(wide[0]), Number(wide[1]), Round(Round(Wind(nodes, w[0] == "river" ? .2 : .26, 0, 190)))));
                        break;
                    case "ravines": _ravines = w.Skip(1).Select(Number).ToArray(); break;
                    case "town":
                        var (a, b) = (At(w[5]), At(w[6]));
                        var at = At(w[3]);
                        Towns.Add(new(w[1], w[2], at, Number(w[4]), new(at.X + a.X, at.Y + a.Y, at.X + b.X, at.Y + b.Y)));
                        if (w.Length > 7) Towns[^1] = Towns[^1] with { Slope = w[7].StartsWith("slope=") ? Number(w[7][6..]) : throw new FormatException($"'{w[7]}' is not slope=<m>") };
                        break;
                    case "slope": Slopes.Add((At(w[3]), Number(w[4]), At(w[6]), Number(w[7]), Number(w[8]))); break;
                    case "road":
                        var through = new List<(Spot, string, double)>();
                        double within = 900, lane = 3.6;
                        int lanes = w[3] == "freeway" ? 2 : 1;
                        string how = "";
                        foreach (var p in w.Skip(5))
                            if (p is "bridge" or "tunnel" or "hairpins") how = p;
                            else if (p.StartsWith("within=")) within = Number(p[7..]);
                            else if (p.StartsWith("lanes=")) lanes = p[6..] is "1" or "2" ? p[6] - '0' : throw new FormatException($"'{p}': a road has 1 or 2 lanes each way");
                            else if (p.StartsWith("lane=")) lane = Number(p[5..]);
                            else if (p != "->") { through.Add((At(p), how, within)); how = ""; }
                        Roads.Add(new(w[1], w[2], w[3], Number(w[4]) / 100, through.ToArray(), lanes, lane));
                        break;
                    case "trees":
                        if (!Roads.Exists(r => r.Name == w[1])) throw new FormatException($"there is no road {w[1]} above this line");
                        if (!Plan.TreeTypes.Append("cedars").Contains(w[2])) throw new FormatException($"'{w[2]}' is not a sort of trees: there are {string.Join(", ", Plan.TreeTypes)} and cedars");
                        double begins = 0, ends = 1e9;
                        foreach (var p in w.Skip(3))
                            if (p.StartsWith("from=")) begins = Number(p[5..]);
                            else if (p.StartsWith("to=")) ends = Number(p[3..]);
                            else throw new FormatException($"'{p}' is not from=<m> or to=<m>");
                        if (!Rows.TryAdd(w[1], (w[2], begins, ends))) throw new FormatException($"{w[1]} has trees already: a road has one trees line");
                        break;
                    case "stands":
                        double yard = w[1] switch { "farm" => 17, "grove" or "shrine" => 23, "teahouse" => 12, "wayside" => 6, "hamlet" => 24, "torii" or "tree" => 9, "castle" => 60, _ => throw new FormatException($"'{w[1]}' can't stand on the land by itself: there are farm, hamlet, teahouse, grove, shrine, wayside, tree, torii and castle") };
                        if (w.Length < 3 || w[2] != "on") { Stands.Add(new(w[1], At(w[2]), w.Length > 3 ? (int)Number(w[3]) : 0, yard, n)); break; }
                        if (w.Length != 7 || w[4] != "at" || w[6] is not ("left" or "right") || !double.TryParse(w[5], CultureInfo.InvariantCulture, out double along) || along < 0) throw new FormatException($"beside a road it is: stands {w[1]} on <road> at <m> <left|right>");
                        if (!Roads.Exists(r => r.Name == w[3])) throw new FormatException($"there is no road {w[3]} above this line");
                        Stands.Add(new(w[1], default, 0, yard, n, w[3], along, w[6] == "left" ? 1 : -1));
                        break;
                    case "view": Marks.Add(new(w[0], w[1], w[2], At(w[3]), At(w[4]))); break;
                    case "peak" or "pass" or "place": Marks.Add(new(w[0], w[1], w[2], At(w[3]), default)); break;
                    case "onward": Marks.Add(new(w[0], w[1].Replace('_', ' '), "", At(w[2]), new(Number(w[3]), 0))); break;
                    default: throw new FormatException($"'{w[0]}' is not a kind of line");
                }
            }
            catch (Exception e) when (e is FormatException or IndexOutOfRangeException) { throw new FormatException($"land.txt, line {n}: {e.Message}"); }
        }
        if (most < 2) { Rivers.RemoveAll(r => r.Level > 1); Lakes.Clear(); }
        for (int i = 0; i < Rivers.Count; i++) Add(i);
        // the summits that have a name stay as high as the ranges make them
        _summits = Marks.Where(m => m.Kind == "peak").Select(m => Ranges.Exists(r => r.Power > 2 && (r.Nodes[0].At - m.At).Length < 50) ? (m.At, 900.0, 420.0) : (m.At, 600.0, 0.0)).ToArray();
        Index();
        Lift();
        if (most < 2) return;
        Made = string.Join('\0', new[] { "Land.cs", "LandWater.cs", "LandRoads.cs", "Landscape.cs", "Curve.cs" }.Select(f => Kept.Source(typeof(Land).Assembly, f)).Prepend(text));
        int known = Rivers.Count, cuts = _cuts.Count;
        var ravines = Kept.Get("ravines", [Made, most.ToString()], () =>
        {
            Ravines();
            return Kept.Bytes(w =>
            {
                foreach (var r in Rivers.Skip(known))
                {
                    w.Write((byte)r.Level); w.Write((float)r.To); w.Write((ushort)r.Nodes.Length);
                    foreach (var v in r.Nodes) { w.Write((float)v.At.X); w.Write((float)v.At.Y); w.Write((float)v.Z); w.Write((float)v.Wide); }
                }
            });
        });
        // also after they were made: the land is the same either way
        Rivers.RemoveRange(known, Rivers.Count - known);
        _cuts.RemoveRange(cuts, _cuts.Count - cuts);
        using var read = new BinaryReader(new MemoryStream(ravines));
        while (read.BaseStream.Position < read.BaseStream.Length)
        {
            var (level, to, nodes) = (read.ReadByte(), read.ReadSingle(), new Node[read.ReadUInt16()]);
            for (int i = 0; i < nodes.Length; i++) nodes[i] = new(new(read.ReadSingle(), read.ReadSingle()), read.ReadSingle(), read.ReadSingle());
            Rivers.Add(new("", "", level, 1.5, to, nodes));
            Add(Rivers.Count - 1);
        }
        Index();
        Pour();
    }

    /// <summary>The text and the source files that this land and its roads follow from.</summary>
    public string Made { get; } = "";

    void Ravines()
    {
        Drain(Heads(_ravines[0]), 3, 1.65, 34, 60, 500);
        Drain(Scattered(_ravines[1], 170), 3, 1.45, 12, 24, 230);
        Drain(Scattered(_ravines[2], 75), 4, 1.35, 3, 12, 130);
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
    static Node[] Round(Node[] line, bool ring = false)
    {
        if (ring) return line.SelectMany((a, i) => { var b = line[(i + 1) % line.Length]; return new[] { a with { At = a.At + (b.At - a.At) * .25 }, a with { At = a.At + (b.At - a.At) * .75 } }; }).ToArray();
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
    Crest[]?[] _over = [], _overLarge = [];

    void Lift()
    {
        _crests = Ranges.SelectMany((r, n) => Enumerable.Range(0, Math.Max(r.Nodes.Length - 1, 1)).Select(i =>
        {
            Node a = r.Nodes[i], b = r.Nodes[Math.Min(i + 1, r.Nodes.Length - 1)];
            var way = b.At - a.At;
            return new Crest(n, r.Power, a.At, way, 1 / Math.Max(way.X * way.X + way.Y * way.Y, 1e-9), a.Z, b.Z - a.Z, a.Wide, b.Wide - a.Wide);
        })).ToArray();
        (_over, _overLarge) = (new Crest[]?[_nx * _ny], new Crest[]?[_lx * _ly]);
    }

    Crest[] Crests(int q) => _over[q] ??= Highest(_overLarge[Larger(q)] ??= Highest(_crests, MiddleOf(Larger(q)), Cell * Large * .71), Middle(q), Cell * .71);

    /// <summary>Of each range, the pieces that reach into a square and can be its highest there. half: from its middle to a corner.</summary>
    static Crest[] Highest(Crest[] crests, Spot m, double half)
    {
        return crests.GroupBy(c => c.Range).SelectMany(g =>
        {
            var all = g.Select(c => (C: c, Low: Of(c, m, -half), High: Of(c, m, half))).ToArray();
            double low = all.Max(c => c.Low);
            return all.Where(c => c.High > 0 && c.High >= low).Select(c => c.C);
        }).ToArray();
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
        foreach (ref readonly var c in (Around.Contains(p.X, p.Y) ? Crests(Square(p)) : _crests).AsSpan())
        {
            if (c.Range != range) { all = Join(all, best); (range, best) = (c.Range, 0); }
            var (d, t) = To(p, c.A, c.Way, c.Per);
            double s = 1 - d / (c.Wide + c.Dwide * t);
            if (s > 0) best = Math.Max(best, (c.Z + c.Dz * t) * Math.Pow(s, c.Power));
        }
        all = Join(all, best);
        // a volcano ends in a crater
        foreach (var r in Ranges) if (r.Power > 2) { double d = (p - r.Nodes[0].At).Length; if (d < 300) all -= .97 * (300 - d) + 70 * Smooth(1 - d / 300); }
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
            _cuts.Add(new(river, a.At, way, 1 / Math.Max(way.X * way.X + way.Y * way.Y, 1e-9), a.Z, b.Z - a.Z, a.Wide, b.Wide - a.Wide, Side(a), Side(b) - Side(a), r.Level > 2 || Side(a) + Side(b) > 2.3 ? 18 : 70 + (a.Wide + b.Wide) * .3 * (1 - Smooth(a.Z / 90)), Bed(i), Bed(i + 1) - Bed(i)));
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

    int Square(Spot p) => Math.Clamp((int)((p.Y - Around.Y0) / Cell), 0, _ny - 1) * _nx + Math.Clamp((int)((p.X - Around.X0) / Cell), 0, _nx - 1);
    Spot Middle(int square) => new(Around.X0 + (square % _nx + .5) * Cell, Around.Y0 + (square / _nx + .5) * Cell);

    // the same for squares of squares, so that few pieces are left to look at for a small one
    const int Large = 8;
    int _lx, _ly;
    int Larger(int q) => q / _nx / Large * _lx + q % _nx / Large;
    Spot MiddleOf(int large) => new(Around.X0 + (large % _lx + .5) * Cell * Large, Around.Y0 + (large / _lx + .5) * Cell * Large);

    /// <summary>Starts anew with the pieces that there are.</summary>
    void Index()
    {
        (_nx, _ny) = ((int)Math.Ceiling((Around.X1 - Around.X0) / Cell), (int)Math.Ceiling((Around.Y1 - Around.Y0) / Cell));
        (_lx, _ly) = ((_nx + Large - 1) / Large, (_ny + Large - 1) / Large);
        (_near, _nearLarge) = (new int[]?[_nx * _ny], new int[]?[_lx * _ly]);
        _cutsNow = _cuts.ToArray();
        _cutsAll = Enumerable.Range(0, _cutsNow.Length).ToArray();
        if (_shoreAll.Length > 0) return;
        _shoreAll = Coasts.SelectMany(c => c.Select((a, i) => (a, c[(i + 1) % c.Length]))).ToArray();
        (_shore, _shoreLarge) = (new (Spot, Spot)[]?[_nx * _ny], new (Spot, Spot)[]?[_lx * _ly]);
    }

    /// <summary>The pieces of coast that can be the closest anywhere in a square.</summary>
    (Spot A, Spot B)[] Shores(int q)
    {
        const double half = Cell * .7072;
        return _shore[q] ??= Closest(_shoreLarge[Larger(q)] ??= Closest(_shoreAll, MiddleOf(Larger(q)), half * Large), Middle(q), half);
        static (Spot A, Spot B)[] Closest((Spot A, Spot B)[] shore, Spot m, double half)
        {
            double close = shore.Min(s => Off(m, s.A, s.B));
            return shore.Where(s => Off(m, s.A, s.B) < close + 2 * half).ToArray();
        }
        static double Off(Spot p, Spot a, Spot b) { var w = b - a; return To(p, a, w, 1 / Math.Max(w.X * w.X + w.Y * w.Y, 1e-9)).D; }
    }

    /// <summary>The pieces that can be the lowest anywhere in a square.</summary>
    Some Cuts(int q)
    {
        const double half = Cell * .7072;
        return new(_cutsNow, _near[q] ??= Lowest(_nearLarge[Larger(q)] ??= Lowest(_cutsAll, MiddleOf(Larger(q)), half * Large), Middle(q), half));
        // for thousands of squares while the city loads. Plain loops: in a browser LINQ over such structs is interpreted, many times slower
        int[] Lowest(int[] cuts, Spot m, double half)
        {
            var low = ArrayPool<double>.Shared.Rent(cuts.Length);           // new ones came to 600 MB while the city loads
            Span<double> top = stackalloc double[Rivers.Count];
            top.Fill(1e9);
            for (int i = 0; i < cuts.Length; i++)
            {
                ref readonly var c = ref _cutsNow[cuts[i]];
                double z = Under(c, m).Z, reach = (Math.Max(Steep, Math.Max(c.Side, c.Side + c.Dside)) + .08) * half;
                low[i] = z - reach;
                top[c.River] = Math.Min(top[c.River], z + reach);
            }
            // two rivers can meet softly, so the second lowest counts too
            double first = 1e9, second = 1e9;
            foreach (double z in top) if (z < first) (first, second) = (z, first); else if (z < second) second = z;
            int n = 0;
            for (int i = 0; i < cuts.Length; i++) if (low[i] < second + Meet) n++;
            var found = new int[n];
            for (int i = cuts.Length - 1; i >= 0; i--) if (low[i] < second + Meet) found[--n] = cuts[i];
            ArrayPool<double>.Shared.Return(low);
            return found;
        }
    }
    /// <summary>Some of the pieces, for foreach.</summary>
    readonly struct Some(Cut[] all, int[] at)
    {
        public int Length => at.Length;
        public Each GetEnumerator() => new(all, at);
        public struct Each(Cut[] all, int[] at)
        {
            int _i = -1;
            public readonly ref readonly Cut Current => ref all[at[_i]];
            public bool MoveNext() => ++_i < at.Length;
        }
    }
    const double Meet = 14;

    /// <summary>Meters to the sea: below 0 in it.</summary>
    public double Shore(double x, double y)
    {
        var p = new Spot(x, y);
        double d = 1e9;
        foreach (var (a, b) in Shores(Square(p))) { var w = b - a; d = Math.Min(d, To(p, a, w, 1 / Math.Max(w.X * w.X + w.Y * w.Y, 1e-9)).D); }
        bool land = false;
        foreach (var c in Coasts)
        {
            land |= Inside(c, x, y);
        }
        d = land ? d : -d;
        // small coves and points, but not at the quays of a town
        if (Math.Abs(d) > 150) return d;
        double calm = 1;
        foreach (var t in Towns) calm = Math.Min(calm, Smooth(((t.At - p).Length - 280) / 200));
        return d + calm * (1 - Math.Abs(d) / 150) * (Noise(x / 75 + 4, y / 75) * 15 + Noise(x / 27, y / 27 + 8) * 6);
    }

    static bool Inside(Spot[] ring, double x, double y)
    {
        bool inside = false;
        for (int i = 0, k = ring.Length - 1; i < ring.Length; k = i++)
            if (ring[i].Y > y != ring[k].Y > y && x < (ring[k].X - ring[i].X) * (y - ring[i].Y) / (ring[k].Y - ring[i].Y) + ring[i].X) inside = !inside;
        return inside;
    }

    /// <summary>The ground of the land at a place, in meters over the sea.</summary>
    public double Height(double x, double y) => Ground(x, y, true).Z;

    /// <summary>What makes a place as high as it is: how high the ranges lift it, and the river that cuts it lowest.</summary>
    public string Why(double x, double y)
    {
        var p = new Spot(x, y);
        Cut c = default;
        double low = double.MaxValue;
        foreach (ref readonly var o in Cuts(Square(p))) if (Under(o, p).Z is var z && z < low) (c, low) = (o, z);
        var r = Rivers[c.River];
        return $"{Height(x, y):0} m: lifted to {Lifted(p, Shore(x, y)):0}, cut to {Under(c, p).Z:0} by {(r.Name == "" ? $"a ravine of level {r.Level} from {r.Nodes[0].At.X:0},{r.Nodes[0].At.Y:0},{r.Nodes[0].Z:0} to {r.Nodes[^1].At.X:0},{r.Nodes[^1].At.Y:0},{r.Nodes[^1].Z:0}" : r.Name)}, {Under(c, p).D:0} m away. {Cuts(Square(p)).Length} pieces near";
    }

    /// <summary>Also the water there: its level where a river or the sea covers the place, else far below. detail: with the small unevenness. For laying roads; what is drawn is Shaped.</summary>
    public (double Z, double Water) Ground(double x, double y, bool detail)
    {
        var (ground, water, off, bed) = Dry(x, y, detail);
        if (water > -1e8) return (ground, water);
        if (off < bed * 1.6) { water = ground; ground -= Math.Min(bed * .7, 2.5) * Smooth((bed * 1.6 - off) / (bed * .6)); return (ground, off < bed && bed > 1.6 ? water - Math.Min(bed * .2, .6) : -1e9); }
        return (ground, -1e9);
    }

    /// <summary>The ground without the beds of the rivers, the level of the sea or of a lake there, and meters to the middle of the closest river and half its width.</summary>
    (double Z, double Water, double Off, double Bed) Dry(double x, double y, bool detail)
    {
        var p = new Spot(x, y);
        double shore = Shore(x, y);
        if (shore <= 0) return (Math.Max(shore * .06, -40) - .5, 0, 1e9, 1);
        double lifted = Lifted(p, shore);
        // the two lowest valleys, of different rivers
        double first = 1e9, second = 1e9, off = 1e9, bed = 1;
        int river = -1;
        foreach (ref readonly var c in Cuts(Square(p)))
        {
            var (z, d, b) = Under(c, p);
            if (z < first) { if (c.River != river) second = first; (first, river) = (z, c.River); }
            else if (c.River != river && z < second) second = z;
            if (d / b < off / bed) (off, bed) = (d, b);
        }
        double cut = Min(first, second, Meet);
        double back = Math.Max(shore - 38, 0), sea = shore < 400 ? 2 + shore * .04 + 1.6 * back * back / (back + 12) : 1e9;         // cliffs behind a narrow shore where hills reach the sea
        double ground = Min(Min(lifted, cut, 26), sea, 8);
        foreach (var (at, reach, flat) in _summits)
        {
            double d = (p - at).Length;
            if (d < reach) ground = Max(ground, lifted - (flat > 0 ? .4 : .55) * Math.Max(d - flat, 0) - 260 * Math.Pow(d / reach, 4), 12);
        }
        double steep = Smooth((ground - first) / 60);                                      // 0 on valley floors
        if (detail && steep > 0) ground += steep * (Noise(x / 170, y / 170) * 9 + Noise(x / 61 + 9.3, y / 61) * 4);
        foreach (var (a, za, b, zb, wide) in Slopes)
        {
            if (_most < 2) break;
            var way = b - a;
            var q = p - a;
            double length = way.Length, along = (q.X * way.X + q.Y * way.Y) / length, aside = Math.Abs(q.X * way.Y - q.Y * way.X) / length, beyond = Math.Max(Math.Max(-along, along - length), 0);
            double far = Math.Sqrt(Math.Pow(Math.Max(aside - wide, 0), 2) + beyond * beyond * 2.2);
            if (far >= 170) continue;
            ground += (za + (zb - za) * Math.Clamp(along / length, -.05, 1.05) + Noise(x / 130, y / 130) * 4 - ground) * (1 - Smooth(far / 170));
        }
        if (_most > 2)
            foreach (var t in Towns)
            {
                double beside = Beside(t.Level, x, y);
                if (beside >= t.Slope) continue;
                double keeps = Smooth(beside / t.Slope);
                // it runs out before the level ground of a town that is so close
                foreach (var o in Towns)
                    if (o != t && t.Level.Grow(t.Slope).Overlaps(o.Level) && Beside(o.Level, x, y) is var other) keeps = 1 - (1 - keeps) * Smooth(other / Math.Max(other + beside, 1e-9));
                ground = t.Z + (ground - t.Z) * keeps;
            }
        ground = Math.Max(ground, .6);
        foreach (var lake in Lakes)
        {
            if (Math.Abs(lake.Edge[0].X - x) > 1500 || Math.Abs(lake.Edge[0].Y - y) > 1500 || ground > lake.Z + 12) continue;
            if (Inside(lake.Edge, x, y)) return (Math.Min(ground, lake.Z - 1.5), lake.Z, off, bed);
        }
        return (ground, -1e9, off, bed);
    }

    /// <summary>Meters from a rectangle, 0 in it.</summary>
    static double Beside(Rect r, double x, double y)
    {
        double dx = Math.Max(Math.Max(r.X0 - x, x - r.X1), 0), dy = Math.Max(Math.Max(r.Y0 - y, y - r.Y1), 0);
        return Math.Sqrt(dx * dx + dy * dy);
    }

    static double Noise(double x, double y)
    {
        double fx = Math.Floor(x), fy = Math.Floor(y), u = x - fx, v = y - fy;
        u = u * u * (3 - 2 * u); v = v * v * (3 - 2 * v);
        static double At(double a, double b) { uint h = (uint)((int)a * 374761393 + (int)b * 668265263); h = (h ^ h >> 13) * 1274126177; return ((h ^ h >> 16) & 0xffff) / 32767.5 - 1; }
        double l = At(fx, fy) + (At(fx + 1, fy) - At(fx, fy)) * u, r = At(fx, fy + 1) + (At(fx + 1, fy + 1) - At(fx, fy + 1)) * u;
        return l + (r - l) * v;
    }

    // ---------------------------------------------------------------- the ravines, from the large to the small: water runs down over the ground as it is so far

    Rect Around => Bounds.Grow(1800);

    /// <summary>The ground without its smallest parts, as far as it is made.</summary>
    double Rough(Spot p)
    {
        double low = 1e9;
        foreach (ref readonly var c in Cuts(Square(p))) low = Math.Min(low, Under(c, p).Z);
        return Min(Lifted(p, Math.Max(Shore(p.X, p.Y), 0)), low, 26);
    }

    /// <summary>Near a summit that has a name the valleys are shallow, and most of all on a volcano, whose cone is younger than they are.</summary>
    double Weak(Spot p)
    {
        double weak = 1;
        foreach (var (at, reach, flat) in _summits) weak = Math.Min(weak, .15 + .85 * Smooth((p - at).Length / (flat > 0 ? 2800 : 800)));
        return weak;
    }

    static double Chance(double a, double b) => Noise(Math.Floor(a) * 1.0 + 17, Math.Floor(b) * 1.0 + 5) * .5 + .5;

    /// <summary>Where the large side valleys begin: below the saddles of the crests, at uneven distances.</summary>
    List<Spot> Heads(double apart)
    {
        var heads = new List<Spot>();
        int n = 0;
        foreach (var range in Ranges)
        {
            if (range.Power < 1) continue;
            if (range.Nodes.Length == 1)
            {
                if (range.Nodes[0].Wide < 2000) continue;
                for (int i = 0; i < 9; i++) { double a = (i + Chance(i, 3) * .7) * Math.Tau / 9; heads.Add(range.Nodes[0].At + new Spot(Math.Cos(a), Math.Sin(a)) * (420 + 260 * Chance(i, 8))); }
                continue;
            }
            double gone = apart * .3;
            for (int i = 0; i + 1 < range.Nodes.Length; i++)
            {
                var way = range.Nodes[i + 1].At - range.Nodes[i].At;
                for (; gone < way.Length; gone += apart * (.25 + .6 * Chance(n, 1)))
                    heads.Add(range.Nodes[i].At + way.Unit * gone + new Spot(-way.Y, way.X).Unit * ((n++ % 2 * 2 - 1) * (70 + 130 * Chance(n, 2))));
                gone -= way.Length;
            }
        }
        return heads;
    }

    /// <summary>Places all over the steep land, at least so far from every valley there is.</summary>
    List<Spot> Scattered(double apart, double clear)
    {
        var all = new List<(Spot At, double Z)>();
        for (double x = Around.X0; x < Around.X1; x += apart)
            for (double y = Around.Y0; y < Around.Y1; y += apart)
            {
                var p = new Spot(x + apart * Chance(x, y), y + apart * Chance(y, x + 3));
                if (!Around.Contains(p.X, p.Y) || Shore(p.X, p.Y) < 60) continue;
                double z = Rough(p), dx = Rough(p + new Spot(30, 0)) - Rough(p - new Spot(30, 0)), dy = Rough(p + new Spot(0, 30)) - Rough(p - new Spot(0, 30));
                if (Math.Sqrt(dx * dx + dy * dy) / 60 < .14) continue;
                bool free = true;
                foreach (ref readonly var c in Cuts(Square(p))) if (To(p, c.A, c.Way, c.Per).D < clear) { free = false; break; }
                if (free) all.Add((p, z));
            }
        return all.OrderByDescending(a => a.Z).Select(a => a.At).ToList();
    }

    /// <summary>
    /// From every start, water runs down the steepest way over the ground until it meets a valley, an earlier one or one of these, so small ones join larger ones like
    /// twigs. power: how deep a valley cuts halfway down. floor: half its width at its end. bends: over how many meters it winds.
    /// </summary>
    void Drain(List<Spot> starts, int level, double power, double floor, double fall, double bends)
    {
        double step = level == 4 ? 25 : 35, meet = step * 1.4;
        var taken = new Dictionary<(int, int), List<(Spot At, double Z)>>();
        static (int, int) Key(Spot p) => ((int)Math.Floor(p.X / 100), (int)Math.Floor(p.Y / 100));
        (Spot At, double Z)? Meets(Spot p)
        {
            var (kx, ky) = Key(p);
            for (int a = -1; a <= 1; a++) for (int b = -1; b <= 1; b++)
                if (taken.TryGetValue((kx + a, ky + b), out var l)) foreach (var q in l) if ((q.At - p).Length < meet) return q;
            return null;
        }
        foreach (var start in starts)
        {
            if (!Around.Contains(start.X, start.Y) || Shore(start.X, start.Y) < 60 || Meets(start) != null) continue;
            var path = new List<Spot> { start };
            var ground = new List<double> { Rough(start) };
            Spot p = start, heading = default;
            double end = double.NaN;
            for (int n = 0; n < 160; n++)
            {
                const double e = 32;
                var down = new Spot(Rough(p - new Spot(e, 0)) - Rough(p + new Spot(e, 0)), Rough(p - new Spot(0, e)) - Rough(p + new Spot(0, e)));
                double slope = down.Length / (2 * e);
                if (n > 4 && slope < .03) break;                              // it seeps away on flat ground
                double bend = Noise(p.X / bends + level * 5.5, p.Y / bends) * .9;
                heading = (heading * .9 + down.Unit * Math.Min(slope * 32, 1.2) + new Spot(-heading.Y, heading.X) * bend).Unit;
                p += heading * step;
                if (!Around.Contains(p.X, p.Y)) break;
                if (Shore(p.X, p.Y) < 15) { end = 1; path.Add(p); ground.Add(1); break; }
                if (Meets(p) is { } other) { end = other.Z; path.Add(other.At); ground.Add(other.Z); break; }
                path.Add(p);
                ground.Add(Rough(p));
                double z = double.NaN, low = 1e9;
                foreach (ref readonly var c in Cuts(Square(p))) if (Under(c, p) is var u && u.Z < low) { low = u.Z; z = To(p, c.A, c.Way, c.Per) is var o && o.D < c.Wide + c.Dwide * o.T + 22 ? u.Z : double.NaN; }
                if (!double.IsNaN(z)) { end = z; break; }
            }
            if (path.Count < 4) continue;
            double head = ground[0] - (level == 4 ? 5 : 12);
            if (double.IsNaN(end)) end = Math.Min(ground[^1] - 3, head);
            if (head - end < fall) continue;
            var nodes = new List<Node>();
            double last = head;
            for (int i = 0; i < path.Count; i++)
            {
                double s = (double)i / (path.Count - 1);
                last = i == path.Count - 1 ? Math.Min(end, last) : Math.Min(last, end + (head - end) * Math.Pow(Math.Clamp((ground[i] - end) / (head - end), 0, 1), 1 + (power - 1) * Weak(path[i])));
                nodes.Add(new(path[i], last, floor * s * s));
                if (!taken.TryGetValue(Key(path[i]), out var l)) taken[Key(path[i])] = l = new();
                l.Add((path[i], last));
            }
            Rivers.Add(new("", "", level, 1.5, floor > 20 ? 7 : level == 4 ? 2.5 : 4, nodes.ToArray()));
            Add(Rivers.Count - 1);
        }
        Index();
    }
}
