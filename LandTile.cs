using System.Numerics;
using CarPhysics;
using CityGen;

namespace CityCelTest;

/// <summary>
/// The ground of a square of the land, as triangles: a grid, and smaller squares beside roads and towns. A car stands on the same triangles that
/// are drawn. Water is solid, a little below where it is drawn. Made when somebody first asks for it, on any thread. No graphics.
/// </summary>
public sealed class LandTile : IRough
{
    public const double Size = 1024, Step = 4;
    public const int N = (int)(Size / Step), Parts = 4;            // squares along a side; and in one of those, where they are smaller
    public const float Shallow = .35f;                               // m that a car stands in water
    readonly LandLook _look;
    public readonly double X0, Y0;
    float[]? _z;
    float[] _wide = [];
    /// <summary>Of the corners of the grid: how steep the land is, and how far from a road.</summary>
    public float[] Slope { get; private set; } = [];
    public float[] ToRoad { get; private set; } = [];
    public LandLook Look => _look;
    /// <summary>The way that the ground faces at a corner of the grid.</summary>
    public Vector3 Normal(int i, int j) { int c = (j + 2) * (N + 5) + i + 2; return Vector3.Normalize(new((_wide[c - 1] - _wide[c + 1]) / (2 * (float)Step), (_wide[c - N - 5] - _wide[c + N + 5]) / (2 * (float)Step), 1)); }
    /// <summary>Of the corners of the grid: the water there, or far below.</summary>
    public float[] Water { get; private set; } = [];
    /// <summary>The squares that are made of smaller ones: (Parts + 1)² heights, with NaN for all four corners of a part that is left out.</summary>
    public readonly Dictionary<int, float[]> Fine = new();
    public Rect Land => new(X0, Y0, X0 + Size, Y0 + Size);

    public LandTile(LandLook look, double x0, double y0) => (_look, X0, Y0) = (look, x0, y0);

    public float[] Heights { get { if (_z == null) lock (Fine) if (_z == null) foreach (var _ in Make()) { } return _z!; } }

    /// <summary>In short steps, see Beside. Nothing else may ask for its heights meanwhile.</summary>
    public IEnumerable<object?> Steps()
    {
        if (_z == null) foreach (var _ in Make()) yield return null;
    }

