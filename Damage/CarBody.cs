using System.Numerics;

namespace Damage;

/// <summary>What a triangle of a car is made of. Engine: the dark room below the hood, seen only while that is open. Load: what it carries for a quest.</summary>
public enum Stuff : byte { Paint, Bumper, Metal, Lamp, Glass, Glint, Dark, Other, Engine, Load }

/// <summary>What can come loose. Body: everything that can't. The boxes: the load of a truck. Load: that of a quest, which bends with the car and never falls off.</summary>
public enum Part : byte { Body, Hood, FrontBumper, RearBumper, LeftMirror, RightMirror, Pipe, Box, Box2, Box3, Box4, Load }

/// <summary>What the model has as pieces of its own, and falls off as a whole without hanging first. Strips: the trim or the skirt along a side. Lips: of the wheel arches.</summary>
public enum Trim : sbyte { None = -1, RearPlate, FrontPlate, LeftStrip, RightStrip, Grille, FrontLeftLip, FrontRightLip, RearLeftLip, RearRightLip, Wing }

/// <summary>A triangle of the undamaged model. Color: the number of its material.</summary>
public readonly record struct Face(Vector3 A, Vector3 B, Vector3 C, Vector3 NormalA, Vector3 NormalB, Vector3 NormalC, float Lift, Stuff Stuff, int Color = 0);

/// <summary>An outline of the undamaged model. Always: a crease, drawn from everywhere.</summary>
public readonly record struct Line(Vector3 A, Vector3 B, bool Always, float Width, float Size, float Lift);

/// <summary>The sizes that decide where a car is soft. x ahead, y left, z up, 0 on the ground in the middle. Hood: from x to x, half as wide as y.</summary>
public sealed record CarForm(float Length, float Width, float Belt, float Roof, float FrontAxle, float RearAxle, float WheelSide, float WheelRadius, float TireWidth, float HoodBack, float HoodFront, float HoodSide);

/// <summary>
/// The undamaged body of one model, cut along a grid, so that it can bend anywhere. All cars of the model share it.
/// Everything is cut along the same planes: a lamp or a stripe bends exactly as the panel that it lies on.
/// </summary>
public sealed class CarBody
{
    /// <summary>m between the planes of the grid, for the car that is driven, and for the others: fewer triangles, because there are many of them.</summary>
    public const float Fine = .10f, Coarse = .20f;
    public readonly float Cell;

    public readonly CarForm Form;
    public readonly Vector3[] Rest;                    // corners
    public readonly Vector3[] Out;                     // and which way is out there
    public readonly Part[] PartOf;                     // each corner's
    public readonly int[] Corners;                     // three for each triangle
    public readonly Vector3[] Normals;                 // for each of those
    public readonly Vector3[] FaceNormals;
    public readonly int[] Source;                      // for each triangle, the one of the model that it was cut from
    public readonly Stuff[] StuffOf;
    public readonly float[] Lift;
    public readonly int[] Piece;                       // what hangs together in the model has one number
    public readonly int[] Around, AroundFrom;          // the triangles at each corner
    public readonly HashSet<int> Large;                // pieces that are longer than half the car is wide, without the lips of the wheel arches
    public readonly sbyte[] Skirt;                     // of each triangle: the bottom of the front corner, before the wheel. 0: the left one, 1: the right one, -1: neither
    public readonly Trim[] TrimOf;                     // each triangle's
    /// <summary>The triangles of each lamp and of each pane, with the number of its piece.</summary>
    public readonly (int Piece, int[] Triangles)[] Lamps, Panes;
    /// <summary>The corners on the rim of each wheel arch: front left, front right, rear left, rear right.</summary>
    public readonly int[][] Arches;
    public int Triangles => Source.Length;
    readonly HashSet<Part> _has;
    /// <summary>Not every model has every part: the truck has no bumper behind.</summary>
    public bool Has(Part part) => _has.Contains(part);

