using System.Globalization;

namespace CityGen;

/// <summary>
/// Turns the plan into the layout. Order: landmarks, then lots along each road (wide roads first, so they get the corners),
/// then what belongs to a road (paint, lights, poles, rails, parked cars), then green and the horizon.
/// </summary>
public sealed partial class CityBuilder
{
    sealed record Land(string Type, double Width, double Depth, double Weight);   // a way to use a lot
    sealed class Lot
    {
        public required Road Road;
        public required int Side, Index;
        public required double Start;
        public required Land Use;
        public double Width;
        public int Corner;                       // -1 or 1: the end of the lot that lies at an intersection
        public LotPlan? Order;
        public string Id = "";
        public Home? Home;                       // see Homes.cs
        public double Middle => Start + Width / 2;
        public Func<double, double> U = u => u;  // from what Start and Width count in to positions on the road. See Measure
        public double At => U(Middle);
    }

    const double Eps = .01, StationHalf = 15;
    public const double StationWidth = 26, StationDepth = 11.4;
    static readonly Land[] Shopping =
    {
        new("zakkyo_48", 5.1, 9, 3), new("zakkyo_56", 5.9, 9, 4), new("zakkyo_66", 6.9, 9, 3), new("ramen", 7.0, 8, 1.2),
    };
    static readonly Land[] Houses =
    {
        new("house_74", 9.4, 9.9, 3), new("house_86", 10.6, 9.9, 2.5), new("townhouse", 6.0, 8.7, 4), new("apartment_120", 13.0, 9.6, 1),
    };
    static readonly Land[] OldTown =
    {
        new("machiya_54", 6.1, 8.2, 3), new("machiya_64", 7.1, 8.2, 4), new("machiya_74", 8.1, 8.2, 2), new("kura", 6.0, 7.4, 1.2),
    };
    static readonly Land[] Downtown =
    {
        new("office_160", 17.4, 16.5, 3), new("office_120", 13.2, 14.5, 3.5), new("zakkyo_66", 6.9, 9, 1.4),
    };
    static readonly Land[] Harbor =
    {
        new("warehouse_140", 15.4, 13.4, 3), new("warehouse_180", 19.4, 13.4, 2), new("yard_120", 13.0, 11, 1.4),
    };
    static readonly Land Konbini = new("konbini", 12.8, 9, 0);
    static readonly Land FarmLot = new("farm", 22, 20, 0);                        // only where a lot line asks for it. The land of Farm in Density.cs
    static readonly string[] CityWalls = { "wall_cream", "wall_mint", "wall_brick", "wall_gray", "wall_pink", "wall_blue" };
    static readonly string[] HouseWalls = { "wall_cream", "wall_mint", "wall_pink", "wall_gray", "white", "wall_blue" };
    static readonly string[] HouseRoofs = { "roof_blue", "roof_brown", "roof_gray", "roof_brown" };
    // the walls and roofs that come up by themselves; a color can be there more than once
    static readonly string[] None = Array.Empty<string>();
    static readonly Dictionary<string, (string[] Walls, string[] Roofs)> Looks = new()
    {
        ["zakkyo"] = (CityWalls, None), ["ramen"] = (None, new[] { "roof_brown", "roof_gray", "roof_blue" }), ["house"] = (HouseWalls, HouseRoofs), ["townhouse"] = (HouseWalls, HouseRoofs),
        ["apartment"] = (new[] { "wall_gray", "wall_cream" }, None), ["machiya"] = (new[] { "wall_cream", "white", "wall_cream", "wood", "stone", "wall_cream" }, new[] { "roof_gray", "roof_blue", "roof_gray", "roof_brown" }),
        ["office"] = (new[] { "wall_gray", "wall_blue", "white", "wall_cream", "wall_pink", "wall_mint" }, None),
        ["warehouse"] = (new[] { "wall_brick", "wall_blue", "wall_cream", "wall_mint", "wall_brick", "wall_gray" }, new[] { "roof_gray", "roof_brown", "roof_blue", "roof_gray" }),
    };

    /// <summary>The colors that the walls and the roof of a type can have by themselves.</summary>
    public static (string[] Walls, string[] Roofs) Colors(string type) => Catalog.OwnType(type) is { } own ? (own.Walls.Distinct().ToArray(), own.Roofs.Distinct().ToArray())
        : Looks.TryGetValue(type, out var l) ? (l.Walls.Distinct().ToArray(), l.Roofs.Distinct().ToArray()) : (None, None);

    static readonly string[] Words = { "歯科", "英会話", "カラオケ", "旅行", "居酒屋", "美容室", "寿司", "内科", "学習塾", "麻雀", "喫茶", "写真", "ホテル", "囲碁", "焼肉", "そろばん" };
    static readonly (string Board, string Ink)[] SignColors =
        { ("red", "white"), ("yellow", "ink"), ("blue", "white"), ("white", "red"), ("green", "white"), ("orange", "white"), ("pink", "white") };
    static readonly (string Word, string Board, string Ink)[] Boards =
    {
        ("桜カメラ", "red", "white"), ("ミドリ電機", "green", "white"), ("コーラ", "vermilion", "white"), ("天神ビール", "yellow", "ink"), ("カセット", "indigo", "yellow"), ("石けん", "white", "blue"),
    };
    static readonly (string Word, string Cloth, string Ink, string Board)[] Trades =
    {
        ("茶", "green", "white", "お茶"), ("そば", "indigo", "white", "手打そば"), ("だんご", "pink", "white", "だんご"), ("酒", "wood", "white", "地酒"),
        ("うなぎ", "vermilion", "white", "うなぎ"), ("和菓子", "teal", "white", "和菓子"), ("豆腐", "white", "black", "とうふ"), ("宿", "indigo", "white", "旅の宿"),
        ("傘", "red", "white", "和傘"), ("筆", "wood", "white", "筆と紙"), ("薬", "green", "white", "漢方薬"), ("せんべい", "orange", "white", "せんべい"),
    };

    readonly Plan _plan;
    readonly Layout _layout;
    readonly double _deepest;                                                     // of all lots that may come up here
    readonly Dictionary<string, List<AreaPlan>> _areas;                           // that count for the streets of a section, the first ones first
    readonly Crossings _crossings;
    readonly bool _turned;                                                        // some road bends or runs at an angle
    readonly Dictionary<Road, Plot[]> _corridors;
    readonly Dictionary<Road, Rect> _around;                                      // the box around each corridor
    readonly Nearby _streets;                                                     // all corridors
    readonly List<Plot> _taken = new();                                           // lots and landmarks. It only grows, see Taken
    readonly Nearby _lots = new([], 0);                                           // the first _known of _taken
    int _known;
    readonly List<(Road Road, double At, int Side)> _open = new();                // landmark fronts, kept free of rails and parked cars

    readonly List<Railway> _railways = new();

    readonly Relief? _relief;
    readonly List<Rect> _walls = new();                                           // steps in the ground, where nothing can stand

    readonly List<Mistake> _mistakes;

    public static Layout Build(Plan plan)
    {
        var mistakes = new List<Mistake>();
        if (plan.Roads.Count == 0) mistakes.Add(new(plan.Line, "there are no roads"));
        var layout = mistakes.Count == 0 ? Build(plan, mistakes) : null;
        return mistakes.Count == 0 ? layout! : throw new PlanException(mistakes);
    }

    /// <summary>Builds on after a mistake. The plan has at least one road.</summary>
    internal static Layout Build(Plan plan, List<Mistake> mistakes) => Steps(plan, mistakes).Last()!;
    /// <summary>The same in short steps, see Beside.</summary>
    internal static IEnumerable<Layout?> Steps(Plan plan, List<Mistake> mistakes) => plan.Pad is { } pad ? [Bare(pad)] : new CityBuilder(plan, mistakes).Run();

    /// <summary>A pad on which nothing stands yet.</summary>
    static Layout Bare(Rect pad)
    {
        var layout = new Layout { Bounds = pad, Start = ((pad.X0 + pad.X1) / 2, (pad.Y0 + pad.Y1) / 2, 0) };
        layout.Add("asphalt").Marks.Add(new("road", pad));
        return layout;
    }

    CityBuilder(Plan plan, List<Mistake> mistakes)
    {
        (_plan, _mistakes) = (plan, mistakes);
        _crossings = new(plan);
        _turned = plan.Roads.Exists(r => r.Course != null);
        _corridors = plan.Roads.ToDictionary(r => r, r => r.Plots(r.A - Reach(r, r.A, true), r.B + Reach(r, r.B, true), -r.Half - r.Walk, r.Half + r.Walk).ToArray());
        _around = _corridors.ToDictionary(c => c.Key, c => c.Value.Select(p => p.Around).Aggregate((p, q) => new(Math.Min(p.X0, q.X0), Math.Min(p.Y0, q.Y0), Math.Max(p.X1, q.X1), Math.Max(p.Y1, q.Y1))));
        _streets = new(Corridors(), 0);
        _thinned = plan.Sections.Append("").Distinct().Where(s => Thinned(s) || plan.Areas.Exists(a => a.Built < 1 && (s == "" || a.Line.Section == "" || a.Line.Section == s))).ToHashSet();
        _deepest = plan.Areas.Select(a => a.Zone).Append(Usual).Max(z => plan.Roads.Max(r => Deepest(r, z)));
        // An area of a section goes before those that all share. A street that they share has the areas of all of them
        _areas = plan.Sections.Append("").Distinct().ToDictionary(s => s, s => plan.Areas.Where(a => s == "" || a.Line.Section == "" || a.Line.Section == s).OrderBy(a => a.Line.Section == "").ToList());
        var all = Corridors().Select(r => r.Around.Grow(11)).ToArray();
        _relief = plan.Relief();
        if (_relief != null) all = all.Append(_relief.Land).ToArray();
        _layout = new Layout
        {
            Bounds = new(all.Min(r => r.X0), all.Min(r => r.Y0), all.Max(r => r.X1), all.Max(r => r.Y1)), Relief = _relief, Canals = plan.Canals, Fences = plan.Fences.ToList(),
        };
    }

    // ------------------------------------------------------------ geometry
    /// <summary>How far a road's surface reaches past its end, so that corners close.</summary>
    double Reach(Road r, double end, bool walk)
    {
        foreach (var c in _crossings[r])
            if (Math.Abs(c.U - end) <= 1)
            {
                if (r.Course == null && c.Other.Course == null) return c.Other.Half + (walk ? c.Other.Walk : 0);
                // At an angle one of its corners comes out farther than the other. Where the other road goes on, both only have to be on that one; where it
                // ends too, the first corner reaches its far side
                var (a, b) = (r.Way(c.U), c.Other.Way(c.V));
                double sin = Math.Abs(a.X * b.Y - a.Y * b.X), cos = Math.Abs(a.X * b.X + a.Y * b.Y), mine = r.Half + (walk ? r.Walk : 0), its = c.Other.Half + (walk ? c.Other.Walk : 0);
                double exact = Crossings.Where(r, 0, c.Other, 0, c.U, c.V).U, more = end == r.A ? r.A - exact : exact - r.B;      // the plan may end it a little beside the middle of the other
                return more + (c.Plus && c.Minus ? Math.Max(mine * cos - c.Other.Half, 0) / sin : Math.Max(its - mine * cos, 0) / sin);
            }
        foreach (var j in _crossings.Joints)
            if (j.A == r && Math.Abs(j.U - end) <= 1 || j.B == r && Math.Abs(j.V - end) <= 1)
            {
                var (a, b) = (j.A.Way(j.U), j.B.Way(j.V));
                return (r.Half + (walk ? r.Walk : 0)) * Math.Tan(Math.Asin(Math.Min(Math.Abs(a.X * b.Y - a.Y * b.X), 1)) / 2);
            }
        return 0;
    }
    IEnumerable<Plot> Carriage(Road r) => r.Plots(r.A - Reach(r, r.A, false), r.B + Reach(r, r.B, false), -r.Half, r.Half);
    /// <summary>A road with its sidewalks.</summary>
    IEnumerable<Plot> Corridors() => _plan.Roads.SelectMany(r => _corridors[r]);
    /// <summary>All that is taken by now, by where it is.</summary>
    Nearby Taken()
    {
        for (; _known < _taken.Count; _known++) _lots.Add(_taken[_known]);
        return _lots;
    }
    /// <summary>Whether the corridors of two roads lie over each other.</summary>
    bool Touch(Road r, Road o)
    {
        var (mine, its) = (_around[r], _around[o]);
        if (!mine.Overlaps(its)) return false;
        var close = _corridors[o].Where(q => q.Around.Overlaps(mine)).ToArray();
        return close.Length > 0 && _corridors[r].Any(p => p.Around.Overlaps(its) && Array.Exists(close, q => p.Overlaps(q)));
    }
    static int Facing(Road r, int side, double u) => r.Vertical ? (side > 0 ? 270 : 90) : (side > 0 ? 0 : 180) + r.Turn(u);
    /// <summary>+1 when a building's own x axis runs the same way as the road's coordinate.</summary>
    static int Along(Road r, int side) => r.Vertical ? -side : side;
    public static string SideName(Road r, int side) => side > 0 ? r.Sides.Plus : r.Sides.Minus;

    /// <summary>
    /// Land beside a road that is laid out from one place on it: from u0 to u1 along the road and from v0 to v1 away from its middle. On a bend it is still a rectangle,
    /// as the building is that stands there, and back is how far it moves away from the road.
    /// </summary>
    static Plot Ground(Road r, int side, double at, double u0, double u1, double v0, double v1, double back = 0)
    {
        if (r.Course == null) return r.Band(u0, u1, side * v0, side * v1);
        var (x, y) = r.At(at, 0);
        return Plot.At(Rect.Of(u0 - at, side * (v0 + back), u1 - at, side * (v1 + back)), x, y, r.Turn(at));
    }

    /// <summary>How far something straight has to stand back from the front of the lots, so that the sidewalk bends past it. half: of its width. n: places looked at to each side; wide land needs more, or the bend comes closest between two of them.</summary>
    static double Back(Road r, int side, double at, double half, int n = 12)
    {
        if (r.Course == null) return 0;
        var front = Ground(r, side, at, at, at, 0, 0);
        double back = 0;
        for (int i = -n; i <= n; i++)
        {
            var (x, y) = r.At(at + half * 1.5 * i / n, side * r.Front);
            var (u, v) = front.FromLand(x, y);
            if (Math.Abs(u) <= half + .5) back = Math.Max(back, side * v - r.Front);
        }
        return back;
    }

    /// <summary>
    /// The meters that lots have along one side of a road, counted from the block that a is in, so that they stay when another street joins. On a bend their backs come together or their fronts do, so there they are measured where they
    /// are closest. Beside a straight road these are the positions on it.
    /// </summary>
    sealed class Measure
    {
        const double Step = .5;
        readonly double _a;
        readonly double[]? _t;
        public readonly double Start, End;
        public Measure(Road r, int side, double a, double b, double depth)
        {
            (_a, Start, End) = (Math.Floor(a / Block) * Block, a, b);
            if (r.Course == null) return;
            _t = new double[(int)((Math.Ceiling(b / Block) * Block - _a) / Step) + 1];
            _t[0] = _a;
            for (int i = 1; i < _t.Length; i++)
            {
                double u = Math.Clamp(_a + (i - .5) * Step, r.A - 20, r.B + 20), most = Step;      // straight on before its beginning and after its end
                foreach (double off in new[] { r.Front, r.Front + depth })
                {
                    var ((ax, ay), (bx, by)) = (r.At(u - 1, side * off), r.At(u + 1, side * off));
                    var way = r.Way(u);
                    most = Math.Min(most, ((bx - ax) * way.X + (by - ay) * way.Y) / 2 * Step);
                }
                _t[i] = _t[i - 1] + Math.Max(most * .985, .1);                  // buildings turn by whole degrees, so each needs a little more room
            }
            (Start, End) = (T(a), T(b));
        }
        public double T(double u)
        {
            if (_t == null) return u;
            double k = Math.Clamp((u - _a) / Step, 0, _t.Length - 1.000001);
            return _t[(int)k] + (_t[(int)k + 1] - _t[(int)k]) * (k - (int)k);
        }
        public double U(double t)
        {
            if (_t == null) return t;
            int i = Math.Clamp(Array.BinarySearch(_t, t) is var k && k < 0 ? ~k - 1 : k, 0, _t.Length - 2);
            return _a + (i + Math.Clamp((t - _t[i]) / (_t[i + 1] - _t[i]), 0, 1)) * Step;
        }
    }

    /// <summary>Plots by where they are, for places that ask what lies within some meters of them. A large town has thousands.</summary>
    sealed class Nearby
    {
        const double Cell = 20;
        static readonly List<Plot> Nothing = [];
        readonly Dictionary<(int, int), List<Plot>> _cells = new();
        static int Of(double v) => (int)Math.Floor(v / Cell);

