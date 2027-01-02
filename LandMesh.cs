using CityGen;
using Effects;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics.PackedVector;
using Spot = CityGen.Spot;

namespace CityCelTest;

/// <summary>What is drawn of a region's land: the ground, roughly and in squares, and the roads with their bridges and tunnels.</summary>
public sealed partial class CityMesh
{
    readonly Dictionary<CornerKey, int> _corners = new();       // of the ground: by place, the way it faces and color
    Profile? _over;                                                  // the heights of the road that things lie along now
    static Vector3 Xna(System.Numerics.Vector3 v) => new(v.X, v.Y, v.Z);

    /// <summary>What GroundPaint needs to know of a corner of water. shore: meters to its edge, below 0 on it. river: see Land.StreamAt. Along a river the first corner of a piece says how often the picture was repeated before it.</summary>
    int Wet(Vector3 at, float shore, int river, ref double before)
    {
        var flow = Vector3.Zero;
        if (river >= 0)
        {
            var (along, left, flows) = _region.Plan.Land!.Land.Flow(river, at.X, at.Y);
            if (double.IsNaN(before)) before = Math.Floor(along / GroundPaint.River) * GroundPaint.River;
            flow = GroundPaint.Flowing(along - before, left, flows);
        }
        return Corner("water", at, flow, Math.Clamp(shore, -GroundPaint.Shore, 0));
    }

    readonly record struct CornerKey(Vector3 At, Vector3 Normal, string Color, float Shore)
    {
        public override int GetHashCode() => (BitConverter.SingleToInt32Bits(At.X) * 486187739 + BitConverter.SingleToInt32Bits(At.Y)) * 486187739 + Color.Length * 31 + Color[0];
    }

    /// <summary>shore: meters to the water, for sand, and for water, whose normal is always up: there it is the way that it flows, see Wet.</summary>
    int Corner(string color, Vector3 at, Vector3 normal, float shore = 0)
    {
        if (_corners.TryGetValue(new(at, normal, color, shore), out int i)) return i;
        var (light, mid, shade) = _palette[color];
        if (color == "water") light = mid;
        _v.Add(new SolidVertex { Position = at, Normal = new NormalizedShort4(new Vector4(normal, shore / GroundPaint.Shore)), Light = light, Mid = GroundPaint.Marked(color == "water" && at.Z < .25f ? "sea" : color, mid), Shade = shade });
        return _corners[new(at, normal, color, shore)] = _v.Count - 1;
    }

    /// <summary>The way that the land faces, from the last two of its values.</summary>
    static Vector3 Climbs(ReadOnlySpan<float> values) => Vector3.Normalize(new(-values[^2], -values[^1], 1));

    void Put(LandCut.Piece p, string color)
    {
        int first = 0, last = 0, river = -1;
        double before = double.NaN;
        bool water = color == "water";
        if (water)
        {
            var middle = Vector3.Zero;
            for (int i = 0; i < p.Count; i++) middle += p.At(i) / p.Count;
            river = _region.Plan.Land!.Land.StreamAt(middle.X, middle.Y);
        }
        for (int i = 0; i < p.Count; i++)
        {
            int c = water ? Wet(p.At(i), p[i][LandCut.Shore], river, ref before) : Corner(color, p.At(i), p.Facing(i), color == "sand" ? Math.Clamp(p[i][LandCut.Shore], 0, GroundPaint.Shore) : 0);
            if (i == 0) first = c;
            else if (i > 1 && last != first && c != last && c != first) { _i.Add(first); _i.Add(last); _i.Add(c); }
            last = c;
        }
    }

    /// <summary>
    /// The sections of a model that share no corners, one behind the other, each made in a mesh of its own. atOnce: the game waits for it, so all processors make them.
    /// The number of triangles of each goes into sections, unless it is 0 and none stay empty.
    /// </summary>
    IEnumerable<object?> Sections(int n, bool atOnce, List<int> sections, bool empty, Func<CityMesh, int, IEnumerable<object?>> steps)
    {
        if (atOnce && !Beside.Alone)
            foreach (var part in Beside.Each(n, i => { var mesh = new CityMesh(this); foreach (var _ in steps(mesh, i)) { } return mesh; })) Append(part);
        else
        {
            var mesh = new CityMesh(this);                               // the same for all: its lists have grown by then
            for (int i = 0; i < n; i++)
            {
                yield return null;
                mesh._v.Clear(); mesh._i.Clear(); mesh._e.Clear(); mesh._corners.Clear();
                foreach (var _ in steps(mesh, i)) yield return null;
                Append(mesh);
            }
        }

        void Append(CityMesh part)
        {
            int from = _v.Count;
            _v.AddRange(part._v);
            _e.AddRange(part._e);
            foreach (int i in part._i) _i.Add(from + i);
            if (empty || part._i.Count > 0) sections.Add(part._i.Count / 3);
        }
    }

    /// <summary>The ground of one square of the land. atOnce: see Sections.</summary>
    public IEnumerable<CelModel?> Tile(ToGraphics? graphics, LandTile t, bool atOnce = false)
    {
        var sections = new List<int>();
        foreach (var _ in Tile(t, atOnce, sections)) yield return null;
        foreach (var made in Take(graphics, sections.ToArray())) yield return made;
    }

    /// <summary>The same, with all that the square has, from the files of the last start.</summary>
    internal IEnumerable<CelModel?> Tile(ToGraphics? graphics, LandTile t, LandKept kept)
    {
        var (corners, index, lines, parts) = kept.Of(t, () =>
        {
            foreach (var _ in t.Steps()) { }
            var sections = new List<int>();
            foreach (var _ in Tile(t, true, sections)) { }
            return new(_v.ToArray(), _i.ToArray(), _e.ToArray(), sections.ToArray());
        });
        return CelModel.Steps(graphics, corners, index, lines, parts);
    }

