using System.Numerics;
using System.Runtime.InteropServices;
using CarPhysics;

namespace CityCelTest;

/// <summary>
/// Everything a car can drive on or run into that is not level ground: ramps, hills, bridges and what stands on them. Surfaces are the
/// same pieces that are drawn, and several may lie above each other. All of it counts from origin, a point
/// of the city. No graphics.
/// </summary>
public sealed class Terrain(Vector2 origin = default)
{
    const float Cell = 4, Widest = 1.5f;             // no wheel or circle of a car is bigger than this
    const float Step = .3f, Tall = 1.5f;             // a wall stops a car that is this much lower than its top, and not this much below its bottom

    /// <summary>One triangle, counterclockwise from above. With D, four corners that lie in no plane: the surface between them is round.</summary>
    readonly record struct Face(Vector3 A, Vector3 B, Vector3 C, Vector2 Slope, Vector3? D = null);

    /// <summary>From A to B, with the height of its top. OneSided: the side of something solid, which pushes to the right of that way only.</summary>
    readonly record struct Wall(Vector3 A, Vector3 B, float BottomA, float BottomB, float Half, bool OneSided);

    readonly List<Face> _faces = new();
    readonly List<Wall> _walls = new();
    readonly List<(int Before, int After)> _joints = new();                       // of each wall: the ones that it goes on in at A and at B, or -1
    readonly Dictionary<(Vector3 End, bool Side, bool Begins), int> _ends = new();
    readonly Dictionary<(int, int), (List<int> Faces, List<int> Walls)> _cells = new();
    static readonly (List<int> Faces, List<int> Walls) Empty = (new(), new());