    double Ground(double x, double y, out double water)
    {
        (double z, water, _, _) = _look.Ground.At(x, y);
        if (z < 0) water = Math.Max(water, 0);
        return z;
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

    /// <summary>The mouth of a tunnel, which has its own walls.</summary>
    bool IsMouth(double x, double y)
    {
        foreach (var f in _look.Ground.Roads)
        {
            if (!f.Line.Locate(x, y, out double s, out double off) || Math.Abs(off) > f.HalfAt(s) + Landscape.Aside + 1) continue;
            string here = f.Over!.Kind(s);
            if (here == "tunnel" != (f.Over.Kind(s - 1.8) == "tunnel") || here == "tunnel" != (f.Over.Kind(s + 1.8) == "tunnel")) return true;
        }
        return false;
    }

    IEnumerable<object?> Make()
    {
        Fine.Clear();
        var z = new float[(N + 1) * (N + 1)];
        Water = new float[z.Length];
        var beside = new float[z.Length];
        var slope = new float[z.Length];
        // the slope of the land over some 16 m
        var wide = new float[(N + 5) * (N + 5)];
        for (int j = -2; j <= N + 2; j++)
        {
            for (int i = -2; i <= N + 2; i++)
            {
                double x = X0 + i * Step, y = Y0 + j * Step;
                var (h, w, road, _) = _look.Ground.At(x, y);
                if (h < 0) w = Math.Max(w, 0);
                h = Math.Max(h, w - Shallow);
                wide[(j + 2) * (N + 5) + i + 2] = (float)h;
                if (i < 0 || j < 0 || i > N || j > N) continue;
                int at = j * (N + 1) + i;
                (z[at], Water[at], beside[at]) = ((float)h, (float)w, (float)road);
            }
            if (j % 8 == 0) yield return null;
        }
        for (int j = 0; j <= N; j++)
            for (int i = 0; i <= N; i++)
            {
                int c = (j + 2) * (N + 5) + i + 2;
                slope[j * (N + 1) + i] = new Vector2(wide[c + 2] - wide[c - 2], wide[c + 2 * (N + 5)] - wide[c - 2 * (N + 5)]).Length() / (float)(4 * Step);
            }
        (Slope, ToRoad, _wide) = (slope, beside, wide);
        yield return null;
        // one more square around, to know where the smaller ones end
        var fine = new bool[(N + 2) * (N + 2)];
        for (int j = -1; j <= N; j++) for (int i = -1; i <= N; i++) fine[(j + 1) * (N + 2) + i + 1] = IsFine(X0 + (i + .5) * Step, Y0 + (j + .5) * Step);
        bool IsAt(int i, int j) => fine[(j + 1) * (N + 2) + i + 1];
        yield return null;
        const int m = Parts + 1;
        const double small = Step / Parts;
        int n = 0;
        for (int j = 0; j < N; j++)
            for (int i = 0; i < N; i++)
            {
                if (!IsAt(i, j)) continue;
                if (n++ % 50 == 49) yield return null;
                var h = new float[m * m];
                float A = z[j * (N + 1) + i], B = z[j * (N + 1) + i + 1], C = z[(j + 1) * (N + 1) + i + 1], D = z[(j + 1) * (N + 1) + i];
                for (int v = 0; v < m; v++)
                    for (int u = 0; u < m; u++)
                    {
                        // along a large neighbor its edge is straight
                        float a = (float)u / Parts, b = (float)v / Parts;
                        h[v * m + u] = u is 0 or Parts && v is 0 or Parts ? (v == 0 ? u == 0 ? A : B : u == 0 ? D : C)
                            : v == 0 && !IsAt(i, j - 1) ? A + (B - A) * a : v == Parts && !IsAt(i, j + 1) ? D + (C - D) * a
                            : u == 0 && !IsAt(i - 1, j) ? A + (D - A) * b : u == Parts && !IsAt(i + 1, j) ? B + (C - B) * b
                            : (float)(Ground(X0 + i * Step + u * small, Y0 + j * Step + v * small, out double w) is var g ? Math.Max(g, w - Shallow) : 0);
                    }
                Fine[j * N + i] = h;
            }
        _z = z;
    }

    /// <summary>Whether a part of a fine square is left out of the ground: in a town and at the mouth of a tunnel.</summary>
    public bool IsOpen(int i, int j, int u, int v)
    {
        double x = X0 + i * Step + (u + .5) * (Step / Parts), y = Y0 + j * Step + (v + .5) * (Step / Parts);
        return _look.Ground.InTown(x, y) || IsMouth(x, y);
    }

    public GroundPoint? At(double x, double y)
    {
        if (!Land.Contains(x, y) || _look.Ground.InTown(x, y)) return null;
        var z = Heights;
        double u = (x - X0) / Step, v = (y - Y0) / Step;
        int i = Math.Min((int)u, N - 1), j = Math.Min((int)v, N - 1);
        if (Fine.TryGetValue(j * N + i, out var h)) return On(h, Parts + 1, (u - i) * Parts, (v - j) * Parts, (float)(Step / Parts));
        return On(z, N + 1, u, v, (float)Step);
    }

    static GroundPoint On(float[] z, int row, double u, double v, float step)
    {
        int i = Math.Min((int)u, row - 2), j = Math.Min((int)v, row - 2);
        float a = z[j * row + i], b = z[j * row + i + 1], c = z[(j + 1) * row + i + 1], d = z[(j + 1) * row + i], s = (float)(u - i), t = (float)(v - j);
        // cut from a to c, as it is drawn
        var (dx, dy) = s > t ? (b - a, c - b) : (c - d, d - a);
        return new(a + dx * s + dy * t, Surface.Grass, new(dx / step, dy / step));
    }
}

/// <summary>The squares of a region's land. Those that nobody holds are forgotten.</summary>
public sealed class LandTiles
{
    public readonly LandLook Look;
    readonly int _nx, _ny;
    readonly Rect _land;
    readonly WeakReference<LandTile>?[] _tiles;
    public int Count => _tiles.Length;

    public LandTiles(Region region)
    {
        Look = new(region);
        _land = Look.Ground.Bounds;
        (_nx, _ny) = ((int)Math.Ceiling((_land.X1 - _land.X0) / LandTile.Size), (int)Math.Ceiling((_land.Y1 - _land.Y0) / LandTile.Size));
        _tiles = new WeakReference<LandTile>?[_nx * _ny];
    }

    public Rect At(int i) => new(_land.X0 + i % _nx * LandTile.Size, _land.Y0 + i / _nx * LandTile.Size, _land.X0 + (i % _nx + 1) * LandTile.Size, _land.Y0 + (i / _nx + 1) * LandTile.Size);