    IEnumerable<object?> Tile(LandTile t, bool atOnce, List<int> sections)
    {
        const int N = LandTile.N, M = LandTile.Parts + 1, Block = N / 8;
        const double step = LandTile.Step, small = step / LandTile.Parts;
        int F = LandLook.Values;
        var z = t.Corners;
        var kinds = new float[(N + 1) * (N + 1) * F];
        foreach (var _ in t.Look.Lie(t.X0, t.Y0, N + 1, N + 1, (int)(LandLook.Rough / step), kinds)) yield return null;
        Vector3 At(int i, int j, float up) => new((float)(t.X0 + i * step), (float)(t.Y0 + j * step), up);
        var normals = new Vector3[N + 1, N + 1];
        for (int j = 0; j <= N; j++) for (int i = 0; i <= N; i++) normals[j, i] = Climbs(kinds.AsSpan((j * (N + 1) + i) * F, F));
        foreach (var _ in Sections(64, atOnce, sections, false, Ground)) yield return null;

        IEnumerable<object?> Ground(CityMesh mesh, int block)
        {
            var cut = new LandCut(t.Look);
            var sheets = new Sheets(mesh, cut, t.Look.Ground);
            int i0 = block % 8 * Block, j0 = block / 8 * Block;
            for (int j = j0; j < j0 + Block; j++)
            {
                if (j % 8 == 7) yield return null;
                for (int i = i0; i < i0 + Block; i++)
                {
                    int a = j * (N + 1) + i, b = a + 1, d = a + N + 1, c = d + 1;
                    Grid At4(int k) => new(At(k % (N + 1), k / (N + 1), 0), z[k], normals[k / (N + 1), k % (N + 1)], kinds.AsMemory(k * F, F));
                    Grid A = At4(a), B = At4(b), C = At4(c), D = At4(d);
                    if (!t.Fine.TryGetValue(j * N + i, out var h))
                    {
                        if (t.Look.Ground.InTown(t.X0 + (i + .5) * step, t.Y0 + (j + .5) * step)) continue;               // it has its own
                        sheets.Put(A, B, C); sheets.Put(A, C, D);
                        continue;
                    }
                    var parts = new Grid[M * M];
                    for (int q = 0; q < M; q++)
                        for (int p = 0; p < M; p++)
                        {
                            float u = (float)p / LandTile.Parts, v = (float)q / LandTile.Parts;
                            var into = new float[F];
                            Vector3 n = default;
                            void Mix(in Grid g, float w)
                            {
                                n += g.Normal * w;
                                var from = g.Kinds.Span;
                                for (int f = 0; f < into.Length; f++) into[f] += from[f] * w;
                            }
                            if (u > v) { Mix(A, 1 - u); Mix(B, u - v); Mix(C, v); } else { Mix(A, 1 - v); Mix(C, u); Mix(D, v - u); }
                            parts[q * M + p] = p is 0 or M - 1 && q is 0 or M - 1 ? q == 0 ? p == 0 ? A : B : p == 0 ? D : C
                                : new(new((float)(t.X0 + i * step + p * small), (float)(t.Y0 + j * step + q * small), 0), h[q * M + p], n, into);
                        }
                    for (int v = 0; v < M - 1; v++)
                        for (int u = 0; u < M - 1; u++)
                        {
                            if (t.IsOpen(i, j, u, v)) continue;
                            int e = v * M + u;
                            sheets.From = t.Opens(i, j, u, v);
                            sheets.Put(parts[e], parts[e + 1], parts[e + M + 1]); sheets.Put(parts[e], parts[e + M + 1], parts[e + M]);
                            sheets.From = null;
                        }
                }
            }
            // a wall down around the square, for where the rough land beside it is lower
            void Down(int i, int j, int p, int q)
            {
                // a town's ground runs on over the border, and its streets lie lower than the top of this
                if (t.Look.Ground.InTown(t.X0 + (i + p) * step / 2, t.Y0 + (j + q) * step / 2)) return;
                int a = j * (N + 1) + i, b = q * (N + 1) + p;
                mesh.WallDown(cut, At(i, j, z[a].Z), At(p, q, z[b].Z), normals[j, i], normals[q, p], kinds.AsSpan(a * F, F), kinds.AsSpan(b * F, F), LandTile.Wall, t.Look.Ground);
            }
            for (int k = 0; k < Block; k++)
            {
                if (j0 == 0) Down(i0 + k, 0, i0 + k + 1, 0);
                if (j0 + Block == N) Down(i0 + k + 1, N, i0 + k, N);
                if (i0 == 0) Down(0, j0 + k + 1, 0, j0 + k);
                if (i0 + Block == N) Down(N, j0 + k, N, j0 + k + 1);
            }
        }
    }

    /// <summary>
    /// The side of a town's ground where a road leaves it. The land is dug out under a road and comes up to the strip beside it, and there the sky would show below the flat ground of the town.
    /// </summary>
    void TownSide(TownMouth m)
    {
        var hub = _region.Hubs.First(h => m.Line != null ? h.Bounds.Grow(1).Contains(m.Area.X, m.Area.Y) : h.Bounds.Overlaps(m.Area.Box));
        var b = hub.Bounds;
        float ground = (float)hub.Rise + Curb, road = (float)m.Z;
        void Along(double x0, double y0, double x1, double y1)                     // from outside, the first point is on the left
        {
            int n = (int)Math.Round((Math.Abs(x1 - x0) + Math.Abs(y1 - y0)) * 2);
            for (int i = 0; i < n; i++)
            {
                (double X, double Y) p = (x0 + (x1 - x0) * i / n, y0 + (y1 - y0) * i / n), q = (x0 + (x1 - x0) * (i + 1) / n, y0 + (y1 - y0) * (i + 1) / n);
                double a = Beside(p), b = Beside(q);
                if (Math.Min(a, b) > Landscape.Verge + LandGround.Meets) continue;
                Vector3 At((double X, double Y) o, float z) => new((float)o.X, (float)o.Y, z);
                Quad(At(p, (float)m.Z - 2), At(q, (float)m.Z - 2), At(q, Top(b)), At(p, Top(a)), "grass", 0);
            }
        }
        double Beside((double X, double Y) p) => m.On.Line.Locate(p.X, p.Y, out double s, out double off) ? Math.Min(m.Area.Beside(p.X, p.Y), Math.Abs(off) - m.On.HalfAt(s)) : m.Area.Beside(p.X, p.Y);
        // under the road and its edge
        float Top(double beside) => beside < (m.On.Narrow ? 0 : 1) ? road - .1f : m.On.Narrow && beside < Landscape.Verge ? road + (ground - road) * (float)(beside / Landscape.Verge) - .02f : ground;
        Along(b.X0, b.Y0, b.X1, b.Y0); Along(b.X1, b.Y0, b.X1, b.Y1); Along(b.X1, b.Y1, b.X0, b.Y1); Along(b.X0, b.Y1, b.X0, b.Y0);
    }

