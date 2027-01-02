using System.Numerics;
using CarPhysics;
using CityGen;

namespace CityCelTest;

/// <summary>
/// The ground of a square of the land, as triangles: a grid, and smaller squares beside roads and towns. Each triangle has the three sheets of
/// LandGround.Sheets and is cut where one meets the other, so the edge of a road cut is a clean line. A car stands on the same surface that is drawn.
/// Water is solid, a little below where it is drawn. Made when somebody first asks for it, on any thread. No graphics.
/// </summary>
public sealed class LandTile : IRough
{
    public const double Size = 1024, Step = 4;
    /// <summary>How far down a wall goes at its edge, for where the rough land beside it is lower: most at the cliff north of Yunohana, 50 m.</summary>
    public const float Wall = 56;
    public const int N = (int)(Size / Step), Parts = 4;            // squares along a side; and in one of those, where they are smaller
    public const float Shallow = .35f;                               // m that a car stands in water
    /// <summary>What a corner of a triangle has, see LandGround.Sheets.</summary>
    public readonly record struct Corner(float Land, float Low, float High, float Water, float Bank, float Beside)
    {
        public static Corner operator +(Corner a, Corner b) => new(a.Land + b.Land, a.Low + b.Low, a.High + b.High, a.Water + b.Water, a.Bank + b.Bank, a.Beside + b.Beside);
        public static Corner operator -(Corner a, Corner b) => new(a.Land - b.Land, a.Low - b.Low, a.High - b.High, a.Water - b.Water, a.Bank - b.Bank, a.Beside - b.Beside);
        public static Corner operator *(Corner a, float t) => new(a.Land * t, a.Low * t, a.High * t, a.Water * t, a.Bank * t, a.Beside * t);
        public float Z => Math.Min(Math.Max(Land, Low), High);
        internal static Corner Of(LandGround.Sheets s) => new((float)s.Land, (float)s.Low, (float)Math.Min(s.High, Math.Max(s.Land, s.Low) + 30), (float)s.Water, (float)s.Bank, (float)s.Beside);
    }
    readonly LandLook _look;
    readonly Land _land;
    public readonly double X0, Y0;
    Corner[]? _at;
    public LandLook Look => _look;
    /// <summary>The squares that are made of smaller ones: (Parts + 1)² corners.</summary>
    public readonly Dictionary<int, Corner[]> Fine = new();
    public Rect Land => new(X0, Y0, X0 + Size, Y0 + Size);

    public LandTile(LandLook look, Land land, double x0, double y0) => (_look, _land, X0, Y0) = (look, land, x0, y0);

    /// <summary>The corners of the grid.</summary>
    public Corner[] Corners { get { if (_at == null) lock (Fine) if (_at == null) foreach (var _ in Make()) { } return _at!; } }

    LandTrees.Tree[]? _trees;
    /// <summary>What stands on it, after Steps.</summary>
    public LandTrees.Tree[] Trees { get { if (_trees == null) lock (Fine) if (_trees == null) foreach (var _ in Steps()) { } return _trees!; } }

    /// <summary>The small things between them, see LandThings. They are there as soon as the trees are.</summary>
    public LandTrees.Tree[] Things { get; internal set; } = [];

    /// <summary>All that Steps makes, from LandKept. Nothing, when it is there already.</summary>
    internal void Take(Corner[] corners, (int At, Corner[] Corners)[] fine, LandTrees.Tree[] trees, LandTrees.Tree[] things)
    {
        if (_at != null) return;
        Fine.Clear();
        foreach (var (at, of) in fine) Fine[at] = of;
        (Things, _trees, _at) = (things, trees, corners);
    }

    /// <summary>In short steps, see Beside. Nothing else may ask for its corners meanwhile.</summary>
    public IEnumerable<object?> Steps()
    {
        if (_at == null) foreach (var _ in Make()) yield return null;
        if (_trees == null) foreach (var t in LandTrees.Of(this)) if (t == null) yield return null; else _trees = t;
    }

