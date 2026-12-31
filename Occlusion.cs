using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Microsoft.Xna.Framework;
#if PLAIN_FOUR
using CityCelTest.Plain;
using Four = CityCelTest.Plain.Four;
#else
using System.Runtime.Intrinsics;
using Four = System.Runtime.Intrinsics.Vector128<float>;
#endif

namespace CityCelTest;

/// <summary>
/// Finds what stands completely behind walls. The large walls of the models in view, which are real faces of them, are drawn into a small picture
/// of depths, on the processor. A cell counts as covered only where walls cover all of it, so nothing that could be seen is ever left out.
/// </summary>
sealed class Occlusion
{
    static readonly int Wide = int.Parse(Environment.GetEnvironmentVariable("OCC_WIDE") ?? "320"); static readonly float LeastCells = float.Parse(Environment.GetEnvironmentVariable("OCC_LEAST") ?? "16");                                        // cells across the view
    const float Start = .1f;                                     // meters ahead: walls are cut off there
    const MethodImplOptions Fast = MethodImplOptions.AggressiveOptimization;       // at full speed from the first frame
    int _high;
    float[] _near = Array.Empty<float>();                        // of each cell: 1 / meters ahead of the closest wall that covers it, or 0
    Rows _view;
    Vector3 _eye;
    int _covered;
    float _cells;                                                // that a square meter covers, a meter ahead
    Four[] _corners = new Four[16], _cut = new Four[16];         // on the screen: cells, and 1 / meters ahead in the third
    bool[] _inner = new bool[16], _cutInner = new bool[16];
    float[] _ahead = new float[64];                              // of each wall of the copy: how far the eye is in front of it
    float[] _left = [], _right = [];                             // where a wall begins and ends in each row

