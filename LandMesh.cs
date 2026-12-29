using CityGen;
using Effects;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics.PackedVector;
using Spot = CityGen.Spot;

namespace CityCelTest;

/// <summary>What is drawn of a region's land: the ground, roughly and in squares, and the roads with their bridges and tunnels.</summary>
public sealed partial class CityMesh
{
    readonly Dictionary<(int, string), int> _corners = new();       // of the squares of the ground: by place and color
    Profile? _over;                                                  // the heights of the road that things lie along now
    static Vector3 Xna(System.Numerics.Vector3 v) => new(v.X, v.Y, v.Z);

    int Corner(int place, string color, Vector3 at, Vector3 normal)
    {
        if (_corners.TryGetValue((place, color), out int i)) return i;
        var (light, mid, shade) = _palette[color];
        if (color == "water") light = mid;
        _v.Add(new SolidVertex { Position = at, Normal = new NormalizedShort4(new Vector4(normal, 0)), Light = light, Mid = mid, Shade = shade });
        return _corners[(place, color)] = _v.Count - 1;
    }

    /// <summary>The ground of one square of the land.</summary>
    public IEnumerable<CelModel?> Tile(ToGraphics? graphics, LandTile t)
    {
        const int N = LandTile.N, M = LandTile.Parts + 1, Block = N / 8;
        const double step = LandTile.Step, small = step / LandTile.Parts;
        var z = t.Heights;
        var sections = new List<int>();
        int before = 0;
        Vector3 At(int i, int j, float up) => new((float)(t.X0 + i * step), (float)(t.Y0 + j * step), up);
        for (int block = 0; block < 64; block++)
        {
            yield return null;
            _corners.Clear();
            int i0 = block % 8 * Block, j0 = block / 8 * Block;
            for (int j = j0; j < j0 + Block; j++)
                for (int i = i0; i < i0 + Block; i++)
                {
                    int a = j * (N + 1) + i, b = a + 1, d = a + N + 1, c = d + 1;
                    double x = t.X0 + (i + .5) * step, y = t.Y0 + (j + .5) * step;
                    float mid = (z[a] + z[b] + z[c] + z[d]) / 4, slope = (t.Slope[a] + t.Slope[c]) / 2;
                    float water = Math.Max(Math.Max(t.Water[a], t.Water[b]), Math.Max(t.Water[c], t.Water[d]));
                    if (t.Fine.TryGetValue(j * N + i, out var h))
                    {
                        for (int v = 0; v < M - 1; v++)
                            for (int u = 0; u < M - 1; u++)
                            {
                                if (t.IsOpen(i, j, u, v)) continue;
                                double px = t.X0 + i * step + (u + .5) * small, py = t.Y0 + j * step + (v + .5) * small;
                                var (gz, gw, road, cut) = t.Look.Ground.At(px, py);
                                string k = cut && road < 25 ? "concrete" : t.Look.Kind(px, py, gz, gw, Math.Min(slope, .9), road, true);
                                if (k == "water") k = "verge";
                                int o = 1_000_000 + (j * N + i) * M * M;
                                int Q(int p, int q) => Corner(o + q * M + p, k, new((float)(t.X0 + i * step + p * small), (float)(t.Y0 + j * step + q * small), h[q * M + p]), Facing(h, p, q));
                                int e = Q(u, v), f = Q(u + 1, v), g = Q(u + 1, v + 1), l = Q(u, v + 1);
                                _i.AddRange([e, f, g, e, g, l]);
                            }
                    }
                    else if (t.Look.Ground.InTown(x, y)) continue;               // it has its own
                    else
                    {
                        float road = Math.Min(t.ToRoad[a], t.ToRoad[c]);
                        // a paddy stands under water, the ground of a river does not show
                        string k = t.Look.Kind(x, y, mid, -1e9, slope, road, true);
                        int A = Corner(a, k, At(i, j, z[a]), Xna(t.Normal(i, j))), B = Corner(b, k, At(i + 1, j, z[b]), Xna(t.Normal(i + 1, j))), C = Corner(c, k, At(i + 1, j + 1, z[c]), Xna(t.Normal(i + 1, j + 1))), D = Corner(d, k, At(i, j + 1, z[d]), Xna(t.Normal(i, j + 1)));
                        _i.AddRange([A, B, C, A, C, D]);
                    }
                    if (water <= Math.Min(Math.Min(z[a], z[b]), Math.Min(z[c], z[d]))) continue;
                    // where there is none, it goes on level into the bank
                    float W(int k) => t.Water[k] > -100 ? t.Water[k] : water;
                    const int wet = 500_000;
                    int E = Corner(wet + a, "water", At(i, j, W(a)), Vector3.UnitZ), F = Corner(wet + b, "water", At(i + 1, j, W(b)), Vector3.UnitZ), G = Corner(wet + c, "water", At(i + 1, j + 1, W(c)), Vector3.UnitZ), H = Corner(wet + d, "water", At(i, j + 1, W(d)), Vector3.UnitZ);
                    _i.AddRange([E, F, G, E, G, H]);
                }
            // a wall down around the square, for where the rough land beside it is a little lower
            void Down(int i, int j, int p, int q)
            {
                Vector3 a = At(i, j, z[j * (N + 1) + i]), b = At(p, q, z[q * (N + 1) + p]), low = Vector3.UnitZ * -12;
                Face(a + low, b + low, b, a, Xna(t.Normal(i, j)), "bank", 0);
            }
            for (int k = 0; k < Block; k++)
            {
                if (j0 == 0) Down(i0 + k, 0, i0 + k + 1, 0);
                if (j0 + Block == N) Down(i0 + k + 1, N, i0 + k, N);
                if (i0 == 0) Down(0, j0 + k + 1, 0, j0 + k);
                if (i0 + Block == N) Down(N, j0 + k, N, j0 + k + 1);
            }
            if (_i.Count / 3 == before) continue;                       // all of it lies in a town
            sections.Add(_i.Count / 3 - before);
            before = _i.Count / 3;
        }
        foreach (var made in Take(graphics, sections.ToArray())) yield return made;

        static Vector3 Facing(float[] h, int p, int q)
        {
            int p0 = Math.Max(p - 1, 0), p1 = Math.Min(p + 1, M - 1), q0 = Math.Max(q - 1, 0), q1 = Math.Min(q + 1, M - 1);
            return Vector3.Normalize(new((h[q * M + p0] - h[q * M + p1]) / (float)((p1 - p0) * small), (h[q0 * M + p] - h[q1 * M + p]) / (float)((q1 - q0) * small), 1));
        }
    }

