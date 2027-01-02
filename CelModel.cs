using System.Runtime.InteropServices;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Graphics.PackedVector;

namespace CityCelTest;

[StructLayout(LayoutKind.Sequential, Pack = 4)]           // the packed normals would otherwise align to 8 bytes
public struct SolidVertex
{
    public Vector3 Position;
    public NormalizedShort4 Normal;
    public Color Light, Mid, Shade;

    public static readonly VertexDeclaration Declaration = new(
        new VertexElement(0, VertexElementFormat.Vector3, VertexElementUsage.Position, 0),
        new VertexElement(12, VertexElementFormat.NormalizedShort4, VertexElementUsage.Normal, 0),
        new VertexElement(20, VertexElementFormat.Color, VertexElementUsage.Color, 0),
        new VertexElement(24, VertexElementFormat.Color, VertexElementUsage.Color, 1),
        new VertexElement(28, VertexElementFormat.Color, VertexElementUsage.Color, 2));
}

[StructLayout(LayoutKind.Sequential, Pack = 4)]           // the packed normals would otherwise align to 8 bytes
public struct LineVertex
{
    public Vector3 A, B;
    public NormalizedShort4 N0, N1;
    public Vector4 Info;

    public static readonly VertexDeclaration Declaration = new(
        new VertexElement(0, VertexElementFormat.Vector3, VertexElementUsage.Position, 0),
        new VertexElement(12, VertexElementFormat.Vector3, VertexElementUsage.Position, 1),
        new VertexElement(24, VertexElementFormat.NormalizedShort4, VertexElementUsage.Normal, 0),
        new VertexElement(32, VertexElementFormat.NormalizedShort4, VertexElementUsage.Normal, 1),
        new VertexElement(40, VertexElementFormat.Vector4, VertexElementUsage.TextureCoordinate, 0));
}

/// <summary>An edge that may be drawn as an outline.</summary>
public readonly record struct Edge(Vector3 A, Vector3 B, Vector3 N0, Vector3 N1, float Always, float Width, float Size, float Lift)
{
    /// <summary>
    /// A wire between two poles: an edge without a surface, always drawn, never thicker than ink, and the wind can swing it. sag: in the middle, in meters. own: when it swings, 0 to 1.
    /// It has no normals, so Swung in Cel.fx finds there what it needs. Always .75 tells that.
    /// </summary>
    public static void Hang(List<Edge> edges, Vector3 from, Vector3 to, float sag, float own)
    {
        const int parts = 8;
        var along = Vector3.Normalize((to - from) with { Z = 0 });
        float Hangs(int i) => 4 * (i / (float)parts) * (1 - i / (float)parts);
        Vector3 At(int i) => Vector3.Lerp(from, to, i / (float)parts) - Vector3.UnitZ * sag * Hangs(i);
        for (int i = 0; i < parts; i++) edges.Add(new(At(i), At(i + 1), new(-along.Y, along.X, Hangs(i)), new(Hangs(i + 1), own, sag), .75f, .9f, 10, 0));
    }
}

/// <summary>Hands work to the graphics card: at once, or later and in small portions, on the thread that draws.</summary>
public delegate void ToGraphics(Action<GraphicsDevice> work);

/// <summary>Static triangles and outline edges: written by art/realtime.py, or made by CityMesh.</summary>
public sealed class CelModel : IDisposable
{
    public VertexBuffer Solid { get; private set; } = null!;
    public IndexBuffer SolidIndex { get; private set; } = null!;
    /// <summary>The same triangles for the shadow maps, see ByPlace.</summary>
    public IndexBuffer CasterIndex => _casterIndex ?? SolidIndex;
    IndexBuffer? _casterIndex;
    int[]? _casters;                                       // what throws the shadows, if that isn't all of it, and the sizes of that
    float[]? _casterSizes;
    bool _shared;                                          // from a file, with many copies
    public VertexBuffer? Lines { get; private set; }
    public IndexBuffer? LineIndex { get; private set; }
    public string Name { get; init; } = "";
    public BoundingBox Box { get; private set; }
    public int Triangles { get; private set; }
    /// <summary>A piece of a large model that can be left out of a draw on its own: its triangles, which lie one after the other, and its bounding sphere.</summary>
    internal readonly record struct Section(int First, int Count, Vector3 Center, float Radius);
    internal Section[] Sections { get; private set; } = Array.Empty<Section>();
    public int Outlines => _sizes.Length;
    /// <summary>The same number for models with the same outlines, edge by edge in the same order, see LineKin. 1: it has none. 0: too many to compare, so it is like no other.</summary>
    internal ulong LineShape { get; private set; }
    const int MostKinEdges = 4096;
    static ulong Shape(Edge[] edges)
    {
        var bytes = System.Runtime.InteropServices.MemoryMarshal.AsBytes(edges.AsSpan());
        HashCode low = new(), high = new();
        low.AddBytes(bytes);
        high.Add(edges.Length);
        high.AddBytes(bytes);
        return (ulong)(uint)low.ToHashCode() | (ulong)(uint)high.ToHashCode() << 32 | 2;
    }
    /// <summary>A car, a wheel or a part of one: its lines have no width in the model, see CarInside in Cel.fx.</summary>
    public bool Car { get; private set; }
    Vector3[] _corners = Array.Empty<Vector3>();
    int[] _index = Array.Empty<int>();
    /// <summary>With their colors, of a model that is only for its shape. Of one that is drawn, the graphics card has them, and only the places are kept.</summary>
    public SolidVertex[] Corners { get; private set; } = Array.Empty<SolidVertex>();
    /// <summary>Its outlines, kept as the corners are.</summary>
    public Edge[] Ink { get; private set; } = Array.Empty<Edge>();
    /// <summary>A corner of a triangle.</summary>
    internal int Corner(int triangle, int corner = 0) => _index[triangle * 3 + corner];
    float[] _sizes = Array.Empty<float>();                 // feature size of each edge, largest first
    /// <summary>Some of it is ground that GroundPaint paints.</summary>
    public bool Ground { get; private set; }
    /// <summary>It is ground, a road or what is painted on one, where hail stays.</summary>
    public bool Land { get; private set; }
    float[] _solidSizes = Array.Empty<float>();            // the same for each triangle; empty: all are large
    float[] _glassSizes = Array.Empty<float>();            // and for those of the reflections, which come after all others
    /// <summary>Where the triangles of the reflections begin.</summary>
    public int Reflections => Triangles - _glassSizes.Length;