    /// <summary>A matrix by its rows, for four numbers at a time. In the order of MonoGame's own functions, so that every bit is the same.</summary>
    readonly struct Rows(in Matrix m)
    {
        public readonly Four A = Vector128.Create(m.M11, m.M12, m.M13, m.M14), B = Vector128.Create(m.M21, m.M22, m.M23, m.M24), C = Vector128.Create(m.M31, m.M32, m.M33, m.M34), D = Vector128.Create(m.M41, m.M42, m.M43, m.M44);

        /// <summary>A model that is turned and stands somewhere, in this view.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Rows(in Matrix turn, Vector3 place, in Rows view) : this(default)
        {
            A = turn.M11 * view.A + turn.M12 * view.B + turn.M13 * view.C;
            B = turn.M21 * view.A + turn.M22 * view.B + turn.M23 * view.C;
            C = turn.M31 * view.A + turn.M32 * view.B + turn.M33 * view.C;
            D = place.X * view.A + place.Y * view.B + place.Z * view.C + view.D;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Four Of(Vector3 p) => p.X * A + p.Y * B + p.Z * C + D;
    }

    public void Begin(in Matrix viewProjection, Vector3 eye, float aspect)
    {
        (_view, _eye, _covered) = (new(viewProjection), eye, 0);
        int high = Math.Max((int)MathF.Round(Wide / aspect), 1);
        if (high != _high) (_near, _left, _right) = (new float[Wide * (_high = high)], new float[high + 4], new float[high + 4]);
        else Array.Clear(_near);
        float up = new Vector3(viewProjection.M12, viewProjection.M22, viewProjection.M32).Length() * _high / 2;
        _cells = up * up;
    }

    /// <summary>Draws the walls of a copy that face the eye.</summary>
    [MethodImpl(Fast)]
    public void Add(CelModel.Wall[] walls, in Copy copy)
    {
        float least = LeastCells;                                  // cells
        var turn = copy.Turn;
        Copies++; Walls += walls.Length;
        var place = new Vector3(copy.Place.X, copy.Place.Y, copy.Place.Z);
        var from = Vector3.TransformNormal(_eye - place, Matrix.Transpose(turn));             // the eye, as the model sees it
        var all = new Rows(turn, place, _view);
        if (_ahead.Length < walls.Length) _ahead = new float[walls.Length];
        for (int k = 0; k < walls.Length; k++)
        {
            ref readonly var w = ref walls[k];
            _ahead[k] = Vector3.Dot(w.Normal, from - w.Corners[0]);
        }
        for (int k = 0; k < walls.Length; k++)
        {
            float ahead = _ahead[k];
            if (ahead <= .01f) continue;                         // faces away
            ref readonly var w = ref walls[k];
            float far = (from - w.Corners[0]).LengthSquared();
            if (w.Area * ahead * _cells < least * far * MathF.Sqrt(far)) continue;            // covers few cells
            int n = w.Corners.Length;
            bool cut = false;
            for (int i = 0; i < n; i++)
            {
                _corners[i] = all.Of(w.Corners[i]);
                cut |= !(_corners[i].GetElement(3) > Start);
                // where another wall in view goes on, there is no gap
                _inner[i] = w.Beside[i] >= 0 && _ahead[w.Beside[i]] > .01f;
            }
            if (cut) n = Cut(n);
            if (n < 3) continue;
            var size = Vector128.Create(Wide / 2f, _high / 2f, 0, 0);
            for (int i = 0; i < n; i++)
            {
                var c = _corners[i];
                float ahead1 = c.GetElement(3);
                _corners[i] = ((c / ahead1 * Vector128.Create(1f, -1, 0, 0) + Vector128.Create(1f, 1, 0, 0)) * size).WithElement(2, 1 / ahead1);
            }
            Fill(n);
        }
    }

    /// <summary>Leaves out what is behind the eye.</summary>
    [MethodImpl(Fast)]
    int Cut(int n)
    {
        int m = 0;
        for (int i = 0; i < n; i++)
        {
            Four a = _corners[i], b = _corners[(i + 1) % n];
            float from = a.GetElement(3), to = b.GetElement(3);
            bool ahead = from > Start, next = to > Start;
            if (ahead) (_cut[m], _cutInner[m++]) = (a, _inner[i]);
            if (ahead != next) (_cut[m], _cutInner[m++]) = (a + (b - a) * ((Start - from) / (to - from)), !ahead && _inner[i]);
        }
        (_corners, _cut, _inner, _cutInner) = (_cut, _corners, _cutInner, _inner);
        return m;
    }

    [MethodImpl(Fast)]
    void Fill(int n)
    {
        float top = float.MaxValue, bottom = float.MinValue, area = 0;
        for (int i = 0; i < n; i++)
        {
            Four a = _corners[i], b = _corners[i + 1 == n ? 0 : i + 1];
            (top, bottom) = (Math.Min(top, a.GetElement(1)), Math.Max(bottom, a.GetElement(1)));
            area += a.GetElement(0) * b.GetElement(1) - a.GetElement(1) * b.GetElement(0);
        }
        if (MathF.Abs(area) < 8) return;
        Fills++;
        // 1 / distance is a plane on the screen: taken from the three corners that span the most
        Vector3 p = Point(_corners[0]), q = default, r = default;
        float most = 0;
        for (int i = 1; i + 1 < n; i++)
        {
            Vector3 s = Point(_corners[i]), t = Point(_corners[i + 1]);
            float a = (s.X - p.X) * (t.Y - p.Y) - (s.Y - p.Y) * (t.X - p.X);
            if (MathF.Abs(a) > MathF.Abs(most)) (most, q, r) = (a, s, t);
        }
        if (MathF.Abs(most) < 1) return;
        float dx = ((q.Z - p.Z) * (r.Y - p.Y) - (r.Z - p.Z) * (q.Y - p.Y)) / most, dy = ((r.Z - p.Z) * (q.X - p.X) - (q.Z - p.Z) * (r.X - p.X)) / most;
        float least = p.Z - p.X * dx - p.Y * dy - (MathF.Abs(dx) + MathF.Abs(dy)) / 2;       // at the farthest corner of a cell
        float sign = MathF.Sign(area);

        int y0 = Math.Max((int)top, 0), rows = Math.Min((int)bottom + 1, _high) - y0;
        if (rows <= 0) return;
        // where each row begins and ends, edge by edge and four rows at a time. Inside an edge: ex * x + ey * y + rest >= 0
        ref float lefts = ref MemoryMarshal.GetArrayDataReference(_left);
        ref float rights = ref MemoryMarshal.GetArrayDataReference(_right);
        Array.Clear(_left, 0, rows + 3);
        Array.Fill(_right, Wide, 0, rows + 3);
        for (int i = 0; i < n; i++)
        {
            Four a = _corners[i], b = _corners[i + 1 == n ? 0 : i + 1];
            float ex = -(b.GetElement(1) - a.GetElement(1)) * sign, ey = (b.GetElement(0) - a.GetElement(0)) * sign;
            Four rest = Vector128.Create(ex * -a.GetElement(0)), room = Vector128.Create(_inner[i] ? 0 : (MathF.Abs(ex) + MathF.Abs(ey)) / 2), high = Vector128.Create(a.GetElement(1)), across = Vector128.Create(ex);
            var middles = Vector128.Create(y0 + .5f) + Vector128.Create(0f, 1, 2, 3);
            for (int k = 0; k < rows; k += 4, middles += Vector128.Create(4f))
            {
                Four inside = rest + ey * (middles - high) - room;
                ref float left = ref Unsafe.Add(ref lefts, k), right = ref Unsafe.Add(ref rights, k);
                if (ex > 1e-6f) Vector128.Max(Vector128.LoadUnsafe(ref left), -inside / across).StoreUnsafe(ref left);
                else if (ex < -1e-6f) Vector128.Min(Vector128.LoadUnsafe(ref right), -inside / across).StoreUnsafe(ref right);
                else Vector128.ConditionalSelect(Vector128.LessThan(inside, Four.Zero), Vector128.Create(-1f), Vector128.LoadUnsafe(ref right)).StoreUnsafe(ref right);
            }
        }
        var steps = Vector128.Create(0f, 1, 2, 3) * dx;
        ref float cells = ref MemoryMarshal.GetArrayDataReference(_near);
        for (int k = 0; k < rows; k++)
        {
            int y = y0 + k, x = (int)MathF.Ceiling(Unsafe.Add(ref lefts, k) - .5f), end = Math.Min((int)MathF.Floor(Unsafe.Add(ref rights, k) - .5f) + 1, Wide);          // cells whose middle lies between
            if (x >= end) continue;
            _covered += end - x;
            ref float row = ref Unsafe.Add(ref cells, y * Wide);
            float first = least + (y + .5f) * dy;
            for (; x + 4 <= end; x += 4)
            {
                ref float four = ref Unsafe.Add(ref row, x);
                Vector128.Max(Vector128.LoadUnsafe(ref four), Vector128.Create(first + (x + .5f) * dx) + steps).StoreUnsafe(ref four);
            }
            for (; x < end; x++) Unsafe.Add(ref row, x) = Math.Max(Unsafe.Add(ref row, x), first + (x + .5f) * dx);
        }
    }

    /// <summary>Too little is covered to look for anything behind it.</summary>
    public bool Open => _covered < _near.Length / 6;

    /// <summary>Is all of a copy's box behind walls? A little nearer and larger than it is, because outlines are drawn around it and in front of it.</summary>
    public bool Hides(in BoundingBox box, in Copy copy) => Hides((box.Min + box.Max) / 2, (box.Max - box.Min) / 2, copy, Vector3.Zero);

    /// <summary>middle, half: of its box, as the model sees it. shift: added to its place.</summary>
    [MethodImpl(Fast)]
    public bool Hides(Vector3 middle, Vector3 half, in Copy copy, Vector3 shift) => Hides(middle, half, new Rows(copy.Turn, new Vector3(copy.Place.X, copy.Place.Y, copy.Place.Z) + shift, _view));

    /// <summary>The same for a box that isn't turned, which is much faster.</summary>
    [MethodImpl(Fast)]
    public bool Hides(Vector3 middle, Vector3 half) => Hides(middle, half, _view);

    [MethodImpl(Fast)]
    bool Hides(Vector3 middle, Vector3 half, in Rows all)
    {
        Tests++;
        bool hides = Hides2(middle, half, all);
        if (hides) Hidden++;
        return hides;
    }
    public static int Tests, Hidden, Middle, Cells, Walls, Fills, Copies;
    [MethodImpl(Fast)]
    bool Hides2(Vector3 middle, Vector3 half, in Rows all)
    {
        var c = all.Of(middle);
        float ahead = c.GetElement(3);
        // most of what is in view is found out by the cell in its middle
        if (ahead < Start) return false;
        int column = (int)((c.GetElement(0) / ahead + 1) * Wide / 2), line = (int)((1 - c.GetElement(1) / ahead) * _high / 2);
        if (column >= 0 && column < Wide && line >= 0 && line < _high && _near[line * Wide + column] * ahead < 1) { Middle++; return false; }
        Four x = all.A * half.X, y = all.B * half.Y, z = all.C * half.Z;
        float closest = ahead - MathF.Abs(x.GetElement(3)) - MathF.Abs(y.GetElement(3)) - MathF.Abs(z.GetElement(3));
        closest -= .15f + closest * .01f;
        if (closest < Start) return false;
        // the eight corners: four, and the same four on its other side
        Four one = Vector128.Create(1f, -1, 1, -1), two = Vector128.Create(1f, 1, -1, -1);
        Four u = Vector128.Create(c.GetElement(0)) + x.GetElement(0) * one + y.GetElement(0) * two, v = Vector128.Create(c.GetElement(1)) + x.GetElement(1) * one + y.GetElement(1) * two, w = Vector128.Create(ahead) + x.GetElement(3) * one + y.GetElement(3) * two;
        Four dz = Vector128.Create(z.GetElement(3)), near = w + dz, far = w - dz;
        Four u0 = (u + Vector128.Create(z.GetElement(0))) / near, u1 = (u - Vector128.Create(z.GetElement(0))) / far, v0 = (v + Vector128.Create(z.GetElement(1))) / near, v1 = (v - Vector128.Create(z.GetElement(1))) / far;
        float left = Least(Vector128.Min(u0, u1)), right = -Least(-Vector128.Max(u0, u1)), low = Least(Vector128.Min(v0, v1)), high = -Least(-Vector128.Max(v0, v1));
        int x0 = Math.Max((int)MathF.Floor((left + 1) * Wide / 2) - 1, 0), x1 = Math.Min((int)MathF.Floor((right + 1) * Wide / 2) + 2, Wide);
        int y0 = Math.Max((int)MathF.Floor((1 - high) * _high / 2) - 1, 0), y1 = Math.Min((int)MathF.Floor((1 - low) * _high / 2) + 2, _high);
        float nearest = 1 / closest;
        Cells += (x1 - x0) * (y1 - y0);
        var nears = Vector128.Create(nearest);
        ref float cells = ref MemoryMarshal.GetArrayDataReference(_near);
        for (int r = y0; r < y1; r++)
        {
            ref float row = ref Unsafe.Add(ref cells, r * Wide);
            int i = x0;
            for (; i + 4 <= x1; i += 4) if (Vector128.LessThanAny(Vector128.LoadUnsafe(ref Unsafe.Add(ref row, i)), nears)) return false;
            for (; i < x1; i++) if (Unsafe.Add(ref row, i) < nearest) return false;
        }
        return true;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    static float Least(Four v)
    {
        v = Vector128.Min(v, Vector128.Shuffle(v, Vector128.Create(2, 3, 0, 1)));
        return Math.Min(v.GetElement(0), v.GetElement(1));
    }

    static Vector3 Point(Four v) => new(v.GetElement(0), v.GetElement(1), v.GetElement(2));
}