    /// <summary>A wall below an edge of the ground, in the colors of the ground there, down to a tunnel at most. From outside, a is on the left.</summary>
    void WallDown(LandCut cut, Vector3 a, Vector3 b, Vector3 facesA, Vector3 facesB, ReadOnlySpan<float> kindsA, ReadOnlySpan<float> kindsB, float deep, LandGround ground)
    {
        float floor = (float)ground.Floor(a.X, a.Y, b.X, b.Y);
        var p = cut.Take();
        for (int k = 0; k < 4; k++)
        {
            bool atA = k is 0 or 3;
            var (at, n) = atA ? (a, facesA) : (b, facesB);
            var v = p.Add();
            (v[0], v[1], v[2], v[3], v[4], v[5], v[6]) = (at.X, at.Y, k < 2 ? Math.Min(Math.Max(at.Z - deep, floor), at.Z) : at.Z, n.X, n.Y, n.Z, GroundPaint.Shore);
            (atA ? kindsA : kindsB)[..LandLook.Kinds.Length].CopyTo(v[LandCut.First..]);
        }
        cut.Kinds(p, Put);
        cut.Give(p);
    }

    readonly record struct Grid(Vector3 At, LandTile.Corner Of, Vector3 Normal, ReadOnlyMemory<float> Kinds);

    /// <summary>Makes the ground of a triangle from its three sheets, cut where they meet, each part with its own kinds of ground.</summary>
    sealed class Sheets(CityMesh mesh, LandCut cut, LandGround ground)
    {
        /// <summary>A cut that is lower over the road than this has no rock.</summary>
        const float Low = .9f;
        readonly float[] _d = new float[24];
        readonly Dictionary<Vector3, Vector3> _away = new();
        readonly float[] _up = new float[24];
        Action<LandCut.Piece, string>? _placed;
        Action<LandCut.Piece, string> _put => _placed ??= Place;
        /// <summary>What lies lower than this is left out, see LandTile.Opens.</summary>
        public float? From;

        void Place(LandCut.Piece p, string color)
        {
            if (From is not { } from) { mesh.Put(p, color); return; }
            for (int i = 0; i < p.Count; i++) _up[i] = p.At(i).Z - from;
            LandCut.Piece above = cut.Take(), below = cut.Take();
            cut.Split(p, _up, above, below);
            if (above.Count > 2) mesh.Put(above, color);
            cut.Give(above); cut.Give(below);
        }

        public void Put(in Grid a, in Grid b, in Grid c)
        {
            var all = cut.Take();
            Span<LandTile.Corner> of = [a.Of, b.Of, c.Of];
            Add(all, a); Add(all, b); Add(all, c);
            float wet = Math.Min(Math.Min(a.Of.Bank, b.Of.Bank), c.Of.Bank);
            if (wet < 0 && Math.Min(Math.Min(a.Of.Water, b.Of.Water), c.Of.Water) > -100)
            {
                var pool = cut.Take();
                all.V.AsSpan(0, 3 * LandCut.Size).CopyTo(pool.V);
                pool.Count = 3;
                for (int i = 0; i < 3; i++) { pool[i][2] = of[i].Water; _d[i] = -of[i].Bank; }
                Part(pool, "water");
            }
            bool filled = false, dug = false;
            for (int i = 0; i < 3; i++) { filled |= of[i].Low > of[i].Land; dug |= Math.Max(of[i].Land, of[i].Low) > of[i].High; }
            if (!filled && !dug) { cut.Kinds(all, _put); cut.Give(all); return; }
            // the land, or a fill below the road
            Plane3 one = new(all, of);
            if (dug) Lay(a.At, b.At, c.At);
            for (int i = 0; i < 3; i++) _d[i] = of[i].Low - of[i].Land;
            var (fill, land) = Halves(all);
            Lift(fill, one, c => c.Low, -1); Lift(land, one, c => c.Land, 0);
            foreach (var (p, isFill) in new[] { (fill, true), (land, false) })
            {
                if (p.Count > 2)
                {
                    for (int i = 0; i < p.Count; i++) _d[i] = one.At(p, i) is var q ? (isFill ? q.Low : q.Land) - q.High : 0;
                    var (under, open) = Halves(p);
                    if (open.Count > 2) cut.Kinds(open, _put);
                    if (under.Count > 2)
                    {
                        // the wall beside the road, as high everywhere, and what is above it. How high the land would be there without the road says where a wall begins.
                        for (int i = 0; i < under.Count; i++) _d[i] = one.At(under, i) is var q ? Math.Max(q.Land, q.Low) - q.High + 1.5f * (q.Beside - (float)Landscape.Verge) - Low : 0;
                        Lift(under, one, c => c.High, 0);
                        var (high, low) = Halves(under);
                        if (low.Count > 2) cut.Kinds(low, _put);
                        for (int i = 0; i < high.Count; i++) _d[i] = one.At(high, i).Beside - (float)Landscape.Verge - Rock(high.At(i)).Z / 1.5f;
                        var (over, wall) = Halves(high);
                        // only the wall has light and shade of its own: green ground looks as if it went on as the land does
                        Lift(wall, one, c => c.High, 1);
                        if (wall.Count > 2) Facets(wall);
                        if (over.Count > 2) Place(over, "leaf_dark");
                        cut.Give(high); cut.Give(low); cut.Give(over); cut.Give(wall);
                    }
                    cut.Give(under); cut.Give(open);
                }
                cut.Give(p);
            }
            cut.Give(all);
        }

        readonly Dictionary<Vector2, (double S, double Side, double Up, double High)> _rocks = new();

        Vector3 _rock0, _rockX, _rockY, _at0;
        /// <summary>Over the triangle at hand: the two families of lines of the rock, and how high it reaches. Flat over it, so that every face of the rock has a simple outline.</summary>
        Vector3 Rock(Vector3 at) => _rock0 + _rockX * (at.X - _at0.X) + _rockY * (at.Y - _at0.Y);

        void Lay(Vector3 a, Vector3 b, Vector3 c)
        {
            var (p, q, r) = (Along(a), Along(b), Along(c));
            // behind the end of a railway on open land, where the next corner is beside nothing
            if (Math.Max(Math.Max(p.Up, q.Up), r.Up) > 1e3) p = q = r = p.Up <= q.Up && p.Up <= r.Up ? p : q.Up <= r.Up ? q : r;
            // between two roads, or two turns of one: what is said of one corner counts for all
            if (p.Side != q.Side || p.Side != r.Side || Math.Max(Math.Abs(p.S - q.S), Math.Abs(p.S - r.S)) > 40) q = r = p;
            static Vector3 Of((double S, double Side, double Up, double High) v) => new((float)(v.S / 5.5 + v.Up * .2 + v.Side * 77.3), (float)(v.S / 9 - v.Up * .28 + v.Side * 41.7), (float)v.High);
            (_at0, _rock0) = (a, Of(p));
            Vector3 u = Of(q) - _rock0, w = Of(r) - _rock0;
            float bx = b.X - a.X, by = b.Y - a.Y, cx = c.X - a.X, cy = c.Y - a.Y, all = bx * cy - by * cx;
            (_rockX, _rockY) = ((u * cy - w * by) / all, (w * bx - u * cx) / all);
        }