    /// <summary>Whether a square of the grid, anywhere on the land, is made of smaller ones.</summary>
    bool IsFine(double cx, double cy)
    {
        var g = _look.Ground;
        if (g.InTown(cx, cy, Step) && !g.InTown(cx, cy, -Step)) return true;
        foreach (var (r, _) in g.Mouths) if (r.Grow(Landscape.Verge + Step).Contains(cx, cy)) return true;
        foreach (var f in g.Roads)
            if (f.Line.Locate(cx, cy, out double s, out double off) && Math.Abs(off) < f.HalfAt(s) + Landscape.Verge + 9 && (f.Over!.Kind(s) != "tunnel" || f.Over.Kind(s - 12) != "tunnel" || f.Over.Kind(s + 12) != "tunnel")) return true;
        return false;
    }

    /// <summary>
    /// The squares, with one more around as in Make, on a river that is hardly wider than one of them. Between corners 4 m apart its middle is missed: the water was drawn thinner there, or not at all,
    /// and its edge had teeth.
    /// </summary>
    bool[] OnBrooks()
    {
        const double narrow = 5, beside = 4;                          // half the width; and to the middle of a square, so that the last ones have no water at their outer edges
        var on = new bool[(N + 2) * (N + 2)];
        int Square(double at, double from) => (int)Math.Floor((at - from) / Step) + 1;
        foreach (var s in _land.Streams)
            foreach (var (at, _, half) in s.Points)
            {
                if (half >= narrow || !Land.Grow(20).Contains(at.X, at.Y)) continue;
                double far = half + beside + Step;                     // there is a point every 8 m
                for (int j = Math.Max(Square(at.Y - far, Y0), 0); j <= Math.Min(Square(at.Y + far, Y0), N + 1); j++)
                    for (int i = Math.Max(Square(at.X - far, X0), 0); i <= Math.Min(Square(at.X + far, X0), N + 1); i++)
                        on[j * (N + 2) + i] |= _land.ToStream(X0 + (i - .5) * Step, Y0 + (j - .5) * Step).Bank < beside;
            }
        return on;
    }

    IEnumerable<object?> Make()
    {
        Fine.Clear();
        var at = new Corner[(N + 1) * (N + 1)];
        var bare = new Corner[at.Length];                                // without what the roads make of it
        for (int j = 0; j <= N; j++)
        {
            for (int i = 0; i <= N; i++)
            {
                double x = X0 + i * Step, y = Y0 + j * Step;
                var (z, water, bank) = _look.Ground.Natural(x, y);
                bare[j * (N + 1) + i] = new((float)z, 0, 0, (float)water, (float)bank, 0);
                at[j * (N + 1) + i] = Corner.Of(_look.Ground.At(x, y, z, water, bank));
            }
            if (j % 8 == 0) yield return null;
        }
        // one more square around, to know where the smaller ones end
        bool[] fine = OnBrooks(), brook = [.. fine];
        for (int j = -1; j <= N; j++)
        {
            for (int i = -1; i <= N; i++) fine[(j + 1) * (N + 2) + i + 1] |= IsFine(X0 + (i + .5) * Step, Y0 + (j + .5) * Step);
            if (j % 32 == 31) yield return null;
        }
        bool IsAt(int i, int j) => fine[(j + 1) * (N + 2) + i + 1];
        bool OnBrook(int i, int j) => brook[(j + 1) * (N + 2) + i + 1];
        yield return null;
        const int m = Parts + 1;
        const double small = Step / Parts;
        int n = 0;
        for (int j = 0; j < N; j++)
            for (int i = 0; i < N; i++)
            {
                if (!IsAt(i, j)) continue;
                if (n++ % 50 == 49) yield return null;
                var h = new Corner[m * m];
                Corner Between(Corner[] of, float a, float b)
                {
                    Corner A = of[j * (N + 1) + i], B = of[j * (N + 1) + i + 1], C = of[(j + 1) * (N + 1) + i + 1], D = of[(j + 1) * (N + 1) + i];
                    return a > b ? A + (B - A) * a + (C - B) * b : A + (C - D) * a + (D - A) * b;
                }
                for (int v = 0; v < m; v++)
                    for (int u = 0; u < m; u++)
                    {
                        float a = (float)u / Parts, b = (float)v / Parts;
                        // along a large neighbor its edge is straight
                        bool plain = u is 0 or Parts && v is 0 or Parts || v == 0 && !IsAt(i, j - 1) || v == Parts && !IsAt(i, j + 1) || u == 0 && !IsAt(i - 1, j) || u == Parts && !IsAt(i + 1, j);
                        // the land itself is smooth enough for the large squares: only what the road makes of it is finer, and a narrow river
                        var flat = Between(plain ? at : bare, a, b);
                        if (!plain)
                        {
                            if (OnBrook(i, j) || u == 0 && OnBrook(i - 1, j) || u == Parts && OnBrook(i + 1, j) || v == 0 && OnBrook(i, j - 1) || v == Parts && OnBrook(i, j + 1))
                            {
                                var (z, water, bank) = _look.Ground.Natural(X0 + i * Step + u * small, Y0 + j * Step + v * small);
                                flat = flat with { Land = (float)z, Water = (float)water, Bank = (float)bank };
                            }
                            double land = flat.Land;
                            var (low, high, beside) = _look.Ground.Roadside(X0 + i * Step + u * small, Y0 + j * Step + v * small, ref land);
                            flat = flat with { Land = (float)land, Low = (float)low, High = (float)Math.Min(high, Math.Max(land, low) + 30), Beside = (float)beside, Bank = (float)LandGround.Dry(flat.Bank, flat.Water, high) };
                        }
                        h[v * m + u] = flat;
                    }
                Fine[j * N + i] = h;
            }
        _at = at;
    }