        public Nearby(IEnumerable<Plot> plots, double within)
        {
            foreach (var p in plots) Add(p, within);
        }

        public void Add(Plot p, double within = 0)
        {
            var a = p.Around.Grow(within);
            for (int i = Of(a.X0); i <= Of(a.X1); i++)
                for (int j = Of(a.Y0); j <= Of(a.Y1); j++)
                {
                    if (!_cells.TryGetValue((i, j), out var here)) _cells[(i, j)] = here = [];
                    here.Add(p);
                }
        }

        /// <summary>All that may touch this box, some more than once.</summary>
        public List<Plot> Over(Rect a)
        {
            var found = new List<Plot>();
            for (int i = Of(a.X0); i <= Of(a.X1); i++)
                for (int j = Of(a.Y0); j <= Of(a.Y1); j++)
                    if (_cells.TryGetValue((i, j), out var here)) found.AddRange(here);
            return found;
        }

        /// <summary>All that are close enough, and some that aren't.</summary>
        public List<Plot> At(double x, double y) => _cells.GetValueOrDefault((Of(x), Of(y)), Nothing);
    }

    /// <summary>Paint or surface along a road.</summary>
    static void Paint(Layout.Section s, Road r, string kind, double a, double b, double off0, double off1)
    {
        if (r.Course == null) { s.Marks.Add(new(kind, r.Band(a, b, off0, off1))); return; }
        var (right, left) = (Math.Min(off0, off1), Math.Max(off0, off1));
        if (kind != "dash") s.Strips.Add(new(kind, r.Course, a + Road.Lead, b + Road.Lead, right, left, right, left));
        else for (double u = a + 1.5; u + 2 <= b + .001; u += 5) s.Strips.Add(new(kind, r.Course, u + Road.Lead, u + 2 + Road.Lead, right, left, right, left));
    }
    static readonly Zone Usual = new("houses");                                   // land in no area
    Zone ZoneAt(double x, double y, string section = "") => _areas[section].Find(a => a.Land.Contains(x, y))?.Zone ?? Usual;
    string AreaAt(double x, double y, string section = "") => ZoneAt(x, y, section).Type;
    /// <summary>What the area there says about its trees, or null.</summary>
    double? TreesAt(double x, double y) => _areas[""].Find(a => a.Land.Contains(x, y))?.Trees;
    static string Whole(double v) => Math.Round(v).ToString(CultureInfo.InvariantCulture);
    static bool Leaves(Meeting c, int side) => side > 0 ? c.Plus : c.Minus;

    /// <summary>Is u clear of every intersection by pad? side 0: any side, otherwise only roads leaving on that side.</summary>
    bool Clear(Road r, double u, double pad, int side = 0) =>
        _crossings[r].TrueForAll(c => side != 0 && !Leaves(c, side) || Math.Abs(u - c.U) >= c.Half + pad) && !OnRails(r, u, pad);
    /// <summary>Is a length of a road without sidewalks across from the end of a street? A truck that turns out of it needs all of the asphalt there.</summary>
    bool AcrossEnd(Road r, int side, double a, double b) => r.Flush && _crossings[r].Exists(c => !Leaves(c, side) && c.Other.Half >= 2.5 && a < c.U + c.Half && b > c.U - c.Half);
    bool OnRails(Road r, double u, double pad) => _layout.LevelCrossings.Exists(c => c.Road == r && Math.Abs(u - c.U) < c.Reach + pad);

    static void Put(Layout.Section s, Road r, int side, double u, double off, string name, double lx = 0, double ly = 0, double z = 0, int turn = 0, params string[] paint)
    {
        int t = Facing(r, side, u);
        var (x, y) = r.At(u, r.Course == null ? side * off : 0);
        var (dx, dy) = Piece.Rotate(lx, r.Course == null ? ly : off + ly, t);
        s.Pieces.Add(new Piece(name, x + dx, y + dy, z, r.Course == null ? (t + turn) % 360 : ((t + turn) % 360 + 360) % 360, paint));
    }

    IEnumerable<Layout?> Run()
    {
        CheckRoads();
        PlaceHeights();
        PlaceRailways();
        foreach (var r in _plan.Roads.Where(r => r.Green > 0))
            foreach (int k in new[] { -1, 1 }) _taken.AddRange(r.Plots(r.A, r.B, k * (r.Half + r.Walk), k * r.Front));
        foreach (var f in _plan.Footbridges) foreach (int k in new[] { -1, 1 }) _open.Add((f.Road, f.At + (f.Road.Vertical ? 1 : -1) * 6.5, k));
        yield return null;
        foreach (var m in _plan.Landmarks) { PlaceLandmark(m); yield return null; }
        if (_plan.Probe?.Landmark is { } asks)
            for (double u = Math.Ceiling(asks.Road.A / Probe.Step) * Probe.Step; u <= asks.Road.B; u += Probe.Step)
                _plan.Probe.Found.Add((u, NoRoom(asks with { At = u }, LandOf(asks with { At = u })), u, u));
        var orders = new HashSet<LotPlan>(_plan.Lots);
        foreach (var r in _plan.Roads.Select((r, i) => (r, i)).OrderBy(p => _plan.Sections.IndexOf(p.r.Section)).ThenBy(p => p.r.Rank).ThenBy(p => p.i).Select(p => p.r))
        {
            foreach (int side in new[] { -1, 1 })
                foreach (var (a, b, zone) in Frontages(r, side))
                {
                    if (zone.Type is "park" or "plaza") continue;
                    _layout.Stretches.Add(new(r, side, a, b, zone.Type, ReferenceEquals(zone, Usual)));
                    PlaceLots(r, side, a, b, zone, orders);
                    yield return null;
                }
            PlaceRoad(r);
            yield return null;
        }
        FillCorners();
        foreach (var _ in FillGaps()) yield return null;
        CloseShort();
        EdgeLanes();
        Spread();
        foreach (var o in orders)
            _mistakes.Add(new(o.Line, o.At < o.Road.A || o.At > o.Road.B ? $"{o.Road.Name} runs from {o.Road.A:0.#} to {o.Road.B:0.#}, so there is no lot at {o.At:0.#}"
                : $"there is no building lot at {o.At:0.#} on the {SideName(o.Road, o.Side)} side of {o.Road.Name}: a crossing, a landmark or the back of another road's lots is there. Pick a spot in front of a building on the map"));
        PlacePlazas();
        yield return null;
        PlacePiers();
        yield return null;
        foreach (var _ in PlaceGreen()) yield return null;
        // what grows beside a street or behind the houses came through the ramp of an elevated road
        foreach (var section in _layout.Sections) section.Pieces.RemoveAll(p => Grows(p) is { High: > 0 } g && IntoDeck((p.X, p.Y), (p.X, p.Y), g.High, g.Room));
        GiveWay(_layout);
        PlaceHorizon();
        if (_relief != null)
        {
            yield return null;
            Stand();
        }
        yield return _layout;
    }

    /// <summary>
    /// A parked car, a machine or a bench never stands in another one. Lots, corners, gaps and curbs each put theirs without looking at what
    /// the others put, so the later one gives way here.
    /// </summary>
    public static void GiveWay(Layout layout)
    {
        var parked = new Nearby([], 0);
        foreach (var section in layout.Sections)
            section.Pieces.RemoveAll(p =>
            {
                if (!Catalog.GivesWay(p.Name)) return false;
                var solids = p.Solids().ToArray();
                if (Array.Exists(solids, s => parked.Over(s.Around).Exists(o => o.Overlaps(s)))) return true;
                foreach (var s in solids) parked.Add(s);
                return false;
            });
    }

    void CheckRoads()
    {
        foreach (var (r, why) in _crossings.Wrong.Select(w => (w.Road, w.Why)).Concat(_crossings.Short(_plan))) _mistakes.Add(new(r.Line, why));
        // two that run beside each other
        for (int i = 0; i < _plan.Roads.Count && _turned; i++)
            for (int j = 0; j < i; j++)
            {
                var (r, o) = (_plan.Roads[i], _plan.Roads[j]);
                if (r.Course == null && o.Course == null || !Touch(r, o)) continue;
                bool Meets(double u) => _crossings[r].Exists(c => c.Other == o && Math.Abs(u - c.U) < c.Edge + Math.Max(6, r.Half + r.Walk + .5)) || _crossings.Joints.Exists(t => (t.A, t.B) == (r, o) && Math.Abs(u - t.U) < Math.Max(20, r.Half + r.Walk + 10) || (t.A, t.B) == (o, r) && Math.Abs(u - t.V) < Math.Max(20, r.Half + r.Walk + 10));
                var wide = _corridors[o].Select(p => p.Grow(r.Half + r.Walk)).Where(p => p.Around.Grow(.01).Overlaps(_around[r])).ToArray();
                for (double u = r.A; u <= r.B && wide.Length > 0; u += 2)
                {
                    var (x, y) = r.At(u, 0);
                    if (!Array.Exists(wide, p => p.Contains(x, y))) continue;
                    if (Crossings.Apart(r, o) && _crossings[r].Exists(c => c.Other.Section == "" && Math.Abs(u - c.U) < c.Edge + Math.Max(6, r.Half + r.Walk + .5))) continue;        // across a street that both sections share
                    if (Meets(u) || _crossings.Wrong.Exists(w => w.Road == r)) continue;
                    _mistakes.Add(new(r.Line, FormattableString.Invariant($"{r.Name} runs too close beside {o.Name} near {x:0},{y:0}: move it away from there")));
                    break;
                }
            }
        for (int i = 0; i < _plan.Roads.Count; i++)
            for (int j = 0; j < i; j++)
            {
                var (r, o) = (_plan.Roads[i], _plan.Roads[j]);
                if (r.Vertical != o.Vertical || r.B <= o.A || o.B <= r.A) continue;
                double need = r.Half + r.Walk + o.Half + o.Walk, have = Math.Abs(r.C - o.C);
                if (have < need) _mistakes.Add(new(r.Line, $"{r.Name} runs over {o.Name}, which lies {have:0.#} m beside it: with their sidewalks the two need {need:0.#} m"));
            }
    }

    // ------------------------------------------------------------ heights
    /// <summary>What the ground does before anything stands on it: steps, canals and decks.</summary>
    void PlaceHeights()
    {
        foreach (var r in _plan.Roads.Where(r => r.Course != null))
        {
            const string only = "So far only streets straight along x or y can be there";
            if (_relief != null) _mistakes.Add(new(r.Line, $"{r.Name} bends or runs at an angle, and this hub has heights. {only}"));
            foreach (var c in _plan.Canals) if (_corridors[r].Any(p => p.Overlaps(c.Area))) _mistakes.Add(new(r.Line, $"{r.Name} bends or runs at an angle, and a canal lies in its way. {only}"));
            foreach (var d in _plan.Decks) if (new[] { d.Through[0], d.Through[^1] }.Any(e => r.Plots(r.A, r.B, -r.Half - 1, r.Half + 1).Any(p => p.Contains(e.X, e.Y)))) _mistakes.Add(new(d.Line, $"{d.Name} begins or ends on {r.Name}, which bends or runs at an angle. {only}"));
        }
        foreach (var d in _plan.Decks)
        {
            (double, double) Way((double X, double Y, double Z) a, (double X, double Y, double Z) b) =>
                Math.Abs(b.X - a.X) > Math.Abs(b.Y - a.Y) ? (Math.Sign(b.X - a.X), 0) : (0, Math.Sign(b.Y - a.Y));       // it leaves and arrives along a road
            var deck = new Deck(d.Name, d.Half, d.Walk, d.Through, Way(d.Through[0], d.Through[1]), Way(d.Through[^2], d.Through[^1]));
            _layout.Decks.Add(deck);
            // where it leaves the ground it is still as low as a road
            foreach (var (s, way) in new[] { (0.0, 1), (deck.Line.Length, -1) })
            {
                double foot = 0;
                while (foot < 20 && deck.Line.At(s + way * foot) is var (fx, fy) && deck.At(s + way * foot).Z < (_relief?.Solid(fx, fy).Z ?? 0) + GroundMap.Curb + .03) foot += .1;
                var ((ax, ay), (bx, by)) = (deck.Line.At(s, -deck.Half), deck.Line.At(s + way * foot, deck.Half));
                _layout.Add($"foot of {d.Name}").Marks.Add(new("road", Rect.Of(ax, ay, bx, by)));
            }
            foreach (var (x, y, z) in new[] { d.Through[0], d.Through[^1] })
                if (Math.Abs((_relief?.At(x, y) ?? 0) - z) > .05) _mistakes.Add(new(d.Line, FormattableString.Invariant($"{d.Name} begins or ends at {x:0.#},{y:0.#} at a height of {z:0.##}, and the ground there is at {_relief?.At(x, y) ?? 0:0.##}")));
        }
        PlaceRamps();
        foreach (var c in _plan.Canals)
        {
            _taken.Add(c.Area.Grow(.4));
            // a railing on both banks, and on both sides of every bridge
            bool along = c.Area.X1 - c.Area.X0 > c.Area.Y1 - c.Area.Y0;
            double a = along ? c.Area.X0 : c.Area.Y0, b = along ? c.Area.X1 : c.Area.Y1;
            var over = _plan.Roads.Where(r => r.Course == null && r.Vertical == along && _corridors[r][0].Overlaps(c.Area)).OrderBy(r => r.C).ToList();
            void Rail(double u0, double v0, double u1, double v1) => _layout.Fences.Add(along ? new(u0, v0, u1, v1, true) : new(v0, u0, v1, u1, true));
            foreach (double v in along ? new[] { c.Area.Y0 - .2, c.Area.Y1 + .2 } : new[] { c.Area.X0 - .2, c.Area.X1 + .2 })
            {
                double at = a;
                foreach (var r in over) { Rail(at, v, r.C - r.Half - r.Walk, v); at = r.C + r.Half + r.Walk; }
                Rail(at, v, b, v);
            }
            foreach (var r in over)
                foreach (int k in new[] { -1, 1 }) Rail(r.C + k * (r.Half + r.Walk - .1), (along ? c.Area.Y0 : c.Area.X0) - .2, r.C + k * (r.Half + r.Walk - .1), (along ? c.Area.Y1 : c.Area.X1) + .2);
            foreach (double end in new[] { a, b }) if (end > (along ? _layout.Bounds.X0 : _layout.Bounds.Y0) + 1 && end < (along ? _layout.Bounds.X1 : _layout.Bounds.Y1) - 1) Rail(end, along ? c.Area.Y0 : c.Area.X0, end, along ? c.Area.Y1 : c.Area.X1);
        }
        if (_relief == null) return;
        foreach (var (vertical, from, to) in _relief.Walls())
        {
            double a = vertical ? _relief.Land.Y0 : _relief.Land.X0, b = vertical ? _relief.Land.Y1 : _relief.Land.X1;
            for (double u = a; u < b; u += 2)
            {
                double Z(double v) => vertical ? _relief.At(v, u + 1) : _relief.At(u + 1, v);
                if (Math.Abs(Z(from) - Z(to)) < .4) continue;
                var piece = vertical ? new Rect(from - .3, u, to + .3, u + 2) : new Rect(u, from - .3, u + 2, to + .3);
                _walls.Add(piece);
            }
        }
        _taken.AddRange(_walls.Select(w => (Plot)w));
        foreach (var r in _plan.Roads.Where(r => r.Course == null))
        {
            foreach (var (vertical, from, to) in _relief.Walls())
                if (vertical != r.Vertical && from > r.A && to < r.B && r.At(from, 0) is var a && r.At(to, 0) is var b && Math.Abs(_relief.At(a.X, a.Y) - _relief.At(b.X, b.Y)) is > .02 and var step)
                    _mistakes.Add(new(r.Line, $"{r.Name} runs over the wall at {from:0.#}, a step of {step:0.#} m: give both lines of the heights table the same height at {r.C:0.#}"));
            if (_relief.Tilt(r) is > .02 and var tilt) _mistakes.Add(new(r.Line, $"{r.Name} tilts {tilt * 100:0} % to its side: give the heights table a line at {r.C:0.#} {(r.Vertical ? "in its x line" : "for y")}"));
            if (_relief.Climb(r) is > .2 and var climb) _mistakes.Add(new(r.Line, $"{r.Name} climbs {climb * 100:0} %, and 20 % is the most: bring the heights along it closer together"));
        }
    }

    // ------------------------------------------------------------ rails
    const double Stop = 2;                                          // from the rails' bed to the line where cars stop

