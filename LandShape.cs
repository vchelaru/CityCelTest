using CityGen;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics.PackedVector;

namespace CityCelTest;

/// <summary>What the land looks like, for LandViews: the ground with its roads cut into it, and what grows and stands on it. The mesh is made for one eye: its squares grow with the distance.</summary>
sealed class LandShape
{
    public sealed record Way(LandRoad Road, (Spot At, double Z, string Kind)[] Points, double Half);

    readonly Land _land;
    readonly List<Rect> _towns;
    readonly Palette _palette;
    public readonly Way[] Roads;
    readonly Dictionary<(int, int), List<(Way Way, int I)>> _near = new();
    const double Square = 60;
    public readonly HashSet<CelModel> Made = new();

    public LandShape(Land land, LandRoad[] roads, List<Rect> towns, Palette palette)
    {
        (_land, _towns, _palette) = (land, towns, palette);
        Roads = roads.Select(r => new Way(r, Fine(r.Points), r.Plan.Kind == "freeway" ? 9.4 : 3.9)).ToArray();
        foreach (var w in Roads)
            for (int i = 0; i + 1 < w.Points.Length; i++)
            {
                if (w.Points[i].Kind != "") continue;
                var p = w.Points[i].At;
                for (int a = -1; a <= 1; a++) for (int b = -1; b <= 1; b++)
                    {
                        var key = ((int)Math.Floor(p.X / Square) + a, (int)Math.Floor(p.Y / Square) + b);
                        if (!_near.TryGetValue(key, out var l)) _near[key] = l = new();
                        l.Add((w, i));
                    }
            }
    }

    /// <summary>A point every 3 m, on a smooth curve.</summary>
    static (Spot, double, string)[] Fine((Spot At, double Z, string Kind)[] p)
    {
        var all = new List<(Spot, double, string)>();
        for (int i = 0; i + 1 < p.Length; i++)
        {
            var (a, b, c, d) = (p[Math.Max(i - 1, 0)], p[i], p[i + 1], p[Math.Min(i + 2, p.Length - 1)]);
            for (int k = 0; k < 3; k++)
            {
                double t = k / 3.0, w0 = t * (t * (2 - t) - 1) / 2, w1 = (t * t * (3 * t - 5) + 2) / 2, w2 = t * (t * (4 - 3 * t) + 1) / 2, w3 = t * t * (t - 1) / 2;
                all.Add((a.At * w0 + b.At * w1 + c.At * w2 + d.At * w3, a.Z * w0 + b.Z * w1 + c.Z * w2 + d.Z * w3, b.Kind));
            }
        }
        all.Add(p[^1]);
        return all.ToArray();
    }

    /// <summary>Meters from the middle of the closest road on the ground, and how high it is there.</summary>
    (double Off, double Z, double Half) Road(double x, double y)
    {
        if (!_near.TryGetValue(((int)Math.Floor(x / Square), (int)Math.Floor(y / Square)), out var l)) return (1e9, 0, 0);
        var best = (Off: 1e9, Z: 0.0, Half: 0.0);
        foreach (var (w, i) in l)
        {
            var (a, b) = (w.Points[i], w.Points[i + 1]);
            double wx = b.At.X - a.At.X, wy = b.At.Y - a.At.Y, t = Math.Clamp(((x - a.At.X) * wx + (y - a.At.Y) * wy) / Math.Max(wx * wx + wy * wy, 1e-6), 0, 1);
            double dx = x - a.At.X - wx * t, dy = y - a.At.Y - wy * t, d = Math.Sqrt(dx * dx + dy * dy);
            if (d < best.Off) best = (d, a.Z + (b.Z - a.Z) * t, w.Half);
        }
        return best;
    }

    static double Smooth(double t) { t = Math.Clamp(t, 0, 1); return t * t * (3 - 2 * t); }

    public double Height(double x, double y) => Ground(x, y).Z;

    /// <summary>The ground with the roads cut into it and filled up below them, and lowered below the towns, which bring their own.</summary>
    (double Z, double Water, double Road, bool Cut) Ground(double x, double y)
    {
        var (z, water) = _land.Ground(x, y, true);
        var (off, h, half) = Road(x, y);
        bool cut = false;
        if (off < 1e8)
        {
            double beside = off - half - 1.6;
            double bed = h - .25 - (beside > 0 ? 0 : .1);
            cut = beside > 0 && z > bed + beside * 1.5;
            z = beside <= 0 ? bed : Math.Clamp(z, bed - beside * (half > 6 ? .75 : 5), bed + Math.Max(beside - .5, 0) * 1.5);
            if (beside < 2) water = -1e9;
        }
        foreach (var t in _towns) if (x > t.X0 + 1 && x < t.X1 - 1 && y > t.Y0 + 1 && y < t.Y1 - 1) { z = Math.Min(z, z - 5); water = -1e9; }
        return (z, water, off - half, cut);
    }

    static double Hash(double a, double b)
    {
        uint h = (uint)((int)a * 374761393 + (int)b * 668265263 + 12345);
        h = (h ^ h >> 13) * 1274126177;
        return ((h ^ h >> 16) & 0xffff) / 65536.0;
    }

    static double Noise(double x, double y)
    {
        double fx = Math.Floor(x), fy = Math.Floor(y), u = Smooth(x - fx), v = Smooth(y - fy);
        double l = Hash(fx, fy) + (Hash(fx + 1, fy) - Hash(fx, fy)) * u, r = Hash(fx, fy + 1) + (Hash(fx + 1, fy + 1) - Hash(fx, fy + 1)) * u;
        return l + (r - l) * v;
    }

    bool InTown(double x, double y, double around) { foreach (var t in _towns) if (x > t.X0 - around && x < t.X1 + around && y > t.Y0 - around && y < t.Y1 + around) return true; return false; }

    /// <summary>Do trees stand there? slope: of the land.</summary>
    bool Wood(double x, double y, double z, double slope, double road) => Dense(x, y, z, slope, road) > .5;