    /// <summary>scale: for a backdrop that stands so many times farther away than it was made for. graphics null: only for its shape.</summary>
    public CelModel(ToGraphics? graphics, string path, Palette palette, float scale = 1) : this(Path.GetFileNameWithoutExtension(path)) { foreach (var _ in Read(graphics, path, palette, scale)) { } }
    CelModel(string name) => Name = name;

    /// <summary>With the models of what is on it.</summary>
    public CelModel(ToGraphics? graphics, string path, Palette palette, string[] extras) : this(Path.GetFileNameWithoutExtension(path)) { foreach (var _ in Read(graphics, path, palette, 1, extras)) { } }

    /// <summary>The same in short steps, see Beside. extras: the models of what is on it.</summary>
    public static IEnumerable<CelModel?> Steps(ToGraphics? graphics, string path, Palette palette, params string[] extras)
    {
        var made = new CelModel(Path.GetFileNameWithoutExtension(path));
        foreach (var _ in made.Read(graphics, path, palette, 1, extras)) yield return null;
        yield return made;
    }

    const int Some = 1 << 14;                              // corners or triangles in one step

    IEnumerable<object?> Read(ToGraphics? graphics, string path, Palette palette, float scale, params string[] extras)
    {
        var file = new MeshFile(path, palette, extras);
        if (scale == 1 && extras.Length == 0 && !CityGen.Catalog.InCode(Path.GetFileNameWithoutExtension(path))) _file = path;
        var (v, ix, e) = (file.Corners, file.Index, file.Edges);
        Box = new BoundingBox(file.Box.Min * scale, file.Box.Max * scale);
        Triangles = ix.Length / 3;
        if (scale != 1)
        {
            for (int i = 0; i < v.Length; i++) v[i].Position *= scale;
            for (int i = 0; i < e.Length; i++) e[i] = e[i] with { A = e[i].A * scale, B = e[i].B * scale, Size = e[i].Size * scale };
        }
        yield return null;
        NightPaint.Tag(Name, file);
        // reflections have no outline, on any glass
        var corners = v.Where(c => Palette.IsReflection(c)).Select(c => c.Position).ToHashSet();
        e = Array.FindAll(e, edge => !(corners.Contains(edge.A) && corners.Contains(edge.B)));
        yield return null;
        foreach (var _ in SortBySize(v, ix)) yield return null;
        _shared = true;
        if (Fronts.Is(Fronts.Near(Name))) Source = new(v, ix, e, _solidSizes, _glassSizes);
        if (Tall.Lowers(Name) is var (tall, names))
        {
            (_tall, Lower) = (tall, new CelModel[names.Length]);
            for (int less = 1; less <= names.Length; less++)
            {
                Lower[less - 1] = Lowered(names[less - 1], v, ix, less);
                yield return null;
            }
        }
        foreach (var _ in Upload(graphics, v, ix, e)) yield return null;
    }

    Tall? _tall;
    /// <summary>Of a model that stands for lower buildings too: their shapes, those with one floor less first, see Tall.</summary>
    internal CelModel[] Lower { get; private set; } = [];
    /// <summary>The shape of a copy.</summary>
    internal CelModel Of(in Copy copy) => Lower.Length > 0 && copy.Paint.Z < -.5f ? Lower[_tall!.Less(copy.Paint.Z) - 1] : this;

    CelModel Lowered(string name, SolidVertex[] v, int[] ix, int less)
    {
        var corners = new List<SolidVertex>(v.Length);
        var to = new int[v.Length];
        for (int i = 0; i < v.Length; i++)
        {
            to[i] = _tall!.At(v[i].Position.Z, less) is null ? -1 : corners.Count;
            if (to[i] >= 0) corners.Add(v[i] with { Position = v[i].Position with { Z = _tall.At(v[i].Position.Z, less)!.Value } });
        }
        var index = new List<int>(ix.Length);
        int reflections = 0;
        for (int i = 0; i < ix.Length; i += 3)
        {
            if (to[ix[i]] < 0) continue;
            for (int k = 0; k < 3; k++) index.Add(to[ix[i + k]]);
            if (Palette.IsReflection(v[ix[i]])) reflections++;
        }
        var made = new CelModel(name) { Triangles = index.Count / 3, Box = BoundingBox.CreateFromPoints(corners.Select(c => c.Position)), _glassSizes = new float[reflections] };
        foreach (var _ in made.Upload(null, corners.ToArray(), index.ToArray(), [])) { }
        if (NightPaint.Rooms.TryGetValue(Name, out var rooms)) NightPaint.Rooms[name] = Array.FindAll(rooms, r => _tall!.At(r.Z, less) != null);
        return made;
    }

    /// <summary>Of a shop front, for the model that all of them share.</summary>
    internal Fronts.Source? Source { get; private set; }

