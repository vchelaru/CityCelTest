using System.Numerics;

namespace CarPhysics;

/// <summary>A solid without dents, given by its corners and flat faces in the coordinates of its model. No graphics.</summary>
public sealed class Solid
{
    /// <summary>The center of mass, in the model. Everything below counts from it.</summary>
    public readonly Vector3 Center;
    public readonly Vector3[] Corners;
    internal readonly int[][] Faces;                 // corners, counterclockwise from outside
    internal readonly Vector3[] Normals;
    readonly float[] _areas;
    /// <summary>In square meters: it never looks larger than this, from anywhere.</summary>
    public readonly float Largest;
    readonly Vector3[] _middles;                      // of each face
    internal readonly (int A, int B)[] Edges;
    internal readonly Vector3[] Ways;                // directions of the edges, each once
    /// <summary>Resistance to turning around x, y and z, for each kilogram.</summary>
    public readonly Vector3 Inertia;
    /// <summary>From the center to the farthest corner, and to the closest face.</summary>
    public readonly float Radius, Inner;
    /// <summary>From the center to its end along x, and to its side along y.</summary>
    public readonly float Long, Wide;

    /// <summary>center, inertia: for something that is not equally heavy everywhere.</summary>
    public Solid(Vector3[] corners, int[][] faces, Vector3? center = null, Vector3? inertia = null)
    {
        var middle = corners.Aggregate(Vector3.Zero, (a, b) => a + b) / corners.Length;
        Faces = faces.Select(f => Vector3.Dot(Normal(corners, f), corners[f[0]] - middle) < 0 ? f.Reverse().ToArray() : f).ToArray();
        // the solid as tetrahedra from its middle to each triangle
        float volume = 0;
        Vector3 moment = default, squares = default;
        foreach (var f in Faces)
            for (int i = 1; i + 1 < f.Length; i++)
            {
                Vector3 a = corners[f[0]] - middle, b = corners[f[i]] - middle, c = corners[f[i + 1]] - middle;
                float v = Vector3.Dot(a, Vector3.Cross(b, c)) / 6;
                volume += v;
                moment += (a + b + c) / 4 * v;
                squares += (a * a + b * b + c * c + a * b + b * c + c * a) / 10 * v;
            }
        var heavy = moment / volume;
        Center = center ?? middle + heavy;
        var s = squares / volume - heavy * heavy;
        Inertia = inertia ?? new(s.Y + s.Z, s.X + s.Z, s.X + s.Y);

        Corners = Array.ConvertAll(corners, c => c - Center);
        Normals = Array.ConvertAll(Faces, f => Normal(Corners, f));
        _areas = Array.ConvertAll(Faces, f => Enumerable.Range(1, f.Length - 2).Sum(i => Vector3.Cross(Corners[f[i]] - Corners[f[0]], Corners[f[i + 1]] - Corners[f[0]]).Length() / 2));
        Largest = _areas.Sum() / 2;
        _middles = Array.ConvertAll(Faces, f => f.Aggregate(Vector3.Zero, (sum, c) => sum + Corners[c]) / f.Length);
        Radius = Corners.Max(c => c.Length());
        (Long, Wide) = (Corners.Max(c => MathF.Abs(c.X)), Corners.Max(c => MathF.Abs(c.Y)));
        Inner = Faces.Select((f, i) => Vector3.Dot(Normals[i], Corners[f[0]])).Min();
        Edges = Faces.SelectMany(f => f.Select((a, i) => (Math.Min(a, f[(i + 1) % f.Length]), Math.Max(a, f[(i + 1) % f.Length])))).Distinct().ToArray();
        var ways = new List<Vector3>();
        foreach (var (a, b) in Edges)
        {
            var way = Vector3.Normalize(Corners[b] - Corners[a]);
            if (!ways.Any(w => MathF.Abs(Vector3.Dot(w, way)) > .9999f)) ways.Add(way);
        }
        Ways = ways.ToArray();
    }

    /// <summary>How large it is in square meters, seen along this way, and the middle of that, from its center of mass. way: in its own directions, 1 long.</summary>
    public (float Area, Vector3 Middle) Seen(Vector3 way)
    {
        float area = 0;
        Vector3 middle = default;
        for (int i = 0; i < Faces.Length; i++)
        {
            float shows = _areas[i] * MathF.Abs(Vector3.Dot(Normals[i], way)) / 2;      // each spot is on one face in front and one behind
            area += shows;
            middle += _middles[i] * shows;
        }
        return (area, middle / area);
    }

    static Vector3 Normal(Vector3[] c, int[] f) => Vector3.Normalize(Vector3.Cross(c[f[1]] - c[f[0]], c[f[2]] - c[f[0]]));

    /// <summary>Between two outlines with the same number of corners, such as the bottom and the top.</summary>
    public static Solid Between(Vector3[] a, Vector3[] b, Vector3? center = null, Vector3? inertia = null)
    {
        int n = a.Length;
        var faces = Enumerable.Range(0, n).Select(i => new[] { i, (i + 1) % n, n + (i + 1) % n, n + i }).Append(Enumerable.Range(0, n).ToArray()).Append(Enumerable.Range(n, n).ToArray());
        return new(a.Concat(b).ToArray(), faces.ToArray(), center, inertia);
    }