        /// <summary>Of a cut beside the closest road: how far along the road, on which side, how far up from it, and how high its rock reaches over the road: now higher, now lower, and highest around a tunnel.</summary>
        (double S, double Side, double Up, double High) Along(Vector3 at)
        {
            if (_rocks.TryGetValue(new(at.X, at.Y), out var known)) return known;
            var (up, f, s, off) = ground.Road(at.X, at.Y);
            double side = off < 0 ? -1 : 1, high = 3, mouth = 1e3;
            if (f != null)
            {
                double t = s / 47 + side * 9, i = Math.Floor(t), a = LandLook.Hash(i, 5), b = LandLook.Hash(i + 1, 5);
                high += 6 * Smooth((a + (b - a) * Smooth(t - i) - .35) / .3);
                foreach (var (p, _) in f.Over!.Portals) mouth = Math.Min(mouth, Math.Abs(s - p));
                high += (Landscape.Mouth + 2.5 - high) * Smooth((45 - mouth) / 30);
            }
            return _rocks[new(at.X, at.Y)] = (s, side, up, high);
            static double Smooth(double t) { t = Math.Clamp(t, 0, 1); return t * t * (3 - 2 * t); }
        }

        /// <summary>Broken rock: a few large faces, each turned a little on its own, along two families of slanted lines. Some of the lines have ink.</summary>
        void Facets(LandCut.Piece wall)
        {
            Lines(wall, 0, (p, a) => Lines(p, 1, (q, b) =>
            {
                double sort = LandLook.Hash(a * 3 + 5, b);
                string color = sort < .55 ? "rock" : "stone";                  // in the shade a face has one color, so they differ in it
                if (sort is < .4 or > .8) { Face(q, a, b, color); return; }
                // the darkest only in a corner of a face
                for (int i = 0; i < q.Count; i++) { var at = Rock(q.At(i)); _d[i] = at.X - a + (at.Y - b) - .75f; }
                var (rest, corner) = Halves(q);
                if (rest.Count > 2) Face(rest, a, b, color);
                if (corner.Count > 2) Face(corner, a, b + 50, "ballast");
                cut.Give(rest); cut.Give(corner);
            }));
        }

        void Face(LandCut.Piece q, int a, int b, string color)
        {
            float turn = (float)(LandLook.Hash(a, b * 7 + 1) - .5) * 1.5f, lean = (float)(LandLook.Hash(b, a * 5 + 2) - .5) * .8f;
            for (int i = 0; i < q.Count; i++)
            {
                var n = q.Facing(i);
                n = Vector3.Normalize(n + new Vector3(-n.Y, n.X, 0) * turn + Vector3.UnitZ * lean);
                var v = q[i];
                (v[3], v[4], v[5]) = (n.X, n.Y, n.Z);
            }
            int first = mesh._v.Count;
            Place(q, color);
            foreach (ref var v in System.Runtime.InteropServices.CollectionsMarshal.AsSpan(mesh._v)[first..]) v.Shade.A = NightPaint.Flat;
        }

        void Lines(LandCut.Piece p, int family, Action<LandCut.Piece, int> then, int below = int.MaxValue)
        {
            float least = float.MaxValue, most = float.MinValue;
            for (int i = 0; i < p.Count; i++)
            {
                var at = Rock(p.At(i));
                _d[i] = family == 0 ? at.X : at.Y;
                (least, most) = (Math.Min(least, _d[i]), Math.Max(most, _d[i]));
            }
            int line = Math.Min((int)MathF.Ceiling(most), below) - 1;         // each line only once, whatever the rounding
            if (line <= least) { then(p, line); return; }
            for (int i = 0; i < p.Count; i++) _d[i] -= line;
            var (after, before) = Halves(p);
            if (after.Count > 2 && LandLook.Hash(line, family + 3) < .45)
            {
                // the line between them: the two corners that both have. Fades away between 30 and 100 m, before many of them close together begin to crawl
                Vector3? from = null;
                for (int i = 0; i < after.Count; i++)
                    for (int k = 0; k < before.Count; k++)
                        if (after.At(i) == before.At(k)) { if (from is { } f && f != after.At(i) && !(Math.Min(f.Z, after.At(i).Z) < From)) mesh.Ink(f, after.At(i), 1.1f, .8f); else from = after.At(i); break; }
            }
            if (after.Count > 2) then(after, line);
            if (before.Count > 2) Lines(before, family, then, line);
            cut.Give(after); cut.Give(before);
        }

        void Add(LandCut.Piece p, in Grid g)
        {
            var v = p.Add();
            (v[0], v[1], v[2], v[3], v[4], v[5], v[6]) = (g.At.X, g.At.Y, g.Of.Land, g.Normal.X, g.Normal.Y, g.Normal.Z, g.Of.Bank);
            g.Kinds.Span[..LandLook.Kinds.Length].CopyTo(v[LandCut.First..]);
        }

        (LandCut.Piece Above, LandCut.Piece Below) Halves(LandCut.Piece p)
        {
            LandCut.Piece above = cut.Take(), below = cut.Take();
            cut.Split(p, _d, above, below);
            return (above, below);
        }

        void Part(LandCut.Piece p, string color)
        {
            var (above, below) = Halves(p);
            if (above.Count > 2) Place(above, color);
            cut.Give(above); cut.Give(below); cut.Give(p);
        }

        /// <summary>Puts the corners of a piece on a sheet. side: 1 faces the road, -1 away from it, 0 as the land does.</summary>
        void Lift(LandCut.Piece p, Plane3 whole, Func<LandTile.Corner, float> sheet, int side)
        {
            for (int i = 0; i < p.Count; i++)
            {
                var v = p[i];
                v[2] = sheet(whole.At(p, i));
                if (side == 0) continue;
                var n = Facing(new(v[0], v[1], 0), side);
                (v[3], v[4], v[5]) = (n.X, n.Y, n.Z);
            }
        }