    /// <summary>0 in the open to 1 deep in a wood.</summary>
    double Dense(double x, double y, double z, double slope, double road)
    {
        if (z < 4 || road < 6 || z > 1180 + 160 * Noise(x / 120, y / 120)) return 0;
        double wild = Noise(x / 260, y / 260) * .6 + Noise(x / 70 + 3, y / 70) * .4;
        double some = Smooth((slope - .03) / .07) * Smooth((wild - .3) / .24);
        double dense = Math.Max(Smooth((slope - .1) / .16), some) + (Noise(x / 19 + 2, y / 19) - .5) * .5;
        return Math.Clamp(dense, 0, 1) * Smooth((road - 4) / 9);
    }

    static double Beside(double x, double y, Spot a, Spot b)
    {
        var way = b - a;
        double t = Math.Clamp(((x - a.X) * way.X + (y - a.Y) * way.Y) / (way.X * way.X + way.Y * way.Y), 0, 1);
        return (new Spot(x, y) - a - way * t).Length;
    }

    /// <summary>The crowns of a wood from far away: rounded heaps, larger ones for places farther off.</summary>
    static double Crown(double x, double y, double size)
    {
        double best = 0;
        double cx = Math.Floor(x / size), cy = Math.Floor(y / size);
        for (int a = -1; a <= 1; a++) for (int b = -1; b <= 1; b++)
            {
                double px = (cx + a + .5 + (Hash(cx + a, cy + b) - .5) * .7) * size, py = (cy + b + .5 + (Hash(cy + b, cx + a + 7) - .5) * .7) * size;
                double d = ((x - px) * (x - px) + (y - py) * (y - py)) / (size * size * .62);
                if (d < 1) best = Math.Max(best, Math.Sqrt(1 - d) * (.75 + .5 * Hash(cx + a + 3, cy + b)));
            }
        return best;
    }