    /// <summary>Whether a part of a fine square is left out of the ground, because it lies in a town.</summary>
    public bool IsOpen(int i, int j, int u, int v) => _look.Ground.InTown(X0 + i * Step + (u + .5) * (Step / Parts), Y0 + j * Step + (v + .5) * (Step / Parts));

    /// <summary>
    /// Where a part of a fine square crosses the mouth of a tunnel: the height up to which it is left out. There the ground jumps from below the road up to the hill, and the lower
    /// part of that cliff would close the tunnel. The upper part stands on the wall around the mouth.
    /// </summary>
    public float? Opens(int i, int j, int u, int v)
    {
        foreach (var f in _look.Ground.Roads)
        {
            bool inside = false, outside = false, near = false;
            double z = 0;
            for (int k = 0; k < 4; k++)
            {
                if (!f.Line.Locate(X0 + i * Step + (u + k % 2) * (Step / Parts), Y0 + j * Step + (v + k / 2) * (Step / Parts), out double s, out double off)) continue;
                near |= Math.Abs(off) < f.HalfAt(s) + Landscape.Aside;
                if (f.Over!.Kind(s) == "tunnel") inside = true; else outside = true;
                z = f.Z(s);
            }
            if (near && inside && outside) return (float)(z + Landscape.Room + 1.5);
        }
        return null;
    }

    public GroundPoint? At(double x, double y)
    {
        if (!Around(x, y, out var at, out var dx, out var dy, out float step)) return null;
        float height = at.Z;
        if (at.Bank < 0 && at.Water - Shallow > height) return new(at.Water - Shallow, Surface.Grass, default);
        return new(height, Surface.Grass, height == at.High ? new(dx.High / step, dy.High / step) : height == at.Low ? new(dx.Low / step, dy.Low / step) : new(dx.Land / step, dy.Land / step));
    }

    /// <summary>As LandMesh draws it.</summary>
    public (float Height, Vector2 Slope)? WaterAt(double x, double y) =>
        Around(x, y, out var at, out var dx, out var dy, out float step) && at.Bank < 0 && at.Water > -100 ? (at.Water, new(dx.Water / step, dy.Water / step)) : null;