        Vector3 Facing(Vector3 at, int side)
        {
            if (_away.TryGetValue(at + Vector3.UnitZ * side, out var known)) return known;
            var (x, y, ax, ay) = ground.Away(at.X, at.Y);
            double steep = side > 0 ? -1.5 : ground.Falls(at.X, at.Y);
            return _away[at + Vector3.UnitZ * side] = Vector3.Normalize(new((float)(x * steep - ax), (float)(y * steep - ay), 1));
        }

        /// <summary>What the sheets are at a place in a triangle.</summary>
        readonly struct Plane3
        {
            readonly LandTile.Corner _a, _x, _y;
            readonly float _x0, _y0;
            public Plane3(LandCut.Piece p, ReadOnlySpan<LandTile.Corner> of)
            {
                (_a, _x0, _y0) = (of[0], p.V[0], p.V[1]);
                float bx = p.V[LandCut.Size] - _x0, by = p.V[LandCut.Size + 1] - _y0, cx = p.V[2 * LandCut.Size] - _x0, cy = p.V[2 * LandCut.Size + 1] - _y0, all = bx * cy - by * cx;
                LandTile.Corner b = of[1] - _a, c = of[2] - _a;
                (_x, _y) = ((b * cy - c * by) * (1 / all), (c * bx - b * cx) * (1 / all));
            }
            public LandTile.Corner At(LandCut.Piece p, int i) => _a + _x * (p.V[i * LandCut.Size] - _x0) + _y * (p.V[i * LandCut.Size + 1] - _y0);
        }
    }

    /// <summary>What throws shade far over the land. There once Whole has begun.</summary>
    public HillShade? Hills { get; private set; }

    /// <summary>The whole land with large squares, a section for each square of LandTiles, and the sea around it. Where woods stand it is as high as they are.</summary>
    public IEnumerable<CelModel?> Whole(ToGraphics? graphics, LandTiles tiles, bool atOnce = false)
    {
        const int n = LandFar.N;
        const double step = LandTile.Size / n;
        var look = tiles.Look;
        var land = _region.Plan.Land!.Land;
        var first = tiles.At(0);
        yield return null;
        var rough = tiles.Rough;
        var (z, water, kinds, w, F) = (rough.Heights, rough.Shore, rough.Kinds, rough.W, LandLook.Values);
        int nx = (w - 1) / n;
        yield return null;
        Hills = new(first.X0, first.Y0, step, w, z) { Water = water };
        yield return null;
        var normals = new Vector3[z.Length];
        for (int i = 0; i < normals.Length; i++) normals[i] = Climbs(kinds.AsSpan(i * F, F));
        var streams = land.Streams.SelectMany(s => Enumerable.Range(0, (s.Points.Length - 1) / 3).Select(i => (s, i: i * 3))).ToLookup(s => (int)((s.s.Points[s.i].At.Y - first.Y0) / LandTile.Size) * nx + (int)((s.s.Points[s.i].At.X - first.X0) / LandTile.Size));
        var sections = new List<int>();
        foreach (var _ in Sections(tiles.Count, atOnce, sections, true, Square)) yield return null;
        foreach (var made in Take(graphics, sections.ToArray())) yield return made;

        IEnumerable<object?> Square(CityMesh mesh, int t)
        {
            var cut = new LandCut(look);
            Action<LandCut.Piece, string> put = mesh.Put;
            var d = new float[24];
            for (int j = t / nx * n; j < (t / nx + 1) * n; j++)
                for (int i = t % nx * n; i < (t % nx + 1) * n; i++)
                {
                    int a = j * w + i;
                    void Three(int a, int b, int c)
                    {
                        var p = cut.Take();
                        int wet = 0;
                        foreach (int k in (ReadOnlySpan<int>)[a, b, c])
                        {
                            if ((d[p.Count] = -water[k]) > 0) wet++;
                            var v = p.Add();
                            var n = normals[k];
                            (v[0], v[1], v[2], v[3], v[4], v[5], v[6]) = ((float)(first.X0 + k % w * step), (float)(first.Y0 + k / w * step), z[k], n.X, n.Y, n.Z, water[k] * 32);
                            kinds.AsSpan(k * F, LandLook.Kinds.Length).CopyTo(v[LandCut.First..]);
                        }
                        if (wet == 3) mesh.Put(p, "water");
                        else if (wet == 0) cut.Kinds(p, put);
                        else
                        {
                            LandCut.Piece sea = cut.Take(), dry = cut.Take();
                            cut.Split(p, d, sea, dry);
                            if (sea.Count > 2) mesh.Put(sea, "water");
                            if (dry.Count > 2) cut.Kinds(dry, put);
                            cut.Give(sea); cut.Give(dry);
                        }
                        cut.Give(p);
                    }
                    Three(a, a + 1, a + w + 1); Three(a, a + w + 1, a + w);
                }
            // a wall down around it: the fine land that stands beside it when a car is there is lower in some places, and the sky would show through
            void Down(int a, int b)
            {
                if (water[a] < 0 && water[b] < 0) return;
                Vector3 At(int k) => new((float)(first.X0 + k % w * step), (float)(first.Y0 + k / w * step), z[k]);
                mesh.WallDown(cut, At(a), At(b), normals[a], normals[b], kinds.AsSpan(a * F, F), kinds.AsSpan(b * F, F), LandFar.Wall, look.Ground);
            }
            int corner = t / nx * n * w + t % nx * n;
            for (int k = 0; k < n; k++)
            {
                Down(corner + k, corner + k + 1);
                Down(corner + n * w + k + 1, corner + n * w + k);
                Down(corner + (k + 1) * w, corner + k * w);
                Down(corner + n + k * w, corner + n + (k + 1) * w);
            }
            // the rivers are narrower than the squares, so they lie on them as bands
            foreach (var (s, i) in streams[t])
            {
                Vector3 On(int k, int side)
                {
                    var (at, level, half) = s.Points[k];
                    var way = (s.Points[Math.Min(k + 1, s.Points.Length - 1)].At - s.Points[Math.Max(k - 1, 0)].At).Unit;
                    return new((float)(at.X - way.Y * half * side), (float)(at.Y + way.X * half * side), (float)level + LandFar.Over);
                }
                int river = land.Streams.IndexOf(s);
                double turns = double.NaN;
                int Bank(int k, int side) => mesh.Wet(On(k, side), side == 0 ? -(float)s.Points[k].Half : 0, river, ref turns);
                for (int side = -1; side < 1; side++)
                {
                    int e = Bank(i, side), g = Bank(i + 3, side + 1);
                    mesh._i.AddRange([e, Bank(i + 3, side), g, e, g, Bank(i, side + 1)]);
                }
            }
            yield break;
        }
    }

