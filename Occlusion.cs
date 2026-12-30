using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;
using Microsoft.Xna.Framework;
using Four = System.Runtime.Intrinsics.Vector128<float>;

namespace CityCelTest;

/// <summary>
/// Finds what stands completely behind walls. The large walls of the models in view, which are real faces of them, are drawn into a small picture
/// of depths, on the processor. A cell counts as covered only where walls cover all of it, so nothing that could be seen is ever left out.
/// </summary>
sealed class Occlusion
{
    const int Wide = 320;                                        // cells across the view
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
    readonly Four[] _across = new Four[4], _down = new Four[4], _begin = new Four[4], _from = new Four[4], _room = new Four[4];      // four edges in each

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
        if (high != _high) _near = new float[Wide * (_high = high)];
        else Array.Clear(_near);
        float up = new Vector3(viewProjection.M12, viewProjection.M22, viewProjection.M32).Length() * _high / 2;
        _cells = up * up;
    }

    /// <summary>Draws the walls of a copy that face the eye.</summary>
    [MethodImpl(Fast)]
    public void Add(CelModel.Wall[] walls, in Copy copy)
    {
        const float least = 16;                                  // cells
        var turn = copy.Turn;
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
        // 1 / distance is a plane on the screen: taken from the three corners that span the most
        Vector3 p = _corners[0].XYZ(), q = default, r = default;
        float most = 0;
        for (int i = 1; i + 1 < n; i++)
        {
            Vector3 s = _corners[i].XYZ(), t = _corners[i + 1].XYZ();
            float a = (s.X - p.X) * (t.Y - p.Y) - (s.Y - p.Y) * (t.X - p.X);
            if (MathF.Abs(a) > MathF.Abs(most)) (most, q, r) = (a, s, t);
        }
        if (MathF.Abs(most) < 1) return;
        float dx = ((q.Z - p.Z) * (r.Y - p.Y) - (r.Z - p.Z) * (q.Y - p.Y)) / most, dy = ((r.Z - p.Z) * (q.X - p.X) - (q.Z - p.Z) * (r.X - p.X)) / most;
        float least = p.Z - p.X * dx - p.Y * dy - (MathF.Abs(dx) + MathF.Abs(dy)) / 2;       // at the farthest corner of a cell
        float sign = MathF.Sign(area);

        // the edges, four at a time. Inside: across * x + down * y + rest >= 0. One that only fills up the four is 0 everywhere, so all is inside
        int fours = (n + 3) / 4;
        Span<Four> across = _across, down = _down, begin = _begin, from = _from, room = _room;
        for (int k = 0; k < fours; k++) (across[k], down[k], begin[k], from[k], room[k]) = (Four.Zero, Four.Zero, Four.Zero, Four.Zero, Four.Zero);
        for (int i = 0; i < n; i++)
        {
            Four a = _corners[i], b = _corners[i + 1 == n ? 0 : i + 1];
            float ex = -(b.GetElement(1) - a.GetElement(1)) * sign, ey = (b.GetElement(0) - a.GetElement(0)) * sign;
            int k = i / 4, at = i % 4;
            across[k] = across[k].WithElement(at, ex);
            down[k] = down[k].WithElement(at, ey);
            begin[k] = begin[k].WithElement(at, ex * -a.GetElement(0));
            from[k] = from[k].WithElement(at, a.GetElement(1));
            room[k] = room[k].WithElement(at, _inner[i] ? 0 : (MathF.Abs(ex) + MathF.Abs(ey)) / 2);
        }
        var steps = Vector128.Create(0f, 1, 2, 3) * dx;
        Four wide = Vector128.Create((float)Wide), little = Vector128.Create(1e-6f);
        ref float cells = ref MemoryMarshal.GetArrayDataReference(_near);
        for (int y = Math.Max((int)top, 0); y < Math.Min((int)bottom + 1, _high); y++)
        {
            float middle = y + .5f;
            Four lefts = Four.Zero, rights = wide, outside = Four.Zero;
            for (int k = 0; k < fours; k++)
            {
                Four inside = begin[k] + down[k] * (Vector128.Create(middle) - from[k]) - room[k], ends = -inside / across[k];
                Four rises = Vector128.GreaterThan(across[k], little), falls = Vector128.LessThan(across[k], -little);
                lefts = Vector128.Max(lefts, ends & rises);                                  // 0 for the others
                rights = Vector128.Min(rights, Vector128.ConditionalSelect(falls, ends, wide));
                outside |= Vector128.AndNot(Vector128.LessThan(inside, Four.Zero), rises | falls);
            }
            if (outside.AsUInt32() != Vector128<uint>.Zero) continue;
            lefts = Vector128.Max(lefts, Vector128.Shuffle(lefts, Vector128.Create(2, 3, 0, 1)));
            rights = Vector128.Min(rights, Vector128.Shuffle(rights, Vector128.Create(2, 3, 0, 1)));
            float left = Math.Max(lefts.GetElement(0), lefts.GetElement(1)), right = Math.Min(rights.GetElement(0), rights.GetElement(1));
            int x = (int)MathF.Ceiling(left - .5f), end = Math.Min((int)MathF.Floor(right - .5f) + 1, Wide);          // cells whose middle lies between
            if (x >= end) continue;
            _covered += end - x;
            ref float row = ref Unsafe.Add(ref cells, y * Wide);
            float first = least + middle * dy;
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
        var c = all.Of(middle);
        float ahead = c.GetElement(3);
        // most of what is in view is found out by the cell in its middle
        if (ahead < Start) return false;
        int column = (int)((c.GetElement(0) / ahead + 1) * Wide / 2), line = (int)((1 - c.GetElement(1) / ahead) * _high / 2);
        if (column >= 0 && column < Wide && line >= 0 && line < _high && _near[line * Wide + column] * ahead < 1) return false;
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
}

static class FourNumbers
{
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Vector3 XYZ(this Four v) => new(v.GetElement(0), v.GetElement(1), v.GetElement(2));
}
