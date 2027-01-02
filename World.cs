using System.Numerics;
using CarPhysics;
using CityGen;

namespace CityCelTest;

/// <summary>
/// The solid parts of the region: carries and stops the car, and keeps buildings out from between the camera and the car. Points come and go
/// as floats, counted from the origin that From set. It is put together from areas, and only those at a spot are asked. No graphics.
/// </summary>
public sealed partial class World : IWorld
{
    readonly WorldArea[] _areas;
    /// <summary>What it is made of. Null in one that is made of single areas or counts from another point.</summary>
    public readonly Region? Region;
    readonly Dictionary<(int, int), WorldArea[]> _near = new();      // by the squares of Square meters that they reach into
    const double Square = 128;
    readonly Vector2 _origin;

    public IWorld From(Vector2 origin) => origin == _origin ? this : new World(this, origin, _gone, _open);

    /// <summary>What stands only for a while, the same for every world that is made from this one.</summary>
    sealed class ForAWhile { public (Vector2 A, Vector2 B, float Half, float Top)? Wall; }
    readonly ForAWhile _standing = new();
    /// <summary>
    /// A wall that stands until it is taken away, as the one across the way into the derby's bowl while a round runs. A, B: its ends in the world. Half: of its thickness.
    /// Top: its upper edge, and what is higher goes over it. Null: none.
    /// </summary>
    public (Vector2 A, Vector2 B, float Half, float Top)? Wall { get => _standing.Wall; set => _standing.Wall = value; }

    /// <summary>Those parked cars are no more where they were. _open: none of them stops anything.</summary>
    readonly HashSet<(double, double)>? _gone;
    readonly bool _open;
    World? _fixed;
    readonly WorldArea[] _parking;                      // those with parked cars

    World(World same, Vector2 origin, HashSet<(double, double)>? gone, bool open = false) => (_areas, _parking, _near, _origin, _gone, _open, _standing) = (same._areas, same._parking, same._near, origin, gone, open, same._standing);
    World(World same, HashSet<(double, double)>? gone) : this(same, same._origin, gone) => Region = same.Region;

    public IWorld Without(HashSet<(double X, double Y)>? gone) => gone == _gone ? this : new World(this, gone);
    public IWorld Fixed => _open ? this : _fixed ??= new World(this, _origin, _gone, true);

    /// <summary>The parked cars around a point, those that are gone too.</summary>
    public void Standing(Vector2 at, float reach, List<Standing> to)
    {
        double x = (double)at.X + _origin.X, y = (double)at.Y + _origin.Y;
        // also of a town that ends before this point
        foreach (var area in _parking) if (area.Reach is var r && x + reach > r.X0 && x - reach < r.X1 && y + reach > r.Y0 && y - reach < r.Y1) area.Standing(x, y, reach, to);
    }

    public World(Region region, Playground? playground = null, Countryside? country = null) : this(new BuiltRegion(region, playground, country)) { }
    public World(BuiltRegion built) : this(WorldArea.In(built)) => Region = built.Region;

    /// <summary>These areas and nothing else. The order counts where two of them meet: hubs first, then their land.</summary>
    public World(IEnumerable<WorldArea> areas)
    {
        _areas = areas.ToArray();
        _parking = Array.FindAll(_areas, a => a.Parked.Length > 0);
        foreach (var (square, a) in _areas.SelectMany(a => Squares(a.Reach).Select(s => (s, a))).GroupBy(p => p.s, p => p.a).Select(g => (g.Key, g.ToArray()))) _near[square] = a;
    }

    static IEnumerable<(int, int)> Squares(Rect r)
    {
        for (int x = Index(r.X0); x <= Index(r.X1); x++)
            for (int y = Index(r.Y0); y <= Index(r.Y1); y++) yield return (x, y);
    }

    static int Index(double v) => (int)Math.Floor(v / Square);

