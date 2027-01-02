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
    readonly Dictionary<(int, int), (Plot Walls, float Eaves)[]> _buildings;              // by the squares of Block meters that they reach into
    internal Rect[] Solids { get; private set; }
    /// <summary>Of a solid that is turned: its real outline, and then Solids has the box around it.</summary>
    internal bool IsTurned(int solid, out Plot outline)
    {
        outline = _turned.Length > 0 ? _turned[solid] : default;
        return _turned.Length > 0 && !outline.Straight;
    }
    readonly Plot[] _turned = [];                                    // all solids, or none when nothing here is turned
    /// <summary>The cars that are parked here, the vending machines, and what stands loose before houses. They are among the solids, and give way when they are hit.</summary>
    internal readonly Standing[] Parked;
    internal int[] ParkedAs { get; private set; }                                // of the solids: the number of the car that it is, or -1
    readonly Dictionary<(int, int), int[]> _parked = new();          // by the cell that their middle is in
    internal float[] Tops { get; private set; }                                  // of the solids: a car above that height is past them
    float[] _feet = [];
    /// <summary>Whether something at this height passes over or under a solid: a tree on a hill does not stop a car in the tunnel below. The height counts from Rise; the lowest number is any height.</summary>
    internal bool Misses(int solid, float height) => Tops[solid] <= height || _feet.Length > 0 && height < _feet[solid] && height > float.MinValue;
    float[] _highs = [];
    Func<int, float>? _high;
    /// <summary>Whether something in the air is over a solid. A car is never over one, so Tops knows only what stands below a deck. Found out when something flies there, and then kept.</summary>
    internal bool FlownOver(int solid, float height)
    {
        if (solid >= _highs.Length) return false;
        if (float.IsNaN(_highs[solid])) _highs[solid] = _high!(solid);
        return _highs[solid] < height;
    }

    static readonly System.Collections.Concurrent.ConcurrentDictionary<string, float> HighOfAll = new();
    /// <summary>m: how high the model of a piece is, from the first bytes of its file, see MeshFile. Of one that is made in code, or isn't there as in a test, an estimate.</summary>
    static float HighOf(string piece) => HighOfAll.GetOrAdd(piece, static piece =>
    {
        if (Catalog.InCode(piece)) return Catalog.Kind(piece) == "castle" ? 60 : (float)Catalog.Eaves(piece) + 7;
        string file = CityFiles.Model(Tall.Model(piece));
        if (!File.Exists(file)) return 30;
        using var r = new BinaryReader(File.OpenRead(file));
        r.ReadBytes(3 * sizeof(int) + 5 * sizeof(float));                // how many corners, indices and edges, and the box up to its last number
        return r.ReadSingle() - -Tall.Lower(piece) % 1000 / 10;
    });
    int _low = int.MaxValue;
    /// <summary>Boats and stones are about as high as a lamp. Their boxes are no more than near their shape, and the light would end in the middle of their sides.</summary>
    internal bool LightPasses(int solid) => solid >= _low;
    /// <summary>What ends the light of a headlamp in place of this solid, see Catalog.StopsLight, or null: the solid itself.</summary>
    internal Plot[]? StopsLight(int solid) => solid < _light.Length ? _light[solid] : null;
    readonly Plot[]?[] _light = [];
    internal readonly (Rect Area, float Level)[] Water;              // except where a road or a sidewalk leads across. The level counts from Rise
    internal Wall[] Walls { get; private set; }                                  // rails, barriers and the ends of the world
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
    internal static IEnumerable<WorldArea> In(BuiltRegion built) => Enumerable.Range(0, built.Areas).Select(i => i > built.Region.Hubs.Count ? new(built.Tiles![i - built.Region.Hubs.Count - 1], built.Tiles[i - built.Region.Hubs.Count - 1]) : Of(built, i));

    /// <summary>The land of a region around a place, without its hubs and with nothing that is drawn: for a look at land that isn't around the car. Its squares are made when they are first needed.</summary>
    internal static IEnumerable<WorldArea> LandAround(BuiltRegion built, Vector2 at, float far)
    {
        int hubs = built.Region.Hubs.Count;
        yield return Of(built, hubs);
        for (int i = 0; i < (built.Tiles?.Count ?? 0); i++)
            if (built.Tiles!.At(i) is var r && Vector2.Distance(Vector2.Clamp(at, new((float)r.X0, (float)r.Y0), new((float)r.X1, (float)r.Y1)), at) < far) yield return new(built.Tiles[i], built.Tiles[i]);
    }

    /// <summary>One of them.</summary>
    public static WorldArea Of(BuiltRegion built, int area) => Steps(built, area).Last()!;

    /// <summary>The same in short steps, see Beside.</summary>
    public static IEnumerable<WorldArea?> Steps(BuiltRegion built, int area)
    {
        var (region, playground, country) = built;
        if (built.Tiles is { } tiles && area >= region.Hubs.Count)
        {
            if (area > region.Hubs.Count) foreach (var _ in tiles[area - region.Hubs.Count - 1].Steps()) yield return null;
            var land = area == region.Hubs.Count ? new WorldArea(region) : new(tiles[area - region.Hubs.Count - 1]);
            if (area > region.Hubs.Count) foreach (var _ in land.Plant(tiles[area - region.Hubs.Count - 1])) yield return null;
            yield return land;
            yield break;
        }
        if (area == region.Hubs.Count)
        {
            yield return new(region, region.Land, null, null);
            yield break;
        }
        var hub = region.Hubs[area];
        Works? works = null;
        if (hub.Relief != null || hub.Decks.Count > 0 || hub.Platforms.Count > 0)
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
        Water = land ? region.Plan.Seas.Select(s => (s, -.6f)).ToArray() : layout.Canals.Select(c => (c.Area, (float)c.Water)).ToArray();          // a sea as CityMesh draws it
        Terrain = terrain;
        Rough = layout.Relief == null ? rough : new HubGround(layout.Relief, new GroundMap(layout, region.Land), layout.Rise, region.Plan.Land == null ? null : new LandWays(region));
        // what stands under a deck ends below it
        float Top(Rect r) => layout.Decks.Select(d => d.Over((r.X0 + r.X1) / 2, (r.Y0 + r.Y1) / 2)).Where(z => z != null).Select(z => (float)(z!.Value - Deck.Thick)).DefaultIfEmpty(float.MaxValue).Min();
        var (solids, parked, parkedAs, light) = Standing(region, layout, Rise);
        _light = light.ToArray();
        var legs = layout.Piers.SelectMany(p => p.Legs.Select(l => (Area: l, p.Top))).ToArray();
        foreach (var leg in legs) { solids.Add(leg.Area); parkedAs.Add(-1); }
        (Solids, Parked, ParkedAs) = (solids.Select(s => s.Around).ToArray(), parked.ToArray(), parkedAs.ToArray());
        foreach (var g in Enumerable.Range(0, Parked.Length).GroupBy(i => (Index(Parked[i].X), Index(Parked[i].Y)))) _parked[g.Key] = g.ToArray();
        if (solids.Exists(s => !s.Straight)) _turned = solids.ToArray();
        Tops = Solids.Select(Top).ToArray();
        // the columns of a frame stand beside the deck that they carry
        for (int i = legs.Length; i > 0; i--) Tops[^i] = (float)legs[^i].Top;
        _buildings = Buildings(layout);

        var walls = new List<Wall>();
        foreach (var t in layout.Rails)
        {
            int n = Math.Max((int)Math.Ceiling((t.S1 - t.S0) / 4), 1);
            Point At(double f) => t.Line.At(t.S0 + (t.S1 - t.S0) * f, t.Off0 + (t.Off1 - t.Off0) * f) is var (x, y) ? new(x, y) : default;
            for (int k = 0; k < n; k++) walls.Add(new(At((double)k / n), At((k + 1.0) / n), (float)t.Half));
        }
        foreach (var f in layout.Fences.Where(f => f.Shut)) walls.Add(new(new(f.X0, f.Y0), new(f.X1, f.Y1), .08f));
        // the end of each town, should a car get past its railings, except between the rails of a freeway. A town without railings has no such end
        if (!land && layout.Start == null && (region.Hubs.IndexOf(layout) is not (>= 0 and var hub) || !region.Plan.Open(region.Plan.Hubs[hub])))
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

        foreach (var _ in Enter()) { }

        var reach = new List<Rect> { layout.Bounds, _ground.Reach };
        if (Rough != null) reach.Add(Rough.Land);
        if (Terrain != null) reach.Add(Terrain.Reach);
        foreach (var (x, y) in _cells.Keys) reach.Add(new(x * Cell, y * Cell, (x + 1) * Cell, (y + 1) * Cell));
        foreach (var (x, y) in _buildings.Keys) reach.Add(new(x * Block, y * Block, (x + 1) * Block, (y + 1) * Block));
        Reach = new(reach.Min(r => r.X0), reach.Min(r => r.Y0), reach.Max(r => r.X1), reach.Max(r => r.Y1));
    }

    internal bool IsRoad(double x, double y) => _ground?.IsRoad(x, y) == true;
    internal bool IsBed(double x, double y) => _ground?.IsBed(x, y) == true;
    internal bool IsWalk(double x, double y) => _ground?.IsWalk(x, y) == true;

    /// <summary>As of Terrain, with heights as in the world.</summary>
    internal (float Top, float Bottom)? Over(Vector2 p, float above, Vector2 from) =>
        (Terrain?.Over(p, above - Rise, from) ?? Rough?.Over((double)p.X + from.X, (double)p.Y + from.Y, above - Rise)) is { } o ? (o.Top + Rise, o.Bottom + Rise) : null;

    internal Vector2 PushOut(Vector2 center, float radius, float height, Vector2 from)
    {
        var push = Terrain?.PushOut(center, radius, height - Rise, from) ?? Vector2.Zero;
        return push + (Rough?.PushOut((double)center.X + push.X + from.X, (double)center.Y + push.Y + from.Y, radius, height - Rise) ?? Vector2.Zero);
    }

    /// <summary>Notes in which cells the solids and walls are. In short steps.</summary>
    IEnumerable<object?> Enter()
    {
        var lists = new Dictionary<(int, int), (List<int> Solids, List<int> Walls)>();
        void Put(Rect r, int index, bool wall)
        {
            for (int x = Index(r.X0 - Widest); x <= Index(r.X1 + Widest); x++)
                for (int y = Index(r.Y0 - Widest); y <= Index(r.Y1 + Widest); y++)
                {
                    if (!lists.TryGetValue((x, y), out var l)) lists[(x, y)] = l = (new(), new());
                    (wall ? l.Walls : l.Solids).Add(index);
                }
        }
        for (int i = 0; i < Solids.Length; i++) { Put(Solids[i], i, false); if (i % Few == Few - 1) yield return null; }
        for (int i = 0; i < Walls.Length; i++) Put(Rect.Of(Walls[i].A.X, Walls[i].A.Y, Walls[i].B.X, Walls[i].B.Y), i, true);
        int n = 0;
        foreach (var (key, l) in lists) { _cells[key] = (l.Solids.ToArray(), l.Walls.ToArray()); if (++n % Few == 0) yield return null; }
    }
    const int Few = 3000;

    (List<Plot> Solids, List<Standing> Parked, List<int> As, List<Plot[]?> Light) Standing(Region region, Layout layout, float rise)
    {
        List<Piece> pieces = new();
        List<Plot> solids = new();
        List<Standing> parked = new();
        List<int> parkedAs = new();
        List<Plot[]?> light = new();
        foreach (var p in layout.Pieces)
        {
            // they give way
            bool vending = Catalog.Kind(p.Name) == "vending", car = Catalog.GivesWay(p.Name);
            // as it is drawn: level, also on a hill
            if (car) parked.Add(new(p.Name, p.X, p.Y, rise + ((float?)p.Base ?? (region.Ground.IsRoad(p.X, p.Y) ? 0 : GroundMap.Curb) + (layout.Relief?.Drawn(p.X, p.Y) ?? 0)) + (float)p.Z, (float)(p.Turn * Math.PI / 180), vending ? p.Name[(p.Name.IndexOf('_') + 1)..] : p.Paint is [{ Length: > 0 } color, ..] ? color : "-"));
            foreach (var r in p.Solids())
            {
                solids.Add(r);
                pieces.Add(p);
                parkedAs.Add(car ? parked.Count - 1 : -1);
                light.Add(Catalog.StopsLight(p.Name)?.Select(p.ToPlot).ToArray());
            }
        }
        _highs = new float[solids.Count];
        Array.Fill(_highs, float.NaN);
        _high = i => pieces[i] is var p ? (float)((p.Base ?? (region.Ground.IsRoad(p.X, p.Y) ? 0 : GroundMap.Curb) + (layout.Relief?.Drawn(p.X, p.Y) ?? 0)) + p.Z) + HighOf(p.Name) : 0;
        return (solids, parked, parkedAs, light);
    }

    static Dictionary<(int, int), (Plot Walls, float Eaves)[]> Buildings(Layout layout) => layout.Pieces.Where(p => Catalog.IsBuilding(p.Name)).SelectMany(p => Catalog.Hiding(p.Name).Select(r => (Walls: p.ToPlot(r), Eaves: (float)Catalog.Eaves(p.Name)))).SelectMany(r => Blocks(r.Walls.Around).Select(b => (b, r))).GroupBy(p => p.b, p => p.r).ToDictionary(g => g.Key, g => g.ToArray());

    /// <summary>The roads over a land that is made of squares, and what land.txt lets stand by itself on it.</summary>
    WorldArea(Region region) : this(new LandWays(region))
    {
        var (solids, parked, parkedAs, light) = Standing(region, region.Land, 0);
        _light = light.ToArray();
        (Solids, Parked, ParkedAs, _buildings) = (solids.Select(s => s.Around).ToArray(), parked.ToArray(), parkedAs.ToArray(), Buildings(region.Land));
        foreach (var g in Enumerable.Range(0, Parked.Length).GroupBy(i => (Index(Parked[i].X), Index(Parked[i].Y)))) _parked[g.Key] = g.ToArray();
        _turned = solids.ToArray();
        Tops = Array.ConvertAll(Solids, _ => float.MaxValue);
        foreach (var _ in Enter()) { }
    }

    /// <summary>One that is only uneven ground. later: it makes the trees of this square when somebody asks for them first.</summary>
    WorldArea(IRough rough, LandTile? later = null)
    {
        (Rough, Ground, Solids, Parked, ParkedAs, Tops, Water, Walls, _buildings, _later) = (rough, rough.Land, [], [], [], [], [], [], new(), later);
        Reach = rough.Land.Grow(Widest + 4);                         // the outer trunks of a piece of woods stand up to 4 m beside its middle
    }
    volatile LandTile? _later;

    /// <summary>Makes the trunks of its trees solid, and of its things what stops a car. In short steps.</summary>
    IEnumerable<object?> Plant(LandTile tile)
    {
        var trees = tile.Trees;
        const float high = 11, low = 5;                              // on a steep slope the trunks of one piece stand higher and lower than its middle
        var trunks = new List<Rect>();
        var tops = new List<float>();
        for (int i = 0; i < trees.Length; i++)
        {
            var t = trees[i];
            foreach (var r in LandTrees.Trunks(t)) { trunks.Add(r); tops.Add((float)t.Z + high); }
            if (i % 1000 == 999) yield return null;
        }
        int count = trunks.Count;
        var rails = new List<Wall>();
        foreach (var t in tile.Things)
        {
            if (!LandThings.Stops(t.Model)) continue;
            foreach (var (r, top) in LandThings.Solids(t)) { trunks.Add(r); tops.Add(top); }
            if (LandThings.Rail(t) is { } l) rails.Add(new(new(l.X0, l.Y0), new(l.X1, l.Y1), (float)LandThings.Post));
        }
        Walls = rails.ToArray();
        (Solids, Tops) = (trunks.ToArray(), tops.ToArray());
        ParkedAs = Array.ConvertAll(Solids, _ => -1);
        _low = count;
        _feet = new float[Tops.Length];
        for (int i = 0; i < Tops.Length; i++) _feet[i] = Tops[i] - (i < count ? high + low : low);
        foreach (var _ in Enter()) yield return null;
    }

    /// <summary>What may be solid around a place. Before this, the solids of a square of the land may not be there yet.</summary>
    internal (int[] Solids, int[] Walls) Near(double x, double y)
    {
        if (_later != null)
            lock (_cells)
                if (_later is { } tile)
                {
                    foreach (var _ in Plant(tile)) { }
                    _later = null;
                }
        return _cells.GetValueOrDefault((Index(x), Index(y)), Nothing);
    }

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

    /// <summary>The buildings that may stand in the way, some of them more than once, and from which height on they stick out over their walls.</summary>
    internal Found Buildings(Rect way) => new(_buildings, way);

    /// <summary>Goes through them without making anything, because the camera asks many times a frame.</summary>
    internal struct Found(Dictionary<(int, int), (Plot Walls, float Eaves)[]> all, Rect way)
    {
        readonly int _x1 = (int)Math.Floor(way.X1 / Block), _y1 = (int)Math.Floor(way.Y1 / Block);
        int _x = (int)Math.Floor(way.X0 / Block), _y = (int)Math.Floor(way.Y0 / Block) - 1, _i = -1;
        (Plot Walls, float Eaves)[] _here = [];

        public readonly Found GetEnumerator() => this;
        public readonly (Plot Walls, float Eaves) Current => _here[_i];

        public bool MoveNext()
        {
            while (++_i >= _here.Length)
            {
                if (++_y > _y1) (_x, _y) = (_x + 1, (int)Math.Floor(way.Y0 / Block));
                if (_x > _x1) return false;
                (_here, _i) = (all.GetValueOrDefault((_x, _y), []), -1);
            }
            return true;
        }
    }

    static IEnumerable<(int, int)> Blocks(Rect r)
    {
        for (int x = (int)Math.Floor(r.X0 / Block); x <= (int)Math.Floor(r.X1 / Block); x++)
            for (int y = (int)Math.Floor(r.Y0 / Block); y <= (int)Math.Floor(r.Y1 / Block); y++) yield return (x, y);
    }

    static int Index(double v) => (int)Math.Floor(v / Cell);
}