    /// <summary>Line: which one of the model it was cut from, or -1. Right: -1 at a border.</summary>
    public readonly record struct Edge(int A, int B, int Left, int Right, int Line);
    public readonly Edge[] Edges;

    public CarBody(CarForm form, Face[] faces, Line[] lines, float cell = Fine)
    {
        (Form, Cell) = (form, cell);
        var spots = new Dictionary<Vector3, int>();
        var rest = new List<Vector3>();
        int Spot(Vector3 p)
        {
            if (!spots.TryGetValue(p, out int i)) { spots[p] = i = rest.Count; rest.Add(p); }
            return i;
        }
        var polygons = faces.Select((f, i) => new Polygon(i, [Spot(f.A), Spot(f.B), Spot(f.C)], [f.NormalA, f.NormalB, f.NormalC])).ToList();
        var segments = lines.Select((l, i) => (A: Spot(l.A), B: Spot(l.B), Line: i)).ToList();

        // ---- what hangs together
        var parent = Enumerable.Range(0, rest.Count).ToArray();
        int Root(int a) { while (parent[a] != a) a = parent[a] = parent[parent[a]]; return a; }
        foreach (var p in polygons) { parent[Root(p.At[0])] = Root(p.At[1]); parent[Root(p.At[1])] = Root(p.At[2]); }
        var piece = polygons.Select(p => Root(p.At[0])).ToArray();
        var parts = new Dictionary<int, Part>();
        Large = [];
        var trims = new Dictionary<int, Trim>();
        var box = Part.Box;
        foreach (var g in polygons.GroupBy(p => piece[p.Of]))
        {
            if (faces[g.First().Of].Stuff == Stuff.Load) { (parts[g.Key], trims[g.Key]) = (Part.Load, Trim.None); continue; }
            Vector3 lo = new(9), hi = new(-9);
            foreach (var p in g) foreach (int i in p.At) (lo, hi) = (Vector3.Min(lo, rest[i]), Vector3.Max(hi, rest[i]));
            if ((hi - lo).Y > form.Width / 2) Large.Add(g.Key);
            parts[g.Key] = Recognize(faces[g.First().Of].Stuff, (lo + hi) / 2, hi - lo);
            trims[g.Key] = parts[g.Key] == Part.Body ? Loosely(faces[g.First().Of].Stuff, (lo + hi) / 2, hi - lo) : Trim.None;
            if (parts[g.Key] == Part.Box) parts[g.Key] = box++;
            // what stands on the hood goes with it as a whole
            if (parts[g.Key] == Part.Body && !Large.Contains(g.Key) && lo.X > form.HoodBack && hi.X < form.HoodFront && MathF.Max(-lo.Y, hi.Y) < form.HoodSide && lo.Z > form.Belt * .6f) parts[g.Key] = Part.Hood;
        }

        // ---- the cuts
        var cuts = new Dictionary<(int, int, int, float), int>();
        int Cut(int a, int b, int axis, float at)
        {
            if (a > b) (a, b) = (b, a);
            if (cuts.TryGetValue((a, b, axis, at), out int i)) return i;
            Vector3 p = rest[a], q = rest[b];
            var m = Vector3.Lerp(p, q, (at - p[axis]) / (q[axis] - p[axis]));
            m[axis] = at;
            rest.Add(m);
            return cuts[(a, b, axis, at)] = rest.Count - 1;
        }
        // the boxes below the car are hardly seen, so they are cut half as often
        var coarse = polygons.GroupBy(p => piece[p.Of]).Where(g => g.All(p => faces[p.Of].Stuff == Stuff.Dark) && g.Any(p => faces[p.Of].Lift == 0)).Select(g => g.Key).ToHashSet();
        var skipped = new HashSet<int>(segments.Where(s => coarse.Contains(Root(s.A))).Select(s => s.Line));
        for (int axis = 0; axis < 3; axis++)
            foreach (var (at, odd) in Planes(axis).Select((x, i) => (x, i % 2 == 1)))
            {
                int count = polygons.Count;
                for (int i = 0; i < count; i++)
                    if (!(odd && coarse.Contains(piece[polygons[i].Of])) && polygons[i].Split(rest, axis, at, Cut) is { } other) polygons.Add(other);
                count = segments.Count;
                for (int i = 0; i < count; i++)
                {
                    var (a, b, l) = segments[i];
                    if (odd && skipped.Contains(l)) continue;
                    if ((rest[a][axis] - at) * (rest[b][axis] - at) >= 0) continue;
                    int m = Cut(a, b, axis, at);
                    segments[i] = (a, m, l);
                    segments.Add((m, b, l));
                }
            }

        polygons = Join(polygons, faces, rest, cell);
        Simplify(polygons, segments, rest);
        // only the corners that are left
        var number = polygons.SelectMany(p => p.At).Distinct().Order().Select((old, now) => (old, now)).ToDictionary(n => n.old, n => n.now);
        rest = number.Keys.Select(i => rest[i]).ToList();
        segments = segments.Where(s => number.ContainsKey(s.A) && number.ContainsKey(s.B)).Select(s => (number[s.A], number[s.B], s.Line)).ToList();
        foreach (var p in polygons) for (int k = 0; k < p.At.Count; k++) p.At[k] = number[p.At[k]];

        // ---- the hood is a part of its own, with the dark room of the engine below it
        List<int> corners = [], source = [], pieces = [];
        List<Vector3> normals = [];
        List<Stuff> stuff = [];
        List<sbyte> skirt = [];
        var partOf = Enumerable.Repeat(Part.Body, rest.Count).ToList();
        var lifted = new Dictionary<int, int>();
        sbyte low = -1;
        foreach (var p in polygons)
        {
            var middle = p.At.Aggregate(Vector3.Zero, (s, i) => s + rest[i]) / p.At.Count;
            var n = Vector3.Normalize(Vector3.Cross(faces[p.Of].B - faces[p.Of].A, faces[p.Of].C - faces[p.Of].A));
            var part = parts[piece[p.Of]];
            bool hood = part == Part.Body && Large.Contains(piece[p.Of]) && n.Z > .6f && middle.Z < form.Belt + .05f && middle.X > form.HoodBack && middle.X < form.HoodFront && MathF.Abs(middle.Y) < form.HoodSide;
            if (hood)
            {
                low = -1;
                if (faces[p.Of].Stuff == Stuff.Paint) Add(p.At, p, Stuff.Engine);          // the same corners as the panels around it, so there is no gap
                Add(p.At.Select(i => Copy(i, i, Part.Hood)).ToList(), p, faces[p.Of].Stuff);
                continue;
            }
            foreach (int i in p.At) partOf[i] = part;
            low = part == Part.Body && trims[piece[p.Of]] == Trim.None && faces[p.Of].Stuff is Stuff.Paint or Stuff.Dark && middle.X > form.FrontAxle + form.WheelRadius * .8f && MathF.Abs(middle.Y) > form.Width * .3f && middle.Z < form.Belt * .53f ? (sbyte)(middle.Y > 0 ? 0 : 1) : (sbyte)-1;
            Add(p.At, p, faces[p.Of].Stuff);
        }
        int Copy(int key, int of, Part part)
        {
            if (lifted.TryGetValue(key, out int i)) return i;
            rest.Add(rest[of]);
            partOf.Add(part);
            return lifted[key] = rest.Count - 1;
        }
        void Add(List<int> at, Polygon p, Stuff made)
        {
            // cuts off the best shaped triangle, until only one is left. Corners in the middle of a straight side stay, because the neighbor has them too
            var left = Enumerable.Range(0, at.Count).ToList();
            while (left.Count >= 3)
            {
                int best = 0;
                float most = float.MinValue;
                for (int k = 0; k < left.Count; k++)
                {
                    float good = Good(k);
                    // what stays must not be flat, or its triangles are left out and there is a hole
                    if (left.Count > 3 && Flat(k)) good = -1;
                    if (good > most) (most, best) = (good, k);
                }
                int a = left[(best + left.Count - 1) % left.Count], b = left[best], c = left[(best + 1) % left.Count];
                left.RemoveAt(best);
                if (most < 1e-5f) continue;
                corners.AddRange([at[a], at[b], at[c]]);
                normals.AddRange([p.Normals[a], p.Normals[b], p.Normals[c]]);
                source.Add(p.Of);
                pieces.Add(piece[p.Of]);
                stuff.Add(made);
                skirt.Add(low);
            }

            // without this corner, are all others in one line?
            bool Flat(int without)
            {
                var others = left.Where((_, k) => k != without).Select(k => rest[at[k]]).ToArray();
                var far = others.MaxBy(o => Vector3.DistanceSquared(o, others[0])) - others[0];
                return others.All(o => Vector3.Cross(o - others[0], far).Length() < 1e-5f * far.LengthSquared());
            }

            // height by length of the triangle at this corner
            float Good(int k)
            {
                Vector3 x = rest[at[left[(k + left.Count - 1) % left.Count]]], y = rest[at[left[k]]], z = rest[at[left[(k + 1) % left.Count]]];
                float longest = Math.Max(Vector3.DistanceSquared(x, y), Math.Max(Vector3.DistanceSquared(y, z), Vector3.DistanceSquared(z, x)));
                return Vector3.Cross(y - x, z - x).Length() / Math.Max(longest, 1e-12f);
            }
        }

        (Rest, PartOf, Corners, Source, Piece, StuffOf) = (rest.ToArray(), partOf.ToArray(), corners.ToArray(), source.ToArray(), pieces.ToArray(), stuff.ToArray());
        _has = Corners.Select(i => PartOf[i]).ToHashSet();
        Arches = Enumerable.Range(0, 4).Select(k =>
        {
            var hub = new Vector3(k < 2 ? form.FrontAxle : form.RearAxle, 0, form.WheelRadius);
            float side = k % 2 == 0 ? 1 : -1;
            float Away(int i) => Vector3.Distance(Rest[i] with { Y = 0 }, hub) - form.WheelRadius;
            return Enumerable.Range(0, Rest.Length).Where(i => PartOf[i] == Part.Body && Rest[i].Z > form.WheelRadius && Rest[i].Y * side > form.WheelSide && Away(i) is > -.02f and < .14f).ToArray();
        }).ToArray();
        Normals = normals.Select(Vector3.Normalize).ToArray();
        Skirt = skirt.ToArray();
        TrimOf = Array.ConvertAll(Piece, p => trims[p]);
        Lamps = Of(Stuff.Lamp);
        Panes = Of(Stuff.Glass);
        (int, int[])[] Of(Stuff what) => Enumerable.Range(0, Triangles).Where(t => StuffOf[t] == what).GroupBy(t => Piece[t]).Select(g => (g.Key, g.ToArray())).ToArray();
        Lift = Array.ConvertAll(Source, i => faces[i].Lift);
        FaceNormals = new Vector3[Triangles];
        Out = new Vector3[Rest.Length];
        AroundFrom = new int[Rest.Length + 1];
        for (int t = 0; t < Triangles; t++)
        {
            int a = Corners[t * 3], b = Corners[t * 3 + 1], c = Corners[t * 3 + 2];
            var across = Vector3.Cross(Rest[b] - Rest[a], Rest[c] - Rest[a]);
            FaceNormals[t] = Vector3.Normalize(across);
            for (int k = 0; k < 3; k++) { Out[Corners[t * 3 + k]] += across; AroundFrom[Corners[t * 3 + k] + 1]++; }
        }
        for (int i = 0; i < Rest.Length; i++) { AroundFrom[i + 1] += AroundFrom[i]; Out[i] = Out[i] == default ? Vector3.UnitZ : Vector3.Normalize(Out[i]); }
        Around = new int[Corners.Length];
        var next = AroundFrom[..^1];
        for (int c = 0; c < Corners.Length; c++) Around[next[Corners[c]]++] = c / 3;

        // ---- edges
        var sides = new Dictionary<(int, int), (int Left, int Right)>();
        for (int t = 0; t < Triangles; t++)
            for (int k = 0; k < 3; k++)
            {
                int a = Corners[t * 3 + k], b = Corners[t * 3 + (k + 1) % 3];
                var key = (Math.Min(a, b), Math.Max(a, b));
                sides[key] = sides.TryGetValue(key, out var s) ? (s.Left, t) : (t, -1);
            }
        var drawn = new Dictionary<(int, int), int>();
        foreach (var (a, b, l) in segments)
        {
            if (a == b) continue;
            drawn[(Math.Min(a, b), Math.Max(a, b))] = l;
            if (lifted.TryGetValue(a, out int c) && lifted.TryGetValue(b, out int d)) drawn[(Math.Min(c, d), Math.Max(c, d))] = l;
        }
        Edges = sides.Select(s => new Edge(s.Key.Item1, s.Key.Item2, s.Value.Left, s.Value.Right, drawn.GetValueOrDefault(s.Key, -1))).ToArray();
    }