    /// <summary>The whole land with large squares, a section for each square of LandTiles, and the sea around it. Where woods stand it is as high as they are.</summary>
    public IEnumerable<CelModel?> Whole(ToGraphics? graphics, LandTiles tiles)
    {
        const int n = 32;
        const double step = LandTile.Size / n;
        var look = tiles.Look;
        var all = tiles.Look.Ground.Bounds;
        var first = tiles.At(0);
        int nx = (int)Math.Ceiling((all.X1 - all.X0) / LandTile.Size), ny = tiles.Count / nx, w = nx * n + 1, rows = ny * n + 1;
        var z = new float[w * rows];
        var kind = new string[w * rows];
        void Row(int j)
        {
            for (int i = 0; i < w; i++)
            {
                double x = first.X0 + i * step, y = first.Y0 + j * step;
                var (h, water, road, _) = look.Ground.At(x, y);
                double sx = look.Ground.At(x + 9, y).Z - look.Ground.At(x - 9, y).Z, sy = look.Ground.At(x, y + 9).Z - look.Ground.At(x, y - 9).Z, slope = Math.Sqrt(sx * sx + sy * sy) / 18;
                string k = look.Kind(x, y, h, water, slope, road, false);
                if (k == "water") h = h < 0 ? 0 : Math.Max(water, h);
                else if (k is "cedar" or "leaf_dark" && look.Dense(x, y, h, slope, road) is var dense) h += Math.Clamp((dense - .4) * 2, 0, 1) * (4 + 8 * LandLook.Crown(x, y, 40));
                // roads and towns lie on it
                if (look.Ground.InTown(x, y, 16)) h -= 1.5;
                if (look.Ground.Road(x, y) is { Road: { } f, S: var s, Beside: < 28 } && f.Over!.Kind(s) != "tunnel") h = Math.Min(h, f.Z(s) - 2.5);
                (z[j * w + i], kind[j * w + i]) = ((float)h, k);
            }
        }
        // it follows from the land, and from the roads and towns on it
        var from = new[] { "LandMesh.cs", "LandLook.cs" }.Select(f => Kept.Source(typeof(CityMesh).Assembly, f)).Append(_region.Plan.Land!.Land.Made).Concat(_region.Hubs.Select(h => h.Bounds.ToString()))
            .Concat(_region.Freeways.SelectMany(f => Enumerable.Range(0, (int)f.Line.Length / 20).Select(i => FormattableString.Invariant($"{f.Line.At(i * 20)} {f.Z(i * 20)} {f.HalfAt(i * 20)} {f.Over!.Kind(i * 20)}"))));
        var whole = Kept.Get("whole", from, () =>
        {
            Parallel.For(0, rows, Row);
            var kinds = kind.Distinct().ToArray();
            return Kept.Bytes(w =>
            {
                w.Write(kinds.Length);
                foreach (var k in kinds) w.Write(k);
                foreach (var h in z) w.Write(h);
                foreach (var k in kind) w.Write((byte)Array.IndexOf(kinds, k));
            });
        });
        yield return null;
        using (var r = new BinaryReader(new MemoryStream(whole)))
        {
            var kinds = new string[r.ReadInt32()];
            for (int i = 0; i < kinds.Length; i++) kinds[i] = r.ReadString();
            for (int i = 0; i < z.Length; i++) z[i] = r.ReadSingle();
            for (int i = 0; i < kind.Length; i++) kind[i] = kinds[r.ReadByte()];
        }
        var sections = new List<int>();
        int before = 0;
        _corners.Clear();
        for (int t = 0; t < tiles.Count; t++)
        {
            if (t % 4 == 0) yield return null;
            for (int j = t / nx * n; j < (t / nx + 1) * n; j++)
                for (int i = t % nx * n; i < (t % nx + 1) * n; i++)
                {
                    int a = j * w + i;
                    string k = kind[a];
                    int C(int i, int j)
                    {
                        float Z(int i, int j) => z[Math.Clamp(j, 0, rows - 1) * w + Math.Clamp(i, 0, w - 1)];
                        return Corner(j * w + i, k, new((float)(first.X0 + i * step), (float)(first.Y0 + j * step), Z(i, j)), k == "water" ? Vector3.UnitZ : Vector3.Normalize(new((Z(i - 1, j) - Z(i + 1, j)) / (2 * (float)step), (Z(i, j - 1) - Z(i, j + 1)) / (2 * (float)step), 1)));
                    }
                    int A = C(i, j), B = C(i + 1, j), D = C(i + 1, j + 1), E = C(i, j + 1);
                    _i.AddRange([A, B, D, A, D, E]);
                }
            sections.Add(_i.Count / 3 - before);
            before = _i.Count / 3;
        }
        foreach (var made in Take(graphics, sections.ToArray())) yield return made;
    }

