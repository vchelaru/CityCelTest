using CityGen;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Graphics.PackedVector;

namespace CityCelTest;

/// <summary>What the layouts describe instead of placing a piece: ground, sidewalks, road paint, curved roads, rails and wires.</summary>
public sealed partial class CityMesh
{
    const float Curb = GroundMap.Curb;
    const float Water = -.6f;
    const double Chunk = 240, Piece = 6;                            // land in separate models for culling; length of the straight pieces of a curve
    readonly Region _region;
    readonly GroundMap _ground;
    readonly Palette _palette;
    readonly List<(double X, double Y)[]> _strips = new();          // the pieces of all curved roads, counterclockwise
    readonly List<Rect> _stripBoxes = new();
    readonly List<(double X, double Y)[]> _walks = new();           // and of the bent streets of towns with their sidewalks, where no grass lies
    readonly List<Rect> _walkBoxes = new();
    readonly List<(double X, double Y)[]> _beds = new();            // and of railways, where neither grass nor sidewalk lies
    readonly List<Rect> _bedBoxes = new();
    readonly ILookup<CityGen.Curve, Strip> _decks;                          // where streets run over rails
    readonly Dictionary<CityGen.Curve, double[]> _cuts = new();              // where everything along a bent street of a town is cut, see Cuts
    readonly List<SolidVertex> _v = new();
    readonly List<int> _i = new();
    readonly List<Edge> _e = new();

    public CityMesh(Region region, Palette palette)
    {
        (_region, _ground, _palette) = (region, region.Ground, palette);
        foreach (var t in region.Land.Strips.Where(t => t.Kind == "road"))
            foreach (var q in Quads(t))
            {
                _strips.Add(q);
                _stripBoxes.Add(Around(q));
            }
        // nor does it lie on the strip beside a road that comes into a town
        foreach (var t in region.Land.Strips.Where(t => t.Kind == "road" && region.Freeways.Exists(f => f.Narrow && f.Line == t.Line)))
            foreach (var q in Quads(t with { Right0 = t.Right0 - Landscape.Verge, Right1 = t.Right1 - Landscape.Verge, Left0 = t.Left0 + Landscape.Verge, Left1 = t.Left1 + Landscape.Verge }))
                if (Around(q) is var around && region.Hubs.Exists(h => h.Bounds.Overlaps(around))) { _walks.Add(q); _walkBoxes.Add(around); }
        foreach (var line in region.Hubs.SelectMany(h => h.Strips).GroupBy(t => t.Line))
            _cuts[line.Key] = Cuts(line.Key, line.Max(t => Math.Max(Math.Max(Math.Abs(t.Right0), Math.Abs(t.Right1)), Math.Max(Math.Abs(t.Left0), Math.Abs(t.Left1)))));
        foreach (var t in region.Hubs.SelectMany(h => h.Strips).Where(t => t.Kind is "road" or "walk" or "ballast" or "deck"))
            foreach (var q in Pieces(t))
            {
                (t.Kind switch { "road" => _strips, "walk" => _walks, _ => _beds }).Add(q);
                (t.Kind switch { "road" => _stripBoxes, "walk" => _walkBoxes, _ => _bedBoxes }).Add(Around(q));
            }
        _decks = region.Hubs.SelectMany(h => h.Strips).Where(t => t.Kind == "deck").ToLookup(t => t.Line);
    }

    static Rect Around((double X, double Y)[] q) => new(q.Min(p => p.X), q.Min(p => p.Y), q.Max(p => p.X), q.Max(p => p.Y));

    /// <summary>The same city. Each can make models on a thread of its own.</summary>
    public CityMesh(CityMesh other) => (_region, _ground, _palette, _strips, _stripBoxes, _walks, _walkBoxes, _beds, _bedBoxes, _decks, _cuts) = (other._region, other._ground, other._palette, other._strips, other._stripBoxes, other._walks, other._walkBoxes, other._beds, other._bedBoxes, other._decks, other._cuts);

    public float HeightAt(double x, double y) => (_ground.IsLow(x, y) ? 0 : Curb) + (_region.Hubs.Find(h => h.Relief != null && h.Relief.Land.Contains(x, y))?.Relief!.Drawn(x, y) ?? 0);

    // All models are made in short steps, see Beside: a null for each, and then the model. One is finished before the next begins.
    IEnumerable<CelModel?> Take(ToGraphics? graphics, int[]? sections = null)
    {
        if (_v.Count == 0) return [];
        var steps = CelModel.Steps(graphics, _v.ToArray(), _i.ToArray(), _e.ToArray(), sections);
        _v.Clear(); _i.Clear(); _e.Clear();                              // the next one needs as much room
        return steps;
    }

    /// <summary>For GroundPaint. Sand and water are only those of the land: elsewhere their corners don't know the shore.</summary>
    static Color Marked(string material, Color mid) => material is "sand" or "water" ? mid : GroundPaint.Marked(material, mid);