    /// <summary>The triangles of a flat panel are long and thin. Their pieces within one square of the grid become one polygon again.</summary>
    static List<Polygon> Join(List<Polygon> polygons, Face[] faces, List<Vector3> rest, float cell)
    {
        var all = new List<Polygon>();
        foreach (var g in polygons.GroupBy(p =>
        {
            var f = faces[p.Of];
            var n = Vector3.Normalize(Vector3.Cross(f.B - f.A, f.C - f.A));
            var m = p.At.Aggregate(Vector3.Zero, (s, i) => s + rest[i]) / p.At.Count;
            bool flat = Vector3.Dot(p.Normals[0], n) > .9999f && p.Normals.All(x => Vector3.Dot(x, p.Normals[0]) > .9999f);
            return ((int)MathF.Round(n.X * 500), (int)MathF.Round(n.Y * 500), (int)MathF.Round(n.Z * 500), f.Color, (int)MathF.Floor(m.X / cell), (int)MathF.Floor(m.Y / cell), (int)MathF.Floor((m.Z - .013f) / cell), flat ? -1 : p.Of);
        }))
        {
            var some = g.ToList();
            for (int i = 0; i < some.Count; i++)
                for (int k = i + 1; k < some.Count; k++)
                    if (some[i].With(some[k], rest)) { some.RemoveAt(k); k = i; }
            all.AddRange(some);
        }
        return all;
    }