    /// <summary>A model made of others, whose triangles are in order already.</summary>
    internal static IEnumerable<CelModel?> Joined(ToGraphics? graphics, string name, Fronts.Source of)
    {
        var made = new CelModel(name) { Triangles = of.Index.Length / 3, _solidSizes = of.Sizes, _glassSizes = of.Glass, _shared = true, _casters = of.Casters, _casterSizes = of.CasterSizes, Box = BoundingBox.CreateFromPoints(of.Corners.Select(c => c.Position)) };
        foreach (var _ in made.Upload(graphics, of.Corners, of.Index, of.Edges)) yield return null;
        yield return made;
    }

    /// <summary>Puts the triangles of large features first, so that far copies can leave out what is smaller than a pixel. A feature is
    /// everything that hangs together.</summary>
    IEnumerable<object?> SortBySize(SolidVertex[] v, int[] ix)
    {
        var parent = new int[v.Length];
        var spots = new Dictionary<Vector3, int>(v.Length);
        for (int i = 0; i < v.Length; i++) parent[i] = spots.TryAdd(v[i].Position, i) ? i : spots[v[i].Position];
        yield return null;
        int Find(int a) { while (parent[a] != a) a = parent[a] = parent[parent[a]]; return a; }
        for (int i = 0; i < ix.Length; i += 3)
        {
            parent[Find(ix[i])] = Find(ix[i + 1]);
            parent[Find(ix[i + 1])] = Find(ix[i + 2]);
        }
        yield return null;
        var boxes = new Dictionary<int, (Vector3 Min, Vector3 Max)>();
        for (int i = 0; i < v.Length; i++)
        {
            int root = Find(i);
            var p = v[i].Position;
            boxes[root] = boxes.TryGetValue(root, out var b) ? (Vector3.Min(b.Min, p), Vector3.Max(b.Max, p)) : (p, p);
        }
        yield return null;
        var sizes = boxes.ToDictionary(b => b.Key, b =>
        {
            var d = b.Value.Max - b.Value.Min;
            float large = Math.Max(d.X, Math.Max(d.Y, d.Z)), small = Math.Min(d.X, Math.Min(d.Y, d.Z));
            return MathF.Sqrt(large * Math.Max(d.X + d.Y + d.Z - large - small, .02f));          // so a long thin strip counts as small
        });
        if (CityFiles.HasFarthest(Name.Replace("far_", "")))
        {
            Middles = new Vector3[v.Length];
            // Blender makes one tree after the other, each from its trunk on, which alone goes into the ground
            Vector2 at = default;
            for (int i = 0, tree = -1, last = -1; i < v.Length; i++)
            {
                int root = Find(i);
                var (min, max) = boxes[root];
                if (root != last && min.Z < 0) (at, tree) = (new(MathF.Round(min.X + max.X) / 2, MathF.Round(min.Y + max.Y) / 2), tree + 1);
                (Middles[i], last) = (new(at.X, at.Y, tree), root);
            }
            Wide = Enumerable.Range(0, v.Length).Max(i => new Vector2(Middles[i].X, Middles[i].Y) is var trunk ? trunk.Length() + LandTrees.Widest * Vector2.Distance(trunk, new(v[i].Position.X, v[i].Position.Y)) : 0);
        }
        for (int i = 0; i < v.Length; i++)
            if (Palette.IsReflection(v[i])) sizes[Find(i)] = Math.Min(sizes[Find(i)], .2f);
        var order = Enumerable.Range(0, ix.Length / 3).OrderBy(t => Palette.IsReflection(v[ix[t * 3]])).ThenByDescending(t => sizes[Find(ix[t * 3])]).ToArray();
        yield return null;
        var all = Array.ConvertAll(order, t => sizes[Find(ix[t * 3])]);
        int solids = order.Count(t => !Palette.IsReflection(v[ix[t * 3]]));
        (_solidSizes, _glassSizes) = (all[..solids], all[solids..]);
        var sorted = order.SelectMany(t => new[] { ix[t * 3], ix[t * 3 + 1], ix[t * 3 + 2] }).ToArray();
        sorted.CopyTo(ix, 0);
    }

    /// <summary>For each corner of a piece of several trees the middle of its trunk, in half meters, and the number of the tree. On a slope each tree moves up or down as a whole and keeps its shape.</summary>
    /// <summary>How far its trees reach from the middle of the piece at the most, whatever size the game gives them. 0: they have no sizes.</summary>
    internal float Wide { get; private set; }
    internal Vector3[] Middles { get; private set; } = [];

    /// <summary>The graphics card gets the middles within the height, see Stand in Cel.fx.</summary>
    void HandOver(SolidVertex[] v, Edge[] edges)
    {
        if (Middles.Length == 0) return;
        var up = new Dictionary<Vector3, Vector3>(v.Length);
        for (int i = 0; i < v.Length; i++)
        {
            var at = v[i].Position;
            v[i].Position.Z += 32 * (1 + MathF.Round(Middles[i].X * 2) + 7 + 15 * (MathF.Round(Middles[i].Y * 2) + 7) + 225 * Middles[i].Z);
            up[at] = v[i].Position;
        }
        for (int i = 0; i < edges.Length; i++) edges[i] = edges[i] with { A = up[edges[i].A], B = up[edges[i].B] };
    }

    /// <summary>The point of the world that this model counts from, close to it. (0,0) for the models of pieces, which stand where their copies do.</summary>
    public System.Numerics.Vector2 From { get; private set; }

    /// <summary>Takes places in the world. sections: how many triangles each piece has that is culled on its own.</summary>
    public CelModel(ToGraphics? graphics, SolidVertex[] vertices, int[] indices, Edge[] edges, int[]? sections = null) : this("ground or rail") { foreach (var _ in Take(graphics, vertices, indices, edges, sections)) { } }

    /// <summary>The same in short steps, see Beside.</summary>
    public static IEnumerable<CelModel?> Steps(ToGraphics? graphics, SolidVertex[] vertices, int[] indices, Edge[] edges, int[]? sections = null)
    {
        var made = new CelModel("ground or rail") { Land = true };
        foreach (var _ in made.Take(graphics, vertices, indices, edges, sections)) yield return null;
        yield return made;
    }

