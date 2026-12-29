using System.Numerics;
using System.Runtime.CompilerServices;
using Microsoft.Xna.Framework;
using Matrix = Microsoft.Xna.Framework.Matrix;
using Vector2 = Microsoft.Xna.Framework.Vector2;
using Vector3 = Microsoft.Xna.Framework.Vector3;
using Vector4 = Microsoft.Xna.Framework.Vector4;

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
    Matrix _view;
    Vector3 _eye;
    int _covered;
    float _cells;                                                // that a square meter covers, a meter ahead
    Vector4[] _corners = new Vector4[16], _cut = new Vector4[16];   // on the screen: cells, and 1 / meters ahead in Z
    bool[] _inner = new bool[16], _cutInner = new bool[16];

    public void Begin(in Matrix viewProjection, Vector3 eye, float aspect)
    {
        (_view, _eye, _covered) = (viewProjection, eye, 0);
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
        turn.Translation = place;
        var all = turn * _view;
        foreach (var w in walls)
        {
            var way = from - w.Corners[0];
            float ahead = Vector3.Dot(w.Normal, way), far = way.LengthSquared();
            if (ahead <= .01f || w.Area * ahead * _cells < least * far * MathF.Sqrt(far)) continue;      // faces away, or covers few cells
            int n = w.Corners.Length;
            for (int i = 0; i < n; i++)
            {
                _corners[i] = Vector4.Transform(w.Corners[i], all);
                // where another wall in view goes on, there is no gap
                _inner[i] = w.Beside[i] >= 0 && Faces(walls[w.Beside[i]], from);
            }
            n = Cut(n);
            if (n >= 3) Fill(n);
        }
        static bool Faces(in CelModel.Wall w, Vector3 from) => Vector3.Dot(w.Normal, from - w.Corners[0]) > .01f;
    }

    /// <summary>Leaves out what is behind the eye, and puts the rest on the screen.</summary>
    [MethodImpl(Fast)]
    int Cut(int n)
    {
        int m = 0;
        for (int i = 0; i < n; i++)
        {
            Vector4 a = _corners[i], b = _corners[(i + 1) % n];
            bool ahead = a.W > Start, next = b.W > Start;
            if (ahead) (_cut[m], _cutInner[m++]) = (a, _inner[i]);
            if (ahead != next)
            {
                var at = Vector4.Lerp(a, b, (Start - a.W) / (b.W - a.W));
                (_cut[m], _cutInner[m++]) = (at, !ahead && _inner[i]);
            }
        }
        (_corners, _cut, _inner, _cutInner) = (_cut, _corners, _cutInner, _inner);
        for (int i = 0; i < m; i++)
        {
            var c = _corners[i];
            _corners[i] = new((c.X / c.W + 1) * Wide / 2, (1 - c.Y / c.W) * _high / 2, 1 / c.W, 0);
        }
        return m;
    }

    [MethodImpl(Fast)]
    void Fill(int n)
    {
        float top = float.MaxValue, bottom = float.MinValue, area = 0;
        for (int i = 0; i < n; i++)
        {
            Vector4 a = _corners[i], b = _corners[(i + 1) % n];
            (top, bottom) = (Math.Min(top, a.Y), Math.Max(bottom, a.Y));
            area += a.X * b.Y - a.Y * b.X;
        }
        if (MathF.Abs(area) < 8) return;
        // 1 / distance is a plane on the screen: taken from the three corners that span the most
        Vector4 p = _corners[0], q = default, r = default;
        float most = 0;
        for (int i = 1; i + 1 < n; i++)
        {
            float a = (_corners[i].X - p.X) * (_corners[i + 1].Y - p.Y) - (_corners[i].Y - p.Y) * (_corners[i + 1].X - p.X);
            if (MathF.Abs(a) > MathF.Abs(most)) (most, q, r) = (a, _corners[i], _corners[i + 1]);
        }
        if (MathF.Abs(most) < 1) return;
        float dx = ((q.Z - p.Z) * (r.Y - p.Y) - (r.Z - p.Z) * (q.Y - p.Y)) / most, dy = ((r.Z - p.Z) * (q.X - p.X) - (q.Z - p.Z) * (r.X - p.X)) / most;
        float least = p.Z - p.X * dx - p.Y * dy - (MathF.Abs(dx) + MathF.Abs(dy)) / 2;       // at the farthest corner of a cell
        float sign = MathF.Sign(area);
        for (int y = Math.Max((int)top, 0); y < Math.Min((int)bottom + 1, _high); y++)
        {
            float middle = y + .5f, left = 0, right = Wide;
            for (int i = 0; i < n && left < right; i++)
            {
                Vector4 a = _corners[i], b = _corners[(i + 1) % n];
                float ex = -(b.Y - a.Y) * sign, ey = (b.X - a.X) * sign;                       // inside: ex * x + ey * y + rest >= 0
                float inside = ex * -a.X + ey * (middle - a.Y) - (_inner[i] ? 0 : (MathF.Abs(ex) + MathF.Abs(ey)) / 2);
                if (ex > 1e-6f) left = Math.Max(left, -inside / ex);
                else if (ex < -1e-6f) right = Math.Min(right, -inside / ex);
                else if (inside < 0) right = -1;
            }
            int x = (int)MathF.Ceiling(left - .5f), end = Math.Min((int)MathF.Floor(right - .5f) + 1, Wide);          // cells whose middle lies between
            if (x >= end) continue;
            _covered += end - x;
            var row = _near.AsSpan(y * Wide, Wide);
            float first = least + middle * dy;
            var steps = new Vector<float>(Indices) * dx;
            for (; x + Vector<float>.Count <= end; x += Vector<float>.Count)
                System.Numerics.Vector.Max(new Vector<float>(row[x..]), new Vector<float>(first + (x + .5f) * dx) + steps).CopyTo(row[x..]);
            for (; x < end; x++) row[x] = Math.Max(row[x], first + (x + .5f) * dx);
        }
    }
    static readonly float[] Indices = Enumerable.Range(0, Vector<float>.Count).Select(i => (float)i).ToArray();

    /// <summary>Too little is covered to look for anything behind it.</summary>
    public bool Open => _covered < _near.Length / 6;

    /// <summary>Is all of a copy's box behind walls? A little nearer and larger than it is, because outlines are drawn around it and in front of it.</summary>
    [MethodImpl(Fast)]
    public bool Hides(in BoundingBox box, in Copy copy)
    {
        var turn = copy.Turn;
        turn.Translation = new(copy.Place.X, copy.Place.Y, copy.Place.Z);
        return Hides((box.Min + box.Max) / 2, (box.Max - box.Min) / 2, turn * _view);
    }

    /// <summary>The same for a box that isn't turned, which is much faster.</summary>
    [MethodImpl(Fast)]
    public bool Hides(Vector3 middle, Vector3 half) => Hides(middle, half, _view);

    [MethodImpl(Fast)]
    bool Hides(Vector3 middle, Vector3 half, in Matrix all)
    {
        var c = Vector4.Transform(middle, all);
        // most of what is in view is found out by the cell in its middle
        if (c.W < Start) return false;
        int column = (int)((c.X / c.W + 1) * Wide / 2), line = (int)((1 - c.Y / c.W) * _high / 2);
        if (column >= 0 && column < Wide && line >= 0 && line < _high && _near[line * Wide + column] * c.W < 1) return false;
        Vector4 x = new Vector4(all.M11, all.M12, all.M13, all.M14) * half.X, y = new Vector4(all.M21, all.M22, all.M23, all.M24) * half.Y, z = new Vector4(all.M31, all.M32, all.M33, all.M34) * half.Z;
        float closest = c.W - MathF.Abs(x.W) - MathF.Abs(y.W) - MathF.Abs(z.W);
        closest -= .15f + closest * .01f;
        if (closest < Start) return false;
        float left = float.MaxValue, right = float.MinValue, low = float.MaxValue, high = float.MinValue;
        for (int i = 0; i < 8; i++)
        {
            var p = c + ((i & 1) == 0 ? x : -x) + ((i & 2) == 0 ? y : -y) + ((i & 4) == 0 ? z : -z);
            float u = p.X / p.W, v = p.Y / p.W;
            (left, right, low, high) = (Math.Min(left, u), Math.Max(right, u), Math.Min(low, v), Math.Max(high, v));
        }
        int x0 = Math.Max((int)MathF.Floor((left + 1) * Wide / 2) - 1, 0), x1 = Math.Min((int)MathF.Floor((right + 1) * Wide / 2) + 2, Wide);
        int y0 = Math.Max((int)MathF.Floor((1 - high) * _high / 2) - 1, 0), y1 = Math.Min((int)MathF.Floor((1 - low) * _high / 2) + 2, _high);
        float near = 1 / closest;
        var nears = new Vector<float>(near);
        for (int r = y0; r < y1; r++)
        {
            var row = _near.AsSpan(r * Wide, Wide);
            int i = x0;
            for (; i + Vector<float>.Count <= x1; i += Vector<float>.Count) if (System.Numerics.Vector.LessThanAny(new Vector<float>(row[i..]), nears)) return false;
            for (; i < x1; i++) if (row[i] < near) return false;
        }
        return true;
    }
}