    WorldArea[] Near(Vector2 p) => Near((double)p.X + _origin.X, (double)p.Y + _origin.Y);
    WorldArea[] Near(double x, double y) => _near.TryGetValue((Index(x), Index(y)), out var areas) ? areas : Array.Empty<WorldArea>();

    /// <summary>Makes now, on all processors, what stands on the land around these places. Otherwise the first who asks makes it, a whole square of the land at a time.</summary>
    public void Make(IEnumerable<Vector2> places) => Parallel.ForEach(places.SelectMany(Near).Distinct(), a => a.Near(0, 0));

    (Vector2 Min, Vector2 Max) Near(in Rect r) => (new WorldArea.Point(r.X0, r.Y0).From(_origin), new WorldArea.Point(r.X1, r.Y1).From(_origin));

    /// <summary>The land itself, level or not. Every kind of uneven ground comes in here, and nowhere else.</summary>
    GroundPoint Land(Vector2 p, float below = float.MaxValue)
    {
        double x = (double)p.X + _origin.X, y = (double)p.Y + _origin.Y;
        var near = Near(x, y);
        foreach (var a in near) if (a.Rough is { } rough && rough.At(x, y, below - a.Rise) is { } g) return g with { Height = g.Height + a.Rise };
        foreach (var a in near) if (a.IsRoad(x, y)) return new(a.Rise, Surface.Road);
        foreach (var a in near) if (a.IsBed(x, y)) return new(a.Rise, Surface.Sidewalk);          // ballast holds a little less than asphalt
        foreach (var a in near) if (a.IsWalk(x, y)) return new(a.Rise + GroundMap.Curb, Surface.Sidewalk);
        foreach (var a in near) if (a.Rise != 0 && a.Ground.Contains(x, y)) return new(a.Rise + GroundMap.Curb, Surface.Grass);
        return new(GroundMap.Curb, Surface.Grass);
    }

    public (float Height, Surface Surface) GroundAt(Vector2 p) => Land(p) is var g ? (g.Height, g.Surface) : default;

    public GroundPoint GroundAt(Vector2 p, float below)
    {
        var land = Land(p, below);
        foreach (var area in Near(p))
            if (area.Terrain?.Under(p, below - area.Rise, _origin) is { } t && t.Height + area.Rise >= land.Height) land = new(t.Height + area.Rise, Surface.Road, t.Slope);
        return land;
    }

    /// <summary>The ground to drive on at a place: on the lowest level that has room for a car, or on the highest deck.</summary>
    public float FloorAt(Vector2 p, bool deck)
    {
        (float Top, float Bottom)? over = null;
        if (!deck) foreach (var area in Near(p)) over ??= area.Over(p, Land(p).Height + 2, _origin);
        return GroundAt(p, over?.Top - .01f ?? float.MaxValue).Height;
    }

    /// <summary>The highest bridge at a place, if one can get under it. A hill over a tunnel is none.</summary>
    public (float Top, float Bottom)? DeckAt(Vector2 p)
    {
        float top = GroundAt(p, float.MaxValue).Height, under = GroundAt(p, top - .3f).Height;
        if (top - under < 2) return null;
        foreach (var area in Near(p)) if (area.Over(p, under + 2, _origin) is { } over && over.Top > top - .5f) return over;
        return null;
    }

    /// <summary>Where a car is put when nothing says how high: on the road there, also in a tunnel, and otherwise on the ground.</summary>
    public float StreetAt(Vector2 p)
    {
        foreach (var a in Near(p)) if (a.Rough is LandWays ways && ways.Street((double)p.X + _origin.X, (double)p.Y + _origin.Y) is { } z) return z;
        return FloorAt(p, false);
    }

    /// <summary>A canal or the sea, where no road leads across on the ground.</summary>
    public bool Wet(Vector2 p) => Canal((double)p.X + _origin.X, (double)p.Y + _origin.Y) != null;