    /// <summary>A piece of several trees, made here. middles: of each corner, the middle of its tree and the number of that.</summary>
    internal static IEnumerable<CelModel?> Trees(ToGraphics? graphics, string name, SolidVertex[] vertices, int[] indices, Vector3[] middles)
    {
        var made = new CelModel(name) { Middles = middles, Wide = LandTrees.Widest * 3 + 4 };
        foreach (var _ in made.Take(graphics, vertices, indices, [], null)) yield return null;
        yield return made;
    }

    /// <summary>A car with damage: three corners for each triangle, the reflections last. It is always drawn as a whole.</summary>
    internal static CelModel Bent(ToGraphics? graphics, SolidVertex[] corners, int reflections, Edge[] edges)
    {
        var made = new CelModel("damaged car") { Triangles = corners.Length / 3, Box = BoundingBox.CreateFromPoints(corners.Select(c => c.Position)) };
        (made._solidSizes, made._glassSizes) = (new float[made.Triangles - reflections], new float[reflections]);
        Array.Fill(made._solidSizes, 1);
        Array.Fill(made._glassSizes, .2f);
        // most corners are the same for all triangles around them
        var spots = new Dictionary<(Vector3, ulong, uint, uint, uint), int>(corners.Length / 2);
        var index = new int[corners.Length];
        int count = 0;
        for (int i = 0; i < corners.Length; i++)
        {
            var c = corners[i];
            if (!spots.TryGetValue((c.Position, c.Normal.PackedValue, c.Light.PackedValue, c.Mid.PackedValue, c.Shade.PackedValue), out int at))
            {
                spots[(c.Position, c.Normal.PackedValue, c.Light.PackedValue, c.Mid.PackedValue, c.Shade.PackedValue)] = at = count;
                corners[count++] = c;
            }
            index[i] = at;
        }
        foreach (var _ in made.Upload(graphics, corners[..count], index, edges)) { }
        return made;
    }

    IEnumerable<object?> Take(ToGraphics? graphics, SolidVertex[] vertices, int[] indices, Edge[] edges, int[]? sections)
    {
        BoundingBox Around()
        {
            Vector3 min = new(float.MaxValue), max = new(float.MinValue);
            foreach (ref readonly var v in vertices.AsSpan()) (min, max) = (Vector3.Min(min, v.Position), Vector3.Max(max, v.Position));
            foreach (ref readonly var e in edges.AsSpan()) (min, max) = (Vector3.Min(min, Vector3.Min(e.A, e.B)), Vector3.Max(max, Vector3.Max(e.A, e.B)));
            return new(min, max);
        }
        Box = Around();
        yield return null;
        var middle = (Box.Min + Box.Max) / 2;
        From = CarPhysics.Car.Near(new(middle.X, middle.Y));
        if (From != default)
        {
            var from = new Vector3(From.X, From.Y, 0);
            for (int i = 0; i < vertices.Length; i++) vertices[i].Position -= from;
            for (int i = 0; i < edges.Length; i++) edges[i] = edges[i] with { A = edges[i].A - from, B = edges[i].B - from };
            yield return null;
            Box = Around();
        }
        yield return null;
        Ground = Array.Exists(vertices, v => GroundPaint.Is(v.Mid));
        Triangles = indices.Length / 3;
        int first = 0;
        if (sections != null)
        {
            Sections = new Section[sections.Length];
            for (int s = 0; s < sections.Length; s++)
            {
                if (s % 16 == 15) yield return null;
                int count = sections[s];
                var box = BoxOf(vertices, indices.AsSpan(first * 3, count * 3));
                Sections[s] = new Section(first, count, (box.Min + box.Max) / 2, Vector3.Distance(box.Min, box.Max) / 2);
                first += count;
            }
        }
        foreach (var _ in Upload(graphics, vertices, indices, edges)) yield return null;
    }

    static BoundingBox BoxOf(SolidVertex[] vertices, ReadOnlySpan<int> indices)
    {
        var (min, max) = (new Vector3(float.MaxValue), new Vector3(float.MinValue));
        foreach (int i in indices) (min, max) = (Vector3.Min(min, vertices[i].Position), Vector3.Max(max, vertices[i].Position));
        return new(min, max);
    }

    public void Dispose()
    {
        foreach (var r in new GraphicsResource?[] { Solid, SolidIndex, _casterIndex, Lines, LineIndex }) r?.Dispose();
    }

    /// <summary>How far ahead a ray hits this copy, or infinity.</summary>
    internal float Hit(in Copy copy, Vector3 eye, Vector3 way)
    {
        if (Of(copy) is var lower && lower != this) return lower.Hit(copy, eye, way);
        var back = copy.Back;
        eye = Vector3.TransformNormal(eye - new Vector3(copy.Place.X, copy.Place.Y, copy.Place.Z), back);
        way = Vector3.TransformNormal(way, back);
        return Hit(eye, way, 0, _index.Length);
    }

    /// <summary>The height of this copy at a place, or the lowest number where it isn't.</summary>
    internal float Top(in Copy copy, float x, float y)
    {
        if (Of(copy) is var lower && lower != this) return lower.Top(copy, x, y);
        const float over = 10;
        var back = copy.Back;
        var way = Vector3.TransformNormal(-Vector3.UnitZ, back);
        var from = Vector3.TransformNormal(new(x - copy.Place.X, y - copy.Place.Y, Box.Max.Z + over), back);
        var ray = new Ray(from, way);
        if (ray.Intersects(Box) == null) return float.MinValue;
        float near = float.PositiveInfinity;
        for (int i = 0; i < _parts.Length; i++)
            if (i % Many == 0 && ray.Intersects(_wholes[i / Many]) == null) i += Many - 1;
            else if (ray.Intersects(_parts[i]) is { } far && far < near) near = Math.Min(near, Hit(from, way, i * Part, Math.Min((i + 1) * Part, _index.Length)));
        return near == float.PositiveInfinity ? float.MinValue : copy.Place.Z + Box.Max.Z + over - near;
    }