    /// <summary>The surface and paint of the roads over the land, a model for each road.</summary>
    public IEnumerable<CelModel?> Roads(ToGraphics? graphics)
    {
        foreach (var f in _region.Freeways)
        {
            _over = f.Over;
            var cuts = Cuts(f);
            var sections = new List<int>();
            int before = 0;
            for (double from = 0; from < f.Line.Length; from += Chunk)
            {
                yield return null;
                foreach (var t in _region.Land.Strips.Where(t => t.Line == f.Line))
                {
                    float up = t.Kind == "road" ? 0 : .012f;
                    if (t.S1 < from || t.S0 >= from + Chunk) continue;
                    foreach (var (s0, s1) in Between(cuts, t.S0, t.S1))
                    {
                        double f0 = (s0 - t.S0) / (t.S1 - t.S0), f1 = (s1 - t.S0) / (t.S1 - t.S0);
                        if (s0 < from || s0 >= from + Chunk) continue;
                        _dry = f.Over!.Kind((s0 + s1) / 2) == "tunnel";
                        double r0 = t.Right0 + (t.Right1 - t.Right0) * f0, r1 = t.Right0 + (t.Right1 - t.Right0) * f1, l0 = t.Left0 + (t.Left1 - t.Left0) * f0, l1 = t.Left0 + (t.Left1 - t.Left0) * f1;
                        Quad(On(f, s0, r0, up), On(f, s1, r1, up), On(f, s1, l1, up), On(f, s0, l0, up), t.Kind == "line" ? "paint" : t.Kind, t.Kind == "road" ? 0 : .035f);
                        if (t.Kind != "road") continue;
                        // the strip beside it
                        string kind = f.Over!.Kind(s0);
                        double wide = kind == "" ? Landscape.Verge : Landscape.Aside;
                        float Edge(double s, int side) => kind == "" ? (float)_region.Edge(f, s, side) : 0;
                        float right0 = Edge(s0, -1), right1 = Edge(s1, -1), left0 = Edge(s0, 1), left1 = Edge(s1, 1);
                        string color = kind == "" ? f.Narrow ? "verge" : "concrete" : "concrete";
                        Quad(On(f, s0, r0 - wide, right0), On(f, s1, r1 - wide, right1), On(f, s1, r1, 0), On(f, s0, r0, 0), color, 0);
                        Quad(On(f, s0, l0, 0), On(f, s1, l1, 0), On(f, s1, l1 + wide, left1), On(f, s0, l0 + wide, left0), color, 0);
                        if (kind != "") continue;
                        // in a town the strip ends at the edge of its ground, which is higher
                        if (right0 > 0 && s0 == 0) Both(On(f, s0, r0 - wide, -.1f), On(f, s0, r0, -.1f), On(f, s0, r0, right0), On(f, s0, r0 - wide, right0), "grass");
                        if (left0 > 0 && s0 == 0) Both(On(f, s0, l0, -.1f), On(f, s0, l0 + wide, -.1f), On(f, s0, l0 + wide, left0), On(f, s0, l0, left0), "grass");
                        if (right1 > 0 && s1 >= f.Line.Length - .001) Both(On(f, s1, r1 - wide, -.1f), On(f, s1, r1, -.1f), On(f, s1, r1, right1), On(f, s1, r1 - wide, right1), "grass");
                        if (left1 > 0 && s1 >= f.Line.Length - .001) Both(On(f, s1, l1, -.1f), On(f, s1, l1 + wide, -.1f), On(f, s1, l1 + wide, left1), On(f, s1, l1, left1), "grass");
                        // and its side, down into the ground
                        Quad(On(f, s0, r0 - wide, right0 - 1), On(f, s1, r1 - wide, right1 - 1), On(f, s1, r1 - wide, right1), On(f, s0, r0 - wide, right0), f.Narrow ? color : "bank", 0);
                        Quad(On(f, s1, l1 + wide, left1 - 1), On(f, s0, l0 + wide, left0 - 1), On(f, s0, l0 + wide, left0), On(f, s1, l1 + wide, left1), f.Narrow ? color : "bank", 0);
                    }
                }
                _dry = false;
                sections.Add(_i.Count / 3 - before);
                before = _i.Count / 3;
            }
            foreach (var step in Take(graphics, sections.ToArray())) yield return step;
        }
        _over = null;
        // the short pieces at the towns
        foreach (var m in _region.Mouths)
        {
            float z = (float)m.Z;
            if (m.Line != null || _region.Hubs.Exists(h => h.Bounds.Overlaps(m.Area.Box))) TownSide(m);
            if (m.Line != null)
            {
                foreach (var t in _region.Land.Strips.Where(t => t.Line == m.Line)) Lie(t.Right0, t.Left0, t.S0, t.S1, t.Kind == "road" ? 0 : .012f, t.Kind == "road" ? "road" : "paint");
                foreach (int side in new[] { -1, 1 }) Lie(side > 0 ? m.Area.Box.Y1 : m.Area.Box.Y0 - Landscape.Verge, side > 0 ? m.Area.Box.Y1 + Landscape.Verge : m.Area.Box.Y0, 0, m.Line.Length, 0, "concrete");
                continue;
                void Lie(double right, double left, double s0, double s1, float up, string color)
                {
                    Vector3 At(double s, double off) => m.Line!.At(s, off) is var (x, y) ? new((float)x, (float)y, z + up) : default;
                    Quad(At(s0, right), At(s1, right), At(s1, left), At(s0, left), color, up > 0 ? .035f : 0);
                }
            }
            var r = m.Area.Box;
            Flat(r, z, "road");
            var g = r.Grow(Landscape.Verge);
            foreach (var part in RegionBuilder.Without(g, r)) if (!_region.Hubs.Exists(h => h.Bounds.Overlaps(part.Grow(-.1)))) Flat(part, z, "concrete");
        }
        foreach (var m in _region.Land.Marks.Where(m => m.Kind is "line" or "dash"))
        {
            int from = _v.Count;
            Paint(m);
            float z = (float)_region.Mouths.MinBy(o => o.Area.Around is var r ? Math.Abs(r.X0 + r.X1 - m.Area.X0 - m.Area.X1) + Math.Abs(r.Y0 + r.Y1 - m.Area.Y0 - m.Area.Y1) : 0)!.Z;
            for (int i = from; i < _v.Count; i++) _v[i] = _v[i] with { Position = _v[i].Position + Vector3.UnitZ * z };
        }
        foreach (var step in Take(graphics)) yield return step;
    }

