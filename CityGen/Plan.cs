using System.Globalization;

namespace CityGen;

/// <summary>An axis-aligned rectangle in meters.</summary>
public readonly record struct Rect(double X0, double Y0, double X1, double Y1)
{
    public static Rect Of(double ax, double ay, double bx, double by) => new(Math.Min(ax, bx), Math.Min(ay, by), Math.Max(ax, bx), Math.Max(ay, by));
    public bool Overlaps(in Rect o, double slack = 0) => X0 < o.X1 - slack && o.X0 < X1 - slack && Y0 < o.Y1 - slack && o.Y0 < Y1 - slack;
    public bool Contains(double x, double y) => x >= X0 && x <= X1 && y >= Y0 && y <= Y1;
    public Rect Grow(double d) => new(X0 - d, Y0 - d, X1 + d, Y1 + d);
}

/// <summary>
/// A road, most often one straight along an axis: C is its fixed coordinate, and A to B its extent along the other one. Any other road has a Course:
/// places on it count in meters from its first point, and offsets to the left of it. So it is built like a road to the east that turns on its way.
/// </summary>
public sealed class Road
{
    public required string Name;
    public required string Class;
    public required bool Vertical;                              // from south to north. Never set with a Course
    public required double C, A, B;                             // C is no number with a Course
    /// <summary>The middle of a road that bends or runs at an angle. It begins Lead before the road does, and goes on by as much behind it, for the corners at its ends.</summary>
    public Curve? Course { get; init; }
    /// <summary>What the plan says that it goes through. Only with a Course.</summary>
    public IReadOnlyList<(double X, double Y)> Points { get; init; } = [];
    public const double Lead = 30;
    public Written Line;                                        // of the plan
    /// <summary>The section of the town that it belongs to, or "" for a street that they share.</summary>
    public string Section => Line.Section;
    public double Half => Class switch { "avenue" => 10.5, "main" => 6, "street" => 3.5, "quiet" or "old" => 2.5, "narrow" => 1.5, "alley" => 1.4, "railway" => Railway.Half, _ => 2.4 };           // half the carriageway
    public double Walk => Class switch { "avenue" => 5.6, "main" => 3.4, "street" => 2.4, "quiet" or "old" => 1, "railway" or "narrow" => 0, _ => .5 };          // sidewalk, on each side
    /// <summary>Asphalt from house to house: people walk on the strip at its edge, which is as high as the road.</summary>
    public bool Flush => Class is "quiet" or "old" or "narrow";
    public double Green;                                        // a strip of lawn with trees between the sidewalk and the houses, on each side
    public double Front => Half + Walk + Green;                 // from the middle to where the lots begin
    public int Rank => Class switch { "avenue" or "main" => 0, "street" or "old" => 1, _ => 2 };
    /// <summary>How fast its traffic is.</summary>
    public double Kmh => Class switch { "avenue" => 50, "main" => 40, "street" => 30, "old" => 25, _ => 20 };
    /// <summary>Where two such roads cross, people have zebra crossings, and lights if one is a main road.</summary>
    public bool Zebras => Rank < 2 && !Flush;
    public (double X, double Y) At(double u, double off) => Course is { } line ? line.At(u + Lead, off) : Vertical ? (C + off, u) : (u, C + off);
    /// <summary>The way it runs there.</summary>
    public (double X, double Y) Way(double u) => Course is { } line ? line.Way(u + Lead) : Vertical ? (0, 1) : (1, 0);
    /// <summary>How far it is turned there from an axis, in whole degrees as pieces are. 0 for one that runs along an axis.</summary>
    public int Turn(double u) => Course is { } line ? (int)Math.Round(line.Degrees(u + Lead)) : 0;
    /// <summary>What its positions count from.</summary>
    public bool Locate(double x, double y, out double u, out double off)
    {
        if (Course == null) (u, off) = Vertical ? (y, x - C) : (x, y - C);
        else if (!Course.Locate(x, y, out u, out off)) return false;
        else u -= Lead;
        return u >= A && u <= B;
    }
    /// <summary>The words for its two sides, and for the two ways along it: those of larger offsets and positions first.</summary>
    public (string Plus, string Minus) Sides => Course != null ? ("left", "right") : Vertical ? ("east", "west") : ("north", "south");
    public (string Plus, string Minus) Ways => Course != null ? ("ahead", "back") : Vertical ? ("north", "south") : ("east", "west");

    /// <summary>The land beside or on it, from one position to another, in as many pieces as its bends need.</summary>
    public IEnumerable<Plot> Plots(double u0, double u1, double off0, double off1)
    {
        if (Course == null) return new Plot[] { Band(u0, u1, off0, off1) };
        return new Strip("", Course, u0 + Lead, u1 + Lead, Math.Min(off0, off1), Math.Max(off0, off1), Math.Min(off0, off1), Math.Max(off0, off1)).Plots();
    }