    /// <summary>Square, and narrower toward the top. bottom, top: the lengths of its sides there.</summary>
    public static Solid Tapered(float bottom, float top, float height, Vector3? center = null) => Between(Rectangle(bottom, bottom, 0), Rectangle(top, top, height), center);
    public static Solid Box(float length, float width, float height, Vector3? center = null) => Between(Rectangle(length, width, 0), Rectangle(length, width, height), center);

    public static Solid Barrel(float radius, float height, int sides = 12)
    {
        Vector3[] Ring(float z) => Enumerable.Range(0, sides).Select(i => { var (s, c) = MathF.SinCos((i + .5f) * MathF.Tau / sides); return new Vector3(c * radius, s * radius, z); }).ToArray();
        return Between(Ring(0), Ring(height));
    }

    /// <summary>A side view, (x, z) in order around it, as wide as this.</summary>
    public static Solid Profile(Vector2[] side, float width, Vector3? center = null, Vector3? inertia = null) =>
        Between(Array.ConvertAll(side, p => new Vector3(p.X, -width / 2, p.Y)), Array.ConvertAll(side, p => new Vector3(p.X, width / 2, p.Y)), center, inertia);

    static Vector3[] Rectangle(float length, float width, float z) => [new(-length / 2, -width / 2, z), new(length / 2, -width / 2, z), new(length / 2, width / 2, z), new(-length / 2, width / 2, z)];

    /// <summary>Where two solids touch. Normal: pushes the first one away. Point: from the center of the first. Apart: below 0 where they are inside each other.</summary>
    internal readonly record struct Touch(Vector3 Point, Vector3 Normal, float Apart);

    /// <summary>
    /// Up to four places where two solids touch or are closer than this. to: from the center of a to that of b. The turns are given as the
    /// directions of their own x, y and z.
    /// </summary>
    internal static int Between(Solid a, in Turned ta, Solid b, in Turned tb, Vector3 to, float close, Span<Touch> found)
    {
        Span<Vector3> pa = stackalloc Vector3[a.Corners.Length], pb = stackalloc Vector3[b.Corners.Length];
        for (int i = 0; i < pa.Length; i++) pa[i] = ta.Out(a.Corners[i]);
        for (int i = 0; i < pb.Length; i++) pb[i] = to + tb.Out(b.Corners[i]);

        // ---- the direction in which they are farthest apart
        int faceA = Face(a, ta, pa, pb, out float apartA);
        if (apartA > close) return 0;
        int faceB = Face(b, tb, pb, pa, out float apartB);
        if (apartB > close) return 0;
        float best = Math.Max(apartA, apartB) + .004f;                        // faces before edges: their contact is steadier
        var edge = Vector3.Zero;
        int wayA = 0, wayB = 0;
        for (int i = 0; i < a.Ways.Length; i++)
        {
            var u = ta.Out(a.Ways[i]);
            for (int k = 0; k < b.Ways.Length; k++)
            {
                var n = Vector3.Cross(u, tb.Out(b.Ways[k]));
                float length = n.Length();
                if (length < .05f) continue;
                n /= length;
                float a0 = float.MaxValue, a1 = float.MinValue, b0 = float.MaxValue, b1 = float.MinValue;
                foreach (var p in pa) { float d = Vector3.Dot(p, n); a0 = Math.Min(a0, d); a1 = Math.Max(a1, d); }
                foreach (var p in pb) { float d = Vector3.Dot(p, n); b0 = Math.Min(b0, d); b1 = Math.Max(b1, d); }
                float apart = Math.Max(a0 - b1, b0 - a1);
                if (apart > close) return 0;
                if (apart > best) (best, edge, wayA, wayB) = (apart, a0 - b1 > b0 - a1 ? n : -n, i, k);
            }
        }
        if (edge != Vector3.Zero)
        {
            var (p, u) = Edge(a, ta, pa, wayA, -edge);
            var (q, v) = Edge(b, tb, pb, wayB, edge);
            // the closest points of the two lines
            float uv = Vector3.Dot(u, v), below = 1 - uv * uv;
            var w = p - q;
            float s = (uv * Vector3.Dot(v, w) - Vector3.Dot(u, w)) / below, t = (Vector3.Dot(v, w) - uv * Vector3.Dot(u, w)) / below;
            found[0] = new((p + u * s + q + v * t) / 2, edge, best);
            return 1;
        }

        // ---- a face of one lies against the closest face of the other, cut off at the sides of the first
        bool first = apartA >= apartB - .002f;
        var (solid, turned, face) = first ? (a, ta, faceA) : (b, tb, faceB);
        var (other, turnedOther) = first ? (b, tb) : (a, ta);
        Span<Vector3> own = first ? pa : pb, others = first ? pb : pa;
        var normal = turned.Out(solid.Normals[face]);
        int against = 0;
        float least = float.MaxValue;
        for (int i = 0; i < other.Normals.Length; i++)
            if (Vector3.Dot(turnedOther.Out(other.Normals[i]), normal) is var d && d < least - 1e-4f) (least, against) = (d, i);

        Span<Vector3> left = stackalloc Vector3[40], cut = stackalloc Vector3[40];
        int n1 = 0;
        foreach (int i in other.Faces[against]) left[n1++] = others[i];
        var rim = solid.Faces[face];
        for (int i = 0; i < rim.Length && n1 > 0; i++)
        {
            Vector3 p = own[rim[i]], inside = Vector3.Cross(normal, own[rim[(i + 1) % rim.Length]] - p);
            int n2 = 0;
            for (int k = 0; k < n1; k++)
            {
                Vector3 r = left[k], t = left[(k + 1) % n1];
                float x = Vector3.Dot(r - p, inside), y = Vector3.Dot(t - p, inside);
                if (x >= 0) cut[n2++] = r;
                if (x >= 0 != y >= 0) cut[n2++] = r + (t - r) * (x / (x - y));
            }
            cut[..n2].CopyTo(left);
            n1 = n2;
        }
        Span<float> apartAt = stackalloc float[40];
        int kept = 0;
        for (int i = 0; i < n1; i++)
            if (Vector3.Dot(left[i] - own[rim[0]], normal) is var d && d <= close) (left[kept], apartAt[kept++]) = (left[i], d);
        if (kept == 0) return 0;

        // ---- of more than four, the ones that span the most: the deepest, the farthest from it, and one to each side
        Span<int> chosen = stackalloc int[4];
        int count = Math.Min(kept, 4);
        for (int i = 0; i < count; i++) chosen[i] = i;
        if (kept > 4)
        {
            int c0 = 0, c1 = 0, c2 = -1, c3 = -1;
            for (int i = 1; i < kept; i++) if (apartAt[i] < apartAt[c0] - 1e-4f) c0 = i;
            float far = 0, more = 1e-6f, less = -1e-6f;
            for (int i = 0; i < kept; i++) if (Vector3.DistanceSquared(left[i], left[c0]) is var d && d > far + 1e-6f) (far, c1) = (d, i);
            for (int i = 0; i < kept; i++)
            {
                float area = Vector3.Dot(Vector3.Cross(left[c1] - left[c0], left[i] - left[c0]), normal);
                if (area > more) (more, c2) = (area, i);
                if (area < less) (less, c3) = (area, i);
            }
            count = 0;
            chosen[count++] = c0;
            if (c1 != c0) chosen[count++] = c1;
            if (c2 >= 0) chosen[count++] = c2;
            if (c3 >= 0) chosen[count++] = c3;
        }
        for (int i = 0; i < count; i++) found[i] = new(left[chosen[i]] - normal * (apartAt[chosen[i]] / 2), first ? -normal : normal, apartAt[chosen[i]]);
        return count;
    }