    /// <summary>Takes out the corners in the middle of a straight side, which the long triangles have left there, from all polygons that have them.</summary>
    static void Simplify(List<Polygon> polygons, List<(int A, int B, int Line)> segments, List<Vector3> rest)
    {
        var with = new List<Polygon>[rest.Count];
        foreach (var p in polygons) foreach (int i in p.At) (with[i] ??= []).Add(p);
        var lines = new List<int>[rest.Count];
        for (int i = 0; i < segments.Count; i++) { (lines[segments[i].A] ??= []).Add(i); (lines[segments[i].B] ??= []).Add(i); }
        for (int v = 0; v < rest.Count; v++)
        {
            if (with[v] == null || with[v].Count > 2 || with[v].Any(p => p.At.Count < 4)) continue;
            var ends = with[v].Select(p => { int k = p.At.IndexOf(v); int a = p.At[(k + p.At.Count - 1) % p.At.Count], b = p.At[(k + 1) % p.At.Count]; return (A: Math.Min(a, b), B: Math.Max(a, b)); }).Distinct().ToArray();
            if (ends.Length != 1) continue;
            var (from, to) = ends[0];
            if (Vector3.Cross(rest[v] - rest[from], rest[to] - rest[v]).Length() > 1e-5f * Vector3.Distance(rest[from], rest[to]) || Vector3.Dot(rest[v] - rest[from], rest[to] - rest[v]) <= 0) continue;
            if (lines[v] is { } on)
            {
                if (on.Count != 2 || segments[on[0]].Line != segments[on[1]].Line) continue;
                int Other(int s) => segments[s].A == v ? segments[s].B : segments[s].A;
                int a = Other(on[0]), b = Other(on[1]);
                if (Math.Min(a, b) != from || Math.Max(a, b) != to) continue;
                segments[on[0]] = (a, b, segments[on[0]].Line);
                segments[on[1]] = (v, v, -1);
                lines[b].Remove(on[1]);
                lines[b].Add(on[0]);
            }
            foreach (var p in with[v]) { int k = p.At.IndexOf(v); p.At.RemoveAt(k); p.Normals.RemoveAt(k); }
        }
    }