    /// <summary>The bed of each railway, and what stands where a street runs over it.</summary>
    void PlaceRailways()
    {
        foreach (var plan in _plan.Railways)
        {
            var way = Railway.Build(plan, _plan, _crossings, Behind, _mistakes);
            if (way == null) continue;
            _railways.Add(way);
            var line = way.Line;
            var bed = line.Plots(line.A, line.B, -Railway.Land, Railway.Land).ToArray();
            if (_relief != null || Array.Exists(bed, p => _plan.Canals.Exists(c => p.Overlaps(c.Area)) || UnderDeck(p, 0))) _mistakes.Add(new(plan.Line, "so far a railway only runs on level ground, in a hub without heights, and not over a canal or under a deck"));
            if (_plan.Areas.Find(a => a.Zone.Type == "plaza" && Array.Exists(bed, p => p.Overlaps(a.Land))) is { } plaza) _mistakes.Add(new(plan.Line, $"the railway runs over the plaza of line {plaza.Line}: move one of them"));
            if (new[] { line.At(line.A, 0), line.At(line.B, 0) }.Any(e => !_layout.Bounds.Contains(e.X, e.Y))) _mistakes.Add(new(plan.Line, FormattableString.Invariant($"the railway leaves the town, which reaches from {_layout.Bounds.X0:0},{_layout.Bounds.Y0:0} to {_layout.Bounds.X1:0},{_layout.Bounds.Y1:0}: end it before")));
            _taken.AddRange(bed);
            _layout.LevelCrossings.AddRange(way.Crossings);
            _layout.Railways.Add(way);
            var rails = _layout.Add("railway");
            foreach (var (kind, a, b) in way.Bed()) Paint(rails, line, kind, a, b, -Railway.Half, Railway.Half);
            for (int i = 0; i < way.Crossings.Count; i++) PlaceLevelCrossing(way, i);
        }

        if (_plan.Platform is { } platform && !_railways.Exists(w => w.Passes)) _mistakes.Add(new(platform.Line, "a platform lies along the rails behind the station, and no railway of this hub runs past one: add a line 'railway <x,y> -> station -> <x,y>'"));

        (double X, double Y) Behind(LandmarkPlan m, double along, double deep)
        {
            var r = m.Road;
            var (_, _, _, beside, back) = LandOf(m);
            double off = beside + back;
            var (x, y) = r.At(m.At, r.Course == null ? m.Side * off : 0);
            var (dx, dy) = Piece.Rotate(along, r.Course == null ? deep : off + deep, Facing(r, m.Side, m.At));
            return (x + dx, y + dy);
        }
    }

    /// <summary>For both ways on the street: the line where cars stop, on the driver's left the sign with its lamps and a barrier, and on the right another barrier. Fences keep cars off the rails beside it.</summary>
    void PlaceLevelCrossing(Railway way, int number)
    {
        var c = way.Crossings[number];
        var r = c.Road;
        var s = _layout.Add($"level crossing {r.Name}/{Whole(c.U)}");
        // the edge of the bed on the arm of the street that runs toward d
        double Edge(double off, int d) => new[] { -1, 1 }.Select(e => d * Crossings.Where(r, off, way.Line, e * Railway.Half, c.U, c.V).U).Max() * d;
        foreach (int d in new[] { -1, 1 })
        {
            int left = r.Vertical ? d : -d;
            double at = c.U + d * (c.Reach + Stop - .35);
            Paint(s, r, "line", Math.Min(at, at + d * .35), Math.Max(at, at + d * .35), left * .12, left * (r.Half - .4));
            foreach (int side in new[] { left, -left })
            {
                if (side != left && r.Rank == 2) continue;          // a lane has one barrier for its whole width
                double off = side * (r.Half + (side == left && r.Walk > 1 ? .95 : r.Flush ? .75 : .4)), u = Edge(off, d) + d * .7;
                var (x, y) = r.At(u, off);
                int turn = r.Vertical ? (d < 0 ? 0 : 180) : ((d < 0 ? 270 : 90) + r.Turn(u) + 360) % 360;
                var post = new Piece(side == left ? "railsignal" : "railgate", x, y, 0, turn);
                s.Pieces.Add(post);
                way.Posts.Add((number, post));
            }
        }
        foreach (int side in new[] { -1, 1 })                        // of the street
            foreach (int e in new[] { -1, 1 })                       // of the rails
            {
                double v = Crossings.Where(r, side * (r.Half + r.Walk), way.Line, e * Railway.Half, c.U, c.V).V;
                v += Math.Sign(v - c.V) * 4.7;
                var (x, y) = way.Line.At(v, e * (Railway.Half + .25));       // on the grass, also where the rails bend
                var fence = new Piece("railfence", x, y, 0, (way.Line.Turn(v) + 360) % 360);
                if (v > way.Line.A + 5 && v < way.Line.B - 5 && !fence.Solids().Any(f => Corridors().Any(p => p.Overlaps(f)))) s.Pieces.Add(fence);
            }
    }

    /// <summary>The loading tracks between a landmark and the railway, with wagons on them. They come off it at the end where no street is in their way. behind: the middle of the back of its land.</summary>
    void PlaceSidings(Layout.Section s, Railway way, BuildingType type, LandmarkPlan mark, (double X, double Y) behind)
    {
        const double apart = RailRules.Apart, turn = RailRules.Parts, next = 24;      // next: so much earlier does each track leave the one beside it
        const double wagon = 20.4, stop = 2.5;
        var line = way.Line;
        line.Locate(behind.X, behind.Y, out double middle, out double off);
        int side = Math.Sign(off), count = type.Tracks;
        double half = type.LandWidth / 2, long_ = half + turn + (count - 1) * next;
        // what is in the way when they come off ahead of the landmark, or behind it
        string? Wrong(int ahead)
        {
            double a = Math.Min(middle - ahead * half, middle + ahead * long_), b = Math.Max(middle - ahead * half, middle + ahead * long_);
            string where = $"from {At(a)} to {At(b)}";
            if (a < line.A + 5 || b > line.B - 5) return $"{where}, where the railway has ended";
            if (way.Crossings.Find(c => c.V + c.Along + 2 > a && c.V - c.Along - 2 < b) is { } street) return $"{where}, where {street.Road.Name} crosses the railway";
            var land = line.Plots(a, b, side * (Railway.Land + .1), side * (count * apart + Railway.Half)).ToArray();
            if (_plan.Roads.Find(o => _corridors[o].Any(c => land.Any(p => p.Overlaps(c, .001)))) is { } road) return $"{where}, where {road.Name} runs";
            return _taken.Exists(t => land.Any(p => p.Overlaps(t, .15))) ? $"{where}, where another landmark stands" : null;
        }
        int free = Wrong(1) == null ? 1 : Wrong(-1) == null ? -1 : 0;
        if (free == 0)
        {
            _mistakes.Add(new(mark.Line, $"the loading tracks of the {mark.Type} need room beside the railway on one side: {Wrong(1)}; and {Wrong(-1)}. Move the landmark, or the street"));
            return;
        }
        _taken.AddRange(line.Plots(Math.Min(middle - free * half, middle + free * long_), Math.Max(middle - free * half, middle + free * long_), side * Railway.Land, side * (count * apart + Railway.Half)));
        for (int track = 1; track <= count; track++)
        {
            // from the buffer stop to where it leaves the railway. d: meters from the middle of the landmark toward that end
            double Beside(double d) => Enumerable.Range(0, track).Sum(j => Math.Clamp((long_ - j * next - d) / turn, 0, 1) is var t ? apart * t * t * (3 - 2 * t) : 0);
            int n = (int)Math.Ceiling((half + long_) / 4);
            var points = Enumerable.Range(0, n + 1).Select(i => -half + 1 + (half + long_ - 1) * i / n).Select(d => line.At(middle + free * d, side * Beside(d))).ToArray();
            (double X, double Y) Along(double d) => line.Way(middle + free * d) is var (wx, wy) ? (wx * free, wy * free) : default;
            var course = new Curve(points, Along(-half + 1), Along(long_));
            var made = new Siding(course, stop, 2 * half - 2);
            way.Sidings.Add(made);
            s.Strips.Add(new("ballast", course, 0, course.Length, -Railway.Half, Railway.Half, -Railway.Half, Railway.Half));
            void Stand(string name, double at, double z, int turned) { var (x, y) = course.At(at); s.Pieces.Add(new Piece(name, x, y, z, ((int)Math.Round(course.Degrees(at)) + turned + 360) % 360) { Base = 0 }); }
            Stand("bufferstop", stop - .6, 0, 180);
            // the track beside the yard is full, and the others hold a few that wait
            int room = (int)((made.To - made.From - 1) / wagon), wagons = track == count ? room : room / 2;
            for (int i = 0; i < wagons; i++) Stand($"flatcar_{1 + (i + track) % 3}", stop + 1 + wagon * (i + .5), Railway.Stands, 0);
        }

        string At(double v) => line.At(v, 0) is var (x, y) ? FormattableString.Invariant($"{x:0},{y:0}") : "";
    }

    /// <summary>Between the station and the track, beside the whole train. gate: where the middle of the station is along the rails, and put: a piece by its place behind the station that looks at the track.</summary>
    void PlacePlatform(Layout.Section s, Railway way, PlatformPlan plan, double gate, int side, LandmarkPlan station, Action<double, double, double, string> put)
    {
        var (stop, ahead) = way.Stop!.Value;
        double middle = stop - ahead * (Timetable.Cars - 1) / 2.0 * Timetable.Apart, half = Timetable.Long / 2 + Platform.More;
        // one board before the station's front half and one behind it, where no roof is over them
        double[] boards = [middle - half * .8, middle + half * .8];
        double building = station.Building is { } own && Catalog.OwnType(own) is { } type ? type.Front + type.Depth : 3.4 + Catalog.Footprint("station").Y1;
        var made = new Platform(way.Line.Course!, middle - half + Road.Lead, middle + half + Road.Lead, side, plan.Width, gate + Road.Lead, StationDepth - building, boards.Select(b => b + Road.Lead).ToArray());
        var land = way.Line.Plots(middle - half, middle + half, side * Railway.Land, side * made.Back).ToArray();
        string where = $"the platform needs the land along the rails from {At(middle - half)} to {At(middle + half)}";
        if (_plan.Roads.Find(o => _corridors[o].Any(c => land.Any(p => p.Overlaps(c, .001)))) is { } road) _mistakes.Add(new(plan.Line, $"{where}, and {road.Name} runs through it: move one of them"));
        else if (_taken.Exists(t => land.Any(p => p.Overlaps(t, .1)))) _mistakes.Add(new(plan.Line, $"{where}, and another landmark stands there: move one of them"));
        _taken.AddRange(land);
        Paint(s, way.Line, "pave_sidewalk", middle - half, middle + half, side * Railway.Half, side * made.Back);
        _layout.Platforms.Add(made);
        string name = station.Building == null ? "ひだまり" : _plan.Title;
        foreach (double b in boards)
            put((b - gate) * -ahead, StationDepth + Platform.BoardBack + .05, Platform.High - GroundMap.Curb + Platform.BoardLow + Platform.BoardHigh * .6, FormattableString.Invariant($"lettering_{Platform.BoardWide * 9:0}_{Platform.BoardHigh * 5:0}_{name}_ink"));

        foreach (var (a, b) in made.Roof) put(((a + b) / 2 - Road.Lead - gate) * -ahead, StationDepth + made.Back - Platform.Lamp, Platform.High - GroundMap.Curb, "rooflamp");

        string At(double v) => way.Line.At(v, 0) is var (x, y) ? FormattableString.Invariant($"{x:0},{y:0}") : "";
    }

    const double PoleTop = 9.7, PoleArm = 1.2;                   // m: how high japan.pole is with its curb, and how far its wires reach to a side, with some room
    /// <summary>The deck or the ramp over some land, as a mistake names it.</summary>
    string Over(Plot land) => _layout.Decks.Find(d => d.Over(land.Around, .6)) is { } d ? $"{(d.OneWay ? "the ramp" : "the deck")} {d.Name}" : "a deck";
    bool UnderDeck(Plot r, double margin) => _layout.Decks.Exists(d => d.Over(r.Around, margin));
    bool UnderDeck(double x, double y, double margin) => UnderDeck(new Rect(x, y, x, y), margin);

    /// <summary>Does something this high on the ground reach into a deck, or closer than margin to its edge? From one place to another, as the wires between two poles.</summary>
    bool IntoDeck((double X, double Y) a, (double X, double Y) b, double top, double margin)
    {
        double from = _relief?.At(a.X, a.Y) ?? 0, to = _relief?.At(b.X, b.Y) ?? 0;
        int n = (int)Math.Ceiling(Math.Sqrt((b.X - a.X) * (b.X - a.X) + (b.Y - a.Y) * (b.Y - a.Y)));
        for (int i = 0; i <= n; i++)
        {
            double t = n == 0 ? 0 : (double)i / n, x = a.X + (b.X - a.X) * t, y = a.Y + (b.Y - a.Y) * t, high = from + (to - from) * t + top;
            if (_layout.Decks.Exists(d => d.Line.Locate(x, y, out double s, out double off) && Math.Abs(off) < d.Edge + margin && d.At(s).Z - Deck.Thick < high)) return true;
        }
        return false;
    }

    void PlacePiers()
    {
        foreach (var d in _layout.Decks)
        {
            double last = -100;
            List<(Piece Piece, Plot Solid)>? things = null;
            var frames = new Dictionary<double, Pier?>();
            Pier? At(double s) => frames.TryGetValue(s, out var f) ? f : frames[s] = Frame(d, s, things ??= Standing(d));
            // whether something can carry the deck close enough behind a frame, on the other side of a wide crossing for example
            bool GoesOn(double s) => Enumerable.Range(22, 13).Any(k => s + k > d.Line.Length || Open(s + k) < Deck.Open || Stands(One(s + k), k) || At(s + k) != null);
            double Open(double s) => d.Line.At(s) is var (x, y) ? d.At(s).Z - (_relief?.At(x, y) ?? 0) : 0;
            Pier One(double s) => d.Line.At(s) is var (x, y) ? new(x, y, _relief?.At(x, y) ?? 0, d.At(s).Z - Deck.Thick, d.Edge, d.Line.Degrees(s)) : throw new InvalidOperationException();
            bool Stands(Pier pier, double far) => !OnAsphalt(pier.Area, r => far < 34 ? r.Walk + .2 : .3) && !_walls.Exists(w => w.Overlaps(pier.Area)) && !_taken.Exists(t => t.Overlaps(pier.Area));
            for (double s = 0; s <= d.Line.Length; s += 1)
            {
                if (Open(s) < Deck.Open || s - last < 22 || d.Left(s) < d.Half) continue;      // none under the narrowing lane of a ramp: its middle is outside it
                var pier = One(s);
                if (!Stands(pier, s - last))
                {
                    if (s - last < 34) continue;
                    // above a road that runs along below it: a frame, as far on as it can be
                    var can = Enumerable.Range(0, s - last > 34 ? 1 : 13).Select(back => s - back).Where(at => At(at) != null).ToList();
                    if (can.Count == 0) continue;
                    s = can.Exists(GoesOn) ? can.Find(GoesOn) : can[0];
                    pier = At(s)!;
                    foreach (var section in _layout.Sections) section.Pieces.RemoveAll(p => Math.Abs(p.X - pier.X) + Math.Abs(p.Y - pier.Y) < 60 && Yields(p) is > 0 and var room && Array.Exists(pier.Legs, l => l.Grow(room).Contains(p.X, p.Y)));
                }
                _layout.Piers.Add(pier);
                last = s;
            }
        }
    }

    /// <summary>Does this lie on a carriageway, or closer to one than so much? A deck asks thousands of times where a column can stand.</summary>
    bool OnAsphalt(Plot area, Func<Road, double> within)
    {
        _asphalt ??= _plan.Roads.Select(r => (r, Carriage(r).ToArray())).Select(r => (r.r, r.Item2, r.Item2.Select(p => p.Around).Aggregate((p, q) => new(Math.Min(p.X0, q.X0), Math.Min(p.Y0, q.Y0), Math.Max(p.X1, q.X1), Math.Max(p.Y1, q.Y1))))).ToArray();
        foreach (var (road, plots, around) in _asphalt)
            if (area.Grow(within(road)) is var a && a.Around is var box && box.Overlaps(around) && Array.Exists(plots, p => p.Around.Overlaps(box) && p.Overlaps(a))) return true;
        return false;
    }
    (Road Road, Plot[] Plots, Rect Around)[]? _asphalt;

    /// <summary>What stops a car within reach of the frames of a deck, except what makes room for them.</summary>
    List<(Piece, Plot)> Standing(Deck d) => _layout.Pieces.Where(p => d.Line.Locate(p.X, p.Y, out _, out double off) && Math.Abs(off) < Widest + 15 && Yields(p) == 0).SelectMany(p => p.Solids().Select(q => (p, q))).ToList();

