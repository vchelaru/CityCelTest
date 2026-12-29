using System.Numerics;
using CarPhysics;
using CityGen;

namespace CityCelTest;

/// <summary>
/// The solid parts of one area: of a hub, or of the land between the hubs of a region. It never changes, so it can be made on any thread. What stands here is kept in doubles, counted from 0,0. No graphics.
/// </summary>
public sealed class WorldArea
{
    const double Cell = 8, Block = 64;
    const float Widest = 1.5f;                                       // no wheel or circle of a car is bigger than this
    internal readonly record struct Point(double X, double Y)
    {
        public Vector2 From(Vector2 origin) => new((float)(X - origin.X), (float)(Y - origin.Y));
    }
    internal readonly record struct Wall(Point A, Point B, float Half);
    static readonly (int[] Solids, int[] Walls) Nothing = (Array.Empty<int>(), Array.Empty<int>());

    readonly GroundMap? _ground;
    readonly Dictionary<(int, int), (int[] Solids, int[] Walls)> _cells = new();
    readonly Dictionary<(int, int), Rect[]> _buildings;              // by the squares of Block meters that they reach into
    internal readonly Rect[] Solids;
    /// <summary>The cars that are parked here. They are among the solids, and give way when they are hit.</summary>
    internal readonly Standing[] Parked;
    internal readonly int[] ParkedAs;                                // of the solids: the number of the car that it is, or -1
    readonly Dictionary<(int, int), int[]> _parked = new();          // by the cell that their middle is in
    internal readonly float[] Tops;                                  // of the solids: a car above that height is past them
    internal readonly Rect[] Water;                                  // except where a road or a sidewalk leads across
    internal readonly Wall[] Walls;                                  // rails, barriers and the ends of the world
    internal readonly IRough? Rough;
    /// <summary>Ramps, hills and bridges on top of the ground.</summary>
    internal readonly Terrain? Terrain;
    /// <summary>Over the sea. All heights here count from there.</summary>
    internal readonly float Rise;
    /// <summary>Of a hub: what it covers itself.</summary>
    internal readonly Rect Ground;
    /// <summary>Outside of it nothing here stops or carries a car.</summary>
    public readonly Rect Reach;

    /// <summary>One for each hub of the region, in their order, and one for the land. playground and country: what a car feels of these two, if they are hubs of the region.</summary>
    public static IEnumerable<WorldArea> In(Region region, Playground? playground = null, Countryside? country = null) => In(new BuiltRegion(region, playground, country));
    // the squares of a land are made when they are first needed
    static IEnumerable<WorldArea> In(BuiltRegion built) => Enumerable.Range(0, built.Areas).Select(i => i > built.Region.Hubs.Count ? new(built.Tiles![i - built.Region.Hubs.Count - 1]) : Of(built, i));

    /// <summary>One of them.</summary>
    public static WorldArea Of(BuiltRegion built, int area) => Steps(built, area).Last()!;

    /// <summary>The same in short steps, see Beside.</summary>
    public static IEnumerable<WorldArea?> Steps(BuiltRegion built, int area)
    {
        var (region, playground, country) = built;
        if (built.Tiles is { } tiles && area >= region.Hubs.Count)
        {
            if (area > region.Hubs.Count) foreach (var _ in tiles[area - region.Hubs.Count - 1].Steps()) yield return null;
            yield return new(area == region.Hubs.Count ? new LandWays(region) : tiles[area - region.Hubs.Count - 1]);
            yield break;
        }
        if (area == region.Hubs.Count)
        {
            yield return new(region, region.Land, null, null);
            yield break;
        }
        var hub = region.Hubs[area];
        Works? works = null;
        if (hub.Relief != null)
            foreach (var step in Works.Steps(hub))
            {
                works = step;
                yield return null;
            }
        yield return new(region, hub, BuiltRegion.Is(hub, country?.At) ? country!.Ground : null,
            works != null ? works.Terrain : BuiltRegion.Is(hub, country?.At) ? country!.Terrain : BuiltRegion.Is(hub, playground?.At) ? playground!.Terrain : null);
    }