    /// <summary>The surface and paint of the roads over the land, a model for each road.</summary>
    public IEnumerable<CelModel?> Roads(ToGraphics? graphics)
    {
        foreach (var f in _region.Freeways)
        {
            _over = f.Over;
            var sections = new List<int>();
            int before = 0;
            for (double from = 0; from < f.Line.Length; from += Chunk)
            {
                yield return null;
                foreach (var t in _region.Land.Strips.Where(t => t.Line == f.Line))
                {
                    int n = Math.Max((int)Math.Ceiling((t.S1 - t.S0) / Piece), 1);
                    float up = t.Kind == "road" ? 0 : .012f;
                    for (int k = 0; k < n; k++)
                    {
                        double f0 = (double)k / n, f1 = (k + 1.0) / n, s0 = t.S0 + (t.S1 - t.S0) * f0, s1 = t.S0 + (t.S1 - t.S0) * f1;
                        if (s0 < from || s0 >= from + Chunk) continue;
                        double r0 = t.Right0 + (t.Right1 - t.Right0) * f0, r1 = t.Right0 + (t.Right1 - t.Right0) * f1, l0 = t.Left0 + (t.Left1 - t.Left0) * f0, l1 = t.Left0 + (t.Left1 - t.Left0) * f1;
                        Quad(On(f, s0, r0, up), On(f, s1, r1, up), On(f, s1, l1, up), On(f, s0, l0, up), t.Kind == "line" ? "paint" : t.Kind, t.Kind == "road" ? 0 : .035f);
                        if (t.Kind != "road") continue;
                        // the strip beside it
                        string kind = f.Over!.Kind(s0);
                        double wide = kind == "" ? Landscape.Verge : Landscape.Aside;
                        float drop = kind == "" ? -(float)wide * .1f : 0;
                        string color = kind == "" ? f.Narrow ? "verge" : "concrete" : "concrete";
                        Quad(On(f, s0, r0 - wide, drop), On(f, s1, r1 - wide, drop), On(f, s1, r1, 0), On(f, s0, r0, 0), color, 0);
                        Quad(On(f, s0, l0, 0), On(f, s1, l1, 0), On(f, s1, l1 + wide, drop), On(f, s0, l0 + wide, drop), color, 0);
                        if (kind != "") continue;
                        // and its side, down into the ground
                        Quad(On(f, s0, r0 - wide, drop - 1), On(f, s1, r1 - wide, drop - 1), On(f, s1, r1 - wide, drop), On(f, s0, r0 - wide, drop), "bank", 0);
                        Quad(On(f, s1, l1 + wide, drop - 1), On(f, s0, l0 + wide, drop - 1), On(f, s0, l0 + wide, drop), On(f, s1, l1 + wide, drop), "bank", 0);
                    }
                }
                sections.Add(_i.Count / 3 - before);
                before = _i.Count / 3;
            }
            foreach (var step in Take(graphics, sections.ToArray())) yield return step;
        }
        _over = null;
        // the short pieces at the towns
        var mouths = new LandGround(_region).Mouths;
        foreach (var (r, z) in mouths)
        {
            Flat(r, (float)z, "road");
            var g = r.Grow(Landscape.Verge);
            foreach (var part in RegionBuilder.Without(g, r)) if (!_region.Hubs.Exists(h => h.Bounds.Overlaps(part.Grow(-.1)))) Flat(part, (float)z, "concrete");
        }
        foreach (var m in _region.Land.Marks.Where(m => m.Kind is "line" or "dash"))
        {
            int from = _v.Count;
            Paint(m);
            float z = (float)mouths.MinBy(o => Math.Abs(o.At.X0 + o.At.X1 - m.Area.X0 - m.Area.X1) + Math.Abs(o.At.Y0 + o.At.Y1 - m.Area.Y0 - m.Area.Y1)).Z;
            for (int i = from; i < _v.Count; i++) _v[i] = _v[i] with { Position = _v[i].Position + Vector3.UnitZ * z };
        }
        foreach (var step in Take(graphics)) yield return step;
    }