    /// <summary>What a place has, and by how much that changes along a side of its square, which is so many m long.</summary>
    bool Around(double x, double y, out Corner at, out Corner dx, out Corner dy, out float step)
    {
        (at, dx, dy, step) = (default, default, default, 0);
        if (!Land.Contains(x, y) || _look.Ground.InTown(x, y)) return false;
        var z = Corners;
        double u = (x - X0) / Step, v = (y - Y0) / Step;
        int i = Math.Min((int)u, N - 1), j = Math.Min((int)v, N - 1);
        int row = N + 1;
        step = (float)Step;
        if (Fine.TryGetValue(j * N + i, out var h)) (z, row, u, v, step) = (h, Parts + 1, (u - i) * Parts, (v - j) * Parts, (float)(Step / Parts));
        (i, j) = (Math.Min((int)u, row - 2), Math.Min((int)v, row - 2));
        Corner a = z[j * row + i], b = z[j * row + i + 1], c = z[(j + 1) * row + i + 1], d = z[(j + 1) * row + i];
        float s = (float)(u - i), t = (float)(v - j);
        // cut from a to c, as it is drawn
        (dx, dy) = s > t ? (b - a, c - b) : (c - d, d - a);
        at = a + dx * s + dy * t;
        return true;
    }
}

/// <summary>The squares of a region's land. Those that nobody holds are forgotten.</summary>
public sealed class LandTiles
{
    public readonly LandLook Look;
    readonly int _nx, _ny;
    readonly Rect _land;
    readonly Land _rivers;
    readonly WeakReference<LandTile>?[] _tiles;
    public int Count => _tiles.Length;
    readonly Lazy<LandFar.Rough> _rough;
    /// <summary>The whole land as it looks from far away.</summary>
    internal LandFar.Rough Rough => _rough.Value;

    public LandTiles(Region region)
    {
        Look = new(region);
        _rivers = region.Plan.Land!.Land;
        _land = Look.Ground.Bounds;
        (_nx, _ny) = ((int)Math.Ceiling((_land.X1 - _land.X0) / LandTile.Size), (int)Math.Ceiling((_land.Y1 - _land.Y0) / LandTile.Size));
        _tiles = new WeakReference<LandTile>?[_nx * _ny];
        _rough = new(() => LandFar.Of(this, region));
    }

    public Rect At(int i) => new(_land.X0 + i % _nx * LandTile.Size, _land.Y0 + i / _nx * LandTile.Size, _land.X0 + (i % _nx + 1) * LandTile.Size, _land.Y0 + (i / _nx + 1) * LandTile.Size);

    public LandTile this[int i]
    {
        get
        {
            lock (_tiles)
            {
                if (_tiles[i] is { } known && known.TryGetTarget(out var tile)) return tile;
                tile = new(Look, _rivers, At(i).X0, At(i).Y0);
                _tiles[i] = new(tile);
                return tile;
            }
        }
    }
}

/// <summary>
/// The roads over the land, as a car feels them: a smooth surface from the same formula as the drawn one, on the ground, on bridges and in tunnels,
/// and the rails and walls beside them. They lie above the ground of the tiles, except in a tunnel.
/// </summary>
public sealed partial class LandWays : IRough
{
    const float Thick = 1.8f, High = 1.1f;                          // of a bridge; of a rail over the road
    const double Part = 4;
    readonly Region _region;
    readonly Freeway[] _roads;
    readonly (Plot At, double Z)[] _mouths;
    readonly Rect[] _towns;
    readonly Dictionary<int, int[]> _squares;                       // by Curve.Square, where one of the roads or mouths can be: those roads. In a town that is nearly nowhere, and every wheel asks
    readonly (double S, bool Ahead)[][] _portals;                    // of each road
    readonly (double S0, double S1)[][] _barriers;                   // of each road
    readonly bool[][,] _guarded;                                     // of each road, by Part meters: right and left
    public Rect Land { get; }

