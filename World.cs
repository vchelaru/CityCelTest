using System.Numerics;
using CarPhysics;
using CityGen;

namespace CityCelTest;

/// <summary>The solid parts of the region: carries and stops the car, and keeps buildings out from between the camera and the car. No graphics.</summary>
public sealed class World : IWorld
{
    const float Cell = 8, Widest = 1.5f;                             // no wheel or circle of a car is bigger than this
    readonly GroundMap _ground;
    readonly struct Box(Rect r) { public readonly Vector2 Min = new((float)r.X0, (float)r.Y0), Max = new((float)r.X1, (float)r.Y1); }
    readonly record struct Wall(Vector2 A, Vector2 B, float Half);
    readonly Box[] _solids, _buildings;
    readonly Wall[] _walls;                                          // rails, barriers and the ends of the world
    readonly Dictionary<(int, int), (int[] Solids, int[] Walls)> _cells = new();

    readonly Terrain? _terrain;

    /// <summary>terrain: ramps, hills and bridges on top of the region's level ground.</summary>
    public World(Region region, Terrain? terrain = null)
    {
        (_ground, _terrain) = (region.Ground, terrain);
        _solids = region.All.SelectMany(l => l.Pieces).SelectMany(p => p.Solids()).Select(r => new Box(r)).ToArray();
        _buildings = region.All.SelectMany(l => l.Pieces).Where(p => Catalog.IsBuilding(p.Name)).Select(p => new Box(p.ToWorld(Catalog.Walls(p.Name)))).ToArray();

        var walls = new List<Wall>();
        static Vector2 V((double X, double Y) p) => new((float)p.X, (float)p.Y);
        foreach (var t in region.Land.Rails)
        {
            int n = Math.Max((int)Math.Ceiling((t.S1 - t.S0) / 4), 1);
            Vector2 At(double f) => V(t.Line.At(t.S0 + (t.S1 - t.S0) * f, t.Off0 + (t.Off1 - t.Off0) * f));
            for (int k = 0; k < n; k++) walls.Add(new(At((double)k / n), At((k + 1.0) / n), (float)t.Half));
        }
        // each town ends behind its outermost trees, except between the rails of a freeway
        foreach (var hub in region.Hubs.Where(h => h.Start == null))
        {
            var e = hub.Bounds.Grow(10);
            var c = new[] { (e.X0, e.Y0), (e.X1, e.Y0), (e.X1, e.Y1), (e.X0, e.Y1) };
            for (int k = 0; k < 4; k++)
            {
                Vector2 a = V(c[k]), b = V(c[(k + 1) % 4]);
                int n = (int)Vector2.Distance(a, b);
                for (int i = 0; i < n; i++)
                {
                    Vector2 p = Vector2.Lerp(a, b, (float)i / n), q = Vector2.Lerp(a, b, (i + 1f) / n), m = (p + q) / 2;
                    if (!region.Freeways.Any(f => f.Line.Locate(m.X, m.Y, out double s, out double off) && Math.Abs(off) < FreewayShape.RailAt(Math.Min(s, f.Line.Length - s)))) walls.Add(new(p, q, .05f));
                }
            }
        }
        _walls = walls.ToArray();

        var lists = new Dictionary<(int, int), (List<int> Solids, List<int> Walls)>();
        void Enter(Vector2 min, Vector2 max, int index, bool wall)
        {
            for (int x = Index(min.X - Widest); x <= Index(max.X + Widest); x++)
                for (int y = Index(min.Y - Widest); y <= Index(max.Y + Widest); y++)
                {
                    if (!lists.TryGetValue((x, y), out var l)) lists[(x, y)] = l = (new(), new());
                    (wall ? l.Walls : l.Solids).Add(index);
                }
        }
        for (int i = 0; i < _solids.Length; i++) Enter(_solids[i].Min, _solids[i].Max, i, false);
        for (int i = 0; i < _walls.Length; i++) Enter(Vector2.Min(_walls[i].A, _walls[i].B), Vector2.Max(_walls[i].A, _walls[i].B), i, true);
        foreach (var (key, l) in lists) _cells[key] = (l.Solids.ToArray(), l.Walls.ToArray());
    }

    static int Index(float v) => (int)MathF.Floor(v / Cell);

    public (float Height, Surface Surface) GroundAt(Vector2 p) =>
        _ground.IsRoad(p.X, p.Y) ? (0, Surface.Road) : (GroundMap.Curb, _ground.IsWalk(p.X, p.Y) ? Surface.Sidewalk : Surface.Grass);

    public GroundPoint GroundAt(Vector2 p, float below)
    {
        var (height, surface) = GroundAt(p);
        return _terrain?.Under(p, below) is { } t && t.Height >= height ? new(t.Height, Surface.Road, t.Slope) : new(height, surface);
    }

    public Vector2 PushOut(Vector2 center, float radius, float height)
    {
        var push = PushOut(center, radius);
        return _terrain == null ? push : push + _terrain.PushOut(center + push, radius, height);
    }

    public Vector2 PushOut(Vector2 center, float radius)
    {
        if (!_cells.TryGetValue((Index(center.X), Index(center.Y)), out var near)) return Vector2.Zero;
        var at = center;
        foreach (int i in near.Solids)
        {
            ref readonly var b = ref _solids[i];
            if (at.X < b.Min.X - radius || at.X > b.Max.X + radius || at.Y < b.Min.Y - radius || at.Y > b.Max.Y + radius) continue;
            var close = Vector2.Clamp(at, b.Min, b.Max);
            var d = at - close;
            float length = d.Length();
            if (length >= radius) continue;
            if (length > 1e-5f) at = close + d / length * radius;
            else
            {
                // the middle is inside: leave by the nearest side
                float left = at.X - b.Min.X, right = b.Max.X - at.X, down = at.Y - b.Min.Y, up = b.Max.Y - at.Y, least = Math.Min(Math.Min(left, right), Math.Min(down, up));
                at = least == left ? new(b.Min.X - radius, at.Y) : least == right ? new(b.Max.X + radius, at.Y) : least == down ? new(at.X, b.Min.Y - radius) : new(at.X, b.Max.Y + radius);
            }
        }
        foreach (int i in near.Walls)
        {
            ref readonly var w = ref _walls[i];
            var along = w.B - w.A;
            var close = w.A + along * Math.Clamp(Vector2.Dot(at - w.A, along) / Math.Max(along.LengthSquared(), 1e-6f), 0, 1);
            var d = at - close;
            float length = d.Length(), reach = radius + w.Half;
            if (length < reach && length > 1e-5f) at = close + d / length * reach;
        }
        return at - center;
    }

    /// <summary>How far one can go from a toward b before coming within margin of a building, as a share of the way.</summary>
    public float Sight(Vector2 a, Vector2 b, float margin)
    {
        float best = 1;
        var d = b - a;
        foreach (ref readonly var w in _buildings.AsSpan())
        {
            float t0 = 0, t1 = best;
            if (Slab(a.X, d.X, w.Min.X - margin, w.Max.X + margin, ref t0, ref t1) && Slab(a.Y, d.Y, w.Min.Y - margin, w.Max.Y + margin, ref t0, ref t1)) best = t0;
        }
        return best;

        static bool Slab(float p, float v, float lo, float hi, ref float t0, ref float t1)
        {
            if (MathF.Abs(v) < 1e-6f) return p > lo && p < hi;
            float a = (lo - p) / v, b = (hi - p) / v;
            if (a > b) (a, b) = (b, a);
            (t0, t1) = (Math.Max(t0, a), Math.Min(t1, b));
            return t0 < t1;
        }
    }
}