    /// <summary>How high a plant or a shed is, and how far it reaches to each side. 0: something else.</summary>
    static (double High, double Room) Grows(Piece p) => Yields(p) is > 0 and var room ? (room / .3, room) : Catalog.Kind(p.Name) switch { "shrub" or "tuft" or "flowers" or "pampas" => (1.3, .8), "shed" => (20, 4.5), _ => default };      // a shed stops a car at any height

    /// <summary>How far a street tree has to stand from a column, for its leaves. One that is closer isn't planted. 0: not a tree.</summary>
    static double Yields(Piece p) => Catalog.Kind(p.Name) is "tree" or "crown" ? .3 * int.Parse(p.Name.Split('_')[^1]) : 0;

    const double Widest = 22.5;                                  // from the middle of a deck to the column of a frame, at the most

    /// <summary>A frame with a column on each sidewalk of the road that runs below a deck, or null where none can stand.</summary>
    Pier? Frame(Deck d, double s, List<(Piece Piece, Plot Solid)> things)
    {
        var (x, y) = d.Line.At(s);
        var way = d.Line.Way(s);
        double ground = _relief?.At(x, y) ?? 0, top = d.At(s).Z - Deck.Thick;
        if (top - Pier.Beam - ground < Pier.Clear || !_plan.Roads.Exists(r => r.Locate(x, y, out double u, out double off) && Math.Abs(off) < r.Half && r.Way(u) is var w && Math.Abs(w.X * way.X + w.Y * way.Y) > .9)) return null;
        var pier = new Pier(x, y, ground, top, d.Edge, d.Line.Degrees(s));
        double Side(int side)
        {
            for (double o = d.Edge - Pier.Column; o < Widest; o += .25)
            {
                var leg = pier.Leg(side * o);
                // behind the railing at the curb
                if (!OnAsphalt(leg, _ => .5) && !_walls.Exists(w => leg.Overlaps(w)) && !_taken.Exists(t => t.Overlaps(leg)) && !things.Exists(t => Catalog.Kind(t.Piece.Name) != "guardrail" && t.Solid.Overlaps(leg.Grow(.3)))) return o;
            }
            return 0;
        }
        pier = pier with { Right = Side(-1), Left = Side(1) };
        if (pier.Right == 0 || pier.Left == 0) return null;
        // what is as high as the beam
        var beam = pier.Across.Grow(.8);
        if (things.Exists(t => Catalog.Kind(t.Piece.Name) is "light" or "pole" or "arch" or "footbridge" && t.Solid.Overlaps(beam)) || _layout.Wires.Any(w => beam.Meets((w.X0, w.Y0), (w.X1, w.Y1)))) return null;
        return pier;
    }

    // A hub on a hill is a large one: it uses few different models, each many times, because every model costs several draw calls.

    /// <summary>On a slope all parts of a building stand on one height: that of the ground in the middle of its front.</summary>
    void Stand()
    {
        foreach (var s in _layout.Sections)
        {
            if (s.On is not { } on) continue;
            double middle = s.Landmark?.At ?? (s.Along.From + s.Along.To) / 2;
            var (x, y) = on.Road.At(middle, on.Side * on.Road.Front);
            double z = _relief!.At(x, y) + GroundMap.Curb;
            for (int i = 0; i < s.Pieces.Count; i++)
                if (Catalog.IsBuilding(s.Pieces[i].Name) || Catalog.Kind(s.Pieces[i].Name) is "shop" or "blade" or "board" or "lettering" or "trade" or "roof") s.Pieces[i] = s.Pieces[i] with { Base = z };
        }
    }

    // ------------------------------------------------------------ landmarks
    /// <summary>The land that a landmark needs, half as wide and as deep as this, from off beside the middle of its road, and set back so far.</summary>
    (Plot Land, double Half, double Depth, double Off, double Back) LandOf(LandmarkPlan m)
    {
        var (r, own) = (m.Road, Catalog.OwnType(m.Type));
        double half = m.Type switch { _ when own != null => own.LandWidth / 2, "station" => StationHalf, "shrine" => 11, "radiotower" => 20, "crane" => 24, "pagoda" => 14, _ => 27 };
        double depth = m.Type switch { _ when own != null => own.LandDepth, "station" => StationDepth, "shrine" => 25, "radiotower" => 38, "crane" => 24, "pagoda" => 32, _ => 30 };
        double off = r.Half + r.Walk, back = Back(r, m.Side, m.At, half, (int)Math.Ceiling(half * 6));
        return (Ground(r, m.Side, m.At, m.At - half, m.At + half, off, off + depth, back), half, depth, off, back);
    }

    /// <summary>Why a landmark has no room on its land, among what stands so far. Null: it has.</summary>
    string? NoRoom(LandmarkPlan m, (Plot Land, double Half, double Depth, double Off, double Back) its)
    {
        var (r, land) = (m.Road, its.Land);
        string where = $"the {m.Type} needs the land from {m.At - its.Half:0.#} to {m.At + its.Half:0.#} along {r.Name}, {its.Depth:0.#} m deep";
        if (m.At < r.A || m.At > r.B) return $"{r.Name} runs from {r.A:0.#} to {r.B:0.#}, so the {m.Type} can't stand at {m.At:0.#}";
        if (_plan.Roads.Find(o => (o != r || r.Course != null) && _corridors[o].Any(p => p.Overlaps(land, .001))) is { } road) return $"{where}, and {road.Name} runs through it: move one of them";
        if (_taken.Exists(t => t.Overlaps(land, .1))) return $"{where}, and {(_railways.Exists(w => w.Line.Plots(w.Line.A, w.Line.B, -Railway.Land, Railway.Land).Any(p => p.Overlaps(land, .1))) ? "the railway runs through it" : "another landmark is there")}: move one of them";
        if (_layout.Ramps.Find(o => o.Deck.Over(land.Around, .6)) is { } ramp) return $"{where}, and the ramp {ramp.Deck.Name} runs over it: move one of them";
        return null;
    }

    void PlaceLandmark(LandmarkPlan m)
    {
        var r = m.Road;
        var s = _layout.Add($"landmark {m.Type}");
        (s.Landmark, s.On) = (m, (r, m.Side));
        var own = Catalog.OwnType(m.Type);
        var (land, half, depth, off, back) = LandOf(m);
        void P(string name, double lx, double ly, int turn = 0, params string[] paint) => Put(s, r, m.Side, m.At, off + back, name, lx, ly, 0, turn, paint);
        Plot Land(double u0, double u1, double v0, double v1) => Ground(r, m.Side, m.At, u0, u1, v0, v1, back);
        s.Land = land;
        if (r.Course != null) Paint(s, r, "pave_sidewalk", Math.Max(m.At - half, r.A), Math.Min(m.At + half, r.B), m.Side * off, m.Side * (off + back + .3));
        if (NoRoom(m, (land, half, depth, off, back)) is { } why) _mistakes.Add(new(m.Line, why));
        _taken.Add(land);
        _open.Add((r, m.At, m.Side));
        var dice = Roll($"landmark {m.Type}");
        void Name(double front) { if (Catalog.NameSpot(m.Type) is { } sign) Put(s, r, m.Side, m.At, off + back, sign.Piece(m.Name != "" ? m.Name : _plan.Names.GetValueOrDefault(m.Type, "")), sign.X, front + sign.Y, sign.Z, 0); }
        if (own != null)
        {
            if (own.Paving != "") s.Marks.Add(Mark.On(own.Paving, land));
            // left and right as seen from the road, like everything of a building
            int right = Along(r, m.Side);
            foreach (var g in own.Grounds) s.Marks.Add(Mark.On(g.Kind, Land(m.At + right * g.Area.X0, m.At + right * g.Area.X1, off + g.Area.Y0, off + g.Area.Y1)));
            P(m.Type, 0, own.Front, 0, own.Walls.Length > 0 ? dice.Of("wall", own.Walls) : "", own.Roofs.Length > 0 ? dice.Of("roof", own.Roofs) : "");
            Name(own.Front);
            foreach (var t in own.Things) P(t.Piece, t.X, t.Y, t.Turn, t.Color == "" ? Array.Empty<string>() : new[] { t.Color });
            if (own.Tracks > 0)
            {
                var (x, y) = r.At(m.At, r.Course == null ? m.Side * (off + back) : 0);
                var (dx, dy) = Piece.Rotate(0, (r.Course == null ? 0 : off + back) + depth, Facing(r, m.Side, m.At));
                if (_railways.Find(w => w.Past.Contains(m.Type)) is { } rails) PlaceSidings(s, rails, own, m, (x + dx, y + dy));
                else _mistakes.Add(new(m.Line, $"the {m.Type} has loading tracks, and no railway of this hub runs past it: write a line 'railway <x,y> -> {m.Type} -> <x,y>'"));
            }
        }
        else if (m.Type == "station")
        {
            s.Marks.Add(Mark.On("pave_stone", land));
            if (m.Building != null)
            {
                P(m.Building, 0, Catalog.OwnType(m.Building)!.Front);
                foreach (double x in new[] { -11.5, -6.3 }) P("taxi", x, 1.6);
            }
            else
            {
                P("station", 0, 3.4);
                foreach (int k in new[] { -1, 1 }) P("railfence", k * 10.7, 5.0);
                P("taxi", -9.6, 1.6);
                P("vending_red", 7.4, 3.9);
                P("vending_blue", 8.6, 3.9);
                P("tree_1_7", 12.2, 2.4, 0, "blossom");
            }
            if (_plan.Railways.Exists(w => w.Station))
            {
                // its nose is on the left, seen from the street
                foreach (var way in _railways.Where(w => w.Passes))
                {
                    var front = Piece.Rotate(-1, 0, Facing(r, m.Side, m.At));
                    var (x, y) = r.At(m.At, r.Course == null ? m.Side * (off + back) : 0);
                    double deep = Railway.Behind(_plan) + (r.Course == null ? 0 : off + back);
                    var (dx, dy) = Piece.Rotate(-8, deep, Facing(r, m.Side, m.At));
                    way.Line.Locate(x + dx, y + dy, out double v, out _);
                    way.Stop = (v, way.Line.Way(v) is var (wx, wy) && wx * front.X + wy * front.Y > 0 ? 1 : -1);
                    if (_plan.Platform is not { } wanted) continue;
                    var (gx, gy) = Piece.Rotate(0, deep, Facing(r, m.Side, m.At));
                    way.Line.Locate(x + gx, y + gy, out double gate, out _);
                    way.Line.Locate(x, y, out _, out double front0);
                    PlacePlatform(s, way, wanted, gate, Math.Sign(front0), m, (lx, ly, z, name) => Put(s, r, m.Side, m.At, off + back, name, lx, ly, z, 180));
                }
                return;
            }
            // the line runs behind the whole side of the city
            var line = Land(m.At - 140, m.At + 140, off + 11.4, off + 16);
            if (_turned && _plan.Roads.Find(o => _corridors[o].Any(p => p.Overlaps(line))) is { } under)
                _mistakes.Add(new(m.Line, $"the rails behind the station run straight on for 140 m both ways, and {under.Name} is in their way: write a line 'railway <x,y> -> station -> <x,y>', whose rails bend and which streets can cross"));
            _taken.Add(line);
            for (int i = -3; i <= 3; i++) P("track", i * 40, 13.6);
            P("train", -8, 13.6);
        }
        else if (m.Type == "radiotower")
        {
            s.Marks.Add(Mark.On("pave_stone", land));
            P("radiotower", 0, 21);
            foreach (int k in new[] { -1, 1 })
            {
                for (int i = 0; i < 4; i++) P($"tree_{1 + i % 2}_10", k * 17.5, 4 + i * 9.5, 0, i % 2 == 0 ? "leaf" : "blossom");
                P(k < 0 ? "vending_red" : "vending_blue", k * 9.5, 5);
            }
            P("taxi", -8, 1.8);
        }
        else if (m.Type == "crane")
        {
            // the quay runs along the whole side of the hub
            s.Marks.Add(Mark.On("pave_concrete", land));
            var quay = Land(m.At - 90, m.At + 90, off + depth - 9, off + depth);
            s.Marks.Add(Mark.On("pave_concrete", quay));
            _taken.Add(quay);
            P("crane", 0, 17);
            for (int i = 0; i < 4; i++) P($"containers_{1 + i % 3}", -19 + i * 5.2 + (i > 1 ? 22.5 : 0), 5.5, 90);
            for (int i = -2; i <= 2; i++) if (i != 0) P(i % 2 == 0 ? "boat" : "ship", i * 34, depth + (i % 2 == 0 ? 4 : 7), 0);
        }
        else if (m.Type == "pagoda")
        {
            s.Marks.Add(Mark.On("pave_stone", Land(m.At - 2, m.At + 2, off, off + 14)));
            s.Marks.Add(Mark.On("pave_stone", Land(m.At - 8, m.At + 8, off + 12, off + 27)));
            P("pagoda", 0, 19.5);
            foreach (int k in new[] { -1, 1 })
            {
                foreach (double y in new[] { 3.0, 7.0, 11.0 }) P("lantern", k * 3.2, y);
                for (int i = 0; i < 6; i++)
                    P($"tree_{dice.Of($"seed {k} {i}", 1, 2)}_{(i % 2 == 0 ? "14" : "10")}", k * (10 + 1.4 * dice.Unit($"x {k} {i}")), 3 + i * 5.2, 0, dice.Chance($"cherry {k} {i}", .6) ? "blossom" : "leaf");
            }
        }
        else if (m.Type == "school")
        {
            s.Marks.Add(Mark.On("pave_sand", Land(m.At - half, m.At + half, off, off + 17)));
            P("school", 0, 18.5);
            Name(18.5);
            foreach (int k in new[] { -1, 1 })
            {
                for (int i = 0; i < 2; i++) P("railfence", k * (8.5 + i * 9), .6);
                for (int i = 0; i < 4; i++) P($"tree_{1 + i % 2}_14", k * (7 + i * 5.6), 2.6, 0, "blossom");
            }
        }
        else
        {
            s.Marks.Add(Mark.On("pave_stone", Land(m.At - 1.5, m.At + 1.5, off, off + 12)));
            P("torii", 0, 1.8);
            foreach (int k in new[] { -1, 1 })
            {
                foreach (double y in new[] { 5.0, 9.0 }) P("lantern", k * 2.7, y);
                for (int i = 0; i < 6; i++)
                    P($"tree_{dice.Of($"seed {k} {i}", 1, 2)}_{(i < 1 ? "10" : "14")}", k * (7.4 + 1.6 * dice.Unit($"x {k} {i}")), 3 + i * 4.0, 0,
                        dice.Chance($"cherry {k} {i}", i < 2 ? .9 : .15) ? "blossom" : "leaf");
                // among old houses that stand at the asphalt it has a wall as they do
                if (r.Flush)
                {
                    for (int i = 0; i < 9; i++) P("edge_plaster", k * (2.6 + i), .3);
                    for (int i = 0; i < 24; i++) P("edge_plaster", k * 11, .8 + i, 90);
                    continue;
                }
                for (int i = 0; i < 3; i++) P("railfence", k * 11, 4.5 + i * 9 - (i == 2 ? 2 : 0), 90);
                P("railfence", k * 6.5, 25);
            }
            P("shrine", 0, 14.8);
        }
    }