    /// <summary>The places where the pieces of a road end: closer in a bend, so that no line on it has a corner, and at the mouth of a tunnel, where what lies beside it changes.</summary>
    static double[] Cuts(Freeway f)
    {
        var ends = new List<double> { 0 };
        while (ends[^1] < f.Line.Length)
        {
            double at = ends[^1], most = Piece;
            while (most > 1 && f.Line.Way(at) is var a && f.Line.Way(Math.Min(at + most, f.Line.Length)) is var b && Math.Abs(a.X * b.Y - a.Y * b.X) * most / 8 > .012) most *= .8;
            ends.Add(at + most);
        }
        return ends.Concat(f.Over!.Portals.Select(p => p.S)).Order().ToArray();
    }

    static Vector3 On(Freeway f, double s, double off, float up) => f.Line.At(s, off) is var (x, y) ? new((float)x, (float)y, (float)f.Z(s) + up) : default;
    void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, string color, float lift = 0) => Face(a, b, c, d, Vector3.Normalize(Vector3.Cross(c - a, d - b)), color, lift);
    void Both(Vector3 a, Vector3 b, Vector3 c, Vector3 d, string color) { Quad(a, b, c, d, color); Quad(b, a, d, c, color); }
    void Ink(Vector3 a, Vector3 b, float width = 1.1f, float size = 4) => _e.Add(new(a, b, Vector3.UnitZ, Vector3.UnitZ, 1, width, size, 0));

    /// <summary>
    /// What stands along the roads: rails, bridges, tunnels. For each 1920 m of a road one model with a section for every 480 m, so that the pieces in view that follow each other are one draw:
    /// as a model each, they were 60 of the 437 draws at Yatsuda north. The outlines of a piece are a model of their own, as lines get fewer with the distance of their model.
    /// </summary>
    public IEnumerable<CelModel?> Alongside(ToGraphics? graphics)
    {
        const double chunk = 480, step = 8;
        foreach (var f in _region.Ways)
        {
            _over = f.Over;
            // so many pieces are a model: its corners count from its middle, and 1 km from there a float still has steps of 0.06 mm
            const int together = 4;
            var sections = new List<int>();
            int before = 0, pieces = 0;
            IEnumerable<CelModel?> Model()
            {
                var made = Take(graphics, sections.ToArray());
                sections.Clear();
                before = 0;
                return made;
            }
            IEnumerable<CelModel?> Piece()
            {
                if (_i.Count / 3 > before) sections.Add(_i.Count / 3 - before);
                before = _i.Count / 3;
                if (_e.Count == 0) return [];
                var lines = _e.ToArray();
                _e.Clear();
                return CelModel.Steps(graphics, [], [], lines);
            }
            for (double from = 0; from < f.Line.Length; from += chunk)
            {
                yield return null;
                foreach (var t in _region.Land.Rails.Where(t => t.Line == f.Line && t.Kind is "rail" or "barrier" && t.Line == f.Line)) Raise(t, Math.Max(from, t.S0), Math.Min(from + chunk, t.S1));
                int n = (int)Math.Ceiling(f.Line.Length / step);
                for (int i = 0; i < n; i++)
                {
                    double s0 = f.Line.Length * i / n, s1 = f.Line.Length * (i + 1) / n;
                    if (s0 < from || s0 >= from + chunk) continue;
                    if (f.Over!.Kind((s0 + s1) / 2) == "bridge") Deck(f, i, s0, s1);
                    // a tunnel ends exactly at its mouths, wherever they are
                    foreach (var (a, b) in Between(f.Over.Portals.Select(p => p.S).ToArray(), s0, s1)) if (f.Over.Kind((a + b) / 2) == "tunnel") Tube(f, a, b);
                    if (f.Over.Kind(s0 + 1) == "tunnel" && f.Over.Kind(s0 + 4) == "tunnel") Lamps(f, s0 + 1, s0 + 4);
                }
                foreach (var (s, ahead) in f.Over!.Portals) if (s >= from && s < from + chunk) Portal(f, s, ahead);
                foreach (var made in Piece()) yield return made;
                if (++pieces % together == 0) foreach (var made in Model()) yield return made;
            }
            foreach (var made in Model()) yield return made;
            if (f.Rail == null) Great(f);
            foreach (var made in Piece()) yield return made;
            foreach (var made in Model()) yield return made;
        }
        _over = null;
    }

    void Deck(Freeway f, int i, double s0, double s1)
    {
        double e0 = f.HalfAt(s0) + Landscape.Aside, e1 = f.HalfAt(s1) + Landscape.Aside;
        const float low = -1.8f;
        // on a slow road one looks out over the water: a curb with an open railing in place of the wall
        bool open = f.Speed != null;
        float high = open ? .25f : .95f;
        foreach (int s in new[] { -1, 1 })
        {
            Vector3 P(bool end, double inside, float z) => On(f, end ? s1 : s0, s * ((end ? e1 : e0) - inside), z);
            Both(P(false, 0, low), P(true, 0, low), P(true, 0, high), P(false, 0, high), "wall_gray");
            double inner = Landscape.Aside - (FreewayShape.RailOff - FreewayShape.Half);
            Both(P(false, inner, 0), P(true, inner, 0), P(true, inner, high), P(false, inner, high), "wall_gray");
            Both(P(false, inner, high), P(true, inner, high), P(true, 0, high), P(false, 0, high), "concrete");
            Ink(P(false, inner, high), P(true, inner, high)); Ink(P(false, 0, high), P(true, 0, high)); Ink(P(false, 0, low), P(true, 0, low));
            if (!open) continue;
            var along = P(true, 0, 0) - P(false, 0, 0);
            foreach (double u in new[] { 0, .5 }) Box(Vector3.Lerp(P(false, inner / 2, high), P(true, inner / 2, high), (float)u), along, .05f, .05f, .72f, "white");
            foreach (float z in new[] { .6f, .95f }) Bar(P(false, inner / 2, z), P(true, inner / 2, z), .045f, "white");
        }
        Quad(On(f, s0, e0, low), On(f, s1, e1, low), On(f, s1, -e1, low), On(f, s0, -e0, low), "concrete");
        double ground = _region.Plan.Land!.Land.Height(f.Line.At(s0).X, f.Line.At(s0).Y);
        if (f.Plan.Name is "Wangan" or "Yamate" && f.Z(s0) - ground > 12 || i % 4 != 0 || f.Z(s0) - ground < 4) return;
        var way = On(f, s1, 0, 0) - On(f, s0, 0, 0);
        Box(On(f, s0, 0, 0) with { Z = (float)Math.Max(ground, -6) - 2 }, way, 1, (float)f.HalfAt(s0) * .6f, (float)(f.Z(s0) + low - Math.Max(ground, -6) + 2), "concrete");
    }

    void Tube(Freeway f, double s0, double s1)
    {
        double r0 = f.RailAt(s0) + .05, r1 = f.RailAt(s1) + .05;
        const float room = (float)Landscape.Room, wall = 3.6f;
        // the walls, from below the road, whose pieces end elsewhere, and a ceiling with a bend on each side
        (double In, float Z)[] shape = [(0, -1), (0, wall), (1.6, 5.4f), (3.6, room - .1f)];
        for (int k = 0; k < 3; k++)
            foreach (int s in new[] { -1, 1 })
            {
                Vector3 P(bool end, int q) => On(f, end ? s1 : s0, s * ((end ? r1 : r0) - shape[q].In), shape[q].Z);
                if (s < 0) Quad(P(true, k), P(false, k), P(false, k + 1), P(true, k + 1), k == 0 ? "stone" : "concrete"); else Quad(P(false, k), P(true, k), P(true, k + 1), P(false, k + 1), k == 0 ? "stone" : "concrete");
                if (k == 0) Ink(P(false, 1), P(true, 1), 1, 5);
            }
        Quad(On(f, s0, r0 - 3.6, room - .1f), On(f, s1, r1 - 3.6, room - .1f), On(f, s1, -r1 + 3.6, room - .1f), On(f, s0, -r0 + 3.6, room - .1f), "concrete");
        // The hill casts no shadow, and at the foot of a wall that wall is too close to do it, so the sun would show there. A shell around the tunnel keeps it out.
        // It faces inward, where the walls hide it, and from outside it isn't drawn.
        const double shell = 1;
        foreach (int s in new[] { -1, 1 })
        {
            Vector3 O(bool end, float z) => On(f, end ? s1 : s0, s * ((end ? r1 : r0) + shell), z);
            if (s < 0) Quad(O(true, -1), O(false, -1), O(false, room), O(true, room), "concrete"); else Quad(O(false, -1), O(true, -1), O(true, room), O(false, room), "concrete");
        }
        Quad(On(f, s0, r0 + shell, room), On(f, s1, r1 + shell, room), On(f, s1, -r1 - shell, room), On(f, s0, -r0 - shell, room), "concrete");
    }

    void Lamps(Freeway f, double a, double b)
    {
        foreach (int s in new[] { -1, 1 })
        {
            Vector3 L(double at, double inside) => On(f, at, s * (f.RailAt(at) - inside), 5.35f + (float)(inside - 1.6) * .55f - .06f);
            if (s < 0) Quad(L(b, 1.6), L(a, 1.6), L(a, 2.2), L(b, 2.2), "lamplight"); else Quad(L(a, 1.6), L(b, 1.6), L(b, 2.2), L(a, 2.2), "lamplight");
        }
    }

    /// <summary>The wall around the mouth of a tunnel. ahead: the tunnel lies toward larger s.</summary>
    void Portal(Freeway f, double s, bool ahead)
    {
        double r = f.RailAt(s) + .05;
        const float room = (float)Landscape.Room, high = (float)Landscape.Mouth;
        double wide = f.HalfAt(s) + LandWays.PortalWide;
        const double thick = 4;
        int way = ahead ? 1 : -1;
        foreach (double at in new[] { s - way * LandWays.PortalBefore })
        {
            // seen from outside, x runs to the right; the wall is this thick
            Vector3 P(double x, float z, double deep = 0) => On(f, at + way * deep, -way * x, z);
            Vector3 In(double x, float z) => On(f, s, -way * x, z);                 // where the tunnel begins
            // down into the ground, which can fall away beside the road
            float Foot(int side) => new[] { 0, thick }.Min(deep => P(side * wide, 0, deep) is var c ? Math.Min((float)_region.Plan.Land!.Land.Height(c.X, c.Y) - c.Z, 0) : 0) - 1;
            float left = Foot(-1), right = Foot(1);
            void Wall(double x0, float z0, double x1, float z1) => Quad(P(x0, z0), P(x1, z0), P(x1, z1), P(x0, z1), "concrete");
            Wall(-wide, left, -r, high); Wall(r, right, wide, high);
            (double X, float Z)[] arch = [(-r, 3.6f), (-r + 1.6, 5.4f), (-r + 3.6, room - .1f), (r - 3.6, room - .1f), (r - 1.6, 5.4f), (r, 3.6f)];
            for (int k = 0; k + 1 < arch.Length; k++)
            {
                var (a, b) = (arch[k], arch[k + 1]);
                Quad(P(a.X, a.Z), P(b.X, b.Z), P(b.X, high), P(a.X, high), "concrete");
                Both(P(a.X, a.Z), P(b.X, b.Z), In(b.X, b.Z), In(a.X, a.Z), "concrete");
                Ink(P(a.X, a.Z), P(b.X, b.Z), 1.3f, 20);
            }
            foreach (double x in new[] { -r, r }) { Both(P(x, -1), In(x, -1), In(x, 3.6f), P(x, 3.6f), "concrete"); Ink(P(x, 0), P(x, 3.6f), 1.3f, 20); }
            Both(P(-wide, high), P(wide, high), P(wide, high, thick), P(-wide, high, thick), "stone");
            // its sides and its back, where the hill is lower
            Quad(P(-wide, left, thick), P(-wide, left), P(-wide, high), P(-wide, high, thick), "concrete"); Quad(P(wide, right), P(wide, right, thick), P(wide, high, thick), P(wide, high), "concrete");
            Quad(P(wide, room, thick), P(-wide, room, thick), P(-wide, high, thick), P(wide, high, thick), "concrete");
            Quad(P(-r - .1, left, thick), P(-wide, left, thick), P(-wide, room, thick), P(-r - .1, room, thick), "concrete"); Quad(P(wide, right, thick), P(r + .1, right, thick), P(r + .1, room, thick), P(wide, room, thick), "concrete");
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