    static Vector3 On(Freeway f, double s, double off, float up) => f.Line.At(s, off) is var (x, y) ? new((float)x, (float)y, (float)f.Z(s) + up) : default;
    void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, string color, float lift = 0) => Face(a, b, c, d, Vector3.Normalize(Vector3.Cross(c - a, d - b)), color, lift);
    void Both(Vector3 a, Vector3 b, Vector3 c, Vector3 d, string color) { Quad(a, b, c, d, color); Quad(b, a, d, c, color); }
    void Ink(Vector3 a, Vector3 b, float width = 1.1f, float size = 4) => _e.Add(new(a, b, Vector3.UnitZ, Vector3.UnitZ, 1, width, size, 0));

    /// <summary>What stands along the roads: rails, bridges, tunnels.</summary>
    public IEnumerable<CelModel?> Alongside(ToGraphics? graphics)
    {
        const double chunk = 480, step = 8;
        foreach (var f in _region.Freeways)
        {
            _over = f.Over;
            for (double from = 0; from < f.Line.Length; from += chunk)
            {
                yield return null;
                foreach (var t in _region.Land.Rails.Where(t => t.Line == f.Line && t.Kind is "rail" or "barrier" && t.Line == f.Line)) Raise(t, Math.Max(from, t.S0), Math.Min(from + chunk, t.S1));
                int n = (int)Math.Ceiling(f.Line.Length / step);
                for (int i = 0; i < n; i++)
                {
                    double s0 = f.Line.Length * i / n, s1 = f.Line.Length * (i + 1) / n;
                    if (s0 < from || s0 >= from + chunk) continue;
                    string kind = f.Over!.Kind((s0 + s1) / 2);
                    if (kind == "bridge") Deck(f, i, s0, s1);
                    if (kind == "tunnel") Tube(f, i, s0, s1);
                }
                foreach (var (s, ahead) in f.Over!.Portals()) if (s >= from && s < from + chunk) Portal(f, s, ahead);
                foreach (var made in Take(graphics)) yield return made;
            }
            Great(f);
            foreach (var made in Take(graphics)) yield return made;
        }
        _over = null;
    }

    void Deck(Freeway f, int i, double s0, double s1)
    {
        double e0 = f.HalfAt(s0) + Landscape.Aside, e1 = f.HalfAt(s1) + Landscape.Aside;
        const float low = -1.8f, high = .95f, thick = .3f;
        foreach (int s in new[] { -1, 1 })
        {
            Vector3 P(bool end, double inside, float z) => On(f, end ? s1 : s0, s * ((end ? e1 : e0) - inside), z);
            Both(P(false, 0, low), P(true, 0, low), P(true, 0, high), P(false, 0, high), "wall_gray");
            double inner = Landscape.Aside - (FreewayShape.RailOff - FreewayShape.Half);
            Both(P(false, inner, 0), P(true, inner, 0), P(true, inner, high), P(false, inner, high), "wall_gray");
            Both(P(false, inner, high), P(true, inner, high), P(true, 0, high), P(false, 0, high), "concrete");
            Ink(P(false, inner, high), P(true, inner, high)); Ink(P(false, 0, high), P(true, 0, high)); Ink(P(false, 0, low), P(true, 0, low));
        }
        Quad(On(f, s0, e0, low), On(f, s1, e1, low), On(f, s1, -e1, low), On(f, s0, -e0, low), "concrete");
        double ground = _region.Plan.Land!.Land.Height(f.Line.At(s0).X, f.Line.At(s0).Y);
        if (f.Plan.Name is "Wangan" or "Yamate" && f.Z(s0) - ground > 12 || i % 4 != 0 || f.Z(s0) - ground < 4) return;
        var way = On(f, s1, 0, 0) - On(f, s0, 0, 0);
        Box(On(f, s0, 0, 0) with { Z = (float)Math.Max(ground, -6) - 2 }, way, 1, (float)f.HalfAt(s0) * .6f, (float)(f.Z(s0) + low - Math.Max(ground, -6) + 2), "concrete");
    }

    void Tube(Freeway f, int i, double s0, double s1)
    {
        double r0 = f.RailAt(s0) + .05, r1 = f.RailAt(s1) + .05;
        const float room = (float)Landscape.Room, wall = 3.6f;
        // the walls, and a ceiling with a bend on each side
        (double In, float Z)[] shape = [(0, 0), (0, wall), (1.6, 5.4f), (3.6, room - .1f)];
        for (int k = 0; k < 3; k++)
            foreach (int s in new[] { -1, 1 })
            {
                Vector3 P(bool end, int q) => On(f, end ? s1 : s0, s * ((end ? r1 : r0) - shape[q].In), shape[q].Z);
                if (s < 0) Quad(P(true, k), P(false, k), P(false, k + 1), P(true, k + 1), k == 0 ? "stone" : "concrete"); else Quad(P(false, k), P(true, k), P(true, k + 1), P(false, k + 1), k == 0 ? "stone" : "concrete");
                if (k == 0) Ink(P(false, 1), P(true, 1), 1, 5);
            }
        Quad(On(f, s0, r0 - 3.6, room - .1f), On(f, s1, r1 - 3.6, room - .1f), On(f, s1, -r1 + 3.6, room - .1f), On(f, s0, -r0 + 3.6, room - .1f), "concrete");
        // lamps
        foreach (int s in new[] { -1, 1 })
        {
            double a = s0 + 1, b = s0 + 4;
            Vector3 L(double at, double inside) => On(f, at, s * (f.RailAt(at) - inside), 5.35f + (float)(inside - 1.6) * .55f - .06f);
            if (s < 0) Quad(L(b, 1.6), L(a, 1.6), L(a, 2.2), L(b, 2.2), "yellow"); else Quad(L(a, 1.6), L(b, 1.6), L(b, 2.2), L(a, 2.2), "yellow");
        }
    }

    /// <summary>The wall around the mouth of a tunnel. ahead: the tunnel lies toward larger s.</summary>
    void Portal(Freeway f, double s, bool ahead)
    {
        double r = f.RailAt(s) + .05;
        const float room = (float)Landscape.Room, high = room + 3.4f;
        double wide = f.HalfAt(s) + 9;
        int way = ahead ? 1 : -1;
        foreach (double at in new[] { s - way * 1.9 })
        {
            // seen from outside, x runs to the right; the wall is 4 m thick
            Vector3 P(double x, float z, double deep = 0) => On(f, at + way * deep, -way * x, z);
            void Wall(double x0, float z0, double x1, float z1) => Quad(P(x0, z0), P(x1, z0), P(x1, z1), P(x0, z1), "concrete");
            Wall(-wide, -1, -r, high); Wall(r, -1, wide, high);
            (double X, float Z)[] arch = [(-r, 3.6f), (-r + 1.6, 5.4f), (-r + 3.6, room - .1f), (r - 3.6, room - .1f), (r - 1.6, 5.4f), (r, 3.6f)];
            for (int k = 0; k + 1 < arch.Length; k++)
            {
                var (a, b) = (arch[k], arch[k + 1]);
                Quad(P(a.X, a.Z), P(b.X, b.Z), P(b.X, high), P(a.X, high), "concrete");
                Both(P(a.X, a.Z), P(b.X, b.Z), P(b.X, b.Z, 2), P(a.X, a.Z, 2), "concrete");
                Ink(P(a.X, a.Z), P(b.X, b.Z), 1.3f, 20);
            }
            foreach (double x in new[] { -r, r }) { Both(P(x, 0), P(x, 0, 2), P(x, 3.6f, 2), P(x, 3.6f), "concrete"); Ink(P(x, 0), P(x, 3.6f), 1.3f, 20); }
            Both(P(-wide, high), P(wide, high), P(wide, high, 4), P(-wide, high, 4), "stone");
            Quad(P(-wide, high - .7f, -.3), P(wide, high - .7f, -.3), P(wide, high, -.3), P(-wide, high, -.3), "stone");
            Both(P(-wide, high, -.3), P(wide, high, -.3), P(wide, high), P(-wide, high), "stone");
            Ink(P(-wide, high, -.3), P(wide, high, -.3), 1.4f, 30); Ink(P(-wide, high - .7f, -.3), P(wide, high - .7f, -.3), 1.1f, 30);
        }
    }

    /// <summary>A box from its middle at the bottom: half its length along way, half its width across, height. With ink on its edges.</summary>
    void Box(Vector3 at, Vector3 way, float along, float wide, float high, string color)
    {
        way.Z = 0; way.Normalize();
        var side = new Vector3(-way.Y, way.X, 0);
        Vector3 P(int x, int y, int z) => at + way * (along * x) + side * (wide * y) + Vector3.UnitZ * (high * z);
        Quad(P(-1, -1, 1), P(1, -1, 1), P(1, 1, 1), P(-1, 1, 1), color);
        Quad(P(-1, -1, 0), P(1, -1, 0), P(1, -1, 1), P(-1, -1, 1), color);
        Quad(P(1, 1, 0), P(-1, 1, 0), P(-1, 1, 1), P(1, 1, 1), color);
        Quad(P(1, -1, 0), P(1, 1, 0), P(1, 1, 1), P(1, -1, 1), color);
        Quad(P(-1, 1, 0), P(-1, -1, 0), P(-1, -1, 1), P(-1, 1, 1), color);
        float size = Math.Max(high, along) * 2;
        foreach (var (x, y) in new[] { (-1, -1), (1, -1), (1, 1), (-1, 1) }) Ink(P(x, y, 0), P(x, y, 1), 1, size);
        Ink(P(-1, -1, 1), P(1, -1, 1), 1, size); Ink(P(1, -1, 1), P(1, 1, 1), 1, size); Ink(P(1, 1, 1), P(-1, 1, 1), 1, size); Ink(P(-1, 1, 1), P(-1, -1, 1), 1, size);
    }

    /// <summary>Between two points, with a thickness: a cable, an arch.</summary>
    void Bar(Vector3 a, Vector3 b, float half, string color)
    {
        var way = Vector3.Normalize(b - a);
        var side = Vector3.Normalize(Vector3.Cross(way, Math.Abs(way.Z) > .95f ? Vector3.UnitX : Vector3.UnitZ)) * half;
        var up = Vector3.Normalize(Vector3.Cross(side, way)) * half;
        Vector3[] c = [side + up, -side + up, -side - up, side - up];
        for (int i = 0; i < 4; i++) { var (p, q) = (c[i], c[(i + 1) % 4]); Quad(a + p, a + q, b + q, b + p, color); if (half > .3f) Ink(a + p, b + p, 1, half * 12); }
    }

    /// <summary>The two large bridges: one held by cables from two towers, and a red girder high over a gorge.</summary>
    void Great(Freeway f)
    {
        const double step = 10;
        int n = (int)(f.Line.Length / step), from = -1, to = -1;
        Vector3 At(int i) => On(f, Math.Clamp(i, 0, n) * step, 0, 0);
        for (int i = 0; i < n; i++)
        {
            int k = i;
            while (k < n && f.Over!.Kind(k * step) == "bridge") k++;
            if (k - i > to - from + 1) (from, to) = (i, k - 1);
            i = Math.Max(i, k);
        }
        if (from < 0) return;
        if (f.Plan.Name == "Wangan")
        {
            // 40% of its length apart
            int half = (int)((to - from) * .21);
            foreach (int t in new[] { (from + to) / 2 - half, (from + to) / 2 + half })
            {
                var p = At(t);
                var way = Vector3.Normalize((At(t + 1) - At(t - 1)) * new Vector3(1, 1, 0));
                var side = new Vector3(-way.Y, way.X, 0);
                float top = p.Z + 92, knee = p.Z - 3;
                foreach (int s in new[] { -1, 1 })
                {
                    Bar(new Vector3(p.X, p.Y, -6) + side * (s * 15), new Vector3(p.X, p.Y, knee) + side * (s * 14.5f), 2.6f, "white");
                    Bar(new Vector3(p.X, p.Y, knee) + side * (s * 14.5f), new Vector3(p.X, p.Y, top - 26) + side * (s * 2.2f), 2.1f, "white");
                }
                Bar(p + side * -14 - Vector3.UnitZ * 3.6f, p + side * 14 - Vector3.UnitZ * 3.6f, 1.6f, "white");
                Bar(new Vector3(p.X, p.Y, top - 28), new Vector3(p.X, p.Y, top), 2.6f, "white");
                Bar(new Vector3(p.X, p.Y, top), new Vector3(p.X, p.Y, top + 3), 1.4f, "vermilion");
                for (int k = 1; k <= 15; k++)
                    foreach (int d in new[] { -1, 1 })
                    {
                        int i = t + d * (int)(k * (half * .92 / 15));
                        if (i < from || i > to) continue;
                        foreach (int s in new[] { -1, 1 }) Bar(new Vector3(p.X, p.Y, top - 2 - (15 - k) * 1.6f), On(f, i * step, s * 10.4, .9f), .16f, "white");
                    }
            }
            for (int i = from; i < to; i += 26)
                if (Math.Abs(i - (from + to) / 2) > half * 1.9)
                    Box(At(i) with { Z = -6 }, At(i + 1) - At(i), 1.3f, 5, At(i).Z - 1.8f + 6, "concrete");
        }
        else if (f.Plan.Name == "Yamate")
        {
            // deeper over each of its slender pillars
            const int span = 24;
            for (int i = from; i + 2 <= to; i += 2)
            {
                var (p, q) = (At(i), At(i + 2));
                var side = Vector3.Normalize(new Vector3(-(q - p).Y, (q - p).X, 0));
                float Deep(int k) => 3 + 5.5f * MathF.Pow(Math.Abs((k - from) % span / (span / 2f) - 1), 2.2f);
                foreach (int s in new[] { -1, 1 })
                {
                    Vector3 a = p + side * (s * 3.4f), b = q + side * (s * 3.4f), a1 = a - Vector3.UnitZ * (1.8f + Deep(i)), b1 = b - Vector3.UnitZ * (1.8f + Deep(i + 2));
                    a -= Vector3.UnitZ * 1.8f; b -= Vector3.UnitZ * 1.8f;
                    Both(a1, b1, b, a, "vermilion"); Ink(a1, b1, 1.2f, 20);
                }
                if ((i - from) % span != 0) continue;
                float g = (float)Math.Max(_region.Plan.Land!.Land.Height(p.X, p.Y), 0);
                if (p.Z - 10 - g > 2) Box(p with { Z = g - 2 }, q - p, 1.5f, 3, p.Z - 10.3f - g + 2, "wall_gray");
            }
        }
    }
}