    /// <summary>The ways in which a road through these points begins and ends.</summary>
    public static ((double X, double Y) From, (double X, double Y) To) Ends(IReadOnlyList<(double X, double Y)> p)
    {
        // it begins and ends on the circle through the three points there
        (double, double) Begin((double X, double Y) a, (double X, double Y) b, (double X, double Y) c)
        {
            static double Way((double X, double Y) p, (double X, double Y) q) => Math.Atan2(q.Y - p.Y, q.X - p.X);
            double way = Way(a, b) - Math.IEEERemainder(Way(b, c) - Way(a, c), 2 * Math.PI);
            return (Math.Cos(way), Math.Sin(way));
        }
        if (p.Count == 2)
        {
            double dx = p[1].X - p[0].X, dy = p[1].Y - p[0].Y, l = Math.Sqrt(dx * dx + dy * dy);
            return ((dx / l, dy / l), (dx / l, dy / l));
        }
        return (Begin(p[0], p[1], p[2]), Begin(p[^1], p[^2], p[^3]) is var (x, y) ? (-x, -y) : default);
    }

    /// <summary>The smooth line of a road through these points.</summary>
    public static Curve Through(IReadOnlyList<(double X, double Y)> p)
    {
        var (from, to) = Ends(p);
        var all = Sampled(new(p, from, to));
        for (double s = 2; s <= Lead; s += 2)
        {
            all.Insert(0, (p[0].X - from.X * s, p[0].Y - from.Y * s));
            all.Add((p[^1].X + to.X * s, p[^1].Y + to.Y * s));
        }
        return new(all, from, to);
    }

    static List<(double X, double Y)> Sampled(Curve line)
    {
        int n = (int)Math.Ceiling(line.Length / 2);
        return Enumerable.Range(0, n + 1).Select(i => line.At(line.Length * i / n)).ToList();
    }

    /// <summary>The same line somewhere else. Not a part of Curve, since the land that is kept in files is made anew whenever Curve.cs changes.</summary>
    public static Curve Moved(Curve line, double dx, double dy) => new(Sampled(line).Select(p => (p.X + dx, p.Y + dy)).ToList(), line.Way(0), line.Way(line.Length));

    /// <summary>Its tightest bend: the radius of its middle, and where that is.</summary>
    public (double Radius, double U) Tightest()
    {
        (double Radius, double U) worst = (double.MaxValue, 0);
        if (Course != null)
            for (double u = A + 3; u <= B - 3; u++)
            {
                var (a, b) = (Way(u - 3), Way(u + 3));
                double r = 6 / Math.Max(Math.Abs(Math.Atan2(a.X * b.Y - a.Y * b.X, a.X * b.X + a.Y * b.Y)), 1e-9);
                if (r < worst.Radius) worst = (r, u);
            }
        return worst;
    }
    /// <summary>The tightest bend that it can have: some room is left on the inside of the sidewalk.</summary>
    public double LeastRadius => Math.Ceiling(Half + Walk + 8);

    public Rect Band(double u0, double u1, double off0, double off1)
    {
        var (ax, ay) = At(u0, off0);
        var (bx, by) = At(u1, off1);
        return Rect.Of(ax, ay, bx, by);
    }
}

/// <summary>What stands along a road by itself. Often: how often the plan wants some types, as "kura=0 ryokan=2" in the order of the names, and "" for the usual mix.
/// Homes: how the homes there stand, one of CityBuilder.HomeKinds, or "" for all in one line.</summary>
public sealed record Zone(string Type, string Often = "", string Homes = "");
/// <summary>A road on pillars, through points with a height.</summary>
public sealed record DeckPlan(string Name, double Half, double Walk, (double X, double Y, double Z)[] Through, Written Line);
/// <summary>Where a ramp leaves or joins: a road or a deck by its name, the place on it as that one counts, and the word for the side.</summary>
public sealed record RampEnd(string On, double At, string Side);
/// <summary>A lane of its own from the side of one road to the side of another, one way. Via: points on its way, each with a height, or none.</summary>
public sealed record RampPlan(string Name, RampEnd From, (double X, double Y, double Z)[] Via, RampEnd To, Written Line);
/// <summary>A row of large trees on each side of a road, from one place on it to another.</summary>
public sealed record TreePlan(Road Road, string Sort, double From, double To);
/// <summary>A bridge for people over a road.</summary>
public sealed record FootbridgePlan(Road Road, double At, Written Line);
/// <summary>An arch over a road with a greeting. Way: 1 when those who drive toward larger positions read it.</summary>
public sealed record GatePlan(Road Road, double At, int Way, string Text, Written Line);
/// <summary>A place with a name, for the quests: what stands on this side of the road there, and the road in front of it.</summary>
public sealed record PlacePlan(string Name, Road Road, double At, int Side, Written Line);
/// <summary>Built: how much of it is built up, as a part of what the centers of the town give it.</summary>
public sealed record AreaPlan(Zone Zone, Rect Land, Written Line, double Built = 1)
{
    /// <summary>The colors that its houses have in place of their own, or null.</summary>
    public string[]? Walls { get; init; }
    public string[]? Roofs { get; init; }
    /// <summary>How closely trees stand wherever nothing else is, 1: a closed wood. Null: as in the rest of the town.</summary>
    public double? Trees { get; init; }
}
/// <summary>Where a town is densest. Built up closed within Dense meters of it, and less and less until nothing is left at Reach.</summary>
public sealed record CenterPlan(double X, double Y, double Dense, double Reach, Written Line, double Trees = 1);
/// <summary>Where the highest buildings of a town stand. From Floors there they get lower in all directions, down to 2 at Reach.</summary>
public sealed record HighestPlan(double X, double Y, int Floors, double Reach);
/// <summary>Building: what stands there in place of the small station, a type of buildings/. Name: what its sign says.</summary>
public sealed record LandmarkPlan(string Type, Road Road, double At, int Side, Written Line, string? Building = null, string Name = "");
public sealed record LotPlan(Road Road, double At, int Side, string Type, IReadOnlyDictionary<string, string> Options, Written Line, bool Centered = false);