    Part Recognize(Stuff stuff, Vector3 middle, Vector3 size)
    {
        if (stuff == Stuff.Bumper && size.Y > Form.Width * .8f && size.Z < .35f && size.X < .5f) return middle.X > 0 ? Part.FrontBumper : Part.RearBumper;
        if (stuff == Stuff.Metal && middle.Z < .4f && middle.X < -Form.Length * .4f && size.Y < .2f) return Part.Pipe;
        // those of the sports car stand half outside, with their middle right at the side
        if (MathF.Abs(middle.Y) > Form.Width / 2 - .005f && middle.Z > Form.Belt - .05f && size.X < .3f && size.Z < .35f) return middle.Y > 0 ? Part.LeftMirror : Part.RightMirror;
        if (stuff == Stuff.Other && size.X > .4f && MathF.Abs(size.X - size.Y) < .01f && MathF.Abs(size.X - size.Z) < .01f) return Part.Box;
        return Part.Body;
    }

    Trim Loosely(Stuff stuff, Vector3 middle, Vector3 size)
    {
        var f = Form;
        bool left = middle.Y > 0, side = MathF.Abs(middle.Y) > f.Width * .44f && size.Y < .15f, end = MathF.Abs(middle.X) > f.Length * .42f;
        if (stuff == Stuff.Lamp || stuff == Stuff.Glass || stuff == Stuff.Glint) return Trim.None;
        if (side && size.X is > 1.1f and < 1.9f && size.Z < .36f && middle.Z < f.Belt * .8f) return left ? Trim.LeftStrip : Trim.RightStrip;
        if (side && size.X is > .7f and < 1.1f && size.Z is > .3f and < .6f)
        {
            if (MathF.Abs(middle.X - f.FrontAxle) < .1f) return left ? Trim.FrontLeftLip : Trim.FrontRightLip;
            if (MathF.Abs(middle.X - f.RearAxle) < .1f) return left ? Trim.RearLeftLip : Trim.RearRightLip;
        }
        if (stuff == Stuff.Other && end && size.X < .1f && size.Y is > .25f and < .5f && size.Z is > .1f and < .22f) return middle.X > 0 ? Trim.FrontPlate : Trim.RearPlate;
        if (middle.X > f.Length * .42f && size.X < .05f && size.Y is > .28f and < 1 && size.Z < .035f) return Trim.Grille;
        if (stuff == Stuff.Paint && middle.X < -f.Length * .42f && middle.Z > f.Belt && size.X < .4f && size.Z < .25f && (size.Y > f.Width * .8f || size.Y < .1f)) return Trim.Wing;
        return Trim.None;
    }

