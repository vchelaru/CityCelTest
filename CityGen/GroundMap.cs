namespace CityGen;

/// <summary>What the ground is at every spot of some layouts: road, sidewalk or neither. Roads win where two things overlap.</summary>
public sealed class GroundMap
{
    /// <summary>Straight roads or walks, by the squares that they reach into: a town has hundreds, and every wheel asks for them in every step.</summary>
    sealed class Straight
    {
        const double Square = 16;
        readonly Dictionary<(int, int), List<Rect>> _near = new();
        static int Index(double v) => (int)Math.Floor(v / Square);
        public void Add(Rect r)
        {
            for (int x = Index(r.X0); x <= Index(r.X1); x++)
                for (int y = Index(r.Y0); y <= Index(r.Y1); y++)
                {
                    if (!_near.TryGetValue((x, y), out var l)) _near[(x, y)] = l = new();
                    l.Add(r);
                }
        }
        public bool Contains(double x, double y)
        {
            if (_near.TryGetValue((Index(x), Index(y)), out var l)) foreach (var r in l) if (r.Contains(x, y)) return true;
            return false;
        }
    }
    public const float Curb = .14f;                                 // height of everything that is not road
    readonly Straight _roads = new(), _walks = new();
    readonly Dictionary<int, List<Bent>> _curves, _curvedWalks, _beds;            // by Curve.Square
    sealed record Bent(Curve Line, Strip[] Strips, double Widest);
    /// <summary>All roads and walks lie in it.</summary>
    public readonly Rect Reach;

    public GroundMap(params Layout[] layouts)
    {
        var blocks = new List<Rect>();
        foreach (var l in layouts)
        {
            Rect[] roads = l.Marks.Where(m => m.Kind == "road").Select(m => m.Area).ToArray(), walks = l.Marks.Where(m => m.Kind == "walk").Select(m => m.Area).ToArray();
            if (roads.Length == 0) continue;
            foreach (var r in roads) _roads.Add(r);
            foreach (var r in walks) _walks.Add(r);
            blocks.Add(roads.Concat(walks).Aggregate(l.Bounds, (all, r) => new(Math.Min(all.X0, r.X0), Math.Min(all.Y0, r.Y0), Math.Max(all.X1, r.X1), Math.Max(all.Y1, r.Y1))));
        }
        Bent[] Along(string kind) => layouts.SelectMany(l => l.Strips).Where(s => s.Kind == kind).GroupBy(s => s.Line).Select(g => new Bent(g.Key, g.OrderBy(s => s.S0).ToArray(), g.Max(s => Math.Max(Math.Max(Math.Abs(s.Right0), Math.Abs(s.Right1)), Math.Max(Math.Abs(s.Left0), Math.Abs(s.Left1)))))).ToArray();
        Bent[] curves = Along("road"), paths = Along("walk"), beds = [.. Along("ballast"), .. Along("deck")];
        static Dictionary<int, List<Bent>> Squares(Bent[] all) => all.SelectMany(b => b.Line.Squares.Select(s => (s, b))).GroupBy(p => p.s, p => p.b).ToDictionary(g => g.Key, g => g.ToList());
        (_curves, _curvedWalks, _beds) = (Squares(curves), Squares(paths), Squares(beds));
        var all = blocks.Concat(curves.Concat(paths).Concat(beds).Select(c => c.Line.Around)).DefaultIfEmpty(layouts[0].Bounds).ToArray();
        Reach = new(all.Min(r => r.X0), all.Min(r => r.Y0), all.Max(r => r.X1), all.Max(r => r.Y1));
    }

    public bool IsRoad(double x, double y) => _roads.Contains(x, y) || On(_curves, x, y);

    /// <summary>The bed of a railway, which lies as low as the roads.</summary>
    public bool IsBed(double x, double y) => On(_beds, x, y);
    /// <summary>Whether the ground lies as low as a road.</summary>
    public bool IsLow(double x, double y) => IsRoad(x, y) || IsBed(x, y);

    static bool On(Dictionary<int, List<Bent>> all, double x, double y)
    {
        if (all.Count == 0 || !all.TryGetValue(Curve.Square(x, y), out var curves)) return false;
        foreach (var (line, strips, widest) in curves)
        {
            if (!line.Locate(x, y, out double s, out double off, widest)) continue;
            foreach (var t in strips)
            {
                if (s < t.S0 || s > t.S1) continue;
                double f = (s - t.S0) / (t.S1 - t.S0);
                if (off >= t.Right0 + (t.Right1 - t.Right0) * f && off <= t.Left0 + (t.Left1 - t.Left0) * f) return true;
            }
        }
        return false;
    }

    public bool IsWalk(double x, double y) => _walks.Contains(x, y) || On(_curvedWalks, x, y);
}
