using System.Numerics;
using CarPhysics;
using CityGen;

namespace CityCelTest;

/// <summary>
/// The solid parts of the region: carries and stops the car, and keeps buildings out from between the camera and the car. Points come and go
/// as floats, counted from the origin that From set. What stands here is kept in doubles, counted from 0,0. No graphics.
/// </summary>
public sealed class World : IWorld
{
    const float Cell = 8, Widest = 1.5f;                             // no wheel or circle of a car is bigger than this
    readonly GroundMap _ground;
    /// <summary>What it is made of. Null in one that counts from another point.</summary>
    public readonly Region? Region;
    readonly record struct Point(double X, double Y)
    {
        public Vector2 From(Vector2 origin) => new((float)(X - origin.X), (float)(Y - origin.Y));
    }
    readonly record struct Wall(Point A, Point B, float Half);
    readonly Rect[] _solids;
    readonly Dictionary<(int, int), Rect[]> _buildings;              // by the squares of Block meters that they reach into
    const double Block = 64;
    readonly float[] _tops;                                          // of the solids: a car above that height is past them
    readonly Wall[] _walls;                                          // rails, barriers and the ends of the world
    readonly Dictionary<(int, int), (int[] Solids, int[] Walls)> _cells = new();

    readonly Terrain[] _terrains;
    readonly IRough[] _rough;
    readonly Vector2 _origin;

    public IWorld From(Vector2 origin) => origin == _origin ? this : new World(this, origin);

    World(World same, Vector2 origin) =>
        (_ground, _solids, _buildings, _walls, _cells, _terrains, _rough, _tops, _origin) = (same._ground, same._solids, same._buildings, same._walls, same._cells, same._terrains, same._rough, same._tops, origin);

    /// <summary>terrain: ramps, hills and bridges on top of the region's ground. country: a place whose ground is uneven.</summary>
    public World(Region region, Terrain? terrain = null, Countryside? country = null)
    {
        (Region, _ground) = (region, region.Ground);
        _terrains = new[] { terrain, country?.Terrain }.OfType<Terrain>().Concat(Works.In(region).Select(w => w.Terrain)).ToArray();
        _rough = region.Hubs.Where(h => h.Relief != null).Select(h => (IRough)new HubGround(h.Relief!, _ground)).Concat(country == null ? [] : [country.Ground]).ToArray();
        // what stands under a deck ends below it
        var decks = region.Hubs.SelectMany(h => h.Decks).ToArray();
        float Top(Rect r) => decks.Select(d => d.Over((r.X0 + r.X1) / 2, (r.Y0 + r.Y1) / 2)).Where(z => z != null).Select(z => (float)(z!.Value - Deck.Thick)).DefaultIfEmpty(float.MaxValue).Min();
        _solids = region.All.SelectMany(l => l.Pieces).SelectMany(p => p.Solids()).Concat(region.Hubs.SelectMany(h => h.Piers).Select(p => p.Area)).ToArray();
        _tops = _solids.Select(Top).ToArray();
        _buildings = region.All.SelectMany(l => l.Pieces).Where(p => Catalog.IsBuilding(p.Name)).Select(p => p.ToWorld(Catalog.Walls(p.Name))).SelectMany(r => Blocks(r).Select(b => (b, r))).GroupBy(p => p.b, p => p.r).ToDictionary(g => g.Key, g => g.ToArray());

        var walls = new List<Wall>();
        foreach (var t in region.Land.Rails)
        {
            int n = Math.Max((int)Math.Ceiling((t.S1 - t.S0) / 4), 1);
            Point At(double f) => t.Line.At(t.S0 + (t.S1 - t.S0) * f, t.Off0 + (t.Off1 - t.Off0) * f) is var (x, y) ? new(x, y) : default;
            for (int k = 0; k < n; k++) walls.Add(new(At((double)k / n), At((k + 1.0) / n), (float)t.Half));
        }
        foreach (var f in region.Hubs.SelectMany(h => h.Fences).Where(f => f.Shut)) walls.Add(new(new(f.X0, f.Y0), new(f.X1, f.Y1), .08f));
        // each town ends behind its outermost trees, except between the rails of a freeway
        foreach (var hub in region.Hubs.Where(h => h.Start == null))
        {
            var e = hub.Bounds.Grow(10);
            var c = new Point[] { new(e.X0, e.Y0), new(e.X1, e.Y0), new(e.X1, e.Y1), new(e.X0, e.Y1) };
            var o = Car.Near(c[0].From(Vector2.Zero));
            Point Far(Vector2 p) => new((double)p.X + o.X, (double)p.Y + o.Y);
            for (int k = 0; k < 4; k++)
            {
                Vector2 a = c[k].From(o), b = c[(k + 1) % 4].From(o);
                int n = (int)Vector2.Distance(a, b);
                for (int i = 0; i < n; i++)
                {
                    Vector2 p = Vector2.Lerp(a, b, (float)i / n), q = Vector2.Lerp(a, b, (i + 1f) / n), m = (p + q) / 2;
                    if (!region.Freeways.Any(f => f.Line.Locate((double)m.X + o.X, (double)m.Y + o.Y, out double s, out double off) && Math.Abs(off) < FreewayShape.RailAt(Math.Min(s, f.Line.Length - s)))) walls.Add(new(Far(p), Far(q), .05f));
                }
            }
        }
        _walls = walls.ToArray();

        var lists = new Dictionary<(int, int), (List<int> Solids, List<int> Walls)>();
        void Enter(Rect r, int index, bool wall)
        {
            for (int x = Index(r.X0 - Widest); x <= Index(r.X1 + Widest); x++)
                for (int y = Index(r.Y0 - Widest); y <= Index(r.Y1 + Widest); y++)
                {
                    if (!lists.TryGetValue((x, y), out var l)) lists[(x, y)] = l = (new(), new());
                    (wall ? l.Walls : l.Solids).Add(index);
                }
        }
        for (int i = 0; i < _solids.Length; i++) Enter(_solids[i], i, false);
        for (int i = 0; i < _walls.Length; i++)
        {
            var (a, b, _) = _walls[i];
            Enter(new(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Max(a.X, b.X), Math.Max(a.Y, b.Y)), i, true);
        }
        foreach (var (key, l) in lists) _cells[key] = (l.Solids.ToArray(), l.Walls.ToArray());
    }