/// <summary>Layer 1 of one hub: what a person writes. See the comments in city.txt for the format. RegionPlan reads the whole file.</summary>
/// <summary>
/// A lot or a landmark that isn't in the plan, for which the builder tells at every place along its road whether it would have room there, and why not.
/// From, To: the lot it would get. For "citycli check --fits".
/// </summary>
public sealed class Probe
{
    public const double Step = .5;
    public LotPlan? Lot;
    public LandmarkPlan? Landmark;
    public readonly List<(double At, string? Why, double From, double To)> Found = new();
}

public sealed class Plan
{
    public Probe? Probe;
    static readonly LotType[] BuiltIn =
    {
        new("zakkyo", new[] { "wall", "floors", "shop" }, 2, 9), new("ramen", new[] { "roof" }), new("konbini", Array.Empty<string>()), new("house", new[] { "wall", "roof" }),
        new("townhouse", new[] { "wall", "roof" }), new("apartment", new[] { "wall", "floors" }, 2, 7), new("machiya", new[] { "wall", "roof" }), new("kura", Array.Empty<string>()),
        new("office", new[] { "wall", "floors" }, 5, 16), new("warehouse", new[] { "wall", "roof" }), new("yard", Array.Empty<string>()), new("farm", Array.Empty<string>()),
    };
    /// <summary>A text on a sign is a part of its model's name.</summary>
    public static bool FitsSign(string text) => text.Length is > 0 and <= 12 && text.IndexOfAny(['_', '/']) < 0;
    public const string SignRule = "has 12 letters at most, without _ and /";
    public static IEnumerable<LotType> LotTypes => BuiltIn.Concat(Catalog.Own.Where(t => !t.IsLandmark).Select(t => t.Lot));
    public static readonly string[] ShopKinds = { "book", "fruit", "cafe", "fish", "drug", "flower", "bakery", "bento" };
    /// <summary>Shops that only a lot line orders, with shop=. No street draws one, so a new one changes no other building.</summary>
    public static readonly string[] OrderedShopKinds = { "pizza" };
    public static readonly string[] AreaTypes = { "shopping", "houses", "oldtown", "downtown", "harbor", "park", "plaza" };
    public static readonly string[] RoadTypes = { "avenue", "main", "street", "lane", "alley", "quiet", "old", "narrow" };
    public static readonly string[] TreeTypes = { "zelkova", "ginkgo", "camphor", "cherry" };
    public static string[] LandmarkTypes => new[] { "station", "shrine", "radiotower", "crane", "pagoda", "school" }.Concat(Catalog.Own.Where(t => t.IsLandmark).Select(t => t.Name)).ToArray();
    public Written Line;                                        // of its hub line
    public string Name = "", Title = "";                        // Title: as road signs write it
    public double X, Y;                                         // where its 0,0 lies
    public double Rise;                                         // how high that is over the sea: 0, unless the region has a land
    public string Salt = "";                                    // another one draws all choices anew
    /// <summary>Of a place that is no town: open asphalt, on which somebody else puts what stands there. Its roads only say where cars drive.</summary>
    public Rect? Pad;
    /// <summary>No house beside its like, and none with a twin nearby.</summary>
    public bool Varied;
    /// <summary>The colors that its houses have in place of their own, or null. An area can have others.</summary>
    public string[]? Walls, Roofs;
    public bool Towers = true;                                  // a skyline around it
    /// <summary>The sections with a file of their own, in the order of their names.</summary>
    public readonly List<string> Sections = new();
    public readonly List<Road> Roads = new();
    public readonly List<AreaPlan> Areas = new();
    public readonly List<CenterPlan> Centers = new();
    public HighestPlan? Highest;
    /// <summary>What the signs of a type say in this town, where the line of a building gives no name.</summary>
    public readonly Dictionary<string, string> Names = new();
    public readonly List<LandmarkPlan> Landmarks = new();
    public readonly List<LotPlan> Lots = new();
    public readonly List<DeckPlan> Decks = new();
    public readonly List<RampPlan> Ramps = new();
    public readonly List<Canal> Canals = new();
    public readonly List<Fence> Fences = new();
    public readonly List<TreePlan> Trees = new();
    public readonly List<FootbridgePlan> Footbridges = new();
    public readonly List<GatePlan> Gates = new();
    public readonly List<PlacePlan> Places = new();
    public readonly List<RailwayPlan> Railways = new();
    /// <summary>The platform behind the station, or null.</summary>
    public PlatformPlan? Platform;
    /// <summary>How its streets were drawn before they changed, or null.</summary>
    public Drawn? Drawn;
    double[]? _heightsX;                                        // the table of heights
    readonly List<(double Y, double[] Z)> _heights = new();
    internal readonly HashSet<string> Broken = new();           // roads with a mistake in their line
    internal bool Incomplete;                                   // a road or an area is missing, so what stands where can't be told

