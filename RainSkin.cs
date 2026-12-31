using System.Numerics;

namespace CityCelTest;

/// <summary>The outside of a car, where the rain can hit it, as triangles. They count from the car, x ahead.</summary>
public sealed class RainSkin
{
    readonly (Vector3 A, Vector3 B, Vector3 C, Vector3 Faces)[] _triangles;
    readonly float[] _sums;                             // of their areas

    public RainSkin(IEnumerable<(Vector3 A, Vector3 B, Vector3 C)> triangles) : this([.. triangles], null) { }

    /// <param name="stands">For how many times its own area each one stands.</param>
    RainSkin(List<(Vector3 A, Vector3 B, Vector3 C)> triangles, List<float>? stands)
    {
        _triangles = [.. triangles.Select(t => (t.A, t.B, t.C, Vector3.Normalize(Vector3.Cross(t.B - t.A, t.C - t.A))))];
        _sums = new float[_triangles.Length];
        float sum = 0;
        for (int i = 0; i < _sums.Length; i++) _sums[i] = sum += Vector3.Cross(_triangles[i].B - _triangles[i].A, _triangles[i].C - _triangles[i].A).Length() * (stands?[i] ?? 1);
    }

    public int Count => _triangles.Length;

    /// <summary>A place and the way it faces, for three numbers from 0 to 1: anywhere on the skin, as often everywhere.</summary>
    public (Vector3 At, Vector3 Faces) Place(float triangle, float u, float v)
    {
        int at = Array.BinarySearch(_sums, triangle * _sums[^1]);
        var (a, b, c, faces) = _triangles[Math.Min(at < 0 ? ~at : at, _sums.Length - 1)];
        if (u + v > 1) (u, v) = (1 - u, 1 - v);
        return (a + (b - a) * u + (c - a) * v, faces);
    }

    /// <summary>Without what something of the car covers, and without its floor. A triangle that is covered in part is split until only its open parts are left. In short steps, see Beside.</summary>
    /// <param name="each">m². Above 0, only some of the triangles that are smaller are tried, and each of those stands for this area. For a bent car, which is cut into very many.</param>
    internal static IEnumerable<RainSkin?> Of(CelModel model, float each = 0)
    {
        const float large = .3f, small = .05f, off = .001f;          // m. Longest side: larger ones may hide something between the points that are tried, and smaller ones aren't split. off: what lies closer is the skin itself
        var all = new (Vector3 A, Vector3 B, Vector3 C)[model.Reflections];
        for (int i = 0; i < all.Length; i++)
        {
            var (a, b, c) = model.Triangle(i);
            all[i] = (a.ToNumerics(), b.ToNumerics(), c.ToNumerics());
        }
        List<(Vector3, Vector3, Vector3)> open = [], covers = [];
        List<float> stands = [];
        float stand = 1, some = .5f;
        int tried = 0;
        for (int i = 0; i < all.Length; i++)
        {
            var (a, b, c) = all[i];
            var across = Vector3.Cross(b - a, c - a);
            if (across.Length() < 1e-8f) continue;
            var faces = Vector3.Normalize(across);
            if (faces.Z <= -.3f) continue;
            float share = across.Length() / 2 / each;
            if (share < 1)
            {
                some += share;                                       // spread evenly over all of them
                if (some < 1) continue;
                some--;
            }
            stand = Math.Max(1, 1 / share);
            if (++tried % 50 == 0) yield return null;
            // only what is somewhere over it can cover it
            Vector3 side = Vector3.Normalize(b - a), other = Vector3.Cross(faces, side);
            float to = Vector3.Dot(b - a, side), u = Vector3.Dot(c - a, side), v = Vector3.Dot(c - a, other);
            (float left, float right) = (Math.Min(0, u), Math.Max(to, u));
            covers.Clear();
            foreach (var t in all)
            {
                Vector3 x = t.A - a, y = t.B - a, z = t.C - a;
                if (Most(x, y, z, faces) < off || Most(x, y, z, side) < left || -Most(-x, -y, -z, side) > right || Most(x, y, z, other) < 0 || -Most(-x, -y, -z, other) > v) continue;
                covers.Add(t);
            }
            Take(a, b, c, faces);
        }
        yield return new(open, stands);

        static float Most(Vector3 x, Vector3 y, Vector3 z, Vector3 way) => Math.Max(Vector3.Dot(x, way), Math.Max(Vector3.Dot(y, way), Vector3.Dot(z, way)));

        bool Free(Vector3 p, Vector3 way)
        {
            foreach (var (a, b, c) in covers)
            {
                Vector3 ab = b - a, ac = c - a, h = Vector3.Cross(way, ac), s = p - a, q = Vector3.Cross(s, ab);
                float d = Vector3.Dot(ab, h);
                if (MathF.Abs(d) < 1e-9f) continue;
                float u = Vector3.Dot(s, h) / d, v = Vector3.Dot(way, q) / d;
                if (u >= 0 && v >= 0 && u + v <= 1 && Vector3.Dot(ac, q) / d > off) return false;
            }
            return true;
        }

        void Take(Vector3 a, Vector3 b, Vector3 c, Vector3 faces)
        {
            float ab = Vector3.Distance(a, b), bc = Vector3.Distance(b, c), ca = Vector3.Distance(c, a), longest = Math.Max(ab, Math.Max(bc, ca));
            if (longest <= large || covers.Count == 0)
            {
                var middle = (a + b + c) / 3;
                int free = (Free(middle, faces) ? 1 : 0) + (Free(Vector3.Lerp(a, middle, .2f), faces) ? 1 : 0) + (Free(Vector3.Lerp(b, middle, .2f), faces) ? 1 : 0) + (Free(Vector3.Lerp(c, middle, .2f), faces) ? 1 : 0);
                if (free == 4)
                {
                    open.Add((a, b, c));
                    stands.Add(stand);
                }
                if (free is 0 or 4 || longest < small) return;
            }
            // in two, through the longest side
            if (longest == bc) (a, b, c) = (b, c, a);
            else if (longest == ca) (a, b, c) = (c, a, b);
            var half = (a + b) / 2;
            Take(a, half, c, faces);
            Take(half, b, c, faces);
        }
    }
}