    public LandWays(Region region)
    {
        _region = region;
        _roads = region.Ways.ToArray();
        _mouths = region.Mouths.Select(m => (m.Area, m.Z)).ToArray();
        _towns = region.Hubs.Select(h => h.Bounds).ToArray();
        var squares = new Dictionary<int, List<int>>();
        List<int> At(int square) => squares.TryGetValue(square, out var l) ? l : squares[square] = [];
        for (int k = 0; k < _roads.Length; k++) foreach (int q in _roads[k].Line.Squares) At(q).Add(k);
        foreach (int q in _mouths.SelectMany(m => Curve.SquaresOf(m.At.Grow(Landscape.Verge).Around))) At(q);
        _squares = squares.ToDictionary(s => s.Key, s => s.Value.ToArray());
        _portals = _roads.Select(f => f.Over!.Portals.ToArray()).ToArray();
        Land = region.Plan.Land!.Land.Bounds;
        _barriers = _roads.Select(f => region.Land.Rails.Where(r => r.Line == f.Line && r.Kind == "barrier").Select(r => (r.S0, r.S1)).ToArray()).ToArray();
        _guarded = _roads.Select(f =>
        {
            int n = (int)Math.Ceiling(f.Line.Length / Part) + 1;
            var on = new bool[n, 2];
            // along a railway only the walls of its bridges
            if (f.Rail != null) for (int i = 0; i < n; i++) on[i, 0] = on[i, 1] = f.Over!.Kind(i * Part) == "bridge";
            foreach (var r in region.Land.Rails.Where(r => r.Line == f.Line && r.Kind != "barrier"))
                for (int i = (int)Math.Round(r.S0 / Part); i < (int)Math.Round(r.S1 / Part) && i < n; i++) on[i, r.Off0 > 0 ? 1 : 0] = true;
            return on;
        }).ToArray();
    }

    public GroundPoint? At(double x, double y) => At(x, y, float.MaxValue);

    public GroundPoint? At(double x, double y, float below)
    {
        if (!_squares.TryGetValue(Curve.Square(x, y), out var near)) return null;
        GroundPoint? best = null;
        foreach (int k in near)
        {
            var f = _roads[k];
            if (!f.Line.Locate(x, y, out double s, out double off)) continue;
            double beside = Math.Abs(off) - f.HalfAt(s);
            string kind = f.Over!.Kind(s);
            if (beside > (kind == "" ? Landscape.Verge : Landscape.Aside)) continue;
            var (z, slope) = f.Over.At(s);
            // a town has its own ground for the rails, and a road that crosses them runs over them
            if (f.Rail != null && (InTown(x, y) || best is { } road && Math.Abs(road.Height - z) < 1)) continue;
            if (kind == "bridge" && z > below || kind == "tunnel" && below > z + Landscape.Room) continue;
            var way = f.Line.Way(s);
            double climbs = kind == "" && beside > 0 ? _region.Edge(f, s, off) / Landscape.Verge : 0, up = beside * climbs, side = climbs * Math.Sign(off);
            if (best is { } b && b.Height > z + up) continue;
            best = new((float)(z + up), beside > 0 ? Surface.Grass : f.Rail != null ? Surface.Sidewalk : Surface.Road, new((float)(way.X * slope - way.Y * side), (float)(way.Y * slope + way.X * side)));
        }
        if (best == null)
            foreach (var (r, z) in _mouths)
                if (r.Contains(x, y) || r.Grow(Landscape.Verge).Contains(x, y) && !InTown(x, y)) return new((float)z, r.Contains(x, y) ? Surface.Road : Surface.Grass);
        return best;
    }

    /// <summary>No lambda in At: it would take memory at each of the many times that somebody asks for the ground.</summary>
    bool InTown(double x, double y)
    {
        foreach (var t in _towns) if (t.Contains(x, y)) return true;
        return false;
    }

    /// <summary>The height of the road there, whether it runs on the ground, on a bridge or in a tunnel.</summary>
    public float? Street(double x, double y)
    {
        if (_squares.TryGetValue(Curve.Square(x, y), out var near))
            foreach (int k in near) if (_roads[k] is { Rail: null } f && f.Line.Locate(x, y, out double s, out double off) && Math.Abs(off) < f.HalfAt(s)) return (float)f.Z(s);
        return null;
    }