    // ------------------------------------------------------------ lots
    /// <summary>The free stretches along one side of a road, each inside a single area.</summary>
    IEnumerable<(double A, double B, Zone Zone)> Frontages(Road r, int side)
    {
        double off = r.Front + .05;
        double a = r.A - Reach(r, r.A, true), b = r.B + Reach(r, r.B, true);
        var cuts = new List<double> { a, b };
        if (r.Course != null) for (double u = Math.Ceiling(a); u < b; u++) cuts.Add(u);
        else foreach (var area in _areas[r.Section]) cuts.AddRange(r.Vertical ? new[] { area.Land.Y0, area.Land.Y1 } : new[] { area.Land.X0, area.Land.X1 });
        cuts = cuts.Where(c => c >= a && c <= b).Distinct().Order().ToList();
        Zone At(double u) { var (x, y) = r.At(u, side * (off + 1)); return ZoneAt(x, y, r.Section); }
        var parts = new List<(double A, double B, Zone Zone)>();
        for (int i = 0; i + 1 < cuts.Count; i++)
        {
            var t = At((cuts[i] + cuts[i + 1]) / 2);
            if (parts.Count > 0 && parts[^1].Zone == t) parts[^1] = (parts[^1].A, cuts[i + 1], t);
            else parts.Add((cuts[i], cuts[i + 1], t));
        }
        List<(double A, double B)> Free(double deepest)
        {
            var free = new List<(double A, double B)> { (a, b) };
            void Take(double x0, double x1) => free = free.SelectMany(f => new[] { (f.A, Math.Min(f.B, x0)), (Math.Max(f.A, x1), f.B) }).Where(f => f.Item2 - f.Item1 > .5).ToList();
            IEnumerable<Plot> Blocks(Rect land) => _plan.Roads.Where(o => o != r && _around[o].Overlaps(land)).SelectMany(o => _corridors[o]).Concat(Taken().Over(land).Distinct());
            if (r.Course == null)
            {
                var strip = r.Band(a, b, side * off, side * (off + deepest));
                foreach (var block in Blocks(strip).Where(o => o.Overlaps(strip, Eps)))
                {
                    var around = block.Straight ? block.Box : Within(block, strip);
                    Take(r.Vertical ? around.Y0 : around.X0, r.Vertical ? around.Y1 : around.X1);
                }
            }
            else
            {
                // straight across the lots, everywhere along the road
                const double step = .25;
                var land = r.Plots(a, b, side * off, side * (off + deepest)).Select(p => p.Around).Aggregate((p, q) => new(Math.Min(p.X0, q.X0), Math.Min(p.Y0, q.Y0), Math.Max(p.X1, q.X1), Math.Max(p.Y1, q.Y1)));
                var near = new Nearby(Blocks(land).Where(o => o.Around.Overlaps(land)), deepest + 1);
                var at = new List<double>();
                for (double u = a; u < b + step; u += step) at.Add(u);
                var met = Beside.Each(at.Count, i =>
                {
                    var (p, q) = (r.At(at[i], side * off), r.At(at[i], side * (off + deepest)));
                    return near.At(p.X, p.Y).Exists(n => n.Meets(p, q));
                });
                for (int i = 0; i < met.Length; i++) if (met[i]) Take(at[i] - step, at[i] + step);
            }
            return free.OrderBy(f => f.A).ToList();
        }
        // In a town with sections each area is as deep as its own lots, so that another section's area changes nothing here
        var rows = new List<List<(double A, double B, Zone Zone)>>();
        if (_plan.Sections.Count == 0)
            foreach (var f in Free(_deepest)) rows.Add(parts.Where(p => p.A < f.B - .5 && p.B > f.A + .5).Select(p => (A: Math.Max(p.A, f.A), B: Math.Min(p.B, f.B), p.Zone)).ToList());
        else
            foreach (var p in parts)
                foreach (var f in Free(Deepest(r, p.Zone)).Where(f => p.A < f.B - .5 && p.B > f.A + .5))
                {
                    var part = (A: Math.Max(p.A, f.A), B: Math.Min(p.B, f.B), p.Zone);
                    if (rows.Count > 0 && rows[^1][^1].B == part.A) rows[^1].Add(part);
                    else rows.Add([part]);
                }
        foreach (var inside in rows)
        {
            // a scrap of one area too small for its own buildings goes to its neighbor
            for (int i = 0; i < inside.Count && inside.Count > 1; i++)
            {
                if (inside[i].B - inside[i].A >= 2 * Uses(inside[i].Zone).Min(l => l.Width)) continue;
                int to = i > 0 ? i - 1 : 1;
                if (_plan.Sections.Count > 0 && Deepest(r, inside[to].Zone) > Deepest(r, inside[i].Zone)) continue;      // it may not be free as deep
                inside[to] = (Math.Min(inside[i].A, inside[to].A), Math.Max(inside[i].B, inside[to].B), inside[to].Zone);
                inside.RemoveAt(i--);
            }
            foreach (var p in inside) yield return p;
        }
    }

    /// <summary>The box around the part of a turned rectangle that lies in another one.</summary>
    static Rect Within(Plot what, Rect land)
    {
        var part = what.Corners.ToList();
        foreach (var (nx, ny, most) in new[] { (1.0, 0.0, land.X1), (-1, 0, -land.X0), (0, 1, land.Y1), (0, -1, -land.Y0) })
        {
            var next = new List<(double X, double Y)>();
            for (int i = 0; i < part.Count; i++)
            {
                var (p, q) = (part[i], part[(i + 1) % part.Count]);
                double a = p.X * nx + p.Y * ny - most, b = q.X * nx + q.Y * ny - most;
                if (a <= 0) next.Add(p);
                if (a <= 0 != b <= 0) next.Add((p.X + (q.X - p.X) * a / (a - b), p.Y + (q.Y - p.Y) * a / (a - b)));
            }
            part = next;
        }
        return part.Count == 0 ? new(land.X0, land.Y0, land.X0, land.Y0) : new(part.Min(p => p.X), part.Min(p => p.Y), part.Max(p => p.X), part.Max(p => p.Y));
    }

    /// <summary>The choices for one thing of this hub.</summary>
    Dice Roll(string id) => new(_plan.Salt + id);

    static bool Rare(Land l) => l.Weight < 1.5;

    /// <summary>What may stand in an area, with how often. Types that the plan gives a number come up that often among the usual ones.</summary>
    static Land[] Uses(Zone zone)
    {
        // how far back each home stands is drawn later, see DrawHomes
        if (zone.Homes != "") return Uses(zone with { Homes = "" }).Select(l => l with { Depth = l.Depth + HomeRoom(zone.Homes, l.Type) }).ToArray();
        var usual = Uses(zone.Type);
        if (zone.Often == "") return usual;
        var asked = zone.Often.Split(' ').Select(o => o.Split('=')).ToDictionary(o => o[0], o => double.Parse(o[1], CultureInfo.InvariantCulture));
        var mix = usual.Where(l => !asked.ContainsKey(Catalog.Kind(l.Type))).ToList();
        foreach (var (type, often) in asked.Where(o => o.Value > 0))
        {
            var sizes = usual.Any(l => Catalog.Kind(l.Type) == type) ? usual.Where(l => Catalog.Kind(l.Type) == type).ToArray() : Sizes(type).DistinctBy(l => l.Type).ToArray();
            double sum = sizes.Sum(l => l.Weight);
            mix.AddRange(sizes.Select(l => l with { Weight = sum > 0 ? l.Weight * often / sum : often / sizes.Length }));
        }
        // the same scale as before, so that rare means the same
        double scale = usual.Sum(l => l.Weight) / Math.Max(mix.Sum(l => l.Weight), 1e-9);
        return mix.Select(l => l with { Weight = l.Weight * scale }).ToArray();
    }

    /// <summary>How often every type comes up in an area.</summary>
    public static IReadOnlyList<(string Type, double Often)> Mix(Zone zone) => Uses(zone).GroupBy(l => Catalog.Kind(l.Type)).Select(g => (g.Key, g.Sum(l => l.Weight))).ToList();
    public static string MixText(Zone zone) => string.Join(" ", Mix(zone).Select(m => FormattableString.Invariant($"{m.Type}={m.Often:0.#}")));

    static Land[] Uses(string type) => (type switch { "shopping" => Shopping, "oldtown" => OldTown, "downtown" => Downtown, "harbor" => Harbor, _ => Houses })
        .Concat(Catalog.Own.Where(t => t.Areas.GetValueOrDefault(type) > 0).Select(t => Use(t, t.Areas[type]))).ToArray();
    static Land Use(BuildingType t, double weight) => new(t.Name, t.Width + 2 * t.Beside, t.Front + t.Depth + .3, weight);

    /// <summary>
    /// Lot uses from one end to the other. The last few (after Drawn) are picked to fit, so no hole is left. Only those depend on
    /// where the stretch ends, so a new road doesn't reshuffle the whole street.
    /// </summary>
    (List<Land> Uses, int Drawn, double Left) Fill(double length, Zone zone, string id, double built = 1)
    {
        var uses = Uses(zone, built);
        if (zone.Often != "") return Mixed(length, uses, id);
        var list = new List<Land>();
        double max = uses.Max(u => u.Width);
        while (length > 3 * max)
        {
            var dice = Roll($"{id} use {list.Count}");
            double roll = dice.Unit("w") * uses.Sum(u => u.Weight);
            var pick = uses.First(u => (roll -= u.Weight) <= 0);
            if (Rare(pick) && list.TakeLast(4).Contains(pick)) pick = uses[0];
            list.Add(pick);
            length -= pick.Width;
        }
        int drawn = list.Count;
        List<Land> best = new();
        double score = double.MaxValue;
        void Try(List<Land> so, double left)
        {
            double s = left + 1.5 * so.Where((l, i) => Rare(l) && list.TakeLast(4).Concat(so.Take(i)).Contains(l)).Count() + Roll($"{id} fit {string.Join(' ', so.Select(l => l.Type))}").Unit("s") * .6;
            if (s < score) (score, best) = (s, so.ToList());
            if (so.Count == 5) return;
            foreach (var u in uses)
                if (u.Width <= left) { so.Add(u); Try(so, left - u.Width); so.RemoveAt(so.Count - 1); }
        }
        Try(new(), length);
        list.AddRange(best);
        return (list, drawn, length - best.Sum(u => u.Width));
    }

    /// <summary>
    /// For a mix of the plan's own: drawn by the numbers alone along the whole stretch, a few times, and the draw that leaves the
    /// least room wins. Fill's last few are picked for their size, which would give a wide type far more or less than its number.
    /// </summary>
    (List<Land> Uses, int Drawn, double Left) Mixed(double length, Land[] uses, string id)
    {
        List<Land> best = new();
        double score = double.MaxValue;
        for (int go = 0; go < 12; go++)
        {
            var list = new List<Land>();
            double left = length, again = 0;
            while (uses.Where(u => u.Width <= left).ToArray() is { Length: > 0 } fits)
            {
                double roll = Roll($"{id} go {go} use {list.Count}").Unit("w") * fits.Sum(u => u.Weight);
                var pick = fits.FirstOrDefault(u => (roll -= u.Weight) <= 0) ?? fits[^1];
                if (Rare(pick) && list.TakeLast(4).Contains(pick)) again += 1.5;
                list.Add(pick);
                left -= pick.Width;
            }
            if (left + again < score) (score, best) = (left + again, list);
        }
        return (best, 0, length - best.Sum(u => u.Width));
    }

    const double Block = 60;

    /// <summary>The lots of a length of road that is drawn as one, from one end of it to the other. first: their index begins there.</summary>
    List<Lot> DrawOne(Road r, int side, double a, double b, Zone area, string id, double built, int first = 0)
    {
        var (uses, drawn, left) = Fill(b - a, area, id, built);
        double at = a;
        var lots = new List<Lot>();
        foreach (var u in uses)
        {
            double pad = lots.Count < drawn ? 0 : left / (uses.Count - drawn);
            lots.Add(new Lot { Road = r, Side = side, Index = first + lots.Count, Start = at, Use = u, Width = u.Width + pad });
            at += u.Width + pad;
        }
        return lots;
    }

    /// <summary>
    /// The lots of a stretch. Those of the lengths in drawn.txt stay where they were, and elsewhere each block of a road has its own, so that a
    /// street that joins changes only the lots at its corners. A town without a drawn.txt and without sections has every stretch drawn as one.
    /// </summary>
    List<Lot> DrawStretch(Road r, int side, double a, double b, Measure along, Zone area, string row)
    {
        // drawn.txt is about straight streets, so one that bends now counts as new
        var lengths = _plan.Drawn?.Along(_plan.Name, r.Name, SideName(r, side), area).Where(l => r.Course == null && l.B > a && l.A < b && !Thins(r)).ToList() ?? (_plan.Sections.Count > 0 || Thins(r) ? [] : null);
        double Built(double from, double to) => Thins(r) ? Density(r, side, (from + to) / 2, false) : 1;
        if (lengths == null || lengths.Exists(l => Math.Abs(l.A - a) < Eps && Math.Abs(l.B - b) < Eps)) return DrawOne(r, side, along.Start, along.End, area, $"{row}/{Whole(a)}", 1);
        var known = lengths.SelectMany(l => DrawOne(r, side, l.A, l.B, area, $"{row}/{Whole(l.A)}", 1)).ToList();
        for (double u = Math.Floor(a / Block) * Block; u < b; u += Block)
            known.AddRange(DrawOne(r, side, along.T(u), along.T(u + Block), area, $"{row}/{Whole(u)}", Built(u, u + Block)).Where(lot => !lengths.Exists(l => l.A < lot.Start + lot.Width - Eps && l.B > lot.Start + Eps)));

        (a, b) = (along.Start, along.End);              // from here on all is in what lots are measured in
        var lots = new List<Lot>();
        Lot? wider = null;                               // the last one, when it got wider
        double at = a;
        foreach (var lot in known.Where(l => l.Start > a - Eps && l.Start + l.Width < b + Eps).OrderBy(l => l.Start))
        {
            Close(lot.Start);
            wider = lot.Start - at > Eps ? lot : null;
            if (wider != null)
            {
                // nothing fits before it, so it gets wider and keeps its looks
                lot.Id = $"{row}/{Whole(along.U(lot.Start))}";
                (lot.Width, lot.Start) = (lot.Start + lot.Width - at, at);
            }
            lots.Add(lot);
            at = lot.Start + lot.Width;
        }
        Close(b);
        return lots;

        void Close(double to)
        {
            if (to - at < Eps) return;
            var gap = DrawOne(r, side, at, to, area, $"{row}/{Whole(along.U(at))} gap", Built(along.U(at), along.U(to)), lots.Count > 0 ? lots[^1].Index + 1 : 0);
            if (gap.Count == 0 && lots.Count == 0) return;
            if (gap.Count == 0 && lots[^1] == wider)
            {
                // wider on both sides it would stand half empty, so its place is filled together with the gaps
                at = wider.Start;
                lots.RemoveAt(lots.Count - 1);
                Close(to);
                return;
            }
            if (gap.Count == 0) lots[^1].Width += to - at;
            lots.AddRange(gap);
            at = to;
        }
    }

    void PlaceLots(Road r, int side, double a, double b, Zone area, HashSet<LotPlan> orders)
    {
        string row = $"{r.Name}/{SideName(r, side)}";
        var asked = _plan.Lots.Where(o => o.Road == r && o.Side == side && o.At >= a && o.At < b).ToList();
        var along = new Measure(r, side, a, b, asked.SelectMany(o => Sizes(o.Type)).Select(u => u.Depth).Append(Deepest(r, area)).Max() + 1);        // a meter for Back
        var lots = DrawStretch(r, side, a, b, along, area, row);
        if (_plan.Probe is { Lot: { } probed } probe && probed.Road == r && probed.Side == side) ProbeLots(probe, asked, r, side, a, b, area, row);
        if (lots.Count == 0)
        {
            // too short for any building: closed with a fence and a tree, once all lots have their place (CloseShort)
            _short.Add((_layout.Add($"gap {row}/{Whole((a + b) / 2)}"), r, side, a, b, area));
            return;
        }
        if (r.Course != null && !Thins(r)) Paint(_layout.Add($"front {row}/{Whole(a)}"), r, "pave_sidewalk", a, b, side * r.Front, side * (r.Front + 2));
        foreach (var o in asked.Where(o => o.Centered)) Center(o, lots, along.Start, along.End, along, area, orders);
        foreach (var o in asked.Where(o => !o.Centered)) Follow(o, lots, along, orders);
        // only where the two roads meet at a right angle, since the building on a corner has one
        int CornerAt(double u) => _crossings[r].Exists(c => Leaves(c, side) && Math.Abs(Math.Abs(u - c.U) - (c.Edge + c.Other.Green)) < .5 && c.Edge - c.Other.Half - c.Other.Walk < .5) ? 1 : 0;
        if (lots[0].Start - along.Start < Eps) lots[0].Corner = -CornerAt(a);
        if (lots[^1].Corner == 0 && along.End - lots[^1].Start - lots[^1].Width < Eps) lots[^1].Corner = CornerAt(b);
        Lot? head = Thins(r) && lots[0].Corner == 0 && lots[0].Start - along.Start < Eps && Angled(r, side, a) ? lots[0] : null;
        Lot? tail = Thins(r) && lots[^1].Corner == 0 && along.End - lots[^1].Start - lots[^1].Width < Eps && Angled(r, side, b) ? lots[^1] : null;
        if (Thins(r)) lots = Thinned(r, side, lots, along, row);
        if (_plan.Varied) Vary(r, side, lots, along, area, row, ref head, ref tail);
        DrawHomes(lots, along, row, area.Homes);
        foreach (var lot in lots)
        {
            lot.U = along.U;
            if (lot.Id == "") lot.Id = $"{row}/{Whole(along.U(lot.Start))}";
            double back = Back(r, side, lot.At, lot.Width / 2);
            var land = LotLand(r, side, lot.At, lot.Start, lot.Width, lot.Use.Depth);
            if (NoLand(lot, r, side, area, land) is { } why)
            {
                if (lot.Order != null) _mistakes.Add(new(lot.Order.Line, why));
                continue;
            }
            _taken.Add(land);
            PlaceBuilding(lot, back);
            if (_plan.Varied && r.At(lot.At, side * r.Front) is var (hx, hy)) _standing.Add(new(lot.Use.Type, hx, hy, r, side, along.U(lot.Start), along.U(lot.Start + lot.Width)));
            if (lot.Order != null) _layout.Sections[^1].Land = land;
            if (r.Class == "old" && lot.Home?.Instead != "garden") Slab(lot);
            if (lot == head) _angled.Add((lot, -1, back, _layout.Sections[^1]));
            if (lot == tail) _angled.Add((lot, 1, back, _layout.Sections[^1]));
        }
    }