    /// <summary>The face of one that the other is farthest in front of.</summary>
    static int Face(Solid s, in Turned t, Span<Vector3> own, Span<Vector3> others, out float apart)
    {
        apart = float.MinValue;
        int best = 0;
        for (int i = 0; i < s.Normals.Length; i++)
        {
            var n = t.Out(s.Normals[i]);
            float least = float.MaxValue;
            foreach (var p in others) least = Math.Min(least, Vector3.Dot(p, n));
            least -= Vector3.Dot(own[s.Faces[i][0]], n);
            if (least > apart + 1e-4f) (apart, best) = (least, i);
        }
        return best;
    }

    /// <summary>The edge in one of its directions that lies farthest that way.</summary>
    static (Vector3 At, Vector3 Way) Edge(Solid s, in Turned t, Span<Vector3> points, int way, Vector3 toward)
    {
        float most = float.MinValue;
        var at = Vector3.Zero;
        foreach (var (a, b) in s.Edges)
        {
            if (MathF.Abs(Vector3.Dot(Vector3.Normalize(s.Corners[b] - s.Corners[a]), s.Ways[way])) < .9999f) continue;
            var middle = (points[a] + points[b]) / 2;
            if (Vector3.Dot(middle, toward) is var d && d > most) (most, at) = (d, middle);
        }
        return (at, t.Out(s.Ways[way]));
    }
}

/// <summary>How something is turned: where its own x, y and z point.</summary>
internal readonly record struct Turned(Vector3 X, Vector3 Y, Vector3 Z)
{
    public static Turned Of(Quaternion q) => new(Vector3.Transform(Vector3.UnitX, q), Vector3.Transform(Vector3.UnitY, q), Vector3.Transform(Vector3.UnitZ, q));
    public Vector3 Out(Vector3 v) => X * v.X + Y * v.Y + Z * v.Z;
    public Vector3 In(Vector3 v) => new(Vector3.Dot(v, X), Vector3.Dot(v, Y), Vector3.Dot(v, Z));
}