    void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n, string material, float lift)
    {
        var (light, mid, shade) = _palette[material];
        if (material == "lamplight") shade.A = NightPaint.Sign;             // it shines at night
        mid = Marked(material, mid);
        if (_dry) mid.A = GroundPaint.Dry;
        int o = _v.Count;
        var corner = new SolidVertex { Normal = new NormalizedShort4(new Vector4(n, lift / .05f)), Light = light, Mid = mid, Shade = shade };
        corner.Position = a; _v.Add(corner);
        corner.Position = b; _v.Add(corner);
        corner.Position = c; _v.Add(corner);
        corner.Position = d; _v.Add(corner);
        ReadOnlySpan<int> index = [o, o + 1, o + 2, o, o + 2, o + 3];
        CollectionExtensions.AddRange(_i, index);
    }

    bool _dry;                                                      // what is made now lies in a tunnel
    Relief? _on;                                                    // the heights that level things lie on now

    static IEnumerable<(double A, double B)> Between(double[] cuts, double a, double b)
    {
        double last = a;
        int first = Array.BinarySearch(cuts, a);
        for (int i = first < 0 ? ~first : first; i < cuts.Length && cuts[i] < b - .001; i++)
            if (cuts[i] > last + .001) { yield return (last, cuts[i]); last = cuts[i]; }
        yield return (last, b);
    }

    /// <summary>As Flat, on ground that has heights: cut where they bend, with their light.</summary>
    void Bent(Rect r, float z, string material, float lift)
    {
        var (light, mid, shade) = _palette[material];
        mid = Marked(material, mid);
        foreach (var (x0, x1) in Between(_on!.CutsX, r.X0, r.X1))
            foreach (var (y0, y1) in Between(_on.CutsY, r.Y0, r.Y1))
            {
                int o = _v.Count;
                foreach (var (x, y) in new[] { (x0, y0), (x1, y0), (x1, y1), (x0, y1) })
                {
                    var (_, sx, sy) = _on.Ground(x, y);
                    _v.Add(new SolidVertex { Position = new((float)x, (float)y, _on.Drawn(x, y) + z), Normal = new NormalizedShort4(new Vector4(Vector3.Normalize(new((float)-sx, (float)-sy, 1)), lift / .05f)), Light = light, Mid = mid, Shade = shade });
                }
                _i.AddRange(new[] { o, o + 1, o + 2, o, o + 2, o + 3 });
            }
    }

    void Flat(Rect r, float z, string material, float lift = 0)
    {
        if (_on != null) { Bent(r, z, material, lift); return; }
        const double most = 30;                                     // big faces lose depth precision once clipped
        int nx = Math.Max(1, (int)Math.Ceiling((r.X1 - r.X0) / most)), ny = Math.Max(1, (int)Math.Ceiling((r.Y1 - r.Y0) / most));
        if (r.X1 - r.X0 > 400 || r.Y1 - r.Y0 > 400) (nx, ny) = (Math.Max(1, nx / 5), Math.Max(1, ny / 5));
        for (int i = 0; i < nx; i++)
            for (int j = 0; j < ny; j++)
            {
                float x0 = (float)(r.X0 + (r.X1 - r.X0) * i / nx), x1 = (float)(r.X0 + (r.X1 - r.X0) * (i + 1) / nx);
                float y0 = (float)(r.Y0 + (r.Y1 - r.Y0) * j / ny), y1 = (float)(r.Y0 + (r.Y1 - r.Y0) * (j + 1) / ny);
                Face(new(x0, y0, z), new(x1, y0, z), new(x1, y1, z), new(x0, y1, z), Vector3.UnitZ, material, lift);
            }
    }

    /// <summary>Anything convex and level, counterclockwise from above.</summary>
    void Level(IReadOnlyList<(double X, double Y)> p, float z, string material, float lift = 0)
    {
        var (light, mid, shade) = _palette[material];
        mid = Marked(material, mid);
        int o = _v.Count;
        foreach (var (x, y) in p) _v.Add(new SolidVertex { Position = new((float)x, (float)y, z), Normal = new NormalizedShort4(new Vector4(Vector3.UnitZ, lift / .05f)), Light = light, Mid = mid, Shade = shade });
        for (int k = 1; k + 1 < p.Count; k++) _i.AddRange(new[] { o, o + k, o + k + 1 });
    }

    // ------------------------------------------------------------ level ground with holes where curved roads run
    static (double X, double Y)[] Corners(Rect r) => new[] { (r.X0, r.Y0), (r.X1, r.Y0), (r.X1, r.Y1), (r.X0, r.Y1) };

    /// <summary>What is left of a convex shape outside another one, as convex shapes.</summary>
    static void Subtract(List<(double X, double Y)> shape, (double X, double Y)[] hole, List<List<(double X, double Y)>> left)
    {
        var rest = shape;
        for (int k = 0; k < hole.Length && rest.Count > 2; k++)
        {
            var (a, b) = (hole[k], hole[(k + 1) % hole.Length]);
            List<(double X, double Y)> inside = new(), outside = new();
            double Side((double X, double Y) p) => (b.X - a.X) * (p.Y - a.Y) - (b.Y - a.Y) * (p.X - a.X);
            for (int i = 0; i < rest.Count; i++)
            {
                var (p, q) = (rest[i], rest[(i + 1) % rest.Count]);
                double sp = Side(p), sq = Side(q);
                (sp >= 0 ? inside : outside).Add(p);
                if (sp >= 0 == sq >= 0) continue;
                double f = sp / (sp - sq);
                var cut = (p.X + (q.X - p.X) * f, p.Y + (q.Y - p.Y) * f);
                inside.Add(cut);
                outside.Add(cut);
            }
            if (outside.Count > 2) left.Add(outside);
            rest = inside;
        }
    }

    /// <summary>A level rectangle without the curved roads that cross it.</summary>
    void Holed(Rect r, float z, string material)
    {
        var parts = Without(new() { Corners(r).ToList() }, r, _strips, _stripBoxes);
        if (material == "grass") parts = Without(parts, r, _walks, _walkBoxes);
        parts = Without(parts, r, _beds, _bedBoxes);
        foreach (var p in parts) Level(p, z, material);
    }

    static List<List<(double X, double Y)>> Without(List<List<(double X, double Y)>> parts, Rect around, List<(double X, double Y)[]> holes, List<Rect> boxes)
    {
        for (int k = 0; k < holes.Count; k++)
        {
            if (!boxes[k].Overlaps(around)) continue;
            var next = new List<List<(double X, double Y)>>();
            foreach (var p in parts)
                if (Meet(p, holes[k])) Subtract(p, holes[k], next);
                else next.Add(p);
            parts = next;
        }
        return parts;
    }

    /// <summary>Whether two convex shapes overlap by more than a tenth of a millimeter: no side of either one has all of the other beyond it.</summary>
    static bool Meet(IReadOnlyList<(double X, double Y)> a, IReadOnlyList<(double X, double Y)> b)
    {
        return !Apart(a, b) && !Apart(b, a);

        static bool Apart(IReadOnlyList<(double X, double Y)> a, IReadOnlyList<(double X, double Y)> b)
        {
            for (int i = 0; i < a.Count; i++)
            {
                var (p, q) = (a[i], a[(i + 1) % a.Count]);
                double dx = q.X - p.X, dy = q.Y - p.Y, least = 1e-4 * Math.Sqrt(dx * dx + dy * dy);
                if (least < 1e-10) continue;
                bool beyond = true;
                for (int j = 0; j < b.Count && beyond; j++) beyond = dx * (b[j].Y - p.Y) - dy * (b[j].X - p.X) < least;
                if (beyond) return true;
            }
            return false;
        }
    }

    static IEnumerable<Rect> Split(Rect r, double most)
    {
        int nx = Math.Max(1, (int)Math.Ceiling((r.X1 - r.X0) / most)), ny = Math.Max(1, (int)Math.Ceiling((r.Y1 - r.Y0) / most));
        for (int i = 0; i < nx; i++)
            for (int j = 0; j < ny; j++)
                yield return new(r.X0 + (r.X1 - r.X0) * i / nx, r.Y0 + (r.Y1 - r.Y0) * j / ny, r.X0 + (r.X1 - r.X0) * (i + 1) / nx, r.Y0 + (r.Y1 - r.Y0) * (j + 1) / ny);
    }

    void Open(Rect r, float z, string material)
    {
        foreach (var part in Split(r, 30))
            if (_stripBoxes.Exists(b => b.Overlaps(part)) || _bedBoxes.Exists(b => b.Overlaps(part)) || material == "grass" && _walkBoxes.Exists(b => b.Overlaps(part))) Holed(part, z, material);
            else Flat(part, z, material);
    }

    // ------------------------------------------------------------ models
    /// <summary>The ground of one hub, out to its bounds.</summary>
    public IEnumerable<CelModel?> Ground(ToGraphics? graphics, Layout layout)
    {
        _on = layout.Relief;
        var far = layout.Bounds;
        var roads = _region.All.SelectMany(l => l.Marks).Where(m => m.Kind == "road" && m.Area.Overlaps(far)).Select(m => m.Area).ToArray();
        var walks = layout.Marks.Where(m => m.Kind == "walk").Select(m => m.Area).ToArray();
        var all = roads.Concat(walks).ToArray();
        var xs = all.SelectMany(r => new[] { r.X0, r.X1 }).Append(far.X0).Append(far.X1).Distinct().Order().ToArray();
        var ys = all.SelectMany(r => new[] { r.Y0, r.Y1 }).Append(far.Y0).Append(far.Y1).Distinct().Order().ToArray();
        // canals and the walls of the ground are drawn by Works
        var steps = _on?.Walls().Select(w => w.Vertical ? new Rect(w.From, far.Y0, w.To, far.Y1) : new Rect(far.X0, w.From, far.X1, w.To)).ToArray() ?? [];
        var gaps = layout.Canals.Select(c => c.Area).Concat(steps).ToArray();
        if (gaps.Length > 0) (xs, ys) = (xs.Concat(gaps.SelectMany(g => new[] { g.X0, g.X1 })).Distinct().Order().ToArray(), ys.Concat(gaps.SelectMany(g => new[] { g.Y0, g.Y1 })).Distinct().Order().ToArray());
        for (int i = 0; i + 1 < xs.Length; i++)
        {
            yield return null;
            for (int j = 0; j + 1 < ys.Length; j++)
            {
                var cell = new Rect(xs[i], ys[j], xs[i + 1], ys[j + 1]);
                double cx = (cell.X0 + cell.X1) / 2, cy = (cell.Y0 + cell.Y1) / 2;
                if (layout.Canals.Exists(c => c.Area.Contains(cx, cy)) && !all.Any(r => r.Contains(cx, cy))) continue;
                if (roads.Any(r => r.Contains(cx, cy))) Flat(cell, 0, "road");
                else
                {
                    Open(cell, Curb, walks.Any(r => r.Contains(cx, cy)) ? "sidewalk" : "grass");
                    if (layout.Strips.Any()) CurbsAround(cell); else Curbs(cell, cx, cy);
                }
            }
        }
        int n = 0;
        foreach (var m in layout.Marks)
        {
            if (n++ % 50 == 0) yield return null;
            Paint(m);
        }
        foreach (var t in layout.Strips)
        {
            yield return null;
            Paint(t, roads);
        }
        _on = null;
        foreach (var step in Take(graphics)) yield return step;
    }

    /// <summary>Everything between the hubs: grass, fields, shore and sea, in chunks.</summary>
    public IEnumerable<CelModel?> Land(ToGraphics? graphics)
    {
        var land = _region.Land;
        var lines = _region.Freeways.SelectMany(f => Enumerable.Range(0, (int)(f.Line.Length / 40) + 1).Select(i => f.Line.At(i * 40))).ToList();
        var near = land.Bounds;
        foreach (var (x, y) in lines) near = new(Math.Min(near.X0, x), Math.Min(near.Y0, y), Math.Max(near.X1, x), Math.Max(near.Y1, y));
        near = near.Grow(480);
        var seas = _region.Plan.Seas;
        var low = _region.Hubs.SelectMany(h => h.Canals).Select(c => c.Area).ToList();
        IEnumerable<Rect> Dry(Rect r, IEnumerable<Rect> wet) => wet.Aggregate(new List<Rect> { r }, (rest, w) => rest.SelectMany(p => RegionBuilder.Without(p, w)).ToList());

        // one sheet a little lower, out to the horizon: it also closes the hairlines between shapes that meet at an angle
        var world = near.Grow(3000);
        int n = 0;
        foreach (var part in Split(world, 300))
        {
            if (n++ % 8 == 0) yield return null;
            foreach (var r in Dry(part, seas.Concat(low))) Flat(r, -.12f, "grass");
        }
        foreach (var s in seas)
        {
            yield return null;
            var wet = new Rect(Math.Max(s.X0, world.X0), Math.Max(s.Y0, world.Y0), Math.Min(s.X1, world.X1), Math.Min(s.Y1, world.Y1));
            foreach (var part in Split(wet, 300)) Flat(part, Water, "water");
            foreach (var part in Split(wet, 60))                                     // the wall of the shore
            {
                if (part.X0 == s.X0) Face(new((float)s.X0, (float)part.Y0, Water), new((float)s.X0, (float)part.Y1, Water), new((float)s.X0, (float)part.Y1, Curb), new((float)s.X0, (float)part.Y0, Curb), Vector3.UnitX, "concrete", 0);
                if (part.X1 == s.X1) Face(new((float)s.X1, (float)part.Y1, Water), new((float)s.X1, (float)part.Y0, Water), new((float)s.X1, (float)part.Y0, Curb), new((float)s.X1, (float)part.Y1, Curb), -Vector3.UnitX, "concrete", 0);
                if (part.Y0 == s.Y0) Face(new((float)part.X1, (float)s.Y0, Water), new((float)part.X0, (float)s.Y0, Water), new((float)part.X0, (float)s.Y0, Curb), new((float)part.X1, (float)s.Y0, Curb), Vector3.UnitY, "concrete", 0);
                if (part.Y1 == s.Y1) Face(new((float)part.X0, (float)s.Y1, Water), new((float)part.X1, (float)s.Y1, Water), new((float)part.X1, (float)s.Y1, Curb), new((float)part.X0, (float)s.Y1, Curb), -Vector3.UnitY, "concrete", 0);
            }
        }
        foreach (var step in Take(graphics)) yield return step;

        var hubs = _region.Hubs.Select(h => h.Bounds).ToList();
        foreach (var chunk in Split(near, Chunk))
        {
            foreach (var part in Split(chunk, 30))
            {
                if (n++ % 16 == 0) yield return null;
                foreach (var r in Dry(part, seas.Concat(hubs))) Open(r, Curb, "grass");
            }
            yield return null;
            foreach (var m in land.Marks)
                if (m.Kind is not ("road" or "line" or "dash") && chunk.Contains((m.Area.X0 + m.Area.X1) / 2, (m.Area.Y0 + m.Area.Y1) / 2)) Paint(m);
            foreach (var step in Take(graphics)) yield return step;
        }
    }

    /// <summary>The surface and paint of the freeways, piece by piece.</summary>
    public IEnumerable<CelModel?> Freeways(ToGraphics? graphics)
    {
        foreach (var line in _region.Freeways.Select(f => f.Line).Concat(_region.Mouths.Where(m => m.Line != null).Select(m => m.Line!)))
            for (double from = 0; from < line.Length; from += Chunk)
            {
                foreach (var t in _region.Land.Strips.Where(t => t.Line == line))
                    foreach (var q in Quads(t, from, from + Chunk))
                    {
                        if (t.Kind != "road") { Level(q, .012f, "paint", .035f); continue; }
                        Level(q, 0, "road");
                        CurbAlong(q[1], q[0], -1);
                        CurbAlong(q[2], q[3], 1);
                    }
                foreach (var step in Take(graphics)) yield return step;
            }
        foreach (var m in _region.Land.Marks.Where(m => m.Kind is "line" or "dash")) Paint(m);
        foreach (var step in Take(graphics)) yield return step;
    }

    /// <summary>The barriers and rails along the freeways.</summary>
    public IEnumerable<CelModel?> Rails(ToGraphics? graphics)
    {
        foreach (var f in _region.Freeways)
            for (double from = 0; from < f.Line.Length; from += Chunk)
            {
                foreach (var t in _region.Land.Rails.Where(t => t.Line == f.Line)) Raise(t, Math.Max(from, t.S0), Math.Min(from + Chunk, t.S1));
                foreach (var step in Take(graphics)) yield return step;
            }
    }

    /// <summary>The ramps, the hill and the bridge of the playground, from its own 0,0, or the walls and decks of a hub.</summary>
    public IEnumerable<CelModel?> Shapes(ToGraphics? graphics, List<Playground.Face> faces, List<(System.Numerics.Vector3 A, System.Numerics.Vector3 B, System.Numerics.Vector3 N0, System.Numerics.Vector3 N1)> edges)
    {
        int n = 0;
        foreach (var f in faces)
        {
            if (n++ % 1000 == 999) yield return null;
            Face(f.A, f.B, f.C, f.D, Vector3.Normalize(Vector3.Cross(f.C - f.A, f.D - f.B)), f.Color, f.Lift);
            for (int k = 0; k < (f.Round?.Length ?? 0); k++) _v[_v.Count - 4 + k] = _v[_v.Count - 4 + k] with { Normal = new NormalizedShort4(new Vector4(f.Round![k], f.Lift / .05f)) };
        }
        foreach (var (a, b, n0, n1) in edges) _e.Add(new(a, b, n0, n1, 1, 1.2f, 2, 0));
        foreach (var step in Take(graphics)) yield return step;
    }

    /// <summary>The ground of the countryside, with a section for each tile, and then its bridge and wires, both from its own 0,0.</summary>
    public IEnumerable<CelModel?> Country(ToGraphics? graphics, Countryside country)
    {
        var sections = new List<int>();
        int before = 0;
        for (int i = 0; i < Countryside.Tiles; i++)
            for (int j = 0; j < Countryside.Tiles; j++)
            {
                yield return null;
                foreach (var (shape, color) in country.Tile(i, j))
                {
                    var (light, mid, shade) = _palette[color];
                    mid = Marked(color, mid);
                    int o = _v.Count;
                    foreach (var c in shape) _v.Add(new SolidVertex { Position = c.At, Normal = new NormalizedShort4(new Vector4(c.Normal, 0)), Light = light, Mid = mid, Shade = shade });
                    for (int k = 1; k + 1 < shape.Length; k++) _i.AddRange(new[] { o, o + k, o + k + 1 });
                }
                sections.Add(_i.Count / 3 - before);
                before = _i.Count / 3;
            }
        foreach (var step in Take(graphics, sections.ToArray())) yield return step;
        foreach (var f in country.Faces) Face(f.A, f.B, f.C, f.D, Vector3.Normalize(Vector3.Cross(f.C - f.A, f.D - f.B)), f.Color, f.Lift);
        foreach (var (a, b) in country.Wires) Edge.Hang(_e, a, b, .5f, Own(a));
        foreach (var step in Take(graphics)) yield return step;
    }

    // ------------------------------------------------------------ along curves
    /// <summary>A strip in straight pieces, cut at the same places whatever part of it is asked for: right start, right end, left end, left start.</summary>
    static IEnumerable<(double X, double Y)[]> Quads(Strip t, double from = 0, double to = double.MaxValue)
    {
        int n = Math.Max((int)Math.Ceiling((t.S1 - t.S0) / Piece), 1);
        for (int k = 0; k < n; k++)
        {
            double f0 = (double)k / n, f1 = (k + 1.0) / n, s0 = t.S0 + (t.S1 - t.S0) * f0, s1 = t.S0 + (t.S1 - t.S0) * f1;
            if (s0 < from || s0 >= to) continue;
            yield return new[]
            {
                t.Line.At(s0, t.Right0 + (t.Right1 - t.Right0) * f0), t.Line.At(s1, t.Right0 + (t.Right1 - t.Right0) * f1),
                t.Line.At(s1, t.Left0 + (t.Left1 - t.Left0) * f1), t.Line.At(s0, t.Left0 + (t.Left1 - t.Left0) * f0),
            };
        }
    }

    /// <summary>
    /// The meters along a bent street at which all that lies along it is cut, at multiples of 2 m as Strip.Quads does:
    /// a piece is as long as its edges stay within Bow of the bend, out to reach on both sides, and at most Longest.
    /// </summary>
    static double[] Cuts(CityGen.Curve line, double reach)
    {
        const double step = 2;
        int n = (int)Math.Ceiling(line.Length / step - 1e-6);
        var cuts = new List<double>();
        for (int a = 0; a < n;)
        {
            int b = a + 1;
            while (b < n && (b + 1 - a) * step <= Longest && Straight(a, b + 1)) b++;
            cuts.Add(b * step);
            a = b;
        }
        return cuts.ToArray();

        bool Straight(int a, int b)
        {
            foreach (double off in new[] { -reach, reach })
            {
                var (p, q) = (line.At(a * step, off), line.At(Math.Min(b * step, line.Length), off));
                double dx = q.X - p.X, dy = q.Y - p.Y, l = Math.Sqrt(dx * dx + dy * dy);
                if (l < 1e-9) return false;
                for (int m = a + 1; m < b; m++)
                    if (line.At(m * step, off) is var (x, y) && Math.Abs(dx * (y - p.Y) - dy * (x - p.X)) > Bow * l) return false;
            }
            return true;
        }
    }

    const double Bow = .02, Longest = 30;

    /// <summary>A strip of a town in straight pieces, cut where Cuts says: right start, right end, left end, left start.</summary>
    IEnumerable<(double X, double Y)[]> Pieces(Strip t)
    {
        if (!_cuts.TryGetValue(t.Line, out var cuts))                 // of a layout that is no town of this land
        {
            foreach (var q in t.Quads()) yield return q;
            yield break;
        }
        (double, double) At(double s, double from, double to) => t.Line.At(s, from + (to - from) * (s - t.S0) / (t.S1 - t.S0));
        int k = 0;
        for (double a = t.S0; a < t.S1 - 1e-6;)
        {
            while (k < cuts.Length && cuts[k] <= a + 1e-6) k++;
            double b = k < cuts.Length ? Math.Min(cuts[k], t.S1) : t.S1;
            yield return new[] { At(a, t.Right0, t.Right1), At(b, t.Right0, t.Right1), At(b, t.Left0, t.Left1), At(a, t.Left0, t.Left1) };
            a = b;
        }
    }

    /// <summary>The curb beside a piece of road, from a to b. out: 1 when the land lies to the left of that way.</summary>
    void CurbAlong((double X, double Y) a, (double X, double Y) b, int out_)
    {
        double l = Math.Sqrt((b.X - a.X) * (b.X - a.X) + (b.Y - a.Y) * (b.Y - a.Y));
        if (l < .001) return;
        var n = new Vector3((float)(-(b.Y - a.Y) / l), (float)((b.X - a.X) / l), 0);
        if (_ground.IsLow((a.X + b.X) / 2 + n.X * .1, (a.Y + b.Y) / 2 + n.Y * .1)) return;
        const float top = Curb + .02f;
        Vector3 p = new((float)a.X, (float)a.Y, 0), q = new((float)b.X, (float)b.Y, 0), up = Vector3.UnitZ * top, over = n * .16f;
        Face(p, q, q + up, p + up, -n, "curb", 0);
        Face(p + up, q + up, q + up + over, p + up + over, Vector3.UnitZ, "curb", .02f);
    }

    /// <summary>The same, only along the parts of a line where a road ends and land begins.</summary>
    void CurbWhere((double X, double Y) a, (double X, double Y) b, int out_)
    {
        double l = Math.Sqrt((b.X - a.X) * (b.X - a.X) + (b.Y - a.Y) * (b.Y - a.Y)), nx = -(b.Y - a.Y) / l, ny = (b.X - a.X) / l;
        if (l < .001) return;
        (double X, double Y) At(double f) => (a.X + (b.X - a.X) * f, a.Y + (b.Y - a.Y) * f);
        bool Ends(double f) => At(f) is var (x, y) && _ground.IsLow(x - nx * .1, y - ny * .1) && !_ground.IsLow(x + nx * .1, y + ny * .1);
        int n = Math.Max((int)Math.Ceiling(l / .5), 1);
        double from = 0;
        bool was = Ends(.5 / n);
        for (int i = 1; i <= n; i++)
        {
            bool now = i < n && Ends((i + .5) / n);
            if (i < n && now == was) continue;
            double at = 1;
            if (i < n)
            {
                double low = (i - .5) / n, high = (i + .5) / n;
                for (int k = 0; k < 8; k++) if (Ends((low + high) / 2) == was) low = (low + high) / 2; else high = (low + high) / 2;
                at = (low + high) / 2;
            }
            if (was) CurbAlong(At(from), At(at), out_);
            (from, was) = (at, now);
        }
    }

    /// <summary>As Curbs, in a town where roads that bend come out of straight ones.</summary>
    void CurbsAround(Rect c)
    {
        CurbWhere((c.X0, c.Y0), (c.X1, c.Y0), 1);
        CurbWhere((c.X1, c.Y1), (c.X0, c.Y1), 1);
        CurbWhere((c.X0, c.Y1), (c.X0, c.Y0), 1);
        CurbWhere((c.X1, c.Y0), (c.X1, c.Y1), 1);
    }

    /// <summary>The surface, sidewalks and paint of a road that bends. roads: the straight ones.</summary>
    void Paint(Strip t, Rect[] roads)
    {
        var quads = Pieces(t).ToArray();
        for (int k = 0; k < quads.Length; k++)
        {
            var q = quads[k];
            switch (t.Kind)
            {
                case "road":
                    Level(q, 0, "road");
                    CurbWhere(q[1], q[0], -1);
                    CurbWhere(q[3], q[2], -1);
                    if (k == 0) CurbWhere(q[0], q[3], 1);
                    if (k == quads.Length - 1) CurbWhere(q[2], q[1], 1);
                    break;
                case "walk" or "pave_sidewalk":
                    foreach (var p in Without(BesideRoads(q), Around(q), _beds, _bedBoxes)) Level(p, Curb, "sidewalk", t.Kind == "walk" ? 0 : Over("sidewalk"));
                    break;
                case "ballast" or "deck":
                    foreach (var p in BesideRoads(q)) Level(p, 0, t.Kind == "deck" ? "road" : "ballast");
                    CurbWhere(q[1], q[0], -1);
                    CurbWhere(q[3], q[2], -1);
                    if (k == 0 && !GoesOn(q[0], q[3])) CurbWhere(q[0], q[3], 1);
                    if (k == quads.Length - 1 && !GoesOn(q[2], q[1])) CurbWhere(q[2], q[1], 1);
                    break;
                case var flat when FlatOf(flat) is var (material, z): Level(q, z, material, .035f); break;
                default: Level(q, .012f, "paint", .035f); break;
            }
        }
        if (t.Kind is "ballast" or "deck") Track(t);

        List<List<(double X, double Y)>> BesideRoads((double X, double Y)[] q)
        {
            var parts = Without(new() { q.ToList() }, Around(q), _strips, _stripBoxes);
            foreach (var r in roads.Where(r => r.Overlaps(Around(q))))
            {
                var next = new List<List<(double X, double Y)>>();
                foreach (var p in parts) Subtract(p, Corners(r), next);
                parts = next;
            }
            return parts;
        }
    }

    /// <summary>Whether the end of a bed lies on a railway over the land, which goes on from there.</summary>
    bool GoesOn((double X, double Y) a, (double X, double Y) b) => _region.Rails.Exists(r => r.Line.Distance((a.X + b.X) / 2, (a.Y + b.Y) / 2, 1) < .5);

    /// <summary>Two rails on wooden sleepers. Where a street runs over them they lie in panels, level with the road, and on both sides of it they come down to that.</summary>
    void Track(Strip t)
    {
        const double gauge = .62, half = .045, slope = 10;
        bool deck = t.Kind == "deck";
        double Top(double s) => Railway.Flush + (Railway.Top - Railway.Flush) * Math.Clamp(_decks[t.Line].Select(d => Math.Max(d.S0 - s, s - d.S1) / slope).DefaultIfEmpty(1).Min(), 0, 1);
        Vector3 P(double s, double off, double z) { var (x, y) = t.Line.At(s, off); return new((float)x, (float)y, (float)z); }
        void Lie(double s0, double s1, double off0, double off1, double z, string material, float lift) => Face(P(s0, off0, z), P(s1, off0, z), P(s1, off1, z), P(s0, off1, z), Vector3.UnitZ, material, lift);
        // a bar from off0 to off1, between two places along the line, up to these heights
        void Bar(double s0, double s1, double off0, double off1, double z0, double z1, string material, bool ends)
        {
            var (way, left) = (t.Line.Way(s0), new Vector3());
            left = new((float)-way.Y, (float)way.X, 0);
            Vector3 a = P(s0, off0, z0), b = P(s1, off0, z1), c = P(s1, off1, z1), d = P(s0, off1, z0), a0 = a with { Z = 0 }, b0 = b with { Z = 0 }, c0 = c with { Z = 0 }, d0 = d with { Z = 0 };
            Face(a, b, c, d, Vector3.UnitZ, material, 0);
            Face(a0, b0, b, a, -left, material, 0);
            Face(c0, d0, d, c, left, material, 0);
            if (!ends) return;
            Face(d0, a0, a, d, new(left.Y * -1, left.X, 0), material, 0);
            Face(b0, c0, c, b, new(left.Y, -left.X, 0), material, 0);
        }
        for (double s0 = t.S0; s0 < t.S1 - 1e-6;)
        {
            double s1 = Math.Min((Math.Floor(s0 / 2 + 1e-6) + 1) * 2, t.S1);
            foreach (int side in new[] { -1, 1 })
            {
                Bar(s0, s1, side * gauge - half, side * gauge + half, Top(s0), Top(s1), "chrome", false);
                if (deck) Lie(s0, s1, side * (gauge - .1) - .05, side * (gauge - .1) + .05, .016, "black", .045f);         // where the flanges of the wheels run
            }
            if (deck) Lie(s0, s1, -1.35, 1.35, .013, "concrete", .04f);
            s0 = s1;
        }
        if (deck) return;
        for (double s = Math.Ceiling(t.S0 / .7) * .7; s + .24 < t.S1; s += .7)
            if (Math.Min(Top(s) - .05, .06) is > .015 and var z) Bar(s, s + .24, -1.1, 1.1, z, z, "wood", true);
    }

    const float High = .9f;                                          // a barrier,
    const double Top = .11;                                          // and half of it up there

    void Raise(Rail t, double from, double to)
    {
        if (to <= from) return;
        double Off(double s) => t.Off0 + (t.Off1 - t.Off0) * (s - t.S0) / (t.S1 - t.S0);
        int n = Math.Max((int)Math.Ceiling((to - from) / 4), 1);
        for (int k = 0; k < n; k++)
        {
            double s0 = from + (to - from) * k / n, s1 = from + (to - from) * (k + 1) / n;
            if (t.Kind == "barrier") Beam(t, s0, s1, 0, High, Rail.Thick, Top, "concrete", false, false);
            else
            {
                Beam(t, s0, s1, Curb + .42f, Curb + .74f, .05, .05, "chrome", false, false);
                Beam(t, s0, Math.Min(s0 + .12, s1), Curb, Curb + .66f, .04, .04, "gray", true, true);
            }
        }

        if (t.Kind == "barrier" && from == t.S0) End(t, t.S0, 1);
        if (t.Kind == "barrier" && to == t.S1) End(t, t.S1, -1);

        // The end of a barrier: round, with yellow and black stripes and three orange posts on top. way: where the barrier lies from there
        void End(Rail t, double s, int way)
        {
            const int parts = 8;
            const double striped = 2.4;
            Vector3 P(double along, double off, float z) { var (x, y) = t.Line.At(s + way * along, off); return new((float)x, (float)y, z + (float)(_over?.At(s + way * Math.Max(along, 0)).Z ?? 0)); }
            void Turned(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 out_, string color, float lift)
            {
                var n = Vector3.Normalize(Vector3.Cross(c - a, d - b));
                if (Vector3.Dot(n, out_) < 0) Face(d, c, b, a, -n, color, lift); else Face(a, b, c, d, n, color, lift);
            }
            // around the end
            for (int i = 0; i < parts; i++)
            {
                double u = Math.PI * i / parts, v = Math.PI * (i + 1) / parts;
                Vector3 Q(double angle, double r, float z) => P(-Math.Sin(angle) * r, Math.Cos(angle) * r, z);
                Vector3 a = Q(u, Rail.Thick, 0), b = Q(v, Rail.Thick, 0), c = Q(v, Top, High), d = Q(u, Top, High);
                var out_ = (a + b) / 2 - P(0, 0, 0);
                Turned(a, b, c, d, out_, i % 4 < 2 ? "yellow" : "black", 0);
                Turned(d, c, P(0, 0, High), P(0, 0, High), Vector3.UnitZ, "yellow", 0);
                _e.Add(new(d, c, Vector3.UnitZ, out_, 1, 1.2f, 8, 0));
                _e.Add(new(a, b, out_, out_, 1, 1.2f, 8, 0));
            }
            // the stripes lean, and lie on the barrier
            foreach (int side in new[] { -1, 1 })
            {
                Vector3 S(double along, double up) => P(along, side * (Rail.Thick + .006 + (Top - Rail.Thick) * up), (float)up * High);
                var out_ = S(0, 0) - P(0, 0, 0);
                Turned(S(0, 0), S(striped, 0), S(striped, 1), S(0, 1), out_, "yellow", .02f);
                for (double at = .1; at + .7 < striped; at += .6) Turned(S(at, 0), S(at + .3, 0), S(at + .7, 1), S(at + .4, 1), out_, "black", .04f);
            }
            foreach (double at in new[] { 0, 1.5, 3 })
            {
                const float tall = .62f, half = .045f;
                Vector3 foot = P(at, 0, High), x = Vector3.Normalize(P(at + 1, 0, 0) - P(at, 0, 0)) * half, y = new(-x.Y, x.X, 0);
                foreach (var (z0, z1, color) in new[] { (0, .3f, "orange"), (.3f, .4f, "lamplight"), (.4f, .48f, "orange"), (.48f, .56f, "lamplight"), (.56f, tall, "orange") })
                    foreach (var (u, v) in new[] { (x, y), (y, -x), (-x, -y), (-y, x) })
                        Turned(foot + u - v + Vector3.UnitZ * z0, foot + u + v + Vector3.UnitZ * z0, foot + u + v + Vector3.UnitZ * z1, foot + u - v + Vector3.UnitZ * z1, u, color, 0);
                Turned(foot - x - y + Vector3.UnitZ * tall, foot + x - y + Vector3.UnitZ * tall, foot + x + y + Vector3.UnitZ * tall, foot - x + y + Vector3.UnitZ * tall, Vector3.UnitZ, "orange", 0);
            }
        }

        void Beam(Rail t, double s0, double s1, float z0, float z1, double low, double high, string material, bool startCap, bool endCap)
        {
            Vector3 P(double s, double side, float z, double half) { var (x, y) = t.Line.At(s, Off(s) + side * half); return new((float)x, (float)y, z + (float)(_over?.At(s).Z ?? 0)); }
            foreach (int side in new[] { 1, -1 })
            {
                Vector3 a = P(s0, side, z0, low), b = P(s1, side, z0, low), c = P(s1, side, z1, high), d = P(s0, side, z1, high);
                var normal = Vector3.Normalize(Vector3.Cross(b - a, d - a)) * -side;
                if (side < 0) Face(a, b, c, d, normal, material, 0);
                else Face(b, a, d, c, normal, material, 0);
                _e.Add(new(d, c, Vector3.UnitZ, normal, 1, 1.2f, startCap ? .2f : .5f, 0));
                _e.Add(new(a, b, normal, normal, 1, 1.2f, startCap ? .2f : .5f, 0));
            }
            Face(P(s0, -1, z1, high), P(s1, -1, z1, high), P(s1, 1, z1, high), P(s0, 1, z1, high), Vector3.UnitZ, material, 0);
            var way = t.Line.Way(s0);
            var ahead = new Vector3((float)way.X, (float)way.Y, 0);
            if (startCap) Face(P(s0, 1, z0, low), P(s0, -1, z0, low), P(s0, -1, z1, high), P(s0, 1, z1, high), -ahead, material, 0);
            if (endCap) Face(P(s1, -1, z0, low), P(s1, 1, z0, low), P(s1, 1, z1, high), P(s1, -1, z1, high), ahead, material, 0);
        }
    }

    void Curbs(Rect c, double cx, double cy)
    {
        const double t = .16;
        const float top = Curb + .02f;
        // a curb stands between this cell and a road, unless a curved road runs over the edge of the cell itself
        bool Edge(double inX, double inY, double outX, double outY) => _ground.IsRoad(outX, outY) && !_ground.IsRoad(inX, inY);
        void Side(double ax, double ay, double bx, double by, Vector3 n, Rect strip)
        {
            if (_on == null) Upright(ax, ay, bx, by, 0, 0);
            else
            {
                bool x = ay == by, ahead = x ? bx > ax : by > ay;
                foreach (var (a, b) in Between(x ? _on.CutsX : _on.CutsY, x ? Math.Min(ax, bx) : Math.Min(ay, by), x ? Math.Max(ax, bx) : Math.Max(ay, by)))
                {
                    var (u, v) = ahead ? (a, b) : (b, a);
                    if (x) Upright(u, ay, v, ay, _on.Drawn(u, ay), _on.Drawn(v, ay)); else Upright(ax, u, ax, v, _on.Drawn(ax, u), _on.Drawn(ax, v));
                }
            }
            Flat(strip, top, "curb", .02f);

            void Upright(double ax, double ay, double bx, double by, float za, float zb) =>
                Face(new((float)ax, (float)ay, za), new((float)bx, (float)by, zb), new((float)bx, (float)by, zb + top), new((float)ax, (float)ay, za + top), n, "curb", 0);
        }
        if (Edge(cx, c.Y0 + .05, cx, c.Y0 - .05)) Side(c.X0, c.Y0, c.X1, c.Y0, -Vector3.UnitY, new(c.X0, c.Y0, c.X1, c.Y0 + t));
        if (Edge(cx, c.Y1 - .05, cx, c.Y1 + .05)) Side(c.X1, c.Y1, c.X0, c.Y1, Vector3.UnitY, new(c.X0, c.Y1 - t, c.X1, c.Y1));
        if (Edge(c.X0 + .05, cy, c.X0 - .05, cy)) Side(c.X0, c.Y1, c.X0, c.Y0, -Vector3.UnitX, new(c.X0, c.Y0, c.X0 + t, c.Y1));
        if (Edge(c.X1 - .05, cy, c.X1 + .05, cy)) Side(c.X1, c.Y0, c.X1, c.Y1, Vector3.UnitX, new(c.X1 - t, c.Y0, c.X1, c.Y1));
    }

    /// <summary>The colors of a field and of the rows in it.</summary>
    static (string Ground, string Rows) Field(string kind) => kind switch { "field_rice" => ("rice", "field"), "field_green" => ("field", "rice"), "field_wheat" => ("wheat", "sand"), _ => ("soil", "roof_brown") };

    void Paint(Mark m)
    {
        if (m.Turned is { } land)
        {
            if (m.Kind.StartsWith("field_"))
            {
                var (crop, rows) = Field(m.Kind);
                Level(land.Corners, Curb, crop, .02f);
                for (double u = land.Box.X0 + 1.2; u + .5 <= land.Box.X1; u += 3) Level((land with { Box = land.Box with { X0 = u, X1 = u + .5 } }).Corners, Curb + .005f, rows, .035f);
                return;
            }
            var paving = m.Kind switch { "pave_sidewalk" => "sidewalk", "pave_concrete" => "concrete", "pave_sand" => "sand", "pave_asphalt" => "road", _ => "stone" };
            Paving((m.Kind is "pave_sidewalk" or "pave_stone" ? land.Grow(.1) : land).Corners, paving);
            return;
        }
        var a = m.Area;
        const float z = .012f, lift = .035f;
        bool wide = a.X1 - a.X0 > a.Y1 - a.Y0;
        float over = _on == null ? 0 : .025f;                      // twisted ground is drawn as other triangles than what lies on it
        IEnumerable<Rect> Pieces(bool alongX, double on, double pitch, double start)
        {
            double from = alongX ? a.X0 : a.Y0, to = alongX ? a.X1 : a.Y1;
            for (double u = from + start; u + on <= to + .001; u += pitch)
                yield return alongX ? new(u, a.Y0, u + on, a.Y1) : new(a.X0, u, a.X1, u + on);
        }
        switch (m.Kind)
        {
            case var flat when FlatOf(flat) is var (material, high): Flat(a, high, material, lift); break;
            case "line": Flat(a, z, "paint", lift); break;
            case "dash": foreach (var r in Pieces(wide, 2, 5, 1.5)) Flat(r, z, "paint", lift); break;
            case "zebra_x": foreach (var r in Pieces(true, .45, .95, .1)) Flat(r, z, "paint", lift); break;
            case "zebra_y": foreach (var r in Pieces(false, .45, .95, .1)) Flat(r, z, "paint", lift); break;
            // paving lies level with the ground around it and a little over its edges: any step or gap would show a line of grass
            case "pave_sidewalk": Paved(a.Grow(.1), Curb + over, "sidewalk"); break;
            case "pave_concrete": Paved(a, Curb + over, "concrete"); break;
            case "pave_asphalt": Paved(a, Curb + over, "road"); break;
            case "pave_sand": Paved(a, Curb, "sand"); break;
            case "wave": Flat(a, Water + .02f, "wall_blue", .035f); break;
            case "field_rice" or "field_wheat" or "field_soil" or "field_green":
                var (soil, planted) = Field(m.Kind);
                Flat(a, Curb, soil, .02f);
                foreach (var r in Pieces(true, .5, 3, 1.2)) Flat(r, Curb + .005f, planted, .035f);
                break;
            case "pave_stone":
                float ground = _ground.IsRoad((a.X0 + a.X1) / 2, (a.Y0 + a.Y1) / 2) ? 0 : Curb;
                if (ground > 0) Paved(a.Grow(.1), ground + over, "stone"); else Flat(a, ground, "stone", Over("stone"));
                if (ground == 0)
                    foreach (var r in Pieces(wide, .05, 1.02, .5)) Flat(r, .014f, "sidewalk", lift);
                break;
        }
    }

    /// <summary>What lies on the asphalt of an old street, see Flush.cs: its material and its height, or null.</summary>
    static (string Material, float Z)? FlatOf(string kind) => kind switch { "gutter_edge" => ("concrete", .012f), "gutter" => ("black", .012f), "slab" => ("stone", .035f), _ => null };

    /// <summary>Paving, without what a curved road takes of it.</summary>
    void Paving((double X, double Y)[] shape, string material)
    {
        foreach (var p in Without(new() { shape.ToList() }, Around(shape), _strips, _stripBoxes)) Level(p, Curb, material, Over(material));
    }

    /// <summary>The same for paving that isn't turned, such as a plaza: it is as high as the curb, so a curved road under it would be covered.</summary>
    void Paved(Rect r, float z, string material)
    {
        if (_on != null || !_stripBoxes.Exists(b => b.Overlaps(r))) { Flat(r, z, material, Over(material)); return; }
        foreach (var part in Split(r, 30))
            foreach (var p in Without(new() { Corners(part).ToList() }, part, _strips, _stripBoxes)) Level(p, z, material, Over(material));
    }

    /// <summary>The lift of paving. Lots lie over each other's edges and over the sidewalk in front of a bend, all at one height, so each kind has its own: the sidewalk is the lowest.</summary>
    static float Over(string paving) => paving switch { "sidewalk" => .011f, "sand" => .014f, "concrete" => .017f, "road" => .023f, _ => .02f };

    /// <summary>When a wire swings: one beside another nearly as that, and those of the next pole at another time.</summary>
    static float Own(Vector3 from) => MathF.Abs(from.X * .173f + from.Y * .119f + from.Z * .05f) % 1;

    public static CelModel Wires(ToGraphics? graphics, Layout layout)
    {
        float Foot(double x, double y) => Curb + (layout.Relief?.Drawn(x, y) ?? 0);
        var edges = new List<Edge>();
        foreach (var w in layout.Wires)
        {
            Vector3 p = new((float)w.X0, (float)w.Y0, Foot(w.X0, w.Y0)), q = new((float)w.X1, (float)w.Y1, Foot(w.X1, w.Y1));
            var along = Vector3.Normalize((q - p) with { Z = 0 });
            var across = new Vector3(-along.Y, along.X, 0);
            // the crossarm ends of japan.pole: two arms of four wires, and two phone lines below
            foreach (var (reach, height) in new[] { (1.0f, 9.32f), (.85f, 8.42f) })
                foreach (float t in new[] { -1, -.45f, .45f, 1 }) Span(across * t * reach * .94f + Vector3.UnitZ * height);
            Span(Vector3.UnitZ * 5.9f);
            Span(Vector3.UnitZ * 5.6f);

            void Span(Vector3 at) => Edge.Hang(edges, p + at, q + at, .45f, CityMesh.Own(p + at));
        }
        return new CelModel(graphics, Array.Empty<SolidVertex>(), Array.Empty<int>(), edges.ToArray());
    }
}