    /// <summary>The height of the water in a canal or the sea of a plan, where no road leads across on the ground.</summary>
    float? Canal(double x, double y)
    {
        float? level = null;
        foreach (var a in Near(x, y))
        {
            if (a.IsRoad(x, y) || a.IsWalk(x, y)) return null;
            foreach (var (area, water) in a.Water) if (area.Contains(x, y)) level = water + a.Rise;
        }
        return level;
    }

    public (float Height, Vector2 Slope)? WaterAt(Vector2 p)
    {
        double x = (double)p.X + _origin.X, y = (double)p.Y + _origin.Y;
        var near = Near(x, y);
        (float Height, Vector2 Slope)? water = null;
        // the first that has ground there, as in Land: of a bridge over the land it is the road
        foreach (var a in near)
            if (a.Rough is { } rough && rough.At(x, y, float.MaxValue) is { } ground)
            {
                if (rough.WaterAt(x, y) is { } w && w.Height > ground.Height) water = (w.Height + a.Rise, w.Slope);
                else if (a.Water.Length == 0) return null;
                break;
            }
        water ??= Canal(x, y) is { } level ? (level, default) : null;
        if (water is { } found)
            foreach (var a in near) if (a.Terrain?.Under(p, float.MaxValue, _origin) is { } deck && deck.Height + a.Rise > found.Height) return null;
        return water;
    }

    public Vector2 PushOut(Vector2 center, float radius, float height)
    {
        var push = Solid(center, radius, height);
        foreach (var area in Near(center + push)) push += area.PushOut(center + push, radius, height, _origin);
        return push;
    }

    /// <summary>The rails and fences have no height. What flies is over them from here on.</summary>
    const float OverWalls = 1.3f;
    public Vector2 PushOutFlying(Vector2 center, float radius, float height)
    {
        var push = Solid(center, radius, height, true);
        foreach (var area in Near(center + push)) push += area.PushOut(center + push, radius, height, _origin);
        return push;
    }

    public Vector2 PushOut(Vector3 point)
    {
        var push = Solid(new Vector2(point.X, point.Y), .001f, point.Z);
        foreach (var area in Near(new Vector2(point.X, point.Y))) if (push == Vector2.Zero) push = area.Terrain?.PushOut(point with { Z = point.Z - area.Rise }, _origin) ?? Vector2.Zero;
        return push;
    }

    public Vector2 PushOut(Vector2 center, float radius) => Solid(center, radius, float.MinValue);

