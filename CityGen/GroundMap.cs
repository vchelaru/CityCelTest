namespace CityGen;

/// <summary>What the ground is at every spot of some layouts: road, sidewalk or neither. Roads win where two things overlap.</summary>
public sealed class GroundMap
{
    sealed class Block(Rect land) { public Rect Land = land; public readonly List<Rect> Roads = new(), Walks = new(); }
    public const float Curb = .14f;                                 // height of everything that is not road
    readonly List<Block> _blocks = new();
    readonly List<(Curve Line, Strip[] Strips)> _curves, _curvedWalks, _beds;
    /// <summary>All roads and walks lie in it.</summary>
    public readonly Rect Reach;

    public GroundMap(params Layout[] layouts)
    {
        foreach (var l in layouts)
        {
            var b = new Block(l.Bounds);
            b.Roads.AddRange(l.Marks.Where(m => m.Kind == "road").Select(m => m.Area));
            b.Walks.AddRange(l.Marks.Where(m => m.Kind == "walk").Select(m => m.Area));
            foreach (var r in b.Roads.Concat(b.Walks)) b.Land = new(Math.Min(b.Land.X0, r.X0), Math.Min(b.Land.Y0, r.Y0), Math.Max(b.Land.X1, r.X1), Math.Max(b.Land.Y1, r.Y1));
            if (b.Roads.Count > 0) _blocks.Add(b);
        }
        List<(Curve, Strip[])> Along(string kind) => layouts.SelectMany(l => l.Strips).Where(s => s.Kind == kind).GroupBy(s => s.Line).Select(g => (g.Key, g.OrderBy(s => s.S0).ToArray())).ToList();
        (_curves, _curvedWalks, _beds) = (Along("road"), Along("walk"), Along("ballast").Concat(Along("deck")).ToList());
        var all = _blocks.Select(b => b.Land).Concat(_curves.Concat(_curvedWalks).Concat(_beds).Select(c => c.Line.Around)).DefaultIfEmpty(layouts[0].Bounds).ToArray();
        Reach = new(all.Min(r => r.X0), all.Min(r => r.Y0), all.Max(r => r.X1), all.Max(r => r.Y1));
    }

    public bool IsRoad(double x, double y)
    {
        foreach (var b in _blocks)
            if (b.Land.Contains(x, y))
                foreach (var r in b.Roads) if (r.Contains(x, y)) return true;
        return On(_curves, x, y);
    }

    /// <summary>The bed of a railway, which lies as low as the roads.</summary>
    public bool IsBed(double x, double y) => _beds.Count > 0 && On(_beds, x, y);
    /// <summary>Whether the ground lies as low as a road.</summary>
    public bool IsLow(double x, double y) => IsRoad(x, y) || IsBed(x, y);

    static bool On(List<(Curve Line, Strip[] Strips)> curves, double x, double y)
    {
        foreach (var (line, strips) in curves)
        {
            if (!line.Locate(x, y, out double s, out double off)) continue;
            foreach (var t in strips)
            {
                if (s < t.S0 || s > t.S1) continue;
                double f = (s - t.S0) / (t.S1 - t.S0);
                if (off >= t.Right0 + (t.Right1 - t.Right0) * f && off <= t.Left0 + (t.Left1 - t.Left0) * f) return true;
            }
        }
        return false;
    }

    public bool IsWalk(double x, double y)
    {
        foreach (var b in _blocks)
            if (b.Land.Contains(x, y))
                foreach (var r in b.Walks) if (r.Contains(x, y)) return true;
        return On(_curvedWalks, x, y);
    }
}