    IEnumerable<float> Planes(int axis)
    {
        float most = axis == 0 ? Form.Length / 2 + .3f : axis == 1 ? Form.Width / 2 + .3f : Form.Roof + .2f;
        var all = new SortedSet<float>();
        for (int i = (int)(-most / Cell); i <= most / Cell; i++) all.Add(i * Cell + (axis == 2 ? .013f : 0));
        void Exactly(float at) { all.RemoveWhere(x => MathF.Abs(x - at) < Cell * .3f); all.Add(at); }
        if (axis == 0) { Exactly(Form.HoodBack); Exactly(Form.HoodFront); }
        if (axis == 1) { Exactly(Form.HoodSide); Exactly(-Form.HoodSide); }
        return all;
    }

    /// <summary>A part of a triangle of the model.</summary>
    sealed class Polygon(int of, List<int> at, List<Vector3> normals)
    {
        public readonly int Of = of;
        public List<int> At = at;
        public List<Vector3> Normals = normals;

        /// <summary>Takes in another one that shares a side, when together they have no dent.</summary>
        public bool With(Polygon other, List<Vector3> rest)
        {
            for (int i = 0; i < At.Count; i++)
            {
                int a = At[i], b = At[(i + 1) % At.Count], k = other.At.IndexOf(b);
                if (k < 0 || other.At[(k + 1) % other.At.Count] != a) continue;
                List<int> at = [];
                List<Vector3> normals = [];
                for (int m = 0; m < At.Count; m++) { at.Add(At[(i + 1 + m) % At.Count]); normals.Add(Normals[(i + 1 + m) % At.Count]); }
                for (int m = 2; m < other.At.Count; m++) { at.Add(other.At[(k + m) % other.At.Count]); normals.Add(other.Normals[(k + m) % other.At.Count]); }
                for (int m = 0; m < at.Count && at.Count > 3; m++)                    // where they shared more than one side
                {
                    if (at[(m + at.Count - 1) % at.Count] != at[(m + 1) % at.Count]) continue;
                    int next = (m + 1) % at.Count;
                    foreach (int gone in new[] { Math.Max(m, next), Math.Min(m, next) }) { at.RemoveAt(gone); normals.RemoveAt(gone); }
                    m = -1;
                }
                if (at.Distinct().Count() < at.Count) return false;
                for (int m = 0; m < at.Count; m++)
                {
                    Vector3 p = rest[at[m]], q = rest[at[(m + 1) % at.Count]], r = rest[at[(m + 2) % at.Count]];
                    if (Vector3.Dot(Vector3.Cross(q - p, r - q), normals[0]) < -1e-7f) return false;
                }
                (At, Normals) = (at, normals);
                return true;
            }
            return false;
        }

        /// <summary>Keeps what is below the plane and returns what is above, or null when all of it is on one side.</summary>
        public Polygon? Split(List<Vector3> rest, int axis, float at, Func<int, int, int, float, int> cut)
        {
            bool below = false, above = false;
            foreach (int i in At) { below |= rest[i][axis] < at; above |= rest[i][axis] > at; }
            if (!below || !above) return null;
            List<int> low = [], high = [];
            List<Vector3> lowN = [], highN = [];
            for (int k = 0; k < At.Count; k++)
            {
                int a = At[k], b = At[(k + 1) % At.Count];
                float p = rest[a][axis] - at, q = rest[b][axis] - at;
                if (p <= 0) { low.Add(a); lowN.Add(Normals[k]); }
                if (p >= 0) { high.Add(a); highN.Add(Normals[k]); }
                if (p * q >= 0) continue;
                int m = cut(a, b, axis, at);
                var n = Vector3.Lerp(Normals[k], Normals[(k + 1) % At.Count], p / (p - q));
                low.Add(m); lowN.Add(n);
                high.Add(m); highN.Add(n);
            }
            (At, Normals) = (low, lowN);
            return new(Of, high, highN);
        }
    }
}