    Vector2 Solid(Vector2 center, float radius, float height, bool flies = false)
    {
        double x = (double)center.X + _origin.X, y = (double)center.Y + _origin.Y;
        var near = Near(x, y);
        var at = center;
        foreach (var area in near)
        foreach (int i in area.Near(x, y).Solids)
        {
            if (area.Misses(i, height - area.Rise) || flies && area.FlownOver(i, height - area.Rise) || area.ParkedAs[i] is >= 0 and var car && (_open || _gone != null && _gone.Contains(area.Parked[car].Key))) continue;
            var b = Near(area.Solids[i]);
            if (at.X < b.Min.X - radius || at.X > b.Max.X + radius || at.Y < b.Min.Y - radius || at.Y > b.Max.Y + radius) continue;
            if (area.IsTurned(i, out var turned))
            {
                // the same seen along its sides
                var (u, v) = turned.FromLand((double)at.X + _origin.X, (double)at.Y + _origin.Y);
                var box = turned.Box;
                Vector2 seen = new((float)(u - box.X0), (float)(v - box.Y0)), moved = Out(seen, Vector2.Zero, new((float)(box.X1 - box.X0), (float)(box.Y1 - box.Y0)), radius) - seen;
                at += new Vector2((float)(moved.X * turned.Cos - moved.Y * turned.Sin), (float)(moved.X * turned.Sin + moved.Y * turned.Cos));
                continue;
            }
            at = Out(at, b.Min, b.Max, radius);
        }
        for (int n = near.Length - 1; n >= 0; n--)
        foreach (int i in near[n].Near(x, y).Walls)
        {
            ref readonly var w = ref near[n].Walls[i];
            Vector2 a = w.A.From(_origin), along = w.B.From(_origin) - a;
            var close = a + along * Math.Clamp(Vector2.Dot(at - a, along) / Math.Max(along.LengthSquared(), 1e-6f), 0, 1);
            var d = at - close;
            float length = d.Length(), reach = radius + w.Half;
            // right on the middle of a wall either side is as good
            if (length < reach && !(flies && height > GroundAt(at, height).Height + OverWalls)) at = close + (length > 1e-5f ? d / length : Vector2.Normalize(new Vector2(along.Y, -along.X))) * reach;
        }
        if (_standing.Wall is var (from, to, half, top) && height < top)
        {
            Vector2 a = from - _origin, along = to - from;
            var close = a + along * Math.Clamp(Vector2.Dot(at - a, along) / Math.Max(along.LengthSquared(), 1e-6f), 0, 1);
            var d = at - close;
            float length = d.Length(), reach = radius + half;
            if (length < reach) at = close + (length > 1e-5f ? d / length : Vector2.Normalize(new Vector2(along.Y, -along.X))) * reach;
        }
        return at - center;

        // where a circle goes that must not reach into a box
        static Vector2 Out(Vector2 at, Vector2 min, Vector2 max, float radius)
        {
            var close = Vector2.Clamp(at, min, max);
            var d = at - close;
            float length = d.Length();
            if (length >= radius) return at;
            if (length > 1e-5f) return close + d / length * radius;
            // the middle is inside: leave by the nearest side
            float left = at.X - min.X, right = max.X - at.X, down = at.Y - min.Y, up = max.Y - at.Y, least = Math.Min(Math.Min(left, right), Math.Min(down, up));
            return least == left ? new(min.X - radius, at.Y) : least == right ? new(max.X + radius, at.Y) : least == down ? new(at.X, min.Y - radius) : new(at.X, max.Y + radius);
        }
    }

    /// <summary>The height for the camera at a place: not in a hill, and below a deck that the car is below too. wanted: without either. car: the height of the car's roof there.</summary>
    public float EyeAt(Vector2 p, float wanted, float car)
    {
        (float Top, float Bottom)? deck = null;
        foreach (var area in Near(p)) deck ??= area.Over(p, car, _origin);
        float z = Math.Max(wanted, GroundAt(p, Math.Min(wanted + 1, deck?.Top - .01f ?? float.MaxValue)).Height + .6f);
        return Math.Min(z, deck?.Bottom - .3f ?? float.MaxValue);
    }

    public bool Sees(Vector2 from, Vector2 to) => Sight(from, to, 0) == 1;
    public float Sight(Vector2 from, Vector2 to) => Sight(from, to, 0);

    [ThreadStatic] static List<(Plot Walls, float Eaves)>? _sights;

    public void Sights(Vector2 from, ReadOnlySpan<Vector2> ways, float reach, Span<float> free)
    {
        var near = _sights ??= new();
        Around(from, reach, near);
        for (int k = 0; k < ways.Length; k++) free[k] = near.Count == 0 ? 1 : Sight(from, from + ways[k] * reach, 0, near);
    }

    const double EavesReach = 1.7;                                // m from a wall that eaves reach at most
    /// <summary>From here on eaves are too far away for Headroom.</summary>
    public const float NearEaves = 4.7f;

    /// <summary>How high over the ground of the buildings around it the camera may be at a place: below their eaves, and from where these end on higher and higher. buildings: from Around.</summary>
    public float Headroom(Vector2 p, List<(Plot Walls, float Eaves)> buildings)
    {
        const double under = 2.5, near = .4, rises = 2;           // m: low signs and air conditioners count for nothing; what the picture needs above the eye
        double x = (double)p.X + _origin.X, y = (double)p.Y + _origin.Y, best = double.MaxValue;
        foreach (var (building, low) in buildings)
            if (Beyond(building, x, y) is var far && far < NearEaves) best = Math.Min(best, Math.Max(low - near, under) + Math.Max(far - EavesReach, 0) * rises);
        return (float)best;
    }