    /// <summary>Why a lot can't have its land, in the words for who ordered it. Null: it can. A lot that nobody ordered is left out then.</summary>
    string? NoLand(Lot lot, Road r, int side, Zone area, Plot land)
    {
        var o = lot.Order;
        // where a road bends around so far that it comes back, or bends more and more. The buildings on two lots don't touch yet when the lots do
        if (r.Course != null && (Taken().Over(land.Around).Exists(t => t.Overlaps(land, .25)) || _streets.Over(land.Around).Exists(p => p.Overlaps(land, .05))))
            return $"the {o?.Type} has no room at {o?.At:0.#} on the {SideName(r, side)} side of {r.Name}, where the road bends: move it along the road";
        // a straight road keeps its rows free as deep as the houses of the area, and an order can be deeper
        if (r.Course == null && o != null && lot.Use.Depth > (_plan.Sections.Count == 0 ? _deepest : Deepest(r, area)) + Eps && OnLand(land, r) is { } behind)
            return $"the {o.Type} at {o.At:0.#} on the {SideName(r, side)} side of {r.Name} is {lot.Use.Depth:0.#} m deep, and {behind} lies behind it there: move it along the road";
        if (UnderDeck(land, .6)) return $"the {o?.Type} stands where {Over(land)} runs: move it along {r.Name}, or move that one";
        return null;
    }

    /// <summary>
    /// For "check --fits": what the lot of the probe would be told at every place of this stretch, with the orders that are there, and nothing
    /// is kept of it. It asks Center, Follow and NoLand, as the lots do. What comes after them, such as the rows of other streets, it can't know.
    /// </summary>
    void ProbeLots(Probe probe, List<LotPlan> asked, Road r, int side, double a, double b, Zone area, string row)
    {
        var along = new Measure(r, side, a, b, asked.Append(probe.Lot!).SelectMany(o => Sizes(o.Type)).Select(u => u.Depth).Append(Deepest(r, area)).Max() + 1);
        var lots = DrawStretch(r, side, a, b, along, area, row);
        int said = _mistakes.Count;
        // o: the probe at a place, or null for what the orders of the plan are told without it
        (Lot? Lot, List<Mistake> Said) Try(LotPlan? o)
        {
            var all = o == null ? asked : [.. asked, o];
            var copy = lots.ConvertAll(l => new Lot { Road = l.Road, Side = l.Side, Index = l.Index, Start = l.Start, Use = l.Use, Width = l.Width, Corner = l.Corner, Order = l.Order, Id = l.Id, Home = l.Home });
            var orders = new HashSet<LotPlan>();
            foreach (var x in all.Where(x => x.Centered)) Center(x, copy, along.Start, along.End, along, area, orders);
            foreach (var x in all.Where(x => !x.Centered)) Follow(x, copy, along, orders);
            var told = _mistakes.Skip(said).ToList();
            _mistakes.RemoveRange(said, _mistakes.Count - said);
            return (copy.Find(l => ReferenceEquals(l.Order, o)), told);
        }
        var known = lots.Count > 0 ? Try(null).Said : [];
        for (double u = Math.Ceiling(Math.Max(a, r.A) / Probe.Step) * Probe.Step; u < b && u <= r.B && lots.Count > 0; u += Probe.Step)
        {
            var (lot, told) = Try(probe.Lot! with { At = u });
            string? why = told.Except(known).OrderBy(m => m.Line != probe.Lot!.Line).FirstOrDefault()?.Message ?? (lot == null ? "no lot is there" : null);
            if (why == null) { lot!.U = along.U; why = NoLand(lot, r, side, area, LotLand(r, side, lot.At, lot.Start, lot.Width, lot.Use.Depth)); }
            probe.Found.Add((u, why, lot == null ? u : along.U(lot.Start), lot == null ? u : along.U(lot.Start + lot.Width)));
        }
    }

    /// <summary>The land of a lot. at: its middle as the road counts. start, width: as lots are measured.</summary>
    static Plot LotLand(Road r, int side, double at, double start, double width, double depth) =>
        r.Course == null ? r.Band(start, start + width, side * r.Front, side * (r.Front + .05 + depth))
        : Ground(r, side, at, at - width / 2, at + width / 2, r.Front, r.Front + .05 + depth, Back(r, side, at, width / 2));

    /// <summary>What lies on the land of a lot: another street by its name, or something that stands there. Null: nothing.</summary>
    string? OnLand(Plot land, Road r) =>
        _plan.Roads.FirstOrDefault(o => o != r && _around[o].Overlaps(land.Around) && Array.Exists(_corridors[o], p => p.Overlaps(land, .05))) is { } road ? road.Name
        : _streets.Over(land.Around).Exists(p => p.Overlaps(land, .05)) ? "the road" : Taken().Over(land.Around).Exists(t => t.Overlaps(land, .25)) ? "what stands on the next lot" : null;

    /// <summary>All sizes of a type, the widest first.</summary>
    static List<Land> Sizes(string type) => Shopping.Concat(Houses).Concat(OldTown).Concat(Downtown).Concat(Harbor).Append(Konbini).Append(FarmLot).Concat(Catalog.Own.Select(t => Use(t, 0)))
        .Where(u => u.Type.Split('_')[0] == type).Distinct().OrderByDescending(u => u.Width).ToList();

    /// <summary>A lot the plan wants with its middle exactly at a position. It replaces the lots it lies over, and the rest of the row stays.</summary>
    void Center(LotPlan o, List<Lot> lots, double a, double b, Measure along, Zone area, HashSet<LotPlan> orders)
    {
        orders.Remove(o);
        double at0 = along.T(o.At);                                                 // from here on all is in what lots are measured in, and U makes positions of it
        double U(double t) => along.U(t);
        // up to the next lot that is centered too
        double from = a, to = b;
        LotPlan? before = null, after = null;
        foreach (var l in lots.Where(l => l.Order != null))
        {
            if (l.Start < at0 && l.Start + l.Width > at0) { _mistakes.Add(new(o.Line, $"the {l.Order!.Type} of line {l.Order.Line} already stands at {o.At:0.#}: its lot runs from {U(l.Start):0.#} to {U(l.Start + l.Width):0.#}")); return; }
            if (l.Start + l.Width <= at0) (from, before) = (l.Start + l.Width, l.Order);
            else if (after == null) (to, after) = (l.Start, l.Order);
        }
        var sizes = Sizes(o.Type);
        double Room(double at) => 2 * Math.Min(at - from, to - at) + .11;                // so that a position with one decimal is good enough
        // the rows of an area are kept free as deep as its own houses are. What is deeper, such as a farm, has to find the land behind free too
        double kept = _plan.Sections.Count == 0 ? _deepest : Deepest(o.Road, area);
        string? Behind(Land u, double t) => u.Depth <= kept + Eps ? null : OnLand(LotLand(o.Road, o.Side, U(t), t - u.Width / 2, u.Width, u.Depth), o.Road);
        var use = sizes.Find(u => u.Width <= Room(at0) && Behind(u, at0) == null);
        if (use == null)
        {
            var least = sizes[^1];
            double need = least.Width, lo = from + need / 2, hi = Math.Max(to - need / 2, lo), near = Math.Round(Math.Clamp(at0, lo, hi), 1);
            bool narrow = need > Room(at0), fits = need <= Room(near) && Behind(least, near) == null;
            for (double d = .5; !fits && need <= Room(near) && (at0 - d >= lo || at0 + d <= hi); d += .5)
                foreach (double t in new[] { at0 - d, at0 + d })
                    if (!fits && t >= lo && t <= hi && Behind(least, t) == null) (near, fits) = (Math.Round(t, 1), true);
            string ends = $"runs from {U(from):0.#}{(before != null ? $" (the {before.Type} of line {before.Line})" : "")} to {U(to):0.#}{(after != null ? $" (the {after.Type} of line {after.Line})" : "")}";
            _mistakes.Add(new(o.Line, (narrow ? $"a {o.Type} centered at {o.At:0.#} needs {U(at0 - need / 2):0.#} to {U(at0 + need / 2):0.#} along {o.Road.Name}, and the free stretch in this area {ends}: "
                    : $"a {o.Type} centered at {o.At:0.#} is {least.Depth:0.#} m deep, and {Behind(least, at0)} lies behind it there: ")
                + (fits ? $"the closest place for its middle is {U(near):0.#}" : narrow && need > to - from ? $"at {to - from:0.#} m it is too short for a {o.Type}" : $"it fits nowhere on the free stretch, which {ends}")));
            return;
        }
        double start = at0 - use.Width / 2, end = start + use.Width;
        int first = lots.FindIndex(l => l.Start + l.Width > start + Eps), last = lots.FindLastIndex(l => l.Start < end - Eps);
        // what is left of the lots at both of its ends
        double left = first <= last ? Math.Min(lots[first].Start, start) : start, right = first <= last ? Math.Max(lots[last].Start + lots[last].Width, end) : end;
        int at = first < 0 ? lots.Count : first, index = first >= 0 && first <= last ? lots[first].Index : at;
        if (first >= 0 && first <= last) lots.RemoveRange(first, last - first + 1);
        var lot = new Lot { Road = o.Road, Side = o.Side, Index = index, Start = start, Use = use, Width = use.Width, Order = o };
        lots.Insert(at, lot);
        Close(at + 1, end, right);
        Close(at, left, start);

        // new lots where some fit, and otherwise a wider one beside it, which keeps its looks
        void Close(int place, double x0, double x1)
        {
            if (x1 - x0 < Eps) return;
            var (uses, _, rest) = Fill(x1 - x0, area, $"{o.Road.Name}/{SideName(o.Road, o.Side)}/{Whole(U(x0))} beside {Whole(o.At)}", Thins(o.Road) ? Density(o.Road, o.Side, o.At, false) : 1);
            double x = x0;
            for (int i = 0; i < uses.Count; i++)
            {
                double width = uses[i].Width + rest / uses.Count;
                lots.Insert(place + i, new Lot { Road = o.Road, Side = o.Side, Index = index + i + 1, Start = x, Use = uses[i], Width = width });
                x += width;
            }
            if (uses.Count > 0) return;
            var beside = place > at ? lots.ElementAtOrDefault(place) : lots.ElementAtOrDefault(place - 1);
            if (beside == null || beside.Order != null || Math.Abs(place > at ? beside.Start - x1 : beside.Start + beside.Width - x0) > Eps) return;
            beside.Id = $"{o.Road.Name}/{SideName(o.Road, o.Side)}/{Whole(U(beside.Start))}";
            if (place > at) beside.Start = x0;
            beside.Width += x1 - x0;
        }
    }

    /// <summary>A lot the plan asks for. When it needs more room than it has, it takes over its neighbors.</summary>
    void Follow(LotPlan o, List<Lot> lots, Measure along, HashSet<LotPlan> orders)
    {
        int i = lots.FindIndex(l => along.T(o.At) >= l.Start && along.T(o.At) < l.Start + l.Width);
        if (i < 0) return;
        var all = Sizes(o.Type);
        var lot = lots[i];
        orders.Remove(o);
        if (lot.Order != null) { _mistakes.Add(new(o.Line, $"the {lot.Order.Type} of line {lot.Order.Line} already stands at {o.At:0.#}: its lot runs from {along.U(lot.Start):0.#} to {along.U(lot.Start + lot.Width):0.#}")); return; }
        while (all[^1].Width > lot.Width + .2)
        {
            int j = i + 1 < lots.Count ? i + 1 : i - 1;
            if (j < 0) { _mistakes.Add(new(o.Line, $"a {o.Type} needs {all[^1].Width:0.#} m, and that stretch of {o.Road.Name} has {lot.Width:0.#} m, from {along.U(lot.Start):0.#} to {along.U(lot.Start + lot.Width):0.#}")); return; }
            if (lots[j].Order is { } next) { _mistakes.Add(new(o.Line, $"a {o.Type} needs {all[^1].Width:0.#} m, and the {next.Type} of line {next.Line} leaves it {lot.Width:0.#} m: move them apart")); return; }
            if (j > i) lot.Width = lots[j].Start + lots[j].Width - lot.Start;
            else (lot.Width, lot.Start, i) = (lot.Start + lot.Width - lots[j].Start, lots[j].Start, j);
            lots.RemoveAt(j);
        }
        lot.Use = all.First(u => u.Width <= lot.Width + .2);
        lot.Order = o;
    }