    public static Plan Parse(string text)
    {
        var region = RegionPlan.Parse(text);
        return region.Hubs.Count > 0 ? region.Hubs[0] : new Plan();
    }

    /// <summary>Reads one line. With a mistake in it, the line adds nothing but the mistakes.</summary>
    internal void Read(string[] w, Written line, List<Mistake> mistakes)
    {
        // a section has its own streets and those that all share
        bool Mine(Road r) => r.Section == "" || r.Section == line.Section;
        string Missing(string name) => $"there is no road '{name}' {(line.File == "" ? $"above this line in {(Name == "" ? "the plan" : "the hub " + Name)}" : $"above this line in {line.Section} or below the hub {Name} in city.txt")}. Its roads: {string.Join(", ", Roads.Where(Mine).Select(r => r.Name))}";
        bool ok = true;
        void Bad(string m) { ok = false; mistakes.Add(new(line, m)); }
        bool Shape(bool fits, string shape) { if (!fits) Bad($"write it as: {shape}"); return fits; }
        double Number(string s)
        {
            if (double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) && double.IsFinite(v)) return v;
            Bad($"'{s}' is not a number");
            return 0;
        }
        (double X, double Y) Point(string s)
        {
            var p = s.Split(',');
            if (p.Length == 2) return (Number(p[0]), Number(p[1]));
            Bad($"'{s}' is not a point like 62,0");
            return (0, 0);
        }
        string One(string s, params string[] of) { if (!of.Contains(s)) Bad($"'{s}' is not one of: {string.Join(", ", of)}"); return s; }
        (Road Road, double At, int Side) Spot(int first)
        {
            var (name, side) = (w[first], w[first + 3]);
            double at = Number(w[first + 2]);
            var road = Roads.Find(r => r.Name == name && Mine(r));
            if (road == null)
            {
                ok = false;
                if (!Broken.Contains(name)) Bad(Missing(name));
                return (null!, 0, 0);
            }
            One(side, road.Sides.Plus, road.Sides.Minus);
            return (road, at, side == road.Sides.Plus ? 1 : -1);
        }