    /// <summary>How far a place is from the closest building, up to most.</summary>
    public float Clear(Vector2 p, float most)
    {
        double x = (double)p.X + _origin.X, y = (double)p.Y + _origin.Y, best = most;
        var around = Rect.Of(x, y, x, y).Grow(most);
        foreach (var area in _areas)
        if (area.Reach.Overlaps(around))
        foreach (var (building, _) in area.Buildings(around)) best = Math.Min(best, Beyond(building, x, y));
        return (float)best;
    }

    static double Beyond(in Plot building, double x, double y)
    {
        var (u, v) = building.FromLand(x, y);
        var box = building.Box;
        double du = Math.Max(Math.Max(box.X0 - u, u - box.X1), 0), dv = Math.Max(Math.Max(box.Y0 - v, v - box.Y1), 0);
        return Math.Sqrt(du * du + dv * dv);
    }

    /// <summary>How far one can go from a toward b before coming within margin of a building, as a share of the way.</summary>
    public float Sight(Vector2 a, Vector2 b, float margin)
    {
        float best = 1;
        var d = b - a;
        var way = Rect.Of((double)a.X + _origin.X, (double)a.Y + _origin.Y, (double)b.X + _origin.X, (double)b.Y + _origin.Y).Grow(margin);
        foreach (var area in _areas)
        if (area.Reach.Overlaps(way))
        foreach (var (building, _) in area.Buildings(way)) Stops(building, a, d, margin, ref best);
        return best;
    }

    /// <summary>The same with buildings that Around has found.</summary>
    public float Sight(Vector2 a, Vector2 b, float margin, List<(Plot Walls, float Eaves)> buildings)
    {
        float best = 1;
        foreach (var (building, _) in buildings) Stops(building, a, b - a, margin, ref best);
        return best;
    }

    /// <summary>Whether a building is higher than this.</summary>
    internal bool Reaches(in Plot building, float height)
    {
        var box = building.Box;
        var (x, y) = building.ToLand((box.X0 + box.X1) / 2, (box.Y0 + box.Y1) / 2);
        return PushOutFlying(new((float)(x - _origin.X), (float)(y - _origin.Y)), .01f, height) != Vector2.Zero;
    }

    /// <summary>All buildings that are this close to a place, each of them once.</summary>
    public void Around(Vector2 p, float reach, List<(Plot Walls, float Eaves)> to)
    {
        to.Clear();
        double x = (double)p.X + _origin.X, y = (double)p.Y + _origin.Y;
        var around = Rect.Of(x, y, x, y).Grow(reach);
        foreach (var area in _areas)
        if (area.Reach.Overlaps(around))
        foreach (var b in area.Buildings(around)) if (Beyond(b.Walls, x, y) <= reach && !to.Contains(b)) to.Add(b);
    }

    void Stops(in Plot building, Vector2 a, Vector2 d, float margin, ref float best)
    {
        float t0 = 0, t1 = best;
        if (!building.Straight)
        {
            // the same seen along its sides
            var (ax, ay) = building.FromLand((double)a.X + _origin.X, (double)a.Y + _origin.Y);
            var box = building.Box;
            float dx = (float)(d.X * building.Cos + d.Y * building.Sin), dy = (float)(d.Y * building.Cos - d.X * building.Sin);
            if (Slab(0, dx, (float)(box.X0 - ax) - margin, (float)(box.X1 - ax) + margin, ref t0, ref t1) && Slab(0, dy, (float)(box.Y0 - ay) - margin, (float)(box.Y1 - ay) + margin, ref t0, ref t1)) best = t0;
            return;
        }
        var w = Near(building.Box);
        if (Slab(a.X, d.X, w.Min.X - margin, w.Max.X + margin, ref t0, ref t1) && Slab(a.Y, d.Y, w.Min.Y - margin, w.Max.Y + margin, ref t0, ref t1)) best = t0;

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