    void PlaceBuilding(Lot lot, double back)
    {
        var (r, side) = (lot.Road, lot.Side);
        var s = _layout.Add($"lot {lot.Id}");
        (s.Order, s.On, s.Along) = (lot.Order, (r, side), (lot.U(lot.Start), lot.U(lot.Start + lot.Width)));
        var dice = Roll(s.Title);
        double off = r.Front + .05, set = lot.Home?.Set ?? 0;
        string type = lot.Use.Type.Split('_')[0];
        string? Option(string key) => lot.Order != null && lot.Order.Options.TryGetValue(key, out var v) ? v : null;
        void P(string name, double lx, double ly, double z = 0, int turn = 0, params string[] paint)
        {
            // what stands on the sidewalk before a house, such as a vending machine, has no place where the road reaches to the lot
            if (r.Flush && back + set + ly < -.1 && z == 0 && !Catalog.IsBuilding(name)) return;
            Put(s, r, side, lot.At, off + back + set, name, lx, ly, z, turn, paint);
        }
        // from the left end of the lot to the right one as the road counts, and away from the road
        void Pave(string kind, double u0, double u1, double v0, double v1) => s.Marks.Add(Mark.On(kind, r.Course == null ? r.Band(u0, u1, side * v0, side * v1) : Ground(r, side, lot.At, lot.At + u0 - lot.Middle, lot.At + u1 - lot.Middle, v0, v1, back)));
        double x0 = lot.Start, x1 = lot.Start + lot.Width;
        int k = lot.Index;
        // the side of the building at the intersection, in its own left (-1) and right (1)
        int corner = lot.Corner * Along(r, side);
        double half = lot.Width / 2;
        if (type == "farm") { Farmstead(s, r, side, lot.At, back, dice, true); return; }
        var palette = Palette(type, r, side, lot.At);
        var (walls, roofs) = lot.Order == null ? (palette.Walls.Own, palette.Roofs.Own) : Catalog.OwnType(type) is { } its ? (its.Walls, its.Roofs) : Looks.GetValueOrDefault(type, (None, None));
        if (r.Green > 0) Pave("pave_sidewalk", lot.Middle - 1.7, lot.Middle + 1.7, r.Half + r.Walk, off);

        if (lot.Home is { } home)
        {
            void Piece(string name, double x, double y, int turn, string[] paint) => P(name, x, y - set, 0, turn, paint);
            void Yard(string kind, double u0, double u1, double v0, double v1) { int way = Along(r, side); Pave(kind, lot.Middle + Math.Min(way * u0, way * u1), lot.Middle + Math.Max(way * u0, way * u1), off + v0, off + v1); }
            if (home.Instead != "") { PlaceBetween(lot, home, dice, Piece, Yard); return; }
            if (type is "house" or "townhouse") { PlaceHome(lot, home, dice, dice.Alternate("wall", k, walls), dice.Alternate("roof", k, roofs), Piece, Yard); Free(); return; }
            if (home.Edge != "") PlaceFront(lot, home, dice, Piece, Yard);
            else Yard("pave_stone", -half, half, -.05, set + (Catalog.OwnType(type)?.Front ?? .4) + .2);
        }
        if (Catalog.OwnType(type) is { } own)
        {
            if (own.Paving != "") Pave(own.Paving, x0, x1, off - .05, off + lot.Use.Depth);
            // wares, benches and pots stand before the wall, and a lane has no edge for them
            double front = r.Class == "narrow" ? Math.Max(own.Front, .4) : own.Front;
            P(type, 0, front, 0, 0, walls.Length > 0 ? Option("wall") ?? dice.Alternate("wall", k, walls) : "", roofs.Length > 0 ? Option("roof") ?? dice.Alternate("roof", k, roofs) : "");
            Free();
            Step(front);
            if (Walled(type) && Lit(r, side, lot.At)) P("lantern", own.Door - .75, front + 1);       // inside its gate
            if (own.Sign is { } sign) P(sign.Piece(Option("name") ?? _plan.Names.GetValueOrDefault(type, "")), sign.X, front + sign.Y, sign.Z);
            foreach (var (bx, by, bz, bw, bh) in own.Boards)
            {
                var (word, ground, ink) = dice.Alternate($"board {bx}", k, Boards);
                P($"board_{bw}_{bh}_{word}", bx, front + by, bz, 0, ground, ink);
            }
            foreach (var (sx, sz, most) in own.Signs)
            {
                // some hang closer together and some leave a gap, and no two houses have the same ones
                int from = dice.Below($"word {sx}", Words.Length), tone = dice.Below($"color {sx}", SignColors.Length), step = dice.Of($"step {sx}", 3, 5, 7);
                double up = sz + 1.4 * dice.Unit($"up {sx}");
                for (int i = 0, n = Math.Max(most - dice.Below($"signs {sx}", 4), 1); i < n; i++)
                {
                    var (ground, ink) = SignColors[(tone + i * 3) % SignColors.Length];
                    P($"blade_{Words[(from + i * step) % Words.Length]}", sx, front, up, 0, ground, ink);
                    up += dice.Chance($"gap {sx} {i}", .25) ? 5.4 : 2.62;
                }
            }
            return;
        }
        if (type is "warehouse" or "yard") Pave("pave_concrete", x0, x1, off - .05, off + lot.Use.Depth);
        else if (type is "zakkyo" or "ramen" or "konbini" or "office") Pave("pave_sidewalk", x0, x1, off - .05, off + lot.Use.Depth);
        else if (type is "machiya" or "kura") Pave("pave_stone", x0, x1, off - .05, off + lot.Use.Depth);
        else
        {
            // paved up to the wall in front and in the gaps beside it: a sliver of grass there reads as a mistake
            Pave("pave_sidewalk", x0, x1, off - .05, off + (type == "house" ? .3 : 2));
            double strip = half - Catalog.Footprint(lot.Use.Type + (type == "apartment" ? "x3" : "")).X1 + .2;
            foreach (double u in new[] { lot.Start, lot.Start + lot.Width - strip })
                Pave("pave_sidewalk", u, u + strip, off - .05, off + lot.Use.Depth);
        }

        switch (type)
        {
            case "zakkyo":
                double w = Catalog.Width(lot.Use.Type);
                // the sun stands in the southwest: lower houses on that side let it reach the road
                int floors = side < 0 ? dice.Alternate("floors", k, 3, 2, 4, 3, 5, 2) : r.Rank == 0 ? dice.Alternate("floors", k, 5, 7, 6, 4, 8, 9) : dice.Alternate("floors", k, 4, 3, 6, 5, 2, 7);
                if (_relief != null) floors = dice.Alternate("few floors", k, 5, 3, 7);
                if (Option("floors") is { } f) floors = int.Parse(f);
                else if (Thins(r)) floors = Floors(floors, r, side, lot.At);
                var shops = _relief != null ? Plan.ShopKinds[..4] : Plan.ShopKinds;
                bool Goods(string kind) => Catalog.Solids($"shop_{kind}_{lot.Use.Type.Split('_')[1]}").Length > 0;
                string shop = Option("shop") ?? dice.Alternate("shop", k, shops);
                if (Option("shop") == null && Goods(shop) && AcrossEnd(r, side, x0, x1)) shop = dice.Alternate("shop", k, [.. shops.Where(s => !Goods(s))]);
                P($"{lot.Use.Type}x{floors}", 0, 0, 0, 0, Option("wall") ?? dice.Alternate("wall", k, walls));
                P($"shop_{shop}_{lot.Use.Type.Split('_')[1]}", 0, 0);
                if (corner != 0) P($"shop_{shop}_{lot.Use.Type.Split('_')[1]}", corner * w / 2, 4.5, 0, corner * 90);     // a shop on a corner opens to both streets
                int edge = corner != 0 ? corner : dice.Chance("edge", .5) ? 1 : -1;
                // every other word is another model, and a town that thins out is seen from end to end
                int signs = Math.Min(floors - 1, 1 + dice.Below("signs", 4)), words = Thins(r) ? 6 : Words.Length, first = dice.Below("word", words), color = dice.Below("color", SignColors.Length);
                for (int i = 0; i < signs; i++)
                {
                    var (board, ink) = SignColors[(color + i) % SignColors.Length];
                    // the pizza shop's house names it on its lowest sign, which a driver reads from both ends of the street
                    P($"blade_{(i == 0 && shop == "pizza" ? "ピザ" : Words[(first + i * 5) % words])}", edge * (w / 2 - .25), 0, 5.2 + i * 2.62, 0, board, ink);
                }
                if (w > 6.5 && dice.Chance("vending", .4)) P(dice.Of("vending", "vending_red", "vending_blue"), w / 2 - .58, -.78);
                break;
            case "ramen":
                P("ramen", 0, 0, 0, 0, "", Option("roof") ?? dice.Of("roof", roofs));
                break;
            case "konbini":
                P("konbini", 0, 0);
                foreach (int i in new[] { 0, 1 }) P(i == 0 ? "vending_red" : "vending_blue", -5.3 + i * 1.2, -.8);
                break;
            case "house":
                P(lot.Use.Type, 0, 2.85, 0, 0, Option("wall") ?? dice.Alternate("wall", k, walls), Option("roof") ?? dice.Alternate("roof", k, roofs));
                if (dice.Chance("vending", .16)) P("vending_red", -half + 1.9, -.76);
                break;
            case "townhouse":
                P("townhouse", 0, .5, 0, 0, Option("wall") ?? dice.Alternate("wall", k, walls), Option("roof") ?? dice.Alternate("roof", k, roofs));
                break;
            case "apartment":
                P($"{lot.Use.Type}x{(Option("floors") is { } af ? int.Parse(af) : dice.Of("floors", 3, 4))}", 0, 1.4, 0, 0,
                    Option("wall") ?? dice.Of("wall", walls), dice.Of("panel", "wall_pink", "wall_blue", "wall_mint"));
                break;
            case "machiya":
                double at = r.Class == "narrow" ? .4 : .1;
                P(lot.Use.Type, 0, at, 0, 0, Option("wall") ?? dice.Alternate("wall", k, walls), Option("roof") ?? dice.Alternate("roof", k, roofs));
                var t = dice.Alternate("trade", k, Trades);
                P($"trade_{t.Word}_{t.Board}", Catalog.Width(lot.Use.Type) * .26, at, 0, 0, t.Cloth, t.Ink);
                Step(at);
                break;
            case "kura":
                P("kura", 0, .1);
                break;
            case "office":
                // the sun stands in the southwest: lower ones on that side
                int high = side < 0 ? dice.Alternate("floors", k, 6, 9, 8, 7, 5, 10) : dice.Alternate("floors", k, 9, 14, 12, 8, 16, 11);
                string style = dice.Alternate("style", k, "a", "b", "c", "a");
                if (_relief != null) (high, style) = dice.Alternate("few floors", k, (9, "a"), (15, "b"), (6, "c"), (12, "a"));
                if (Option("floors") is { } of) high = int.Parse(of);
                P($"{lot.Use.Type}x{high}{style}", 0, 1.6, 0, 0, Option("wall") ?? dice.Alternate("wall", k, walls));
                foreach (int j in new[] { -1, 1 }) P($"tree_{(j < 0 ? 1 : 2)}_7", j * (half - 1.3), .9, 0, 0, "leaf");
                break;
            case "warehouse":
                P(lot.Use.Type, 0, .4, 0, 0, Option("wall") ?? dice.Alternate("wall", k, walls), Option("roof") ?? dice.Alternate("roof", k, roofs));
                break;
            case "yard":
                foreach (int j in new[] { -1, 0, 1 }) P($"containers_{1 + dice.Below($"stack {j}", 3)}", j * 3.9, 7.4, 0, 90);
                P("truck", -2, 1.7);
                break;
        }
        Free();

        // where an old house stands far enough back for it
        void Step(double front) { if (lot.Home != null && set >= .4) P("step", Catalog.Door(lot.Use.Type), front - .19); }

        void Free()
        {
            if (_plan.Varied && lot.Order == null && s.Pieces.Find(p => Catalog.IsBuilding(p.Name)) is { } house) _paintable.Add(new(s, house, palette.Walls, palette.Roofs));
        }
    }

    /// <summary>Does the end of another road lie here on this one, and does it run the same way? Also where one of them bends.</summary>
    static bool GoesOn(Road r, double at, Road o)
    {
        var (x, y) = r.At(at, 0);
        var ((ax, ay), (bx, by)) = (r.At(Math.Max(at - 5, r.A), 0), r.At(Math.Min(at + 5, r.B), 0));
        return new[] { (End: o.A, In: o.A + 5), (End: o.B, In: o.B - 5) }.Any(e =>
        {
            var ((ex, ey), (ix, iy)) = (o.At(e.End, 0), o.At(e.In, 0));
            double length = Math.Sqrt((bx - ax) * (bx - ax) + (by - ay) * (by - ay)) * Math.Sqrt((ix - ex) * (ix - ex) + (iy - ey) * (iy - ey));
            return Math.Abs(ex - x) + Math.Abs(ey - y) < 1.5 && Math.Abs((bx - ax) * (ix - ex) + (by - ay) * (iy - ey)) > .97 * length;
        });
    }

    // ------------------------------------------------------------ what belongs to a road
    void PlaceRoad(Road r)
    {
        var s = _layout.Add($"road {r.Name}");
        var dice = Roll($"road {r.Name}");
        void Lay(string kind, double a, double b, double off0, double off1) => Paint(s, r, kind, a, b, off0, off1);
        double paved = r.Flush ? r.Half + r.Walk : r.Half;
        Lay("road", r.A - Reach(r, r.A, false), r.B + Reach(r, r.B, false), -paved, paved);
        if (r.Flush) { }
        else if (!Thins(r)) Lay("walk", r.A - Reach(r, r.A, true), r.B + Reach(r, r.B, true), -r.Half - r.Walk, r.Half + r.Walk);
        else foreach (int side in new[] { -1, 1 }) foreach (var (a, b) in Sidewalks(r, side)) Lay("walk", a, b, 0, side * (r.Half + r.Walk));
        var cross = _crossings[r];
        bool Paved(Road o) => o.Rank < 2;

        // ---- the old town's stone path down the middle
        bool Old(double u) { var (x, y) = r.At(u, 0); return AreaAt(x, y, r.Section) == "oldtown"; }
        var stops = cross.Select(c => (From: c.U - c.Half, To: c.U + c.Half)).ToList();
        // not over rails, where nothing is painted between the two lines at which cars stop
        IEnumerable<(double A, double B)> Runs(double pad, Func<Meeting, bool>? which = null, Func<Meeting, (double From, double To)>? mouth = null) => _layout.LevelCrossings.Where(c => c.Road == r).Aggregate(Painted(pad, which, mouth),
            (runs, c) => runs.SelectMany(p => new[] { (p.A, B: Math.Min(p.B, c.U - c.Reach - Stop)), (A: Math.Max(p.A, c.U + c.Reach + Stop), p.B) }).Where(p => p.B - p.A > 1));
        IEnumerable<(double A, double B)> Painted(double pad, Func<Meeting, bool>? which, Func<Meeting, (double From, double To)>? mouth)
        {
            double a = r.A;
            foreach (var c in cross)
            {
                if (which != null && !which(c)) continue;
                double p = Paved(c.Other) && r.Rank < 2 ? pad : Math.Min(pad, 1.2);
                var (from, to) = mouth?.Invoke(c) ?? (c.U - c.Half, c.U + c.Half);
                if (from - p - a > 1) yield return (a, from - p);
                a = Math.Max(a, to + p);
            }
            if (r.B - a > 1) yield return (a, r.B);
        }

        foreach (var (a, b) in Runs(4.9))
        {
            if (r.Class == "avenue")
            {
                foreach (int k in new[] { -1, 1 })
                {
                    Lay("line", a, b, k * .2 - .07, k * .2 + .07);
                    foreach (double lane in new[] { 3.6, 7.0 }) Lay("dash", a, b, k * lane - .07, k * lane + .07);
                }
            }
            else if (r.Rank == 0)
            {
                Lay("line", a, b, -.09, .09);
                foreach (int k in new[] { -1, 1 }) Lay("dash", a, b, k * r.Half / 2 - .07, k * r.Half / 2 + .07);
            }
            else if (r.Rank == 1 && !r.Flush && Old((a + b) / 2)) Lay("pave_stone", a, b, -1.25, 1.25);
            else if (r.Rank == 1 && !r.Flush) Lay("dash", a, b, -.07, .07);
        }
        foreach (int side in new[] { -1, 1 })
            foreach (var (a, b) in r.Flush ? [] : Runs(.6, c => Leaves(c, side)))
            {
                // dashes where the lane of a ramp lies beside the road: the line ends there
                double at = a;
                foreach (var (from, to) in BesideRamps(r, side).Where(l => l.From < b && l.To > a).OrderBy(l => l.From))
                {
                    if (from > at) Lay("line", at, from, side * (r.Half - .34), side * (r.Half - .22));
                    Lay("dash", Math.Max(from, a), Math.Min(to, b), side * (r.Half - .34), side * (r.Half - .22));
                    at = Math.Min(to, b);
                }
                if (b > at) Lay("line", at, b, side * (r.Half - .34), side * (r.Half - .22));
            }

        if (r.Flush) FlushEdges(r, s, (pad, side) => Runs(pad, c => Leaves(c, side)), side => Runs(0, c => Leaves(c, side), c => Mouth(r, c, side * (r.Half + r.Walk - Gutter), side * (r.Half + r.Walk))));

        // ---- zebra crossings, stop lines and lights where other roads meet this one
        foreach (var c in cross)
            foreach (int d in new[] { -1, 1 })                                    // the arm of this road that runs toward d
            {
                if (d < 0 ? r.A > c.U - 6 : r.B < c.U + 6) continue;
                double edge = c.U + d * c.Half;
                bool zebra = r.Zebras && c.Other.Zebras;
                if (zebra && r.Course == null) s.Marks.Add(new(r.Vertical ? "zebra_x" : "zebra_y", r.Band(edge + d * .7, edge + d * 3.5, -r.Half + .35, r.Half - .35)));
                else if (zebra) for (double off = -r.Half + .45; off + .45 <= r.Half - .349; off += .95) Lay("line", Math.Min(edge + d * .7, edge + d * 3.5), Math.Max(edge + d * .7, edge + d * 3.5), off, off + .45);
                // Traffic keeps left. It arrives heading -d; its left is this side of the middle:
                int left = r.Vertical ? d : -d;
                if (c.Other.Rank <= r.Rank || zebra)
                {
                    // a road without a sidewalk is asphalt up to the houses, and the line lies before all of it
                    double at = zebra ? edge + d * 4.2 : c.Other.Flush ? c.U + d * (c.Edge + .15) : edge + d * .5;
                    Lay("line", Math.Min(at, at + d * .35), Math.Max(at, at + d * .35), left * .12, left * (r.Half - .4));
                }
                if (zebra && (r.Rank == 0 || c.Other.Rank == 0) && !cross.Exists(k => Math.Abs(k.U - c.U) < 1 && k.Half > c.Half + 1 && GoesOn(k.Other, k.V, c.Other)))        // of two that go on in each other, the wider one's is clear of both
                {
                    // on the far left corner, with its arm over the lanes; the road may go on there as a wider one
                    double half = _plan.Roads.Where(o => o == r || GoesOn(r, c.U, o) || o.Vertical == r.Vertical && Math.Abs(o.C - r.C) <= 1 && o.A <= c.U + 1 && o.B >= c.U - 1).Max(o => o.Half);
                    double far = c.U - d * (c.Half + .7);
                    var (x, y) = r.At(far, left * (half + .6));
                    // where another road goes on from there at a slight angle, beside that one
                    if ((far < r.A || far > r.B) && _plan.Roads.Find(o => o != r && GoesOn(r, c.U, o)) is { } next)
                    {
                        double u = Away(next.A) < Away(next.B) ? next.A + c.Half + .7 : next.B - c.Half - .7;
                        (x, y) = new[] { next.At(u, half + .6), next.At(u, -half - .6) }.MinBy(p => (p.X - x) * (p.X - x) + (p.Y - y) * (p.Y - y));
                        double Away(double end) => next.At(end, 0) is var e && r.At(c.U, 0) is var at ? Math.Abs(e.X - at.X) + Math.Abs(e.Y - at.Y) : 0;
                    }
                    int turn = r.Vertical ? (d < 0 ? 0 : 180) : ((d < 0 ? 270 : 90) + r.Turn(c.U) + 360) % 360;
                    s.Pieces.Add(new($"light_{(c.NorthSouth ? "red" : "blue")}_{(r.Rank == 0 ? 36 : 24)}", x, y, 0, turn));
                }
            }

        // ---- poles stand on one side of narrow streets; none in the old town
        foreach (var (_, sort, from, to) in _plan.Trees.Where(t => t.Road == r))
            foreach (int side in new[] { -1, 1 })
                for (double u = Math.Ceiling(from / 9) * 9; u <= to; u += 9)
                {
                    if (!Clear(r, u, r.Rank == 0 ? 6 : 4.5) || _open.Exists(o => o.Road == r && o.Side == side && Math.Abs(o.At - u) < 9)) continue;
                    var (x, y) = r.At(u, side * (r.Flush ? r.Half + r.Walk - .15 : r.Half + (r.Rank == 0 ? 1.5 : .7)));
                    if (_layout.Canals.Exists(c => c.Area.Grow(1).Contains(x, y)) || _layout.Decks.Exists(d => d.Over(new Rect(x, y, x, y), 3.5))) continue;
                    var one = Roll($"crown {r.Name}/{side}/{Whole(u)}");
                    s.Pieces.Add(new($"crown_{sort}_1_{(r.Class == "avenue" ? 12 : 8)}", x, y, 0, one.Below("turn", 8) * 45));
                }
        if (r.Rank > 0 && r.Class != "narrow")
        {
            // on a road without a sidewalk as far out as it goes, so that people get past
            double pole = r.Flush ? r.Half + r.Walk - .15 : r.Half + .3;
            int side = dice.Chance("poles", .5) ? 1 : -1, n = 0;
            // no wires before the view from a plaza
            if (_areas[r.Section].Exists(a => a.Zone.Type == "plaza" && r.Plots(r.A, r.B, side * r.Half, side * (r.Half + r.Walk + 2)).Any(p => p.Overlaps(a.Land)))) side = -side;
            (double X, double Y)? last = null;
            for (double u = Math.Ceiling(r.A / 20) * 20 + 5; u <= r.B; u += 20)
            {
                double v = new[] { u, u + 4, u - 4 }.FirstOrDefault(q => Clear(r, q, 1.6, side) && q >= r.A && q <= r.B, double.NaN);
                if (double.IsNaN(v) || Old(v)) { last = null; continue; }
                n = (int)Math.Round(u / 20);
                var p = r.At(v, side * pole);
                // where a deck is lower than its top, the row has a gap, and no wire goes through the deck
                if (IntoDeck(p, p, PoleTop, PoleArm)) { last = null; continue; }
                Put(s, r, side, v, pole, n % 2 == 0 ? "pole_b" : "pole_a");
                if (last is { } l && !IntoDeck(l, p, PoleTop, PoleArm)) s.Wires.Add(new(l.X, l.Y, p.X, p.Y));
                last = p;
            }
        }
        else if (r.Class != "narrow")                               // there the houses stand at the asphalt
            foreach (int side in new[] { -1, 1 })
            {
                // where a deck begins there is a way through
                bool Mouth(double u) => new[] { -2.0, 0, 2 }.Any(v => r.At(u + v, side * (r.Half + .25)) is var (x, y) && _layout.Decks.Exists(d => d.Over(x, y) < (_relief?.At(x, y) ?? 0) + 1));
                bool Shut(double u, double pad) => _open.Exists(o => o.Road == r && o.Side == side && Math.Abs(o.At - u) < pad);
                for (double u = Math.Ceiling(r.A / 4) * 4; u <= r.B; u += 4)
                    if (Clear(r, u, 6.6, side) && Clear(r, u, 6.6) && !Shut(u, 13) && !Mouth(u) && u >= r.A + 2 && u <= r.B - 2)
                        Put(s, r, side, u, r.Half + .25, "guardrail");
                for (double u = Math.Ceiling(r.A / 12) * 12 + 6; u <= r.B; u += 12)
                    if (!_plan.Trees.Exists(t => t.Road == r && u >= t.From && u <= t.To) && Clear(r, u, 7) && !Shut(u, 7) && !Mouth(u))
                        Put(s, r, side, u, r.Half + 1.0, $"tree_{Roll($"{r.Name}/{side}/{Whole(u)}").Of("seed", 1, 2)}_7", 0, 0, 0, 0, "leaf");
            }

        // ---- parked cars at the curb, on their left
        if (r.Rank == 1 && !r.Flush)
            foreach (int side in new[] { -1, 1 })
                for (double u = Math.Ceiling(r.A / 14) * 14 + 7; u <= r.B; u += 14)
                {
                    var car = Roll($"parked {r.Name}/{side}/{Whole(u)}");
                    bool old = Old(u);
                    if (Thins(r) && Roll($"parked {r.Name}/{Whole(u)}").Chance("left", .5) != side > 0) continue;       // two across from each other would leave no room for two cars
                    if (!Clear(r, u, 8) || _open.Exists(o => o.Road == r && Math.Abs(o.At - u) < 8) || !car.Chance("here", (old ? .15 : .22) * (Thins(r) ? Density(r, side, u) : 1))) continue;
                    int nose = r.Vertical ? (side < 0 ? 90 : 270) : ((side < 0 ? 180 : 0) + r.Turn(u) + 360) % 360;      // the curb is on the driver's left
                    var (x, y) = r.At(u, side * (r.Half - .95));
                    string kind = old ? "truck" : car.Of("kind", "car", "car", "car", "truck");
                    s.Pieces.Add(kind == "car" ? new("car", x, y, 0, nose, car.Of("color", "teal", "yellow", "gray", "white", "blue", "green", "pink")) : new("truck", x, y, 0, nose));
                }

        // ---- an arch where a shopping street opens onto a main road
        foreach (var c in cross.Where(c => c.Other.Rank == 0 && r.Rank == 1))
            foreach (int d in new[] { -1, 1 })
            {
                double u = c.U + d * (c.Half + 8.5);
                if ((d < 0 ? r.A > u : r.B < u) || OnRails(r, u, 3)) continue;
                var (x, y) = r.At(u, 0);
                var (qx, qy) = r.At(u, r.Half + r.Walk + 2);
                var (px, py) = r.At(u + d * 25, 0);
                if (AreaAt(px, py, r.Section) == "shopping" && AreaAt(qx, qy, r.Section) == "shopping")
                    s.Pieces.Add(new("arch_40", x, y, 0, r.Vertical ? (d > 0 ? 0 : 180) : ((d > 0 ? 270 : 90) + r.Turn(u) + 360) % 360));
            }
    }