    /// <summary>The corners of a triangle, counterclockwise from the side it is drawn on.</summary>
    internal (Vector3 A, Vector3 B, Vector3 C) Triangle(int i) => (_corners[_index[i * 3]], _corners[_index[i * 3 + 1]], _corners[_index[i * 3 + 2]]);

    internal float Hit(Vector3 eye, Vector3 way, int from, int to)
    {
        float near = float.PositiveInfinity;
        for (int i = from; i < to; i += 3)
        {
            Vector3 a = _corners[_index[i]], ab = _corners[_index[i + 1]] - a, ac = _corners[_index[i + 2]] - a;
            var p = Vector3.Cross(way, ac);
            float d = Vector3.Dot(ab, p);
            if (MathF.Abs(d) < 1e-9f) continue;
            var t = eye - a;
            var q = Vector3.Cross(t, ab);
            float u = Vector3.Dot(t, p) / d, v = Vector3.Dot(way, q) / d, s = Vector3.Dot(ac, q) / d;
            if (u >= 0 && v >= 0 && u + v <= 1 && s > CelRenderer.Near && s < near) near = s;
        }
        return near;
    }

    /// <summary>
    /// One corner of each triangle that a ray goes into from the side it is drawn on, from so many meters ahead to so many, how far that is, and the way the triangle lies, as the copy counts.
    /// backs: those that it goes into from the other side, which nobody sees.
    /// </summary>
    internal IEnumerable<(SolidVertex Corner, float Far, Vector3 Lies)> Faces(Copy copy, Vector3 eye, Vector3 way, float from, float to, bool backs = false)
    {
        var back = copy.Back;
        eye = Vector3.TransformNormal(eye - new Vector3(copy.Place.X, copy.Place.Y, copy.Place.Z), back);
        way = Vector3.TransformNormal(way, back);
        for (int i = 0; i < _index.Length; i += 3)
        {
            if (Hit(eye, way, i, i + 3) is var far && (far < from || far > to)) continue;
            var (a, b, c) = Triangle(i / 3);
            if (Vector3.Cross(b - a, c - a) is var lies && Vector3.Dot(lies, way) < 0 != backs) yield return (Whole(_index[i]), far, Vector3.Normalize(lies));
        }

        SolidVertex Whole(int corner)
        {
            if (Corners.Length > 0) return Corners[corner];
            var one = new SolidVertex[1];
            Solid.GetData(corner * 32, one, 0, 1, 32);
            return one[0];
        }
    }

    const int Part = 3 * 24;                 // indices
    BoundingBox[] _parts = Array.Empty<BoundingBox>();      // around each so many triangles, because the crown of a tree has thousands
    const int Many = 64;
    BoundingBox[] _wholes = Array.Empty<BoundingBox>();     // around each so many parts, because the ground of a town has ten thousand

    /// <summary>Does this copy stand anywhere on the way to the sun?</summary>
    internal bool Blocks(in Copy copy, Vector3 from, Vector3 way)
    {
        if (Of(copy) is var lower && lower != this) return lower.Blocks(copy, from, way);
        var back = copy.Back;
        from = Vector3.TransformNormal(from - new Vector3(copy.Place.X, copy.Place.Y, copy.Place.Z), back);
        way = Vector3.TransformNormal(way, back);
        var ray = new Ray(from, way);
        if (ray.Intersects(Box) == null) return false;
        for (int i = 0; i < _parts.Length; i++)
            if (i % Many == 0 && ray.Intersects(_wholes[i / Many]) == null) i += Many - 1;
            else if (ray.Intersects(_parts[i]) != null && Hit(from, way, i * Part, Math.Min((i + 1) * Part, _index.Length)) < float.PositiveInfinity) return true;
        return false;
    }

    /// <summary>Meters ahead of the camera to the closest surface of this copy in the picture, or most.</summary>
    internal float Closest(in Copy copy, Vector3 eye, in Matrix viewProjection, float most)
    {
        if (Of(copy) is var lower && lower != this) return lower.Closest(copy, eye, viewProjection, most);
        eye = Vector3.TransformNormal(eye - new Vector3(copy.Place.X, copy.Place.Y, copy.Place.Z), copy.Back);
        float wide = CelRenderer.Corner(viewProjection);
        if (Away(Box) >= most * wide) return most;
        var m = copy.Turn * viewProjection;
        Span<Vector3> face = stackalloc Vector3[8], cut = stackalloc Vector3[8];
        for (int n = 0; n < _parts.Length; n++)
        {
            if (n % Many == 0 && Away(_wholes[n / Many]) >= most * wide) { n += Many - 1; continue; }
            if (Away(_parts[n]) >= most * wide) continue;
            for (int i = n * Part; i < Math.Min((n + 1) * Part, _index.Length); i += 3)
            {
                for (int k = 0; k < 3; k++) face[k] = Clip(_corners[_index[i + k]] - eye);
                if (Math.Min(face[0].Z, Math.Min(face[1].Z, face[2].Z)) >= most) continue;
                // cut off what is outside of the picture, side by side
                int count = 3;
                for (int side = 0; side < 4 && count > 0; side++)
                {
                    float Inside(Vector3 p) => p.Z + (side < 2 ? p.X : p.Y) * (side % 2 * 2 - 1);
                    int left = 0;
                    for (int k = 0; k < count; k++)
                    {
                        Vector3 p = face[k], q = face[(k + 1) % count];
                        float a = Inside(p), b = Inside(q);
                        if (a >= 0) cut[left++] = p;
                        if (a >= 0 != b >= 0) cut[left++] = p + (q - p) * (a / (a - b));
                    }
                    cut[..left].CopyTo(face);
                    count = left;
                }
                for (int k = 0; k < count; k++) most = Math.Min(most, face[k].Z);
            }
        }
        return most;

        float Away(in BoundingBox box) => Vector3.Distance(eye, Vector3.Clamp(eye, box.Min, box.Max));
        // on the screen, and z: meters ahead
        Vector3 Clip(Vector3 p) => new(p.X * m.M11 + p.Y * m.M21 + p.Z * m.M31, p.X * m.M12 + p.Y * m.M22 + p.Z * m.M32, p.X * m.M14 + p.Y * m.M24 + p.Z * m.M34);
    }