    public (float Top, float Bottom)? Over(double x, double y, float above)
    {
        if (!_squares.TryGetValue(Curve.Square(x, y), out var near)) return null;
        foreach (int k in near)
        {
            var f = _roads[k];
            if (!f.Line.Locate(x, y, out double s, out double off) || Math.Abs(off) > f.HalfAt(s) + Landscape.Aside) continue;
            float z = (float)f.Z(s);
            string kind = f.Over!.Kind(s);
            if (kind == "bridge" && z - Thick > above) return (z, z - Thick);
            if (kind == "tunnel" && above < z + Landscape.Room && above > z - 2) return (z + (float)Landscape.Room + 1, z + (float)Landscape.Room);
        }
        return null;
    }

    /// <summary>The wall around the mouth of a tunnel: how far before the mouth it begins, and how far it reaches beside the road.</summary>
    public const double PortalBefore = 1.9, PortalWide = 9;

    /// <summary>What pushes a circle out of the wall around a mouth, into the tunnel and to the side. It stands beside the road from near to far, and behind it is the hill.</summary>
    static (double Deep, double Aside) AtMouth(double deep, double a, double near, double far, double radius)
    {
        deep += PortalBefore;
        double dx = Math.Min(deep, 0), dy = a - Math.Clamp(a, near, far), d = Math.Sqrt(dx * dx + dy * dy);
        if (d >= radius) return default;
        if (d > 0) return (dx / d * (radius - d), dy / d * (radius - d));
        // its middle is in the wall already: out by the front or into the road, whichever is closer
        return deep < a - near ? (-deep - radius, 0) : (0, near - radius - a);
    }

    public Vector2 PushOut(double x, double y, float radius, float height)
    {
        if (!_squares.TryGetValue(Curve.Square(x, y), out var near)) return Vector2.Zero;
        foreach (int k in near)
        {
            var f = _roads[k];
            if (!f.Line.Locate(x, y, out double s, out double off)) continue;
            double z = f.Z(s), rail = f.RailAt(s), a = Math.Abs(off);
            string kind = f.Over!.Kind(s);
            if (height > z + (kind == "tunnel" ? Landscape.Room : High) || height < z - 1.5) continue;
            var way = f.Line.Way(s);
            foreach (var (at, ahead) in _portals[k])
                if (Math.Abs(s - at) < 8 && AtMouth((s - at) * (ahead ? 1 : -1), a, rail - .08, f.HalfAt(at) + PortalWide, radius) is var (deep, aside) && (deep != 0 || aside != 0))
                {
                    if (!ahead) deep = -deep;
                    if (off < 0) aside = -aside;
                    return new((float)(way.X * deep - way.Y * aside), (float)(way.Y * deep + way.X * aside));
                }
            double push = 0;
            if ((kind == "tunnel" || _guarded[k][Math.Min((int)(s / Part), _guarded[k].GetLength(0) - 1), off > 0 ? 1 : 0]) && Math.Abs(a - rail) < radius + .08)
                push = a < rail || kind == "tunnel" ? rail - radius - .08 - a : rail + radius + .08 - a;
            else if (!f.Narrow && a < radius + Rail.Thick)
                foreach (var (s0, s1) in _barriers[k])
                {
                    double past = s < s0 ? s - s0 : s > s1 ? s - s1 : 0, d = Math.Sqrt(past * past + a * a), reach = radius + Rail.Thick;
                    if (d >= reach) continue;
                    if (past == 0) { push = reach - a; break; }
                    // its end is round
                    double on = past / d * (reach - d), beside = off / d * (reach - d);
                    return new((float)(way.X * on - way.Y * beside), (float)(way.Y * on + way.X * beside));
                }
            if (push == 0) continue;
            push *= off < 0 ? -1 : 1;
            return new((float)(-way.Y * push), (float)(way.X * push));
        }
        return Vector2.Zero;
    }
}