    /// <summary>The lawns beside a road, planted once the houses have their paths through them.</summary>
    IEnumerable<object?> PlaceLawns(Layout.Section s)
    {
        var paths = _layout.Marks.Where(m => m.Kind == "pave_sidewalk").Select(m => m.Plot).Concat(Corridors()).ToArray();
        foreach (var row in _plan.Trees.Where(t => t.Road.Green > 0))
            foreach (int side in new[] { -1, 1 })
                for (int line = 0; line * 4 + 2 < row.Road.Green; line++)
                {
                    yield return null;
                    for (int i = (int)(row.From / 6); i * 6 <= row.To; i++)
                    {
                        var one = Roll($"lawn {row.Road.Name}/{side}/{line}/{i}");
                        var (x, y) = row.Road.At(i * 6 + (line % 2) * 3 + 2 * one.Unit("u"), side * (row.Road.Half + row.Road.Walk + 2 + line * 4));
                        if (Array.Exists(paths, p => p.Grow(.6).Contains(x, y)) || UnderDeck(x, y, 4)) continue;
                        s.Pieces.Add(new($"crown_{(one.Chance("other", .35) ? "camphor" : row.Sort)}_1_{one.Of("size", 8, 12)}", x, y, 0, one.Below("turn", 8) * 45));
                    }
                }
    }

    /// <summary>Paved open places: trees in rows, benches between them and a telephone booth. Footbridges, too.</summary>
    void PlacePlazas()
    {
        foreach (var f in _plan.Footbridges)
        {
            var (x, y) = f.Road.At(f.At, 0);
            var s = _layout.Add($"footbridge {f.Road.Name}/{Whole(f.At)}");
            s.Over = (f.Line, "footbridge");
            s.Pieces.Add(new($"footbridge_{Whole(f.Road.Half * 10)}", x, y, 0, f.Road.Vertical ? 0 : (90 + f.Road.Turn(f.At) + 360) % 360));
        }
        foreach (var g in _plan.Gates)
        {
            // its posts stand on the sidewalks, behind the railing
            var (x, y) = g.Road.At(g.At, 0);
            int turn = g.Road.Vertical ? (g.Way > 0 ? 0 : 180) : ((g.Way > 0 ? 270 : 90) + g.Road.Turn(g.At) + 360) % 360;
            var s = _layout.Add($"gate {g.Road.Name}/{Whole(g.At)}");
            s.Over = (g.Line, "gate");
            s.Pieces.Add(new($"arch_{Whole((g.Road.Half + Math.Min(g.Road.Walk, 1)) * 10)}_{g.Text}", x, y, 0, turn));
        }
        foreach (var a in _plan.Areas.Where(a => a.Zone.Type == "plaza"))
        {
            var s = _layout.Add($"plaza {Whole(a.Land.X0)},{Whole(a.Land.Y0)}");
            foreach (var part in _plan.Roads.Where(r => r.Course == null).Aggregate(new List<Rect> { a.Land }, (left, r) => left.SelectMany(l => RegionBuilder.Without(l, _corridors[r][0].Box)).ToList())) s.Marks.Add(new("pave_stone", part));
            var keep = Corridors().Concat(_taken).ToArray();
            bool Free(double x, double y, double by) => a.Land.Grow(-by).Contains(x, y) && !Array.Exists(keep, k => k.Grow(by).Contains(x, y)) && !UnderDeck(x, y, 3);
            double w = a.Land.X1 - a.Land.X0, h = a.Land.Y1 - a.Land.Y0;
            int nx = Math.Max((int)(w / 9), 1), ny = Math.Max((int)(h / 9), 1);
            for (int i = 0; i < nx; i++)
                for (int j = 0; j < ny; j++)
                {
                    double x = a.Land.X0 + (i + .5) * w / nx, y = a.Land.Y0 + (j + .5) * h / ny;
                    var one = Roll($"plaza {Whole(x)},{Whole(y)}");
                    if (Free(x, y, 1.4)) s.Pieces.Add(new($"crown_{one.Of("sort", "zelkova", "zelkova", "camphor")}_1_{one.Of("size", 8, 12)}", x, y, 0, one.Below("turn", 8) * 45));
                    if (Free(x + w / nx / 2, y, 1)) s.Pieces.Add(new((i + j) % 4 == 1 ? "booth" : "bench", x + w / nx / 2, y, 0, 0));
                }
        }
    }

    // ------------------------------------------------------------ green and horizon
    const double Closed = .6;                                // of the places for a tree, in a closed wood
    IEnumerable<object?> PlaceGreen()
    {
        var s = _layout.Add("trees behind the lots");
        foreach (var _ in PlaceLawns(s)) yield return null;
        if (_relief != null)
        {
            foreach (var _ in PlaceWoods(s)) yield return null;
            yield break;
        }
        if (_thinned.Count > 0) foreach (var _ in PlaceFields()) yield return null;
        var keep = new Nearby(Corridors().Concat(_taken), 2.3);
        var land = _layout.Bounds.Grow(14);
        int first = (int)(land.Y0 / 5) - 1, rows = 0;
        while ((first + rows) * 5 <= land.Y1) rows++;
        if (Beside.Alone) for (int j = 0; j < rows; j++) { yield return null; s.Pieces.AddRange(Row(first + j)); }
        else foreach (var row in Beside.Each(rows, j => Row(first + j))) s.Pieces.AddRange(row);

        List<Piece> Row(int j)
        {
            var trees = new List<Piece>();
            for (int i = (int)(land.X0 / 5) - 1; i * 5 <= land.X1; i++)
            {
                var dice = Roll($"tree {i},{j}");
                bool inside = _layout.Bounds.Grow(-8).Contains(i * 5, j * 5);
                double x = i * 5 + 3 * dice.Unit("x"), y = j * 5 + 3 * dice.Unit("y");
                if (!dice.Chance("here", TreesAt(x, y) * Closed ?? (_thinned.Count > 0 ? Wooded(x, y) : inside ? .45 : .6)) || keep.At(x, y).Exists(k => k.Grow(2.3).Contains(x, y)) || UnderDeck(x, y, 3)) continue;
                trees.Add(new($"tree_{dice.Of("seed", 1, 2)}_{(inside ? dice.Of("size", 7, 10) : dice.Of("size", 10, 14))}", x, y, 0, dice.Below("turn", 4) * 90,
                    dice.Chance("cherry", .12) ? "blossom" : "leaf"));
            }
            return trees;
        }
    }

    /// <summary>Large trees wherever nothing else is: in parks, behind the houses and on the slopes around the hub.</summary>
    IEnumerable<object?> PlaceWoods(Layout.Section s)
    {
        var keep = Corridors().Concat(_taken).ToArray();
        var land = _layout.Bounds.Grow(-2);
        const double step = 7;
        for (int j = (int)(land.Y0 / step); j * step <= land.Y1; j++)
        {
            yield return null;
            for (int i = (int)(land.X0 / step); i * step <= land.X1; i++)
            {
                var dice = Roll($"crown {i},{j}");
                double x = i * step + 4 * dice.Unit("x"), y = j * step + 4 * dice.Unit("y");
                bool park = AreaAt(x, y) == "park";
                if (AreaAt(x, y) == "plaza") continue;
                int size = dice.Of("size", 8, 12);
                if (!land.Contains(x, y) || !dice.Chance("here", TreesAt(x, y) * Closed ?? .5) || Array.Exists(keep, k => k.Grow(size * .22).Contains(x, y)) || UnderDeck(x, y, size * .3) || _layout.Piers.Exists(p => p.Area.Grow(1).Contains(x, y))) continue;
                s.Pieces.Add(new($"crown_{dice.Of("sort", "zelkova", "camphor", "zelkova", "camphor", "ginkgo", park ? "cherry" : "camphor")}_1_{size}", x, y, 0, dice.Below("turn", 8) * 45));
            }
        }
    }

    void PlaceHorizon()
    {
        var s = _layout.Add("horizon");
        var b = _layout.Bounds;
        double cx = (b.X0 + b.X1) / 2, cy = (b.Y0 + b.Y1) / 2, rx = (b.X1 - b.X0) / 2, ry = (b.Y1 - b.Y0) / 2;
        // the ring is an ellipse, and the corners of a large town reach past it: there a tower stood on a street, and another in two houses. Fields and trees are no reason to move
        var taken = new Nearby(Corridors().Concat(_layout.Sections.SelectMany(q => q.Pieces).Where(q => Catalog.Kind(q.Name) is not ("tree" or "crown")).SelectMany(q => q.Solids())), 0);
        (double X, double Y) Free(double a, double beyond, double half)
        {
            for (double far = beyond; ; far += 5)
            {
                var (x, y) = (cx + Math.Cos(a) * (rx + far), cy + Math.Sin(a) * (ry + far));
                if (Untouched(taken, new Rect(x - half, y - half, x + half, y + half), 1)) return (x, y);
            }
        }
        s.Pieces.Add(new("mountain", cx + (_relief != null ? 420 : 10), b.Y1 + 430, 0, 0));      // beside the avenue that climbs toward it
        for (int i = 0; i < 18; i++)
        {
            double a = i * Math.PI / 9;
            var dice = Roll($"hill {i}");
            var (x, y) = Free(a, 150 + 40 * dice.Unit("d"), 62);
            s.Pieces.Add(new("hill", x, y, -4 * dice.Unit("z"), 0));
        }
        for (int i = 0; i < 12 && _plan.Towers; i++)                               // a downtown to the south, east and west
        {
            double a = Math.PI * (.97 + i * 1.06 / 11);
            var dice = Roll($"tower {i}");
            string style = dice.Alternate("style", i, "bands", "grid", "fins", "bands");
            var (x, y) = Free(a, 45 + 30 * dice.Unit("d"), Catalog.Solids("tower")[0].X1);
            s.Pieces.Add(new($"tower_{style}_{dice.Alternate("height", i, 28, 40, 34, 52)}", x, y, 0, 0, dice.Alternate("wall", i, "wall_gray", "wall_pink", "wall_cream", "wall_blue")));
        }
    }
}