    /// <summary>A large flat face that hides what is behind it: its corners, counterclockwise from outside, and for the edge that begins at each the wall that goes on there, or -1.</summary>
    internal readonly record struct Wall(Vector3[] Corners, Vector3 Normal, float Area, int[] Beside);
    /// <summary>The largest walls, for Occlusion.</summary>
    internal Wall[] Walls { get; private set; } = Array.Empty<Wall>();

    IEnumerable<object?> FindWalls()
    {
        const float close = .001f, least = 6;                    // meters, and square meters
        static float Area(List<Vector3> p) { var sum = Vector3.Zero; for (int i = 1; i + 1 < p.Count; i++) sum += Vector3.Cross(p[i] - p[0], p[i + 1] - p[0]); return sum.Length() / 2; }
        static bool Same(Vector3 a, Vector3 b) => Vector3.DistanceSquared(a, b) < close * close;
        // most triangles are small, so they are passed over before anything is made of them
        var large = new List<(int Triangle, float Area)>();
        for (int t = 0; t < Reflections; t++)
        {
            if (t % Some == Some - 1) yield return null;
            Vector3 a = _corners[_index[t * 3]], across = Vector3.Cross(_corners[_index[t * 3 + 1]] - a, _corners[_index[t * 3 + 2]] - a);
            if (across.Length() / 2 is > least / 4 and var area) large.Add((t, area));
        }
        yield return null;
        var walls = large.OrderByDescending(p => p.Area).Take(64)
            .Select(p => (Corners: Enumerable.Range(0, 3).Select(k => _corners[_index[p.Triangle * 3 + k]]).ToList(), p.Area))
            .Select(p => (p.Corners, Normal: Vector3.Normalize(Vector3.Cross(p.Corners[1] - p.Corners[0], p.Corners[2] - p.Corners[0])))).ToList();
        for (int i = 0; i < walls.Count; i++)
            for (int k = i + 1; k < walls.Count; k++)
                if (Joined(walls[i], walls[k]) is { } both)
                {
                    walls[i] = (both, walls[i].Normal);
                    walls.RemoveAt(k);
                    k = i;
                }
        walls.RemoveAll(w => Area(w.Corners) < least || w.Corners.Count > 8);
        Walls = walls.Select(w => new Wall(w.Corners.ToArray(), w.Normal, Area(w.Corners), w.Corners.Select((a, i) =>
            walls.FindIndex(o => o.Corners != w.Corners && EdgeOf(o.Corners, w.Corners[(i + 1) % w.Corners.Count], a) >= 0)).ToArray())).ToArray();

        // where the edge from a to b begins
        static int EdgeOf(List<Vector3> p, Vector3 a, Vector3 b) { for (int i = 0; i < p.Count; i++) if (Same(p[i], a) && Same(p[(i + 1) % p.Count], b)) return i; return -1; }

        // two in one plane with a common edge, when together they have no dent
        static List<Vector3>? Joined((List<Vector3> Corners, Vector3 Normal) a, (List<Vector3> Corners, Vector3 Normal) b)
        {
            if (Vector3.Dot(a.Normal, b.Normal) < .99999f || MathF.Abs(Vector3.Dot(a.Normal, a.Corners[0] - b.Corners[0])) > close) return null;
            for (int i = 0; i < a.Corners.Count; i++)
            {
                int k = EdgeOf(b.Corners, a.Corners[(i + 1) % a.Corners.Count], a.Corners[i]);
                if (k < 0) continue;
                var all = a.Corners[..(i + 1)];
                for (int m = 2; m < b.Corners.Count; m++) all.Add(b.Corners[(k + m) % b.Corners.Count]);
                all.AddRange(a.Corners[(i + 1)..]);
                for (int m = 0; m < all.Count; m++)
                    if (Vector3.Dot(Vector3.Cross(all[(m + 1) % all.Count] - all[m], all[(m + 2) % all.Count] - all[(m + 1) % all.Count]), a.Normal) < -1e-4f) return null;
                return all;
            }
            return null;
        }
    }