        if (line.File != "" && w[0] is "hub" or "freeway" or "sea" or "heights" or "deck" or "ramp" or "canal" or "railway" or "platform" or "highest" or "names")
        {
            Bad($"'{w[0]}' is about more than one section: write it in city.txt");
            return;
        }
        switch (w[0])
        {
            case "road":
                Road? road = null;
                if (Shape(w.Length >= 5, "road <name> <avenue|main|street|lane|alley> <x,y> -> <x,y> [-> <x,y> ...]"))
                {
                    One(w[2], RoadTypes);
                    if (Roads.Find(r => r.Name == w[1]) is { } same) Bad($"there are two roads named '{w[1]}' in this hub{(same.Section != line.Section ? $": the other is in line {same.Line}{(same.Section == "" ? " of city.txt" : "")}" : "")}");
                    var p = w.Skip(3).Select(Point).ToArray();
                    if (ok && Enumerable.Range(1, p.Length - 1).Any(i => Math.Abs(p[i].X - p[i - 1].X) + Math.Abs(p[i].Y - p[i - 1].Y) < 1)) Bad("two points of a road are the same place");
                    if (ok && p.Length == 2 && (p[0].X == p[1].X || p[0].Y == p[1].Y))
                    {
                        var ((ax, ay), (bx, by)) = (p[0], p[1]);
                        bool v = ax == bx;
                        road = new Road { Name = w[1], Class = w[2], Vertical = v, C = v ? ax : ay, A = v ? Math.Min(ay, by) : Math.Min(ax, bx), B = v ? Math.Max(ay, by) : Math.Max(ax, bx) };
                    }
                    else if (ok)
                    {
                        var way = Road.Through(p);
                        road = new Road { Name = w[1], Class = w[2], Vertical = false, C = double.NaN, A = 0, B = way.Length - 2 * Road.Lead, Course = way, Points = p };
                        if (road.Tightest() is var (radius, u) && radius < road.LeastRadius && road.At(u, 0) is var (x, y))
                            Bad(FormattableString.Invariant($"{road.Name} bends too tightly near {x:0},{y:0}: a radius of {radius:0.0} m, and a {road.Class} needs {road.LeastRadius:0}. Move its points there further apart"));
                    }
                    if (road != null) road.Line = line;
                }
                if (ok) Roads.Add(road!);
                else { Incomplete = true; if (w.Length > 1 && !Roads.Exists(r => r.Name == w[1])) Broken.Add(w[1]); }
                break;
            case "area":
                if (Shape(w.Length >= 4, $"area <{string.Join('|', AreaTypes)}> <x,y> -> <x,y> [built=<0 to 1>] [trees=<0 to 1>] [homes=<{string.Join('|', CityBuilder.HomeKinds)}>] [walls=color,...] [roofs=color,...] [type=how often]"))
                {
                    One(w[1], AreaTypes);
                    var (p, q) = (Point(w[2]), Point(w[3]));
                    var often = new SortedDictionary<string, double>(StringComparer.Ordinal);
                    double built = 1;
                    double? wood = null;
                    string homes = "";
                    string[]? walls = null, roofs = null;
                    foreach (var o in w.Skip(4))
                    {
                        var kv = o.Split('=');
                        if (PaintOf(o) is { } paint)
                        {
                            if (kv[0] == "walls") walls = paint; else roofs = paint;
                            continue;
                        }
                        if (kv[0] == "homes")
                        {
                            One(homes = kv.ElementAtOrDefault(1) ?? "", CityBuilder.HomeKinds.ToArray());
                            continue;
                        }
                        if (kv[0] == "built")
                        {
                            if (kv.Length != 2 || !double.TryParse(kv[1], NumberStyles.Float, CultureInfo.InvariantCulture, out built) || !(built >= 0 && built <= 1)) Bad($"'{o}' is not built=number, from 0 to 1");
                            continue;
                        }
                        if (kv[0] == "trees")
                        {
                            if (kv.Length == 2 && double.TryParse(kv[1], NumberStyles.Float, CultureInfo.InvariantCulture, out double much) && much is >= 0 and <= 1) wood = much;
                            else Bad($"'{o}' is not trees=number, from 0 to 1");
                            continue;
                        }
                        if (kv.Length != 2 || !double.TryParse(kv[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var n) || !double.IsFinite(n) || n < 0) { Bad($"'{o}' is not type=number, without spaces. 0 leaves the type out"); continue; }
                        One(kv[0], LotTypes.Select(t => t.Name).ToArray());
                        if (!often.TryAdd(kv[0], n)) Bad($"'{kv[0]}' is there twice");
                    }
                    var zone = new Zone(w[1], string.Join(' ', often.Select(o => FormattableString.Invariant($"{o.Key}={o.Value}"))), homes);
                    if (ok && zone.Type is not ("park" or "plaza") && CityBuilder.Mix(zone).Count == 0) Bad($"this leaves out every type of {w[1]}: {CityBuilder.MixText(new(w[1]))}");
                    if (ok) Areas.Add(new(zone, Rect.Of(p.X, p.Y, q.X, q.Y), line, built) { Walls = walls, Roofs = roofs, Trees = wood });
                }
                Incomplete |= !ok;
                break;
            case "center":
                if (!Shape((w.Length == 4 || w.Length == 5 && w[4].StartsWith("trees=")) && w[2].StartsWith("dense=") && w[3].StartsWith("reach="), "center <x,y> dense=<m> reach=<m> [trees=<0 to 1>]")) break;
                var (middle, dense, reach, trees) = (Point(w[1]), Number(w[2][6..]), Number(w[3][6..]), w.Length == 5 ? Number(w[4][6..]) : 1);
                if (ok && !(dense >= 0 && reach > dense)) Bad("dense is 0 or more, and reach is more than dense");
                if (ok && trees is not (>= 0 and <= 1)) Bad("trees is a number from 0 to 1");
                if (trees != 1 && line.Section != "") Bad("trees is for the whole town, so it goes on a center line of the hub");
                if (ok) Centers.Add(new(middle.X, middle.Y, dense, reach, line, trees));
                break;
            case "highest":
                if (!Shape(w.Length == 4 && w[2].StartsWith("floors=") && w[3].StartsWith("reach="), "highest <x,y> floors=<2 to 9> reach=<m>")) break;
                var (top, floors, wide) = (Point(w[1]), Number(w[2][7..]), Number(w[3][6..]));
                if (ok && !(floors is >= 2 and <= 9 && floors == Math.Floor(floors) && wide > 0)) Bad("floors is a number from 2 to 9, and reach is more than 0");
                if (Highest != null) Bad("this hub has a highest line already");
                if (Centers.Count == 0) Bad("highest is for a town that thins out, so write its center line above it");
                if (ok) Highest = new(top.X, top.Y, (int)floors, wide);
                break;
            case "names":
                if (!Shape(w.Length > 1 && w.Skip(1).All(o => o.Split('=') is { Length: 2 }), "names <type>=<text> [<type>=<text> ...]")) break;
                foreach (var kv in w.Skip(1).Select(o => o.Split('=')))
                {
                    if (Catalog.NameSpot(kv[0]) == null) Bad($"a {kv[0]} has no sign for a name, so leave out '{kv[0]}={kv[1]}'");
                    else if (!FitsSign(kv[1])) Bad($"the name of a {kv[0]} {SignRule}");
                    if (ok) Names[kv[0]] = kv[1];
                }
                break;
            case "landmark":
                bool larger = w.Length == 8 && w[1] == "station";
                string named = w.Length == 8 && w[7].StartsWith("name=") ? w[7][5..] : "";
                larger &= named == "";
                if (!Shape((w.Length == 7 || larger || named != "") && w[2] == "on" && w[4] == "at", $"landmark <{string.Join('|', LandmarkTypes)}> on <road> at <x or y> <side> [name=<text>], and for a larger station = <type of buildings/>")) break;
                One(w[1], LandmarkTypes);
                if (named != "" && Catalog.NameSpot(w[1]) == null) Bad($"a {w[1]} has no sign for a name, so leave out '{w[7]}'");
                else if (named != "" && !FitsSign(named)) Bad($"the name of a {w[1]} {SignRule}");
                var l = Spot(3);
                if (larger && !(Catalog.OwnType(w[7]) is { IsLandmark: false } at && at.Width <= CityBuilder.StationWidth && at.Front + at.Depth <= CityBuilder.StationDepth))
                    Bad($"'{w[7]}' is no type of buildings/ that fits a station: up to {CityBuilder.StationWidth} m wide, and {CityBuilder.StationDepth} m from the sidewalk to its back, since the rails lie behind it");
                if (ok) Landmarks.Add(new(w[1], l.Road, l.At, l.Side, line, larger ? w[7] : null, named));
                break;
            case "lot":
                bool centered = w.Length > 3 && w[3] == "centered";
                if (centered) w = w.Where((_, i) => i != 3).ToArray();
                if (!Shape(w.Length >= 7 && w[1] == "on" && w[3] == "at", "lot on <road> [centered] at <x or y> <side> = <type> [option=value]")) break;
                var spot = Spot(2);
                One(w[6], LotTypes.Select(t => t.Name).ToArray());
                var type = LotTypes.FirstOrDefault(t => t.Name == w[6]);
                var options = new SortedDictionary<string, string>(StringComparer.Ordinal);
                foreach (var o in w.Skip(7))
                {
                    var kv = o.Split('=');
                    if (kv.Length != 2 || kv[0] == "" || kv[1] == "") { Bad($"'{o}' is not option=value, without spaces"); continue; }
                    options[kv[0]] = kv[1];
                    if (type == null) continue;
                    if (!type.Options.Contains(kv[0])) Bad(type.Options.Length == 0 ? $"a {type.Name} takes no options, so leave out '{o}'" : $"a {type.Name} has no option '{kv[0]}'. It has: {string.Join(", ", type.Options)}");
                    else if (kv[0] == "floors" && !(int.TryParse(kv[1], out int n) && n >= type.Least && n <= type.Most)) Bad($"floors of a {type.Name} is a number from {type.Least} to {type.Most}");
                    else if (kv[0] == "name") { if (!FitsSign(kv[1])) Bad($"the name of a {type.Name} {SignRule}"); }
                    else if (kv[0] == "shop") { if (!ShopKinds.Contains(kv[1]) && !OrderedShopKinds.Contains(kv[1])) Bad($"shop is one of: {string.Join(", ", ShopKinds.Concat(OrderedShopKinds))}"); }
                }
                if (ok) Lots.Add(new(spot.Road, spot.At, spot.Side, w[6], options, line, centered));
                break;
            case "heights":
                if (!Shape(w.Length >= 4 && (w[1] == "x" || w.Length >= 5 && w[1] == "y"), "heights x <x> <x> ..., and below it for every y: heights y <y> <height at each x>")) break;
                var numbers = w.Skip(2).Select(Number).ToArray();
                if (!ok) break;
                if (w[1] == "x")
                {
                    if (_heightsX != null) Bad("this hub has a heights x line already");
                    else if (!Rising(numbers)) Bad("the lines go from west to east, each further than the one before it");
                    else _heightsX = numbers;
                }
                else if (_heightsX == null) Bad("a heights x line comes first");
                else if (numbers.Length != _heightsX.Length + 1) Bad($"it takes one height for each of the {_heightsX.Length} lines of heights x, and here are {numbers.Length - 1}");
                else if (_heights.Count > 0 && numbers[0] <= _heights[^1].Y) Bad("the lines go from south to north, each further than the one before it");
                else _heights.Add((numbers[0], numbers[1..]));
                break;
            case "deck":
                if (!Shape(w.Length >= 5, "deck <name> <width of the road> [walk=<width of a sidewalk>] <x,y,height> -> <x,y,height> ...")) break;
                double walk = w[3].StartsWith("walk=") ? Number(w[3][5..]) : 0;
                var through = w.Skip(w[3].StartsWith("walk=") ? 4 : 3).Select(s =>
                {
                    var p = s.Split(',');
                    if (p.Length == 3) return (Number(p[0]), Number(p[1]), Number(p[2]));
                    Bad($"'{s}' is not a point with a height like 62,0,8");
                    return (0, 0, 0);
                }).ToArray();
                if (through.Length < 2) Bad("a deck needs two points or more");
                double width = Number(w[2]);
                if (ok) Decks.Add(new(w[1], width / 2, walk, through, line));
                break;
            case "ramp":
                const string ramp = "ramp <name> <road or deck> at <place> <side> -> [<x,y,height> -> ...] <road or deck> at <place> <side>";
                if (!Shape(w.Length >= 10 && w[3] == "at" && w[^3] == "at", ramp)) break;
                if (Ramps.Exists(r => r.Name == w[1]) || Decks.Exists(d => d.Name == w[1]) || Roads.Exists(r => r.Name == w[1])) Bad($"there is a road, a deck or a ramp named '{w[1]}' in this hub already");
                var via = w[6..^4].Select(s =>
                {
                    var p = s.Split(',');
                    if (p.Length == 3) return (Number(p[0]), Number(p[1]), Number(p[2]));
                    Bad($"'{s}' is not a point with a height like 62,0,8");
                    return (0, 0, 0);
                }).ToArray();
                var (leaves, joins) = (new RampEnd(w[2], Number(w[4]), w[5]), new RampEnd(w[^4], Number(w[^2]), w[^1]));
                if (ok) Ramps.Add(new(w[1], leaves, via, joins, line));
                break;
            case "canal":
                if (!Shape(w.Length == 4, "canal <x,y> -> <x,y> <height of the water>")) break;
                var (c0, c1) = (Point(w[1]), Point(w[2]));
                double water = Number(w[3]);
                if (ok) Canals.Add(new(Rect.Of(c0.X, c0.Y, c1.X, c1.Y), water));
                break;
            case "railing":
                if (!Shape(w.Length == 3, "railing <x,y> -> <x,y>")) break;
                var (f0, f1) = (Point(w[1]), Point(w[2]));
                if (ok) Fences.Add(new(f0.X, f0.Y, f1.X, f1.Y));
                break;
            case "trees":
                if (!Shape(w.Length >= 3 && w.Skip(3).All(o => o.Split('=') is { Length: 2 } p && p[0] is "from" or "to" or "deep"), $"trees <road> <{string.Join('|', TreeTypes)}> [from=<x or y>] [to=<x or y>] [deep=<meters of lawn with more trees behind the sidewalk>]")) break;
                One(w[2], TreeTypes);
                double Given(string key, double usual) => w.Skip(3).FirstOrDefault(o => o.StartsWith(key + "=")) is { } o ? Number(o[(key.Length + 1)..]) : usual;
                if (Roads.Find(r => r.Name == w[1] && Mine(r)) is not { } lined) Bad(Missing(w[1]));
                else
                {
                    var row = new TreePlan(lined, w[2], Given("from", lined.A), Given("to", lined.B));
                    double deep = Given("deep", 0);
                    if (deep > 0 && lined.Section != line.Section) Bad($"deep moves all houses along {lined.Name}, which the sections share: write it in city.txt");
                    if (!ok) break;
                    Trees.Add(row);
                    lined.Green = Math.Max(lined.Green, deep);
                }
                break;
            case "footbridge":
                if (!Shape(w.Length == 4 && w[2] == "at", "footbridge <road> at <x or y>")) break;
                double spanned = Number(w[3]);
                if (Roads.Find(r => r.Name == w[1] && Mine(r)) is not { } under) Bad(Missing(w[1]));
                else if (ok) Footbridges.Add(new(under, spanned, line));
                break;
            case "gate":
                if (!Shape(w.Length == 6 && w[2] == "at", "gate <road> at <x or y> <the way of those who read it> = <text without spaces>")) break;
                double gated = Number(w[3]);
                if (Roads.Find(r => r.Name == w[1] && Mine(r)) is not { } entered) { Bad(Missing(w[1])); break; }
                One(w[4], entered.Ways.Plus, entered.Ways.Minus);
                if (!FitsSign(w[5])) Bad($"the text of a gate {SignRule}");
                if (gated < entered.A || gated > entered.B) Bad(FormattableString.Invariant($"{entered.Name} runs from {entered.A:0.#} to {entered.B:0.#}, so no gate can stand at {gated:0.#}"));
                if (ok) Gates.Add(new(entered, gated, w[4] == entered.Ways.Plus ? 1 : -1, w[5], line));
                break;
            case "place":
                if (!Shape(w.Length == 7 && w[2] == "on" && w[4] == "at", "place <name> on <road> at <x or y> <side>")) break;
                if (!w[1].All(c => char.IsLetterOrDigit(c) || c == '_')) Bad($"'{w[1]}' is no name for a place: use letters, digits and _, such as doctors_office");
                var stands = Spot(3);
                if (ok && (stands.At < stands.Road.A || stands.At > stands.Road.B)) Bad(FormattableString.Invariant($"{stands.Road.Name} runs from {stands.Road.A:0.#} to {stands.Road.B:0.#}, so {w[1]} can't be at {stands.At:0.#}"));
                if (ok) Places.Add(new(w[1], stands.Road, stands.At, stands.Side, line));
                break;
            case "railway":
                // the name of a landmark in place of a point
                string[] past = w.Skip(1).Select(p => p == "station" || Catalog.OwnType(p) is { Tracks: > 0 } ? p : "").ToArray();
                if (!Shape(w.Length >= 3 && past.Where(p => p != "").GroupBy(p => p).All(g => g.Count() == 1), "railway <x,y> -> <x,y> [-> <x,y> ...], with the word station in place of one point where it runs past the station")) break;
                var rails = w.Skip(1).Select((p, i) => past[i] != "" ? ((double, double)?)null : Point(p)).ToArray();
                if (ok) Railways.Add(new(rails, past, line));
                break;
            case "platform":
                if (!Shape(w.Length is 2 or 3 && w[1] == "side" && (w.Length == 2 || w[2].StartsWith("width=")), "platform side [width=<m>]")) break;
                double broad = w.Length == 3 ? Number(w[2][6..]) : PlatformPlan.Usual;
                if (ok && broad is < PlatformPlan.Least or > PlatformPlan.Most) Bad(FormattableString.Invariant($"a platform is {PlatformPlan.Least} to {PlatformPlan.Most} m wide, and not {broad:0.#}"));
                if (ok && Platform != null) Bad($"this hub has a platform already, in line {Platform.Line}");
                if (ok) Platform = new(broad, line);
                break;
            default:
                Bad($"'{w[0]}' is not one of: hub, road, center, highest, names, area, landmark, lot, heights, deck, ramp, canal, railing, trees, footbridge, gate, place, railway, platform, freeway, sea");
                break;
        }
    }

    /// <summary>The colors of walls=white,wood or roofs=..., or null for any other word.</summary>
    internal static string[]? PaintOf(string word) => word.StartsWith("walls=") || word.StartsWith("roofs=") ? word[6..].Split(',') : null;

    static bool Rising(double[] v) => Enumerable.Range(1, v.Length - 1).All(i => v[i] > v[i - 1]);

    /// <summary>The height of the ground, or null for a hub on level land.</summary>
    internal Relief? Relief()
    {
        if (_heightsX == null || _heightsX.Length < 2 || _heights.Count < 2) return null;
        var z = new double[_heightsX.Length, _heights.Count];
        for (int i = 0; i < _heightsX.Length; i++)
            for (int j = 0; j < _heights.Count; j++) z[i, j] = _heights[j].Z[i];
        double Beside(double at, bool vertical) => Roads.Where(r => r.Vertical == vertical && Math.Abs(r.C - at) < .01).Select(r => r.Half + r.Walk).DefaultIfEmpty(0).Max();
        var y = _heights.Select(h => h.Y).ToArray();
        return new(_heightsX, y, z, _heightsX.Select(v => Beside(v, true)).ToArray(), y.Select(v => Beside(v, false)).ToArray());
    }
}
