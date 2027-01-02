using System.Numerics;
using Stories;

namespace CityCelTest;

/// <summary>
/// The circle of a spot as paint on the ground: small squares that follow every slope and curb, cut where the ground breaks off or is water, and a low rim that stands on its edge.
/// It begins at the spot and goes on from there to what a car could drive to, so it never jumps to a deck above or a street below. Counted from the spot. No graphics.
/// </summary>
public sealed class SpotMesh
{
    public const float Rise = 1;                          // height of the rim
    const float Smallest = .04f, Even = .008f;            // m: squares are split down to this size, where the ground is off by more than that
    const float Edge = .25f;                              // m along the rim

    /// <summary>xyz, and w: below 0 on the ground, or how far up the rim, from 0 to 1.</summary>
    public readonly List<Vector4> Vertices = new();
    public readonly List<int> Index = new();
    /// <summary>How many of Index are paint on the ground. The rim comes after them.</summary>
    public int Ground { get; private set; }
    readonly Spot _spot;
    readonly World _world;                                // counted from the spot
    readonly float _cell;
    readonly int _n;
    readonly float[] _floor;                              // at the corners of a grid; NaN: a car doesn't get there from the spot
    /// <summary>Of the paint and the rim, see SpotFit. The ground is known as far as the radius of the spot, where a car counts as there.</summary>
    public readonly float Radius;

    public SpotMesh(World world, Spot spot, float? radius = null)
    {
        (_spot, _world, Radius) = (spot, (World)world.From(spot.Place), radius ?? SpotFit.Radius(world.Region, spot));
        _cell = Math.Max(.5f, spot.Radius / 24);
        _n = (int)MathF.Ceiling((spot.Radius + Story.Around) / _cell) + 1;
        _floor = new float[(2 * _n + 1) * (2 * _n + 1)];
        Array.Fill(_floor, float.NaN);
    }

    ref float At(int i, int j) => ref _floor[(j + _n) * (2 * _n + 1) + i + _n];

    /// <summary>The ground a little way off from a point where it is this high, or NaN when a car can't go on there.</summary>
    float Next(Vector2 p, float from, float way)
    {
        float room = .3f + .7f * way, z = _world.GroundAt(p, from + room).Height;
        return MathF.Abs(z - from) > room || _world.Wet(p) && z <= _world.GroundAt(p).Height + .01f ? float.NaN : z;
    }

    /// <summary>Makes it bit by bit, so that no frame has to wait for all of it.</summary>
    public IEnumerable<bool> Steps()
    {
        var next = new Queue<(int, int)>();
        At(0, 0) = _world.FloorAt(Vector2.Zero, _spot.Deck);
        next.Enqueue((0, 0));
        while (next.TryDequeue(out var at))
        {
            var (i, j) = at;
            foreach (var (u, v) in new[] { (i + 1, j), (i - 1, j), (i, j + 1), (i, j - 1) })
            {
                if (Math.Abs(u) > _n || Math.Abs(v) > _n || !float.IsNaN(At(u, v))) continue;
                float z = Next(new Vector2(u, v) * _cell, At(i, j), _cell);
                if (float.IsNaN(z)) continue;
                At(u, v) = z;
                next.Enqueue((u, v));
            }
            yield return false;
        }
        for (int i = -_n; i < _n; i++)
            for (int j = -_n; j < _n; j++)
            {
                if (Beside(i, j) is var z && !float.IsNaN(z)) Square(new Vector2(i, j) * _cell, _cell, z);
                yield return false;
            }
        Ground = Index.Count;
        int around = (int)MathF.Ceiling(MathF.Tau * Radius / Edge);
        Vector3? last = null;
        for (int k = 0; k <= around; k++)
        {
            var (y, x) = MathF.SinCos(k * MathF.Tau / around);
            var p = new Vector2(x, y) * Radius;
            Vector3? here = Floor(p) is { } z ? new(p, z) : null;
            if (last is { } a && here is { } b && MathF.Abs(a.Z - b.Z) < .5f)
                Quad(new(a, 0), new(b, 0), new(b.X, b.Y, b.Z + Rise, 1), new(a.X, a.Y, a.Z + Rise, 1));
            last = here;
            yield return false;
        }
    }

    /// <summary>How high it lies at a point counted from the spot, also a little outside of the circle. Null where a car doesn't get to from the spot.</summary>
    public float? Floor(Vector2 p)
    {
        int i = (int)MathF.Floor(p.X / _cell), j = (int)MathF.Floor(p.Y / _cell);
        if (i < -_n || j < -_n || i >= _n || j >= _n || Beside(i, j) is var near && float.IsNaN(near)) return null;
        float z = Next(p, near, _cell);
        return float.IsNaN(z) ? null : z;
    }

    /// <summary>About how high the ground is in a square of the grid.</summary>
    float Beside(int i, int j)
    {
        float sum = 0;
        int count = 0;
        foreach (float z in (ReadOnlySpan<float>)[At(i, j), At(i + 1, j), At(i, j + 1), At(i + 1, j + 1)])
            if (!float.IsNaN(z)) (sum, count) = (sum + z, count + 1);
        return sum / count;                               // NaN without any
    }

    void Square(Vector2 at, float size, float near)
    {
        if (Vector2.Clamp(Vector2.Zero, at, at + new Vector2(size)).Length() > Radius) return;
        Span<float> z = stackalloc float[9];
        bool whole = true;
        for (int k = 0; k < 9; k++)
        {
            z[k] = Next(at + new Vector2(k % 3, k / 3) * (size / 2), near, _cell);
            whole &= !float.IsNaN(z[k]);
        }
        bool even = whole;
        for (int k = 0; k < 9 && even; k++)
        {
            float u = k % 3 / 2f, v = k / 3 / 2f;
            even = MathF.Abs(z[k] - float.Lerp(float.Lerp(z[0], z[2], u), float.Lerp(z[6], z[8], u), v)) < Even;
        }
        if (!even && size > Smallest)
        {
            for (int k = 0; k < 4; k++) Square(at + new Vector2(k % 2, k / 2) * (size / 2), size / 2, near);
            return;
        }
        if (whole) Quad(new(at, z[0], -1), new(at.X + size, at.Y, z[2], -1), new(at.X + size, at.Y + size, z[8], -1), new(at.X, at.Y + size, z[6], -1));
    }

    void Quad(Vector4 a, Vector4 b, Vector4 c, Vector4 d)
    {
        int o = Vertices.Count;
        Vertices.Add(a); Vertices.Add(b); Vertices.Add(c); Vertices.Add(d);
        foreach (int k in (ReadOnlySpan<int>)[0, 1, 2, 0, 2, 3]) Index.Add(o + k);
    }
}