    /// <summary>Is there high ground a short way inland?</summary>
    bool Cliffs(double x, double y)
    {
        foreach (var (a, b) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1), (.7, .7), (-.7, .7), (.7, -.7), (-.7, -.7) }) if (_land.Height(x + a * 105, y + b * 105) > 30) return true;
        return false;
    }

    readonly System.Collections.Concurrent.ConcurrentDictionary<(double, double), double> _turns = new();

    /// <summary>The fields of a village lie along the nearest river or road.</summary>
    double Turn(double x, double y) => _turns.GetOrAdd((x, y), _ =>
    {
        double best = 1500, turn = Hash(x, y) * 1.5;
        void Try(Spot a, Spot b)
        {
            double d = Beside(x, y, a, b);
            if (d < best && (b - a).Length > 1) (best, turn) = (d, Math.Atan2(b.Y - a.Y, b.X - a.X));
        }
        foreach (var r in _land.Rivers.Where(r => r.Level < 3)) for (int i = 0; i + 1 < r.Nodes.Length; i++) Try(r.Nodes[i].At, r.Nodes[i + 1].At);
        foreach (var w in Roads) for (int i = 0; i + 20 < w.Points.Length; i += 20) Try(w.Points[i].At, w.Points[i + 20].At);
        return turn;
    });

    /// <summary>The land of each village was laid out by itself: which way its fields lie, meters to the lane between it and the next, and how wide its fields are.</summary>
    (double Turn, double Edge, double Size) Farmland(double x, double y)
    {
        const double size = 720;
        double cx = Math.Floor(x / size), cy = Math.Floor(y / size), best = 1e9, next = 1e9, bx = 0, by = 0;
        for (int a = -1; a <= 1; a++) for (int b = -1; b <= 1; b++)
            {
                double px = (cx + a + .15 + .7 * Hash(cx + a + 50, cy + b)) * size, py = (cy + b + .15 + .7 * Hash(cy + b, cx + a + 60)) * size, d = Math.Sqrt((x - px) * (x - px) + (y - py) * (y - py));
                if (d < best) (next, best, bx, by) = (best, d, px, py);
                else if (d < next) next = d;
            }
        return (Turn(bx, by), (next - best) / 2, 26 + 34 * Hash(bx, by + 9));
    }

    const double Trees0 = 420;                                    // up to there every tree is a model

    string Kind(double x, double y, double z, double water, double slope, double road, double far)
    {
        if (z < 0 || water > z && water > -100) return "water";
        double shore = z < 40 ? _land.Shore(x, y) : 1e9;
        if (road < 1.8) return "verge";
        if (shore < 200 && slope > .72) return "stone";
        if (shore < 45 && slope < .3 && z < 5) return Cliffs(x, y) ? shore < 16 + 14 * Noise(x / 14, y / 14) ? "stone" : "verge" : "sand";
        if (Wood(x, y, z, slope, road)) return Noise(x / 190 + 40, y / 190) > .56 ? "cedar" : far > Trees0 ? "leaf_dark" : "bank";
        if (z > 1330 + 230 * Noise(x / 90 + 6, y / 90) && slope < 1.2) return "snow";
        if (z > 1150) return "ballast";
        if (slope > 1.05) return "stone";
        if (slope > .5) return "bank";
        if (slope < .065 && z < 330 && !InTown(x, y, 60))
        {
            // paddies, along the way the land falls, in blocks between farm tracks
            var (turn, edge, size) = Farmland(x, y);
            if (edge < 3.5 && far < 2600) return "dirt";
            double u = x * Math.Cos(turn) + y * Math.Sin(turn), v = y * Math.Cos(turn) - x * Math.Sin(turn);
            double across = u - Math.Floor(u / size) * size, along = v - Math.Floor(v / 104) * 104;
            if (far < 900 && (across < 1.6 || along < 3.2)) return along < 3.2 ? "dirt" : "verge";
            double h = Hash(Math.Floor(u / size), Math.Floor(v / 104)), wet = Noise(x / 420 + 11, y / 420);
            return h < (wet > .74 ? .3 : 0) ? "water" : h < .62 ? "rice" : h < .86 ? "field" : wet < .4 ? h < .95 ? "wheat" : "stubble" : "rice";
        }
        return Noise(x / 60, y / 60) > .5 ? "field" : "grass";
    }

    // ---------------------------------------------------------------- the mesh

    readonly List<SolidVertex> _v = new();
    readonly List<int> _i = new();
    readonly List<Edge> _e = new();
    float _down;
    Vector3 _air;
    (double X, double Y, double Z) _eye;

    Color Hazed(Color c, double far)
    {
        // in steps, as everything here
        far /= Math.Max(1, _eye.Z / 900);
        float share = far < 900 ? 0 : far < 1900 ? .07f : far < 3300 ? .16f : far < 5200 ? .28f : far < 7800 ? .42f : far < 11000 ? .56f : .68f;
        return new Color(Vector3.Lerp(c.ToVector3(), _air, share));
    }

    IEnumerable<(CelModel Model, bool Shadow)> Take(ToGraphics graphics, bool shadow)
    {
        if (_v.Count == 0) yield break;
        var m = new CelModel(graphics, _v.ToArray(), _i.ToArray(), _e.ToArray());
        _v.Clear(); _i.Clear(); _e.Clear();
        Made.Add(m);
        yield return (m, shadow);
    }

    public IEnumerable<(CelModel Model, bool Shadow)> Mesh((double X, double Y, double Z) eye, double heading, double half, Vector3 air, float down, ToGraphics graphics)
    {
        (_eye, _air, _down) = (eye, air, down);
        const int columns = 1900;
        half = Math.Min(half, 1.45);
        // rings about a pixel apart as the eye sees flat ground, and where that is less than the share that slopes need, that
        double over = Math.Max(eye.Z - Math.Max(_land.Height(eye.X, eye.Y), 0), 1), start = Math.Max(1.2, over * .5);
        var dist = new List<double> { start };
        while (dist[^1] < 24000) { double d = dist[^1]; dist.Add(d + Math.Clamp(d * d / (1143 * over) * 1.3, .03, Math.Max(d * .0032, .05))); }
        int rings = dist.Count;
        var bare = new double[(columns + 1) * rings];
        var water = new double[bare.Length];
        var road = new double[bare.Length];
        var bank = new bool[bare.Length];
        var ways = Enumerable.Range(0, columns + 1).Select(c => heading + half - 2 * half * c / columns).Select(a => (Math.Cos(a), Math.Sin(a))).ToArray();
        (double X, double Y) At(int c, int r) => (eye.X + ways[c].Item1 * dist[r], eye.Y + ways[c].Item2 * dist[r]);
        Parallel.For(0, rings, r => { for (int c = 0; c <= columns; c++) { var (x, y) = At(c, r); int q = r * (columns + 1) + c; (bare[q], water[q], road[q], bank[q]) = Ground(x, y); } });
        // the slope of the land over some 18 m, however small the squares are
        var top = new float[bare.Length];
        var kind = new string[bare.Length];
        var raised = new bool[bare.Length];
        Parallel.For(0, rings, r =>
        {
            double d = dist[r], wide = 2 * half * d / columns;
            int dc = Math.Clamp((int)Math.Round(9 / wide), 1, 300), r0 = r, r1 = r;
            while (r0 > 0 && d - dist[r0] < 9) r0--;
            while (r1 < rings - 1 && dist[r1] - d < 9) r1++;
            for (int c = 0; c <= columns; c++)
            {
                int q = r * (columns + 1) + c;
                var (x, y) = At(c, r);
                double slope;
                if (dc < 300)
                {
                    int c0 = Math.Max(c - dc, 0), c1 = Math.Min(c + dc, columns);
                    double sx = (bare[r * (columns + 1) + c1] - bare[r * (columns + 1) + c0]) / ((c1 - c0) * wide), sr = (bare[r1 * (columns + 1) + c] - bare[r0 * (columns + 1) + c]) / (dist[r1] - dist[r0]);
                    slope = Math.Sqrt(sx * sx + sr * sr);
                }
                else { double sx = Height(x + 9, y) - Height(x - 9, y), sy = Height(x, y + 9) - Height(x, y - 9); slope = Math.Sqrt(sx * sx + sy * sy) / 18; }
                double z = bare[q];
                string k = bank[q] ? "concrete" : Kind(x, y, z, water[q], slope, road[q], d);
                kind[q] = k;
                if (k == "water") z = Math.Max(water[q], z < 0 ? 0 : z + .05);
                else if (d > Trees0 - 60 && k is "cedar" or "leaf_dark" && d > Trees0 - 60 && Dense(x, y, z, slope, road[q]) is > .5 and var dense && !InTown(x, y, 15))
                {
                    double size = d < 1500 ? 9 : d < 3000 ? 14 : d < 5500 ? 24 : 40;
                    double share = Smooth((d - Trees0 + 60) / 120) * (.25 + .75 * Smooth((dense - .5) / .35));
                    z += share * (4 + Crown(x, y, size) * Math.Min(size * .55, 11));
                    raised[q] = share > .2;
                }
                top[q] = (float)(z - down);
            }
        });
        var place = new Vector3[bare.Length];
        var normal = new Vector3[bare.Length];
        Parallel.For(0, rings, r => { for (int c = 0; c <= columns; c++) { var (x, y) = At(c, r); place[r * (columns + 1) + c] = new Vector3((float)x, (float)y, top[r * (columns + 1) + c]); } });
        Parallel.For(0, rings, r =>
        {
            for (int c = 0; c <= columns; c++)
            {
                int q = r * (columns + 1) + c, l = c > 0 ? q - 1 : q, right = c < columns ? q + 1 : q, near = r > 0 ? q - columns - 1 : q, far = r < rings - 1 ? q + columns + 1 : q;
                normal[q] = Vector3.Normalize(Vector3.Cross(place[right] - place[l], place[far] - place[near]));
            }
        });
        // what stands behind higher ground isn't made
        var shown = new bool[bare.Length];
        Parallel.For(0, columns + 1, c =>
        {
            float best = float.MinValue;
            for (int r = 0; r < rings; r++)
            {
                int q = r * (columns + 1) + c;
                float a = (place[q].Z - (float)(eye.Z - down)) / (float)dist[r];
                shown[q] = a >= best - .002f;
                best = Math.Max(best, a);
            }
        });
        // in parts, so that no buffer gets too large. Corners are shared by the squares of one color
        const int part = 200;
        var made = new Dictionary<(int, string), int>();
        for (int r0 = 0; r0 < rings - 1; r0 += part)
        {
            int r1 = Math.Min(r0 + part, rings - 1);
            made.Clear();
            for (int r = r0; r < r1; r++)
                for (int c = 0; c < columns; c++)
                {
                    int q = r * (columns + 1) + c, q1 = q + 1, q2 = q + columns + 2, q3 = q + columns + 1;
                    if (!shown[q] && !shown[q1] && !shown[q2] && !shown[q3]) continue;
                    string k = raised[q] ? kind[q] : raised[q1] ? kind[q1] : raised[q2] ? kind[q2] : raised[q3] ? kind[q3] : kind[q];
                    int a = Corner(q), b = Corner(q1), e = Corner(q2), f = Corner(q3);
                    _i.AddRange([a, b, e, a, e, f]);

                    int Corner(int at)
                    {
                        if (made.TryGetValue((at, k), out int i)) return i;
                        double d = dist[at / (columns + 1)];
                        var (light, mid, shade) = _palette[k];
                        if (k == "water") (light, mid) = (mid, mid);
                        _v.Add(new SolidVertex { Position = place[at], Normal = new NormalizedShort4(new Vector4(k == "water" ? Vector3.UnitZ : normal[at], 0)), Light = Hazed(light, d), Mid = Hazed(mid, d), Shade = Hazed(shade, d) });
                        return made[(at, k)] = _v.Count - 1;
                    }
                }
            foreach (var m in Take(graphics, false)) yield return m;
        }
        Skyline(place, normal, columns, rings);
        Ways();
        Works();
        Rocks();
        foreach (var m in Take(graphics, true)) yield return m;
    }

    /// <summary>Ink where the land ends in front of land that is much farther away.</summary>
    void Skyline(Vector3[] place, Vector3[] normal, int columns, int rings)
    {
        var eye = new Vector3((float)_eye.X, (float)_eye.Y, (float)_eye.Z - _down);
        // for each column, the rings after which the ground hides itself for a good while
        var ends = new List<(int Ring, float Gap)>[columns + 1];
        Parallel.For(0, columns + 1, c =>
        {
            var l = ends[c] = new();
            float best = float.MinValue;
            int at = 0;
            float Dist(int r) { var p = place[r * (columns + 1) + c]; return MathF.Sqrt((p.X - eye.X) * (p.X - eye.X) + (p.Y - eye.Y) * (p.Y - eye.Y)); }
            for (int r = 0; r < rings; r++)
            {
                float d = Dist(r), a = (place[r * (columns + 1) + c].Z - eye.Z) / d;
                if (a < best) continue;
                if (r > at + 3 && Dist(at) is var from && from > 60 && d - from > 30 + from * .07f) l.Add((at, d - from));
                (best, at) = (a, r);
            }
            if (at < rings - 2) l.Add((at, 1e6f));
        });
        for (int c = 0; c < columns; c++)
            foreach (var (r, gap) in ends[c])
            {
                float d = Vector3.Distance(place[r * (columns + 1) + c], eye);
                var next = ends[c + 1].Where(n => Math.Abs(n.Ring - r) < 22).OrderBy(n => Math.Abs(n.Ring - r)).ToList();
                if (next.Count == 0) continue;
                Vector3 a = place[r * (columns + 1) + c], b = place[next[0].Ring * (columns + 1) + c + 1];
                var n0 = normal[r * (columns + 1) + c];
                _e.Add(new(a, b, n0, n0, 1, d < 1500 ? 1.5f : 1.9f + d * .00025f, 1000, 0));
            }
    }

    void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 d, string color, float lift = 0)
    {
        var (light, mid, shade) = _palette[color];
        double far = Math.Sqrt(Math.Pow(a.X - _eye.X, 2) + Math.Pow(a.Y - _eye.Y, 2));
        (light, mid, shade) = (Hazed(light, far), Hazed(mid, far), Hazed(shade, far));
        var n = Vector3.Normalize(Vector3.Cross(c - a, d - b));
        int o = _v.Count;
        foreach (var p in new[] { a, b, c, d }) _v.Add(new SolidVertex { Position = p, Normal = new NormalizedShort4(new Vector4(n, lift / .05f)), Light = light, Mid = mid, Shade = shade });
        _i.AddRange([o, o + 1, o + 2, o, o + 2, o + 3]);
    }

    void Ink(Vector3 a, Vector3 b, float width = 1.1f, float size = 4) => _e.Add(new(a, b, Vector3.UnitZ, Vector3.UnitZ, 1, width, size, 0));

    /// <summary>A box from its middle at the bottom: half its length along way, half its width across, height. With ink on its edges.</summary>
    void Box(Vector3 at, Vector3 way, float along, float wide, float high, string color)
    {
        way.Z = 0; way.Normalize();
        var side = new Vector3(-way.Y, way.X, 0);
        Vector3 P(int x, int y, int z) => at + way * (along * x) + side * (wide * y) + Vector3.UnitZ * (high * z);
        Face(P(-1, -1, 1), P(1, -1, 1), P(1, 1, 1), P(-1, 1, 1), color);
        Face(P(-1, -1, 0), P(1, -1, 0), P(1, -1, 1), P(-1, -1, 1), color);
        Face(P(1, 1, 0), P(-1, 1, 0), P(-1, 1, 1), P(1, 1, 1), color);
        Face(P(1, -1, 0), P(1, 1, 0), P(1, 1, 1), P(1, -1, 1), color);
        Face(P(-1, 1, 0), P(-1, -1, 0), P(-1, -1, 1), P(-1, 1, 1), color);
        float size = Math.Max(high, along) * 2;
        foreach (var (x, y) in new[] { (-1, -1), (1, -1), (1, 1), (-1, 1) }) Ink(P(x, y, 0), P(x, y, 1), 1, size);
        Ink(P(-1, -1, 1), P(1, -1, 1), 1, size); Ink(P(1, -1, 1), P(1, 1, 1), 1, size); Ink(P(1, 1, 1), P(-1, 1, 1), 1, size); Ink(P(-1, 1, 1), P(-1, -1, 1), 1, size);
    }

    /// <summary>Between two points, with a thickness: a cable, an arch.</summary>
    void Beam(Vector3 a, Vector3 b, float half, string color)
    {
        var way = Vector3.Normalize(b - a);
        var side = Vector3.Normalize(Vector3.Cross(way, Math.Abs(way.Z) > .95f ? Vector3.UnitX : Vector3.UnitZ)) * half;
        var up = Vector3.Normalize(Vector3.Cross(side, way)) * half;
        Vector3[] c = [side + up, -side + up, -side - up, side - up];
        for (int i = 0; i < 4; i++) { var (p, q) = (c[i], c[(i + 1) % 4]); Face(a + p, a + q, b + q, b + p, color); if (half > .3f) Ink(a + p, b + p, 1, half * 12); }
    }

    // ---------------------------------------------------------------- roads

    void Ways()
    {
        foreach (var w in Roads)
        {
            int n = w.Points.Length;
            var left = new Vector3[n];
            var mid = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                var d = (w.Points[Math.Min(i + 1, n - 1)].At - w.Points[Math.Max(i - 1, 0)].At).Unit;
                left[i] = new Vector3(-(float)d.Y, (float)d.X, 0);
                mid[i] = new Vector3((float)w.Points[i].At.X, (float)w.Points[i].At.Y, (float)w.Points[i].Z - _down);
            }
            float half = (float)w.Half;
            for (int i = 0; i + 1 < n; i++)
            {
                string kind = w.Points[i].Kind;
                if (kind == "tunnel") continue;
                double far = Math.Sqrt(Math.Pow(mid[i].X - _eye.X, 2) + Math.Pow(mid[i].Y - _eye.Y, 2));
                float up = (float)(far * .0006);                           // so that the coarse ground of far places doesn't cover it
                Vector3 P(int k, float off, float z = 0) => mid[k] + left[k] * off + Vector3.UnitZ * (z + up);
                void Strip(float a, float b, string color, float lift, float z = 0) => Face(P(i, a, z), P(i + 1, a, z), P(i + 1, b, z), P(i, b, z), color, lift);
                Strip(-half, half, "road", 0);
                if (far < 2600)
                {
                    Strip(half - .5f, half - .3f, "paint", .02f, .01f); Strip(-half + .3f, -half + .5f, "paint", .02f, .01f);
                    if (half > 6)
                    {
                        Strip(-.5f, .5f, "concrete", 0, .8f);
                        Face(P(i, -.5f), P(i + 1, -.5f), P(i + 1, -.5f, .8f), P(i, -.5f, .8f), "concrete"); Face(P(i + 1, .5f), P(i, .5f), P(i, .5f, .8f), P(i + 1, .5f, .8f), "concrete");
                        if (i % 4 < 2) { Strip(4.7f, 4.9f, "paint", .02f, .01f); Strip(-4.9f, -4.7f, "paint", .02f, .01f); }
                    }
                    else if (w.Road.Plan.Kind == "mountain") Strip(-.1f, .1f, "yellow", .02f, .01f);
                    else if (i % 4 < 2) Strip(-.1f, .1f, "paint", .02f, .01f);
                }
                if (far < 900 && kind == "")
                    foreach (int s in new[] { -1, 1 })
                    {
                        // the frame of beams that holds a high bank
                        const float rise = 1.5f, row = 2.4f;
                        float High(int k)
                        {
                            float b = 1;
                            for (; b < 30; b += 1) { var q = P(k, s * (half + 1.6f + b)); if (_land.Height(q.X, q.Y) - _down < mid[k].Z - .25f + (b - .5f) * rise) break; }
                            return b - 1;
                        }
                        float h0 = High(i), h1 = High(i + 1);
                        Vector3 On(int k, float b) => P(k, s * (half + 1.6f + b), -.18f + Math.Max(b - .5f, 0) * rise);
                        for (float b = row; b < Math.Min(h0, h1); b += row) Ink(On(i, b), On(i + 1, b), .9f, 3);
                        if (i % 2 == 0 && h0 > 2) Ink(On(i, .5f), On(i, h0), .9f, 3);
                    }
                Ink(P(i, half), P(i + 1, half), .9f, 5); Ink(P(i, -half), P(i + 1, -half), .9f, 5);
                // a rail where the ground falls away beside it
                foreach (int s in new[] { -1, 1 })
                {
                    float e = s * (half + .5f);
                    var o = P(i, s * (half + 7));
                    bool falls = kind == "bridge" || far < 1800 && Height(o.X, o.Y) < w.Points[i].Z - 1.6 || half > 6;
                    if (!falls || far > 1800 && kind != "bridge") continue;
                    if (kind == "bridge")
                    {
                        Face(P(i, e, -1.8f), P(i + 1, e, -1.8f), P(i + 1, e, .9f), P(i, e, .9f), "wall_gray"); Face(P(i + 1, e, -1.8f), P(i, e, -1.8f), P(i, e, .9f), P(i + 1, e, .9f), "wall_gray");
                        Ink(P(i, e, .9f), P(i + 1, e, .9f)); Ink(P(i, e, -1.8f), P(i + 1, e, -1.8f));
                        Strip(Math.Min(s * half, e), Math.Max(s * half, e), "concrete", 0);
                        continue;
                    }
                    Face(P(i, e, .4f), P(i + 1, e, .4f), P(i + 1, e, .75f), P(i, e, .75f), "white"); Face(P(i + 1, e, .4f), P(i, e, .4f), P(i, e, .75f), P(i + 1, e, .75f), "white");
                    Ink(P(i, e, .75f), P(i + 1, e, .75f), .8f, 3); Ink(P(i, e, .4f), P(i + 1, e, .4f), .8f, 3);
                    double foot = Height(o.X, o.Y) - _down - 1;
                    if (half < 6 && mid[i].Z - foot > 2)
                    {
                        // the wall it stands on
                        float deep = (float)(foot - mid[i].Z);
                        Face(P(i, e + s * .3f, deep), P(i + 1, e + s * .3f, deep), P(i + 1, e + s * .3f, .1f), P(i, e + s * .3f, .1f), "concrete"); Face(P(i + 1, e + s * .3f, deep), P(i, e + s * .3f, deep), P(i, e + s * .3f, .1f), P(i + 1, e + s * .3f, .1f), "concrete");
                        Ink(P(i, e + s * .3f, .1f), P(i + 1, e + s * .3f, .1f), 1, 5);
                        Strip(Math.Min(s * half, e + s * .3f), Math.Max(s * half, e + s * .3f), "concrete", 0, .05f);
                    }
                    if (i % 2 == 0 && far < 500) Box(P(i, e + s * .12f, -.3f), left[i], .06f, .06f, 1.1f, "gray");
                }
                if (kind == "bridge")
                {
                    Face(P(i, half + .5f, -1.8f), P(i + 1, half + .5f, -1.8f), P(i + 1, -half - .5f, -1.8f), P(i, -half - .5f, -1.8f), "concrete");
                    double below = _land.Height(mid[i].X, mid[i].Y);
                    bool hung = w.Road.Plan.Name is "Wangan" or "Yamate";
                    if (i % (hung ? 26 : 12) == 0 && w.Points[i].Z - below > 4 && !hung)
                        Box(new Vector3(mid[i].X, mid[i].Y, (float)Math.Max(below, -6) - _down - 2), new Vector3(-left[i].Y, left[i].X, 0), 1.1f, half * .6f, (float)(w.Points[i].Z - 1.8 - Math.Max(below, -6) + 2), "concrete");
                }
            }
            // where the road goes into a hill
            for (int i = 1; i < n; i++)
            {
                bool now = w.Points[i].Kind == "tunnel";
                if (now == (w.Points[i - 1].Kind == "tunnel")) continue;
                int k = now ? i - 1 : i;
                var way = Vector3.Normalize(mid[Math.Min(k + 1, n - 1)] - mid[Math.Max(k - 1, 0)]) * (now ? 1 : -1);          // into the hill
                Portal(mid[k], way, half);
            }
        }
        Bridges();
    }

    void Portal(Vector3 at, Vector3 into, float half)
    {
        var side = new Vector3(-into.Y, into.X, 0);
        float w = half + 1, h = half > 6 ? 8.5f : 6;
        Vector3 P(float x, float z, float deep = 0) => at + side * x + Vector3.UnitZ * z + into * deep;
        // a wall with an arched opening
        const int parts = 10;
        var arch = new List<(float X, float Z)> { (-w, 0) };
        for (int k = 0; k <= parts; k++) { float a = MathF.PI * k / parts; arch.Add((-w * MathF.Cos(a), h - 3.4f + 3.4f * MathF.Sin(a))); }
        arch.Add((w, 0));
        float high = h + 5, wide = w + 9;
        for (int k = 0; k + 1 < arch.Count; k++)
        {
            var (a, b) = (arch[k], arch[k + 1]);
            // seen from outside, x runs to the left of the way in
            Face(P(b.X, b.Z), P(a.X, a.Z), P(a.X, high), P(b.X, high), "concrete");
            Face(P(a.X, a.Z), P(b.X, b.Z), P(b.X, b.Z, 40), P(a.X, a.Z, 40), "arch");
            Ink(P(a.X, a.Z), P(b.X, b.Z), 1.6f, 20);
        }
        Face(P(w, -3), P(w, high), P(wide, high), P(wide, -3), "concrete"); Face(P(w, high), P(w, -3), P(wide, -3), P(wide, high), "concrete");
        Face(P(-wide, -3), P(-wide, high), P(-w, high), P(-w, -3), "concrete"); Face(P(-wide, high), P(-wide, -3), P(-w, -3), P(-w, high), "concrete");
        Face(P(w, 0, 39), P(-w, 0, 39), P(-w, h, 39), P(w, h, 39), "arch");
        Face(P(-wide, high), P(wide, high), P(wide, high, 14), P(-wide, high, 14), "stone"); Face(P(wide, high), P(-wide, high), P(-wide, high, 14), P(wide, high, 14), "stone");
        Ink(P(-wide, high), P(wide, high), 1.4f, 30);
        Face(P(-w, .02f), P(w, .02f), P(w, .02f, 40), P(-w, .02f, 40), "arch"); Face(P(w, .02f), P(-w, .02f), P(-w, .02f, 40), P(w, .02f, 40), "arch");
    }

    void Bridges()
    {
        foreach (var w in Roads)
        {
            int n = w.Points.Length;
            Vector3 At(int i) => new((float)w.Points[i].At.X, (float)w.Points[i].At.Y, (float)w.Points[i].Z - _down);
            // the longest bridge of the road
            int from = -1, to = -1;
            for (int i = 0; i < n; i++)
            {
                if (w.Points[i].Kind != "bridge") continue;
                int k = i;
                while (k < n && w.Points[k].Kind == "bridge") k++;
                if (k - i > to - from) (from, to) = (i, k - 1);
                i = k;
            }
            if (from < 0) continue;
            if (w.Road.Plan.Name == "Wangan")
            {
                // held by cables from two towers, 40% of its length apart
                int half = (int)((to - from) * .21);
                foreach (int t in new[] { (from + to) / 2 - half, (from + to) / 2 + half })
                {
                    var p = At(t);
                    var way = Vector3.Normalize(At(t + 1) - At(t - 1));
                    var side = new Vector3(-way.Y, way.X, 0);
                    float sea = -_down - 6, top = p.Z + 92, knee = p.Z - 3;
                    foreach (int s in new[] { -1, 1 })
                    {
                        Beam(new Vector3(p.X, p.Y, sea) + side * (s * 15), new Vector3(p.X, p.Y, knee) + side * (s * 14.5f), 2.6f, "white");
                        Beam(new Vector3(p.X, p.Y, knee) + side * (s * 14.5f), new Vector3(p.X, p.Y, top - 26) + side * (s * 2.2f), 2.1f, "white");
                    }
                    Beam(p + side * -14 - Vector3.UnitZ * 3.4f, p + side * 14 - Vector3.UnitZ * 3.4f, 1.6f, "white");
                    Beam(new Vector3(p.X, p.Y, top - 28), new Vector3(p.X, p.Y, top), 2.6f, "white");
                    Beam(new Vector3(p.X, p.Y, top), new Vector3(p.X, p.Y, top + 3), 1.4f, "vermilion");
                    for (int k = 1; k <= 15; k++)
                        foreach (int d in new[] { -1, 1 })
                        {
                            int i = t + d * (int)(k * (half * .92 / 15));
                            if (i < from || i > to) continue;
                            var q = At(i);
                            foreach (int s in new[] { -1, 1 }) Beam(new Vector3(p.X, p.Y, top - 2 - (15 - k) * 1.6f), q + side * (s * 9.7f), .16f, "white");
                        }
                }
                for (int i = from; i < to; i += 26)
                    if (Math.Abs(i - (from + to) / 2) > half * 1.9)
                        Box(At(i) with { Z = -_down - 6 }, At(i + 1) - At(i), 1.3f, 5, At(i).Z - 1.8f + _down + 6, "concrete");
            }
            else if (w.Road.Plan.Name == "Yamate")
            {
                // a red girder on slender pillars, deeper over each
                const int span = 24;
                for (int i = from; i + 4 <= to; i += 4)
                {
                    var (p, q) = (At(i), At(i + 4));
                    var side = Vector3.Normalize(new Vector3(-(q - p).Y, (q - p).X, 0));
                    float Deep(int k) => 3 + 5.5f * MathF.Pow(Math.Abs((k - from) % span / (span / 2f) - 1), 2.2f);
                    foreach (int s in new[] { -1, 1 })
                    {
                        Vector3 a = p + side * (s * 3.4f), b = q + side * (s * 3.4f);
                        Vector3 a1 = a - Vector3.UnitZ * (1.8f + Deep(i)), b1 = b - Vector3.UnitZ * (1.8f + Deep(i + 4));
                        a -= Vector3.UnitZ * 1.8f; b -= Vector3.UnitZ * 1.8f;
                        Face(a1, b1, b, a, "vermilion"); Face(b1, a1, a, b, "vermilion"); Ink(a1, b1, 1.2f, 20);
                    }
                    if ((i - from) % span != 0) continue;
                    double g = Math.Max(_land.Height(p.X, p.Y), 0) - _down;
                    if (p.Z - 10 - g > 2) Box(p with { Z = (float)g - 2 }, q - p, 1.5f, 3, p.Z - 10.3f - (float)g + 2, "wall_gray");
                }
            }
        }
    }

    // ---------------------------------------------------------------- what stands on the land

    /// <summary>Rocks in the water below the cliffs.</summary>
    void Rocks()
    {
        foreach (var coast in _land.Coasts)
            for (int i = 0; i < coast.Length; i++)
            {
                Spot a = coast[i], b = coast[(i + 1) % coast.Length], way = b - a;
                if (way.Length > 3000) continue;
                for (double s = 0; s < way.Length; s += 17)
                {
                    double h = Hash(s + a.X, a.Y), k = Hash(a.X, s + 5);
                    if (h > .55) continue;
                    foreach (int side in new[] { -1, 1 })
                    {
                        var p = a + way.Unit * s + new Spot(-way.Y, way.X).Unit * (side * (5 + 55 * k));
                        if (_land.Shore(p.X, p.Y) > -3) continue;
                        var inland = a + way.Unit * s - new Spot(-way.Y, way.X).Unit * (side * 100);
                        if (_land.Height(inland.X, inland.Y) < 26) continue;
                        float r = 2.5f + 7 * (float)Hash(s + 9, a.X), high = r * (.5f + 1.5f * (float)Hash(s, a.Y + 4));
                        var foot = new Vector3[7]; var top = new Vector3[7];
                        for (int n = 0; n < 7; n++)
                        {
                            double t = n * Math.Tau / 7;
                            var d = new Vector3((float)Math.Cos(t), (float)Math.Sin(t), 0);
                            var m = new Vector3((float)p.X, (float)p.Y, -_down);
                            foot[n] = m + d * r * (.8f + .4f * (float)Hash(n, s)) - Vector3.UnitZ;
                            top[n] = m + d * r * (.35f + .3f * (float)Hash(n + 3, s)) + Vector3.UnitZ * high * (.75f + .35f * (float)Hash(n + 6, s));
                        }
                        for (int n = 0; n < 7; n++)
                        {
                            int o = (n + 1) % 7;
                            Face(foot[n], foot[o], top[o], top[n], "stone");
                            Ink(top[n], top[o], 1.1f, r * 2); if (n % 2 == 0) Ink(foot[n], top[n], 1, r * 2);
                        }
                        Face(top[0], top[1], top[2], top[3], "stone"); Face(top[0], top[3], top[4], top[5], "stone"); Face(top[0], top[5], top[6], top[0], "stone");
                    }
                }
            }
    }

    /// <summary>A castle on its hill: a stone base and white floors that get smaller, each with its roof.</summary>
    void Works()
    {
        foreach (var m in _land.Marks.Where(m => m.Name == "Castle"))
        {
            var top = m.At;
            for (int i = -20; i <= 20; i++) for (int k = -20; k <= 20; k++) { var q = m.At + new Spot(i * 10, k * 10); if (_land.Height(q.X, q.Y) > _land.Height(top.X, top.Y)) top = q; }
            var at = new Vector3((float)top.X, (float)top.Y, (float)_land.Height(top.X, top.Y) - _down - 7);
            var way = Vector3.Normalize(new Vector3(1, .25f, 0));
            Tier(at, way, 24, 19, 15, "stone", .8f);
            float z = 15;
            foreach (var (l, w, h) in new[] { (17f, 13f, 6f), (13.5f, 10.5f, 5.5f), (10.5f, 8f, 5f), (7.5f, 5.8f, 4.6f), (5f, 4f, 4.2f) })
            {
                Tier(at + Vector3.UnitZ * z, way, l, w, h, "white", 1);
                Roof(at + Vector3.UnitZ * (z + h), way, l + 2.4f, w + 2.4f, 2.6f, l * .78f, w * .7f);
                z += h + 1.4f;
            }
        }

        void Tier(Vector3 at, Vector3 way, float l, float w, float h, string color, float narrow)
        {
            var side = new Vector3(-way.Y, way.X, 0);
            Vector3 P(int x, int y, int z) => at + way * (l * x * (z == 1 ? narrow : 1)) + side * (w * y * (z == 1 ? narrow : 1)) + Vector3.UnitZ * (h * z);
            foreach (var (a, b) in new[] { ((-1, -1), (1, -1)), ((1, -1), (1, 1)), ((1, 1), (-1, 1)), ((-1, 1), (-1, -1)) })
            {
                Face(P(a.Item1, a.Item2, 0), P(b.Item1, b.Item2, 0), P(b.Item1, b.Item2, 1), P(a.Item1, a.Item2, 1), color);
                Ink(P(a.Item1, a.Item2, 0), P(a.Item1, a.Item2, 1), 1, l);
            }
            Face(P(-1, -1, 1), P(1, -1, 1), P(1, 1, 1), P(-1, 1, 1), color);
        }

        void Roof(Vector3 at, Vector3 way, float l, float w, float h, float l1, float w1)
        {
            var side = new Vector3(-way.Y, way.X, 0);
            Vector3 P(int x, int y, bool up) => at + way * ((up ? l1 : l) * x) + side * ((up ? w1 : w) * y) + Vector3.UnitZ * (up ? h : 0);
            foreach (var (a, b) in new[] { ((-1, -1), (1, -1)), ((1, -1), (1, 1)), ((1, 1), (-1, 1)), ((-1, 1), (-1, -1)) })
            {
                Face(P(a.Item1, a.Item2, false), P(b.Item1, b.Item2, false), P(b.Item1, b.Item2, true), P(a.Item1, a.Item2, true), "roof_gray");
                Ink(P(a.Item1, a.Item2, false), P(b.Item1, b.Item2, false), 1.3f, l * 2); Ink(P(a.Item1, a.Item2, false), P(a.Item1, a.Item2, true), 1.1f, l * 2);
            }
            Face(P(-1, -1, true), P(1, -1, true), P(1, 1, true), P(-1, 1, true), "roof_gray");
            Face(P(-1, 1, false), P(1, 1, false), P(1, -1, false), P(-1, -1, false), "roof_gray");
        }
    }

    double Slope(double x, double y) { double sx = _land.Height(x + 9, y) - _land.Height(x - 9, y), sy = _land.Height(x, y + 9) - _land.Height(x, y - 9); return Math.Sqrt(sx * sx + sy * sy) / 18; }

    /// <summary>Every tree close by.</summary>
    public List<(string, Vector4)> Trees(Spot eye, double heading)
    {
        const double apart = 7.6;
        int n = (int)(Trees0 * 1.06 / apart);
        double cx = Math.Floor(eye.X / apart), cy = Math.Floor(eye.Y / apart);
        var rows = new List<(string, Vector4)>[2 * n + 1];
        Parallel.For(-n, n + 1, i =>
        {
            var row = rows[i + n] = new();
            for (int k = -n; k <= n; k++)
            {
                double a = cx + i, b = cy + k, x = (a + Hash(a, b)) * apart, y = (b + Hash(b, a + 9)) * apart, d = (new Spot(x, y) - eye).Length;
                if (d < 14 || d > Trees0 * 1.05 || InTown(x, y, 12)) continue;
                var (z, water, road, _) = Ground(x, y);
                double slope = Slope(x, y);
                double dense = Dense(x, y, z, slope, road);
                if (road < 5 || water > z || dense < .3 + .4 * Hash(a + 2, b + 8) || _land.Shore(x, y) < 25) continue;
                bool cedar = Noise(x / 190 + 40, y / 190) > .56;
                float turn = (float)(Hash(a + 5, b) * Math.Tau);
                row.Add((dense < .62 || road < 13 ? Hash(a, b + 3) < .5 ? "tree_1_14" : "tree_2_14" : cedar ? "cedars" : Hash(a, b + 3) < .5 ? "woods_1" : "woods_2", new Vector4((float)x, (float)y, (float)z - .4f, turn)));
            }
        });
        return rows.SelectMany(r => r).ToList();
    }

    /// <summary>Villages: farmhouses in small groups on the flat land, and by themselves along the roads.</summary>
    public List<(string, Vector4)> Houses(Spot eye)
    {
        var all = new List<(string, Vector4)>();
        const double apart = 640;
        for (double a = Math.Floor(_land.Bounds.X0 / apart); a < _land.Bounds.X1 / apart; a++)
            for (double b = Math.Floor(_land.Bounds.Y0 / apart); b < _land.Bounds.Y1 / apart; b++)
            {
                if (Hash(a + 31, b) > .5) continue;
                double x = (a + .2 + .6 * Hash(a, b + 11)) * apart, y = (b + .2 + .6 * Hash(b, a + 12)) * apart;
                if (_land.Height(x, y) < 3 || Slope(x, y) > .05 || _land.Height(x, y) > 420) continue;
                int count = 9 + (int)(Hash(a, b) * 22);
                for (int i = 0; i < count; i++)
                {
                    // on a loose grid with a common direction
                    double u = (i % 6 - 2.5) * 21 + 7 * Hash(i, a), v = (i / 6 - 2) * 24 + 7 * Hash(i, b), t = .22;
                    double hx = x + u * Math.Cos(t) - v * Math.Sin(t), hy = y + u * Math.Sin(t) + v * Math.Cos(t);
                    var (z, water, road, _) = Ground(hx, hy);
                    if (road < 14 || water > z || Slope(hx, hy) > .08 || InTown(hx, hy, 25) || _land.Shore(hx, hy) < 40) continue;
                    double pick = Hash(i + 3, a + b);
                    all.Add((pick < .4 ? "house_86" : pick < .7 ? "house_74" : pick < .85 ? "kura" : "tree_1_14", new Vector4((float)hx, (float)hy, (float)z, (float)(t + Math.PI / 2 * (int)(Hash(i, b + 4) * 4)))));
                }
            }
        return all;
    }

    /// <summary>What there is one of: the shrine on its island and its gate, and boats in the bays.</summary>
    public IEnumerable<(string, Vector4)> Special()
    {
        foreach (var m in _land.Marks.Where(m => m.Name == "Shrine"))
        {
            yield return ("shrine", new Vector4((float)m.At.X, (float)m.At.Y, (float)Height(m.At.X, m.At.Y), 0));
            yield return ("torii", new Vector4((float)m.At.X - 60, (float)m.At.Y + 10, (float)Height(m.At.X - 60, m.At.Y + 10), MathHelper.PiOver2));
        }
        for (int i = 0; i < 26; i++)
        {
            double x = 5050 + Hash(i, 3) * 1500, y = 2700 + Hash(i, 8) * 1500;
            if (_land.Shore(x, y) < -60) yield return (i % 6 == 0 ? "ship" : "boat", new Vector4((float)x, (float)y, 0, (float)(Hash(i, 1) * 6.28)));
            (x, y) = (5000 + Hash(i, 13) * 1700, -1200 + Hash(i, 18) * 2700);
            if (_land.Shore(x, y) < -120) yield return ("boat", new Vector4((float)x, (float)y, 0, (float)(Hash(i, 1) * 6.28)));
        }
    }
}