    /// <summary>Are there two faces of different colors closer than this in one plane, with nothing that puts one of them in front?</summary>
    public bool Overlaps(float close)
    {
        var planes = new Dictionary<(int, int, int), List<(float D, Vector3 N, int At)>>();
        for (int i = 0; i < _index.Length; i += 3)
        {
            var a = _corners[_index[i]];
            var n = Vector3.Cross(_corners[_index[i + 1]] - a, _corners[_index[i + 2]] - a);
            if (n.Length() < 1e-6f) continue;
            n.Normalize();
            var key = ((int)MathF.Round(n.X * 200), (int)MathF.Round(n.Y * 200), (int)MathF.Round(n.Z * 200));
            (planes.TryGetValue(key, out var list) ? list : planes[key] = new()).Add((Vector3.Dot(n, a), n, i));
        }
        foreach (var faces in planes.Values)
        {
            faces.Sort((a, b) => a.D.CompareTo(b.D));
            var n = faces[0].N;
            var side = Vector3.Normalize(Vector3.Cross(n, MathF.Abs(n.Z) < .9f ? Vector3.UnitZ : Vector3.UnitX));
            var up = Vector3.Cross(n, side);
            Vector2[] Flat(int at) => Enumerable.Range(at, 3).Select(k => _corners[_index[k]]).Select(p => new Vector2(Vector3.Dot(p, side), Vector3.Dot(p, up))).ToArray();
            for (int i = 0; i < faces.Count; i++)
                for (int k = i + 1; k < faces.Count && faces[k].D - faces[i].D < close; k++)
                {
                    SolidVertex a = Corners[_index[faces[i].At]], b = Corners[_index[faces[k].At]];
                    if (a.Mid != b.Mid && MathF.Abs(a.Normal.ToVector4().W - b.Normal.ToVector4().W) < .001f / .05f && Common(Flat(faces[i].At), Flat(faces[k].At)) > .001f) return true;
                }
        }
        return false;
    }

    /// <summary>Area that two triangles share.</summary>
    static float Common(Vector2[] a, Vector2[] b)
    {
        static float Side(Vector2 p, Vector2 q, Vector2 r) => (q.X - p.X) * (r.Y - p.Y) - (q.Y - p.Y) * (r.X - p.X);
        var left = a.ToList();
        for (int k = 0; k < 3 && left.Count > 2; k++)
        {
            var cut = new List<Vector2>();
            for (int i = 0; i < left.Count; i++)
            {
                Vector2 r = left[i], t = left[(i + 1) % left.Count];
                float x = Side(b[k], b[(k + 1) % 3], r), y = Side(b[k], b[(k + 1) % 3], t);
                if (x >= 0) cut.Add(r);
                if (x >= 0 != y >= 0) cut.Add(r + (t - r) * (x / (x - y)));
            }
            left = cut;
        }
        return left.Count < 3 ? 0 : left.Select((p, i) => Side(Vector2.Zero, p, left[(i + 1) % left.Count])).Sum() / 2;
    }

    /// <summary>Finds corners that are the same in everything. The ground of a town came with three for each triangle, twice as many as it has, and the card works out each of them.</summary>
    internal sealed class Merging(int most)
    {
        readonly int[] _slots = new int[(int)System.Numerics.BitOperations.RoundUpToPowerOf2((uint)most * 2 + 2)];       // 1 + a corner that is kept. 0: free
        readonly int[] _kept = new int[most];
        int _count;
        /// <summary>Which of the kept ones each corner is now.</summary>
        public int[] Of { get; } = new int[most];

        public void Add(SolidVertex[] v, int i)
        {
            var own = MemoryMarshal.Cast<SolidVertex, ulong>(v.AsSpan(i, 1));
            for (int at = HashCode.Combine(own[0], own[1], own[2], own[3]); ; at++)
            {
                ref int slot = ref _slots[at & _slots.Length - 1];
                if (slot == 0) (_kept[_count], slot) = (i, ++_count);
                else if (!MemoryMarshal.Cast<SolidVertex, ulong>(v.AsSpan(_kept[slot - 1], 1)).SequenceEqual(own)) continue;
                Of[i] = slot - 1;
                return;
            }
        }

        public SolidVertex[] Kept(SolidVertex[] v) => Array.ConvertAll(_kept[.._count], i => v[i]);
    }