    static IEnumerable<(int, int)> Blocks(Rect r)
    {
        for (int x = (int)Math.Floor(r.X0 / Block); x <= (int)Math.Floor(r.X1 / Block); x++)
            for (int y = (int)Math.Floor(r.Y0 / Block); y <= (int)Math.Floor(r.Y1 / Block); y++) yield return (x, y);
    }

    static int Index(double v) => (int)Math.Floor(v / Cell);

    (Vector2 Min, Vector2 Max) Near(in Rect r) => (new Point(r.X0, r.Y0).From(_origin), new Point(r.X1, r.Y1).From(_origin));

    /// <summary>The land itself, level or not. Every kind of uneven ground comes in here, and nowhere else.</summary>
    GroundPoint Land(Vector2 p)
    {
        double x = (double)p.X + _origin.X, y = (double)p.Y + _origin.Y;
        foreach (var r in _rough) if (r.At(x, y) is { } g) return g;
        return _ground.IsRoad(x, y) ? new(0, Surface.Road) : new(GroundMap.Curb, _ground.IsWalk(x, y) ? Surface.Sidewalk : Surface.Grass);
    }

    public (float Height, Surface Surface) GroundAt(Vector2 p) => Land(p) is var g ? (g.Height, g.Surface) : default;

    public GroundPoint GroundAt(Vector2 p, float below)
    {
        var land = Land(p);
        foreach (var terrain in _terrains)
            if (terrain.Under(p, below, _origin) is { } t && t.Height >= land.Height) land = new(t.Height, Surface.Road, t.Slope);
        return land;
    }

    public Vector2 PushOut(Vector2 center, float radius, float height)
    {
        var push = Solid(center, radius, height);
        foreach (var terrain in _terrains) push += terrain.PushOut(center + push, radius, height, _origin);
        return push;
    }

    public Vector2 PushOut(Vector3 point)
    {
        var push = Solid(new Vector2(point.X, point.Y), .001f, point.Z);
        foreach (var terrain in _terrains) if (push == Vector2.Zero) push = terrain.PushOut(point, _origin);
        return push;
    }

    public Vector2 PushOut(Vector2 center, float radius) => Solid(center, radius, float.MinValue);

    Vector2 Solid(Vector2 center, float radius, float height)
    {
        if (!_cells.TryGetValue((Index((double)center.X + _origin.X), Index((double)center.Y + _origin.Y)), out var near)) return Vector2.Zero;
        var at = center;
        foreach (int i in near.Solids)
        {
            if (_tops[i] <= height) continue;
            var b = Near(_solids[i]);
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
            Vector2 a = w.A.From(_origin), along = w.B.From(_origin) - a;
            var close = a + along * Math.Clamp(Vector2.Dot(at - a, along) / Math.Max(along.LengthSquared(), 1e-6f), 0, 1);
            var d = at - close;
            float length = d.Length(), reach = radius + w.Half;
            if (length < reach && length > 1e-5f) at = close + d / length * reach;
        }
        return at - center;
    }

    /// <summary>The height for the camera at a place: not in a hill, and below a deck that the car is below too. wanted: without either. car: the height of the car's roof there.</summary>
    public float EyeAt(Vector2 p, float wanted, float car)
    {
        (float Top, float Bottom)? deck = null;
        foreach (var t in _terrains) deck ??= t.Over(p, car, _origin);
        float z = Math.Max(wanted, GroundAt(p, Math.Min(wanted + 1, deck?.Top - .01f ?? float.MaxValue)).Height + .6f);
        return Math.Min(z, deck?.Bottom - .3f ?? float.MaxValue);
    }

    /// <summary>How far one can go from a toward b before coming within margin of a building, as a share of the way.</summary>
    public float Sight(Vector2 a, Vector2 b, float margin)
    {
        float best = 1;
        var d = b - a;
        var way = Rect.Of((double)a.X + _origin.X, (double)a.Y + _origin.Y, (double)b.X + _origin.X, (double)b.Y + _origin.Y).Grow(margin);
        foreach (var block in Blocks(way))
        foreach (var building in _buildings.GetValueOrDefault(block, []))
        {
            var w = Near(building);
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