    public LandTile this[int i]
    {
        get
        {
            lock (_tiles)
            {
                if (_tiles[i] is { } known && known.TryGetTarget(out var tile)) return tile;
                tile = new(Look, At(i).X0, At(i).Y0);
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
public sealed class LandWays : IRough
{
    const float Thick = 1.8f, High = 1.1f;                          // of a bridge; of a rail over the road
    const double Part = 4;
    readonly Freeway[] _roads;
    readonly (Rect At, double Z)[] _mouths;
    readonly Rect[] _towns;
    readonly bool[][,] _guarded;                                     // of each road, by Part meters: right and left
    public Rect Land { get; }

    public LandWays(Region region)
    {
        _roads = region.Freeways.ToArray();
        _mouths = new LandGround(region).Mouths;
        _towns = region.Hubs.Select(h => h.Bounds).ToArray();
        Land = region.Plan.Land!.Land.Bounds;
        _guarded = _roads.Select(f =>
        {
            int n = (int)Math.Ceiling(f.Line.Length / Part) + 1;
            var on = new bool[n, 2];
            foreach (var r in region.Land.Rails.Where(r => r.Line == f.Line && r.Kind != "barrier"))
                for (int i = (int)Math.Round(r.S0 / Part); i < (int)Math.Round(r.S1 / Part) && i < n; i++) on[i, r.Off0 > 0 ? 1 : 0] = true;
            return on;
        }).ToArray();
    }

    public GroundPoint? At(double x, double y) => At(x, y, float.MaxValue);

    public GroundPoint? At(double x, double y, float below)
    {
        GroundPoint? best = null;
        foreach (var f in _roads)
        {
            if (!f.Line.Locate(x, y, out double s, out double off)) continue;
            double beside = Math.Abs(off) - f.HalfAt(s);
            string kind = f.Over!.Kind(s);
            if (beside > (kind == "" ? Landscape.Verge : Landscape.Aside)) continue;
            var (z, slope) = f.Over.At(s);
            if (kind == "bridge" && z > below || kind == "tunnel" && below > z + Landscape.Room) continue;
            var way = f.Line.Way(s);
            // the strip beside the road falls a little
            double drop = kind == "" && beside > 0 ? beside * .1 : 0, side = drop > 0 ? -.1 * Math.Sign(off) : 0;
            if (best is { } b && b.Height > z - drop) continue;
            best = new((float)(z - drop), beside <= 0 ? Surface.Road : Surface.Grass, new((float)(way.X * slope - way.Y * side), (float)(way.Y * slope + way.X * side)));
        }
        if (best == null)
            foreach (var (r, z) in _mouths)
                if (r.Contains(x, y) || r.Grow(Landscape.Verge).Contains(x, y) && !Array.Exists(_towns, t => t.Contains(x, y))) return new((float)z, r.Contains(x, y) ? Surface.Road : Surface.Grass);
        return best;
    }

    /// <summary>The height of the road there, whether it runs on the ground, on a bridge or in a tunnel.</summary>
    public float? Street(double x, double y)
    {
        foreach (var f in _roads) if (f.Line.Locate(x, y, out double s, out double off) && Math.Abs(off) < f.HalfAt(s)) return (float)f.Z(s);
        return null;
    }

    public (float Top, float Bottom)? Over(double x, double y, float above)
    {
        foreach (var f in _roads)
        {
            if (!f.Line.Locate(x, y, out double s, out double off) || Math.Abs(off) > f.HalfAt(s) + Landscape.Aside) continue;
            float z = (float)f.Z(s);
            string kind = f.Over!.Kind(s);
            if (kind == "bridge" && z - Thick > above) return (z, z - Thick);
            if (kind == "tunnel" && above < z + Landscape.Room && above > z - 2) return (z + (float)Landscape.Room + 1, z + (float)Landscape.Room);
        }
        return null;
    }

    public Vector2 PushOut(double x, double y, float radius, float height)
    {
        for (int k = 0; k < _roads.Length; k++)
        {
            var f = _roads[k];
            if (!f.Line.Locate(x, y, out double s, out double off)) continue;
            double z = f.Z(s), rail = f.RailAt(s), a = Math.Abs(off);
            string kind = f.Over!.Kind(s);
            if (height > z + (kind == "tunnel" ? Landscape.Room : High) || height < z - 1.5) continue;
            double push = 0;
            if (_guarded[k][Math.Min((int)(s / Part), _guarded[k].GetLength(0) - 1), off > 0 ? 1 : 0] && Math.Abs(a - rail) < radius + .08)
                push = a < rail || kind == "tunnel" ? rail - radius - .08 - a : rail + radius + .08 - a;
            else if (!f.Narrow && a < radius + .28 && s > FreewayShape.BarrierFrom && s < f.Line.Length - FreewayShape.BarrierFrom) push = radius + .28 - a;
            if (push == 0) continue;
            var way = f.Line.Way(s);
            push *= off < 0 ? -1 : 1;
            return new((float)(-way.Y * push), (float)(way.X * push));
        }
        return Vector2.Zero;
    }
}