    WorldArea(Region region, Layout layout, IRough? rough, Terrain? terrain)
    {
        bool land = layout == region.Land;
        (Rise, Ground) = ((float)layout.Rise, layout.Bounds);
        _ground = new GroundMap(layout);
        Water = land ? region.Plan.Seas.ToArray() : layout.Canals.Select(c => c.Area).ToArray();
        Terrain = terrain;
        Rough = layout.Relief == null ? rough : new HubGround(layout.Relief, new GroundMap(layout, region.Land));
        // what stands under a deck ends below it
        float Top(Rect r) => layout.Decks.Select(d => d.Over((r.X0 + r.X1) / 2, (r.Y0 + r.Y1) / 2)).Where(z => z != null).Select(z => (float)(z!.Value - Deck.Thick)).DefaultIfEmpty(float.MaxValue).Min();
        List<Rect> solids = new();
        List<Standing> parked = new();
        List<int> parkedAs = new();
        foreach (var p in layout.Pieces)
        {
            bool car = p.Name is "car" or "taxi" or "truck";
            // as it is drawn: level, also on a hill
            if (car) parked.Add(new(p.Name, p.X, p.Y, Rise + ((float?)p.Base ?? (region.Ground.IsRoad(p.X, p.Y) ? 0 : GroundMap.Curb) + (layout.Relief?.Drawn(p.X, p.Y) ?? 0)) + (float)p.Z, (float)(p.Turn * Math.PI / 180), p.Paint is [{ Length: > 0 } color, ..] ? color : "-"));
            foreach (var r in p.Solids())
            {
                solids.Add(r);
                parkedAs.Add(car ? parked.Count - 1 : -1);
            }
        }
        foreach (var p in layout.Piers) { solids.Add(p.Area); parkedAs.Add(-1); }
        (Solids, Parked, ParkedAs) = (solids.ToArray(), parked.ToArray(), parkedAs.ToArray());
        foreach (var g in Enumerable.Range(0, Parked.Length).GroupBy(i => (Index(Parked[i].X), Index(Parked[i].Y)))) _parked[g.Key] = g.ToArray();
        Tops = Solids.Select(Top).ToArray();
        _buildings = layout.Pieces.Where(p => Catalog.IsBuilding(p.Name)).SelectMany(p => Catalog.Hiding(p.Name).Select(p.ToWorld)).SelectMany(r => Blocks(r).Select(b => (b, r))).GroupBy(p => p.b, p => p.r).ToDictionary(g => g.Key, g => g.ToArray());

        var walls = new List<Wall>();
        foreach (var t in layout.Rails)
        {
            int n = Math.Max((int)Math.Ceiling((t.S1 - t.S0) / 4), 1);
            Point At(double f) => t.Line.At(t.S0 + (t.S1 - t.S0) * f, t.Off0 + (t.Off1 - t.Off0) * f) is var (x, y) ? new(x, y) : default;
            for (int k = 0; k < n; k++) walls.Add(new(At((double)k / n), At((k + 1.0) / n), (float)t.Half));
        }
        foreach (var f in layout.Fences.Where(f => f.Shut)) walls.Add(new(new(f.X0, f.Y0), new(f.X1, f.Y1), .08f));
        // the end of each town, should a car get past its railings, except between the rails of a freeway
        if (!land && layout.Start == null)
        {
            var e = TownEdge.End(layout);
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
                    if (!region.Freeways.Any(f => f.Line.Locate((double)m.X + o.X, (double)m.Y + o.Y, out double s, out double off) && Math.Abs(off) < f.RailAt(s))) walls.Add(new(Far(p), Far(q), .05f));
                }
            }
        }
        Walls = walls.ToArray();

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
        for (int i = 0; i < Solids.Length; i++) Enter(Solids[i], i, false);
        for (int i = 0; i < Walls.Length; i++) Enter(Rect.Of(Walls[i].A.X, Walls[i].A.Y, Walls[i].B.X, Walls[i].B.Y), i, true);
        foreach (var (key, l) in lists) _cells[key] = (l.Solids.ToArray(), l.Walls.ToArray());

        var reach = new List<Rect> { layout.Bounds, _ground.Reach };
        if (Rough != null) reach.Add(Rough.Land);
        if (Terrain != null) reach.Add(Terrain.Reach);
        foreach (var (x, y) in _cells.Keys) reach.Add(new(x * Cell, y * Cell, (x + 1) * Cell, (y + 1) * Cell));
        foreach (var (x, y) in _buildings.Keys) reach.Add(new(x * Block, y * Block, (x + 1) * Block, (y + 1) * Block));
        Reach = new(reach.Min(r => r.X0), reach.Min(r => r.Y0), reach.Max(r => r.X1), reach.Max(r => r.Y1));
    }

    internal bool IsRoad(double x, double y) => _ground?.IsRoad(x, y) == true;
    internal bool IsWalk(double x, double y) => _ground?.IsWalk(x, y) == true;

    /// <summary>As of Terrain, with heights as in the world.</summary>
    internal (float Top, float Bottom)? Over(Vector2 p, float above, Vector2 from) =>
        (Terrain?.Over(p, above - Rise, from) ?? Rough?.Over((double)p.X + from.X, (double)p.Y + from.Y, above - Rise)) is { } o ? (o.Top + Rise, o.Bottom + Rise) : null;

    internal Vector2 PushOut(Vector2 center, float radius, float height, Vector2 from)
    {
        var push = Terrain?.PushOut(center, radius, height - Rise, from) ?? Vector2.Zero;
        return push + (Rough?.PushOut((double)center.X + push.X + from.X, (double)center.Y + push.Y + from.Y, radius, height - Rise) ?? Vector2.Zero);
    }

    /// <summary>One that is only uneven ground.</summary>
    WorldArea(IRough rough)
    {
        (Rough, Ground, Solids, Parked, ParkedAs, Tops, Water, Walls, _buildings) = (rough, rough.Land, [], [], [], [], [], [], new());
        Reach = rough.Land;
    }
    internal (int[] Solids, int[] Walls) Near(double x, double y) => _cells.GetValueOrDefault((Index(x), Index(y)), Nothing);

    /// <summary>The parked cars whose middle is no farther away than this, by their places along x and y.</summary>
    internal void Standing(double x, double y, float reach, List<Standing> to)
    {
        if (_parked.Count == 0) return;
        for (int i = Index(x - reach); i <= Index(x + reach); i++)
            for (int k = Index(y - reach); k <= Index(y + reach); k++)
            {
                if (!_parked.TryGetValue((i, k), out var here)) continue;
                foreach (int n in here) if (Math.Abs(Parked[n].X - x) <= reach && Math.Abs(Parked[n].Y - y) <= reach) to.Add(Parked[n]);
            }
    }

    /// <summary>The buildings that may stand in the way, some of them more than once.</summary>
    internal IEnumerable<Rect> Buildings(Rect way) => Blocks(way).SelectMany(b => _buildings.GetValueOrDefault(b, []));

    static IEnumerable<(int, int)> Blocks(Rect r)
    {
        for (int x = (int)Math.Floor(r.X0 / Block); x <= (int)Math.Floor(r.X1 / Block); x++)
            for (int y = (int)Math.Floor(r.Y0 / Block); y <= (int)Math.Floor(r.Y1 / Block); y++) yield return (x, y);
    }

    static int Index(double v) => (int)Math.Floor(v / Cell);
}