    /// <summary>
    /// A surface to drive on: four corners, counterclockwise from above. Where they lie in no plane it stays one round piece. As two triangles, one
    /// has the slope of one edge and one that of the other, so a bank or a spiral would go up and down like stairs, however short its pieces are.
    /// </summary>
    public void Surface(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
    {
        Vector3 n = Vector3.Cross(b - a, c - a), m = Vector3.Cross(c - a, d - a);
        bool convex = n.Z > 1e-6f && m.Z > 1e-6f && Vector3.Cross(c - b, d - b).Z > 1e-6f && Vector3.Cross(b - a, d - a).Z > 1e-6f;
        if (convex && Vector2.Distance(SlopeOf(n), SlopeOf(m)) > .001f)
        {
            Enter(Flat(Vector3.Min(Vector3.Min(a, b), Vector3.Min(c, d))), Flat(Vector3.Max(Vector3.Max(a, b), Vector3.Max(c, d))), 0).ForEach(l => l.Faces.Add(_faces.Count));
            _faces.Add(new(a, b, c, default, d));
            return;
        }
        Triangle(a, b, c);
        Triangle(a, c, d);
    }

    void Triangle(Vector3 a, Vector3 b, Vector3 c)
    {
        var n = Vector3.Cross(b - a, c - a);
        if (n.Z < 1e-6f) return;                     // no area from above
        Enter(Flat(Vector3.Min(a, Vector3.Min(b, c))), Flat(Vector3.Max(a, Vector3.Max(b, c))), 0).ForEach(l => l.Faces.Add(_faces.Count));
        _faces.Add(new(a, b, c, SlopeOf(n)));
    }

    static Vector2 SlopeOf(Vector3 normal) => new(-normal.X / normal.Z, -normal.Y / normal.Z);

    /// <summary>Height and slope at a point of a round piece, whose heights are straight along its edges and between them.</summary>
    static (float Height, Vector2 Slope) Round(in Face f, Vector3 d, Vector2 p)
    {
        Vector3 ab = f.B - f.A, ad = d - f.A, twist = f.C - f.B - ad;
        var at = p - Flat(f.A);
        float u = .5f, v = .5f;                      // the point's place from A to B and from A to D, by Newton's method
        for (int k = 0; ; k++)
        {
            Vector3 along = ab + twist * v, across = ad + twist * u;
            float area = along.X * across.Y - along.Y * across.X;
            if (k == 5) return (f.A.Z + ab.Z * u + ad.Z * v + twist.Z * u * v, new((along.Z * across.Y - across.Z * along.Y) / area, (across.Z * along.X - along.Z * across.X) / area));
            var miss = at - Flat(ab * u + ad * v + twist * (u * v));
            u += (miss.X * across.Y - miss.Y * across.X) / area;
            v += (along.X * miss.Y - along.Y * miss.X) / area;
        }
    }

    /// <summary>The side of something solid: a and b are its upper edge, seen from outside from right to left.</summary>
    public void Side(Vector3 a, Vector3 b, float bottom = 0) => Add(new(a, b, bottom, bottom, 0, true));

    /// <summary>A railing along a and b, at the height of the ground it stands on.</summary>
    public void Railing(Vector3 a, Vector3 b, float height, float half) => Add(new(a + Vector3.UnitZ * height, b + Vector3.UnitZ * height, a.Z, b.Z, half, false));

    void Add(Wall w)
    {
        Enter(Flat(Vector3.Min(w.A, w.B)), Flat(Vector3.Max(w.A, w.B)), Widest).ForEach(l => l.Walls.Add(_walls.Count));
        int i = _walls.Count, before = Joined(w.A, false), after = Joined(w.B, true);
        _walls.Add(w);
        _joints.Add((before, after));
        if (before >= 0) _joints[before] = _joints[before] with { After = i };
        if (after >= 0) _joints[after] = _joints[after] with { Before = i };
        (_ends[(w.A, w.OneSided, true)], _ends[(w.B, w.OneSided, false)]) = (i, i);

        // a wall that begins or ends there and runs on without a corner
        int Joined(Vector3 end, bool begins) => _ends.TryGetValue((end, w.OneSided, begins), out int o)
            && Vector2.Dot(Vector2.Normalize(Flat(_walls[o].B - _walls[o].A)), Vector2.Normalize(Flat(w.B - w.A))) > .9f ? o : -1;
    }

    static Vector2 Flat(Vector3 p) => new(p.X, p.Y);
    static int Index(float v) => (int)MathF.Floor(v / Cell);

    List<(List<int> Faces, List<int> Walls)> Enter(Vector2 min, Vector2 max, float around)
    {
        var all = new List<(List<int>, List<int>)>();
        for (int x = Index(min.X - around); x <= Index(max.X + around); x++)
            for (int y = Index(min.Y - around); y <= Index(max.Y + around); y++)
            {
                if (!_cells.TryGetValue((x, y), out var l)) _cells[(x, y)] = l = (new(), new());
                all.Add(l);
            }
        return all;
    }

    /// <summary>Outside of it nothing here carries or stops a car. Counts from 0,0.</summary>
    public CityGen.Rect Reach => _cells.Count == 0 ? new(origin.X, origin.Y, origin.X, origin.Y) : new((double)origin.X + _cells.Keys.Min(c => c.Item1) * Cell, (double)origin.Y + _cells.Keys.Min(c => c.Item2) * Cell,
        (double)origin.X + (_cells.Keys.Max(c => c.Item1) + 1) * Cell, (double)origin.Y + (_cells.Keys.Max(c => c.Item2) + 1) * Cell);

    (List<int> Faces, List<int> Walls) At(Vector2 p) => _cells.TryGetValue((Index(p.X), Index(p.Y)), out var l) ? l : Empty;

    /// <summary>The highest surface at a point that is not above this height. from: what the point counts from.</summary>
    public (float Height, Vector2 Slope)? Under(Vector2 p, float below, Vector2 from = default) => Under(CollectionsMarshal.AsSpan(At(p - (origin - from)).Faces), p, below, from);

    /// <summary>The same among these faces.</summary>
    internal (float Height, Vector2 Slope)? Under(ReadOnlySpan<int> faces, Vector2 p, float below, Vector2 from)
    {
        p -= origin - from;
        (float Height, Vector2 Slope)? best = null;
        foreach (int i in faces)
        {
            var f = _faces[i];
            if (Beside(f.A, f.B, p) < -1e-4f || Beside(f.B, f.C, p) < -1e-4f) continue;
            if (f.D is { } d ? Beside(f.C, d, p) < -1e-4f || Beside(d, f.A, p) < -1e-4f : Beside(f.C, f.A, p) < -1e-4f) continue;
            var (z, slope) = f.D is { } last ? Round(f, last, p) : (f.A.Z + Vector2.Dot(p - Flat(f.A), f.Slope), f.Slope);
            if (z <= below && (best == null || z > best.Value.Height)) best = (z, slope);
        }
        return best;
    }

    readonly List<(Vector3 A, Vector3 B, Vector3 C, float Thick)> _decks = new();

    /// <summary>Says that a surface is a deck this thick and open below, for the camera. Corners as for Surface.</summary>
    public void OpenBelow(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float thick)
    {
        _decks.Add((a, b, c, thick));
        _decks.Add((a, c, d, thick));
    }

    /// <summary>The lowest deck over a point whose underside is above this height: its top and its underside. Looks at all of them, so once a frame and not in every step.</summary>
    public (float Top, float Bottom)? Over(Vector2 p, float above, Vector2 from = default)
    {
        p -= origin - from;
        (float Top, float Bottom)? best = null;
        foreach (var (a, b, c, thick) in _decks)
        {
            float u = Beside(b, c, p), v = Beside(c, a, p), w = Beside(a, b, p);
            if (u < -1e-4f || v < -1e-4f || w < -1e-4f || u + v + w < 1e-6f) continue;
            float z = (u * a.Z + v * b.Z + w * c.Z) / (u + v + w);
            if (z - thick > above && (best == null || z < best.Value.Top)) best = (z, z - thick);
        }
        return best;
    }

    /// <summary>The cell that a point is in. from: what the point counts from.</summary>
    internal (int, int) CellOf(Vector2 p, Vector2 from) { p -= origin - from; return (Index(p.X), Index(p.Y)); }

    /// <summary>Adds the numbers of those faces and walls that a question at p looks at and that reach into a box.</summary>
    internal void Within(Vector2 p, Vector2 min, Vector2 max, Vector2 from, List<int> faces, List<int> walls)
    {
        const float some = .1f;                      // a point this close beside a small face may still be on it
        var by = origin - from;
        var (all, sides) = At(p - by);
        (min, max) = (min - by, max - by);
        foreach (int i in all)
        {
            var f = _faces[i];
            var d = f.D ?? f.A;
            if (Touches(Vector3.Min(Vector3.Min(f.A, f.B), Vector3.Min(f.C, d)), Vector3.Max(Vector3.Max(f.A, f.B), Vector3.Max(f.C, d)), some)) faces.Add(i);
        }
        foreach (int i in sides) if (_walls[i] is var w && Touches(Vector3.Min(w.A, w.B), Vector3.Max(w.A, w.B), w.Half + .01f)) walls.Add(i);

        bool Touches(Vector3 a, Vector3 b, float more) => b.X >= min.X - more && a.X <= max.X + more && b.Y >= min.Y - more && a.Y <= max.Y + more;
    }

    static float Beside(Vector3 a, Vector3 b, Vector2 p) => (b.X - a.X) * (p.Y - a.Y) - (b.Y - a.Y) * (p.X - a.X);

    /// <summary>Where a point is beside a wall: from 0 at A to 1 at B.</summary>
    static float Along(in Wall w, Vector2 p)
    {
        Vector2 a = Flat(w.A), along = Flat(w.B) - a;
        return Vector2.Dot(p - a, along) / Math.Max(along.LengthSquared(), 1e-6f);
    }

    /// <summary>As IWorld.PushOut. from: what the center counts from.</summary>
    public Vector2 PushOut(Vector2 center, float radius, float height, Vector2 from = default) => PushOut(CollectionsMarshal.AsSpan(At(center - (origin - from)).Walls), center, radius, height, from, float.MaxValue, out _);

    /// <summary>The same for these walls. strayed: one of them pushed it farther away than strays.</summary>
    internal Vector2 PushOut(ReadOnlySpan<int> walls, Vector2 center, float radius, float height, Vector2 from, float strays, out bool strayed)
    {
        strayed = false;
        center -= origin - from;
        var at = center;
        foreach (int i in walls)
        {
            var w = _walls[i];
            Vector2 a = Flat(w.A), along = Flat(w.B) - a;
            float t = Along(w, at);
            // Beside a joint there is no end to run into: the wall goes on smoothly, also where the piece next to the car is low enough to drive on
            var (before, after) = _joints[i];
            if (t < 0 && before >= 0 && Along(_walls[before], at) < 1 || t > 1 && after >= 0 && Along(_walls[after], at) > 0) continue;
            t = Math.Clamp(t, 0, 1);
            if (w.A.Z + (w.B.Z - w.A.Z) * t < height + Step || w.BottomA + (w.BottomB - w.BottomA) * t > height + Tall) continue;
            var d = at - a - along * t;
            float length = d.Length(), reach = radius + w.Half;
            if (length >= reach) continue;
            var right = Vector2.Normalize(new Vector2(along.Y, -along.X));
            if (!w.OneSided) at += (length > 1e-5f ? d / length : right) * (reach - length);
            else if (Vector2.Dot(d, right) is var off && off >= 0) at += (length > 1e-5f ? d / length : right) * (reach - length);
            else if (t is > 0 and < 1) at += right * (reach - off);                     // the middle is inside
            strayed |= Vector2.Distance(at, center) > strays;
        }
        return at - center;
    }

    /// <summary>The way out of the nearest side of something solid that a point is in, or zero. from: what the point counts from.</summary>
    public Vector2 PushOut(Vector3 point, Vector2 from = default)
    {
        var at = Flat(point) - (origin - from);
        Vector2 best = default;
        if (Under(Flat(point), float.MaxValue, from) is not { } top || top.Height <= point.Z) return best;       // nothing above it
        foreach (int i in At(at).Walls)
        {
            var w = _walls[i];
            float t = Along(w, at);
            if (!w.OneSided || t < 0 || t > 1 || w.A.Z + (w.B.Z - w.A.Z) * t <= point.Z || w.BottomA + (w.BottomB - w.BottomA) * t >= point.Z) continue;
            var along = Flat(w.B - w.A);
            var right = Vector2.Normalize(new Vector2(along.Y, -along.X));
            float off = Vector2.Dot(at - Flat(w.A), right);
            float inside = Math.Max(-off, .001f);                                   // a point right on the edge is beside the wall, and not below the surface
            if (off < .002f && (best == default || inside < best.Length())) best = right * inside;
        }
        return best;
    }
}