    /// <summary>
    /// The triangles with one corner for each place. A corner is there once for each side and color that meet in it, but a shadow has neither, and the card works out each corner
    /// that a triangle names: for a house that is two to three times as many. Only what CasterVS leaves out, reflections and decals, stays apart.
    /// </summary>
    internal static int[] ByPlace(SolidVertex[] v, int[] ix)
    {
        var first = new Dictionary<(Vector3, bool), int>(v.Length);
        var of = new int[v.Length];
        for (int i = 0; i < v.Length; i++) of[i] = first.TryAdd((v[i].Position, LeftOut(v[i])), i) ? i : first[(v[i].Position, LeftOut(v[i]))];
        return Array.ConvertAll(ix, i => of[i]);
    }
    bool[] _leftOut = [];
    ulong _casterShape;
    /// <summary>The same number for models whose files are the same, so that they look the same in every way. 0: it has no file of its own.</summary>
    internal ulong Look => _look != 0 || _file == null ? _look : _look = BitConverter.ToUInt64(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(_file))) | 1;
    ulong _look;
    string? _file;

    /// <summary>
    /// The same number for models that throw the same shadows: of every triangle that CasterVS draws, where its corners are and how large its feature is, in any order.
    /// So two signs with different letters on the same board have one, as letters are decals.
    /// </summary>
    internal ulong CasterShape
    {
        get
        {
            if (_casterShape != 0) return _casterShape;
            var (index, sizes) = (_casters ?? _index, _casterSizes ?? _solidSizes);
            int count = _casterSizes?.Length ?? Reflections;
            ulong all = 1;
            for (int t = 0; t < count; t++)
            {
                int a = index[t * 3], b = index[t * 3 + 1], c = index[t * 3 + 2];
                if (_leftOut[a] || _leftOut[b] || _leftOut[c]) continue;
                var one = new HashCode();
                foreach (int corner in (ReadOnlySpan<int>)[a, b, c]) one.Add(_corners[corner]);
                one.Add(t < sizes.Length ? sizes[t] : float.MaxValue);
                ulong h = (uint)one.ToHashCode();
                all += (h * 0x9E3779B97F4A7C15 ^ h << 31) * 0xC2B2AE3D27D4EB4F | 1;
            }
            return _casterShape = all | 1ul << 63;
        }
    }
    static bool LeftOut(in SolidVertex v) => Palette.IsReflection(v) || v.Normal.ToVector4().W > .1f;

    IEnumerable<object?> Upload(ToGraphics? graphics, SolidVertex[] v, int[] ix, Edge[] edges)
    {
        // who only wants the shape keeps its corners as they came, and those of trees have a middle each
        if (graphics != null && Middles.Length == 0)
        {
            var merged = new Merging(v.Length);
            for (int i = 0; i < v.Length; i++)
            {
                if (i % Some == Some - 1) yield return null;
                merged.Add(v, i);
            }
            (v, ix) = (merged.Kept(v), Array.ConvertAll(ix, i => merged.Of[i]));
            yield return null;
        }
        (_corners, _index) = (Array.ConvertAll(v, c => c.Position), ix);
        _leftOut = Array.ConvertAll(v, c => LeftOut(c));
        if (graphics == null) (Corners, Ink) = (v, edges);
        yield return null;
        foreach (var _ in FindWalls()) yield return null;
        yield return null;
        _parts = new BoundingBox[(ix.Length + Part - 1) / Part];
        Array.Fill(_parts, new(new(float.MaxValue), new(float.MinValue)));
        for (int i = 0; i < ix.Length; i++)
        {
            if (i % (3 * Some) == 3 * Some - 1) yield return null;
            ref var part = ref _parts[i / Part];
            part = new(Vector3.Min(part.Min, v[ix[i]].Position), Vector3.Max(part.Max, v[ix[i]].Position));
        }
        _wholes = Array.ConvertAll(_parts.Chunk(Many).ToArray(), some => some.Aggregate(BoundingBox.CreateMerged));
        _sizes = Array.ConvertAll(edges, e => e.Size);
        LineShape = edges.Length == 0 ? 1 : edges.Length > MostKinEdges ? 0 : Shape(edges);
        Car = Array.Exists(edges, e => e.Width == 0);
        if (graphics == null) yield break;
        HandOver(v, edges);
        yield return null;
        if (ix.Length > 0)
        {
            graphics(d => Solid = new VertexBuffer(d, SolidVertex.Declaration, VulkanSpike.Some(v.Length), BufferUsage.None) { Name = Name });
            Portions(v.Length, 32, (from, n) => Solid.SetData(from * 32, v, from, n, 32));
            graphics(d => SolidIndex = new IndexBuffer(d, IndexElementSize.ThirtyTwoBits, VulkanSpike.Some(ix.Length), BufferUsage.WriteOnly));
            Portions(ix.Length, 4, (from, n) => SolidIndex.SetData(from * 4, ix, from, n));
            if (_shared)
            {
                yield return null;
                var joined = ByPlace(v, _casters ?? ix);
                graphics(d => _casterIndex = new IndexBuffer(d, IndexElementSize.ThirtyTwoBits, VulkanSpike.Some(joined.Length), BufferUsage.WriteOnly));
                Portions(joined.Length, 4, (from, n) => _casterIndex!.SetData(from * 4, joined, from, n));
            }
        }
        if (edges.Length == 0) yield break;
        var lv = new LineVertex[edges.Length * 4];
        var li = new int[edges.Length * 6];
        for (int n = 0; n < edges.Length; n++)
        {
            if (n % (Some / 4) == Some / 4 - 1) yield return null;
            var e = edges[n];
            for (int k = 0; k < 4; k++)
                lv[n * 4 + k] = new LineVertex
                {
                    A = e.A, B = e.B, N0 = new NormalizedShort4(new Vector4(e.N0, e.Always)), N1 = new NormalizedShort4(new Vector4(e.N1, e.Lift / .05f)),
                    Info = new Vector4(k >> 1, (k & 1) * 2 - 1, e.Width, e.Size),
                };
            int i = n * 6, o = n * 4;
            li[i] = o; li[i + 1] = o + 1; li[i + 2] = o + 2; li[i + 3] = o + 2; li[i + 4] = o + 1; li[i + 5] = o + 3;
        }
        graphics(d => Lines = new VertexBuffer(d, LineVertex.Declaration, VulkanSpike.Some(lv.Length), BufferUsage.WriteOnly) { Name = Name });
        Portions(lv.Length, 56, (from, n) => Lines!.SetData(from * 56, lv, from, n, 56));
        graphics(d => LineIndex = new IndexBuffer(d, IndexElementSize.ThirtyTwoBits, VulkanSpike.Some(li.Length), BufferUsage.WriteOnly));
        Portions(li.Length, 4, (from, n) => LineIndex!.SetData(from * 4, li, from, n));

        void Portions(int count, int size, Action<int, int> set)
        {
            int most = (1 << 20) / size;
            for (int i = 0; i < count; i += most)
            {
                int from = i;
                graphics(_ => set(from, Math.Min(most, count - from)));
            }
        }
    }

    /// <summary>How many triangles belong to features of at least this size, without the reflections.</summary>
    public int TrianglesFrom(float size) => _solidSizes.Length == 0 ? Reflections : First(_solidSizes, size);
    /// <summary>The same for CasterIndex.</summary>
    public int CastersFrom(float size) => _casterSizes == null ? TrianglesFrom(size) : First(_casterSizes, size);
    /// <summary>The same for the reflections.</summary>
    public int ReflectionsFrom(float size) => First(_glassSizes, size);

    /// <summary>How many of the sizes, largest first, are at least this.</summary>
    static int First(float[] sizes, float size)
    {
        int lo = 0, hi = sizes.Length;
        while (lo < hi)
        {
            int mid = (lo + hi) / 2;
            if (sizes[mid] >= size) lo = mid + 1; else hi = mid;
        }
        return lo;
    }

    /// <summary>How many edges belong to features of at least this size.</summary>
    public int EdgesFrom(float size) => First(_sizes, size);
}
