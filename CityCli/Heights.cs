using CityGen;

namespace CityCli;

/// <summary>
/// Where the height of a building doesn't fit what stands around it, as facts for whoever plans the town: tall buildings beside open land, and buildings higher than the road they face allows.
/// The rules are the traps "Height follows what the land is worth" and "The road a building faces caps its height" of the grow-town skill.
/// </summary>
static class Heights
{
    /// <summary>Over so many floors a building has built land on every side.</summary>
    public const int Low = 3;
    /// <summary>m of land beside a wall, streets not counted, without a building or paved ground: then that side is open.</summary>
    public const double Near = 30;
    /// <summary>Over so many floors it is a tower, which stands on an avenue and within so many m of another.</summary>
    public const int Tower = 10;
    public const double Together = 100;
    const double Step = 2, Far = 150;

    /// <summary>How many floors the kind of road a building faces allows. An avenue any number.</summary>
    public static int Most(string kind) => kind switch { "avenue" => int.MaxValue, "main" => Tower, "street" => 5, _ => Low };

    /// <summary>What a driver would call that kind of road.</summary>
    static string Kind(string kind) => kind switch { "avenue" => "an avenue", "main" => "a main road", "street" => "a street", "lane" => "a lane", "old" => "an old road", "alley" => "an alley", "quiet" => "a quiet street", _ => $"a {kind} lane" };

    /// <summary>Beside: the lines of the buildings over Low floors with open land on a side. High: of those higher than their road allows, and of towers that stand alone. Both by street and place.
    /// Tall: how many buildings over Low floors were looked at. Open, Roads: how many lines name which kind of open land, and which kind of road.</summary>
    public sealed record Found(List<string> Beside, List<string> High, int Tall, string Open, string Roads);

    /// <summary>The buildings of a town, or of some of its roads, whose height doesn't fit.</summary>
    /// <param name="roads">Only the buildings on these, or null for all of the town.</param>
    /// <param name="waters">What water is at a place of the world, or null.</param>
    /// <param name="all">Also what every side of a building meets.</param>
    public static Found Find(Region region, int hub, IReadOnlyCollection<Road>? roads, Func<double, double, string?> waters, bool all = false)
    {
        var (plan, layout) = (region.Plan.Hubs[hub], region.Hubs[hub]);
        var edge = TownEdge.End(layout);
        // what stands: the walls of every building, also of those on the land around the town
        var walls = new Lands<Piece>();
        foreach (var p in region.All.SelectMany(l => l.Pieces))
            if (Catalog.IsBuilding(p.Name) && edge.Grow(Far).Contains(p.X, p.Y))
                foreach (var r in Catalog.Hiding(p.Name)) walls.Add(p.ToPlot(r), p);
        // a car park, a yard, the ground of a station: nobody builds there, but the land is used. Not the strip around a house
        var (paved, grounds, fields, rails, streets) = (new Lands<bool>(), new Lands<string>(), new Lands<bool>(), new Lands<bool>(), new Lands<Road>());
        foreach (var s in layout.Sections)
        {
            foreach (var m in s.Marks)
                if (m.Kind.StartsWith("field_")) fields.Add(m.Plot, true);
                else if (m.Kind.StartsWith("pave_") && (s.Landmark != null || m.Kind != "pave_sidewalk" && (s.Title.StartsWith("lot ") || s.Title.StartsWith("parking ")))) paved.Add(m.Plot, true);
            if (s.Landmark != null && s.Land is { } land) grounds.Add(land, s.Landmark.Type);
            if (s.Title == "railway") foreach (var t in s.Strips) foreach (var p in t.Plots()) rails.Add(p, true);
        }
        // as the plan counts, from the place of the town
        foreach (var r in plan.Roads) if (r.Class != "railway") foreach (var p in r.Plots(r.A, r.B, -r.Front, r.Front)) streets.Add(p, r);
        var wet = new Dictionary<(int, int), string?>();

        // at a place: what is built there, the street it lies on, or what kind of open land it is
        (string? Built, string? Road, string Open) At(double x, double y, Piece own)
        {
            foreach (var of in walls.At(x, y)) if (of != own) return (Catalog.Kind(of.Name) is "home" or "rowhome" ? "a house" : $"a {Catalog.Kind(of.Name)}", null, "");
            if (rails.At(x, y).Any()) return (null, null, "rails");
            foreach (var r in streets.At(x - plan.X, y - plan.Y)) return (null, r.Name, "");
            if (layout.Canals.Exists(c => c.Area.Contains(x, y))) return (null, null, "canal");
            if (plan.Areas.Find(a => a.Zone.Type is "park" or "plaza" && a.Land.Contains(x - plan.X, y - plan.Y)) is { } area) return (null, null, area.Zone.Type == "park" ? "park" : "square");
            if (paved.At(x, y).Any()) return ("paved ground", null, "");
            foreach (var type in grounds.At(x, y)) return (null, null, $"the land of the {type}");
            var square = ((int)Math.Floor(x / 4), (int)Math.Floor(y / 4));
            if (!wet.TryGetValue(square, out var water)) wet[square] = water = waters(x, y);
            if (water != null) return (null, null, water);
            if (!layout.Bounds.Contains(x, y)) return (null, null, "the town's edge");
            return (null, null, fields.At(x, y).Any() ? "field" : "grass");
        }

        var tall = new List<(Road Road, double At, int Side, Piece Piece, int Floors)>();
        foreach (var s in layout.Sections)
            foreach (var p in s.Pieces)
            {
                if (!Catalog.IsBuilding(p.Name) || Catalog.Floors(p.Name) is not (> Low and var floors)) continue;
                var (road, side) = s.On ?? Faces(plan, p);
                if (road == null) continue;
                double at = s.Order?.At ?? s.Landmark?.At ?? (s.On != null && s.Along != default ? (s.Along.From + s.Along.To) / 2 : road.Locate(p.X - plan.X, p.Y - plan.Y, out double u, out _) ? u : road.A);
                tall.Add((road, at, side, p, floors));
            }

        var (beside, high) = (new List<(string Road, double At, string Text)>(), new List<(string Road, double At, string Text)>());
        var (lands, kinds, looked) = (new Dictionary<string, int>(), new Dictionary<string, int>(), 0);
        string Counts(Dictionary<string, int> of) => string.Join(", ", of.OrderByDescending(k => k.Value).ThenBy(k => k.Key, StringComparer.Ordinal).Select(k => $"{k.Value} {k.Key}"));
        foreach (var (road, at, side, p, floors) in tall)
        {
            if (roads != null && !roads.Contains(road)) continue;
            looked++;
            var its = new HashSet<string>();
            string kind = Catalog.Kind(p.Name), where = FormattableString.Invariant($"  {road.Name} at {at:0} {CityBuilder.SideName(road, side)} ({p.X:0},{p.Y:0}): {kind}, {floors} floors");
            var box = Catalog.Footprint(p.Name);
            var (open, sides) = (new List<string>(), new List<string>());
            foreach (var (dx, dy) in new[] { (0, -1), (1, 0), (0, 1), (-1, 0) })
            {
                var (wx, wy) = Piece.Rotate(dx, dy, p.Turn);
                string to = Compass(wx, wy);
                var met = new Dictionary<string, int>();
                var (free, first, reach) = (0, "", Far);
                foreach (double share in new[] { .25, .5, .75 })
                {
                    // from a point of that wall outward
                    var (lx, ly) = dx == 0 ? (box.X0 + (box.X1 - box.X0) * share, dy < 0 ? box.Y0 : box.Y1) : (dx < 0 ? box.X0 : box.X1, box.Y0 + (box.Y1 - box.Y0) * share);
                    var (ox, oy) = Piece.Rotate(lx, ly, p.Turn);
                    string? built = null, across = null;
                    double land = 0, m = Step / 2;
                    var seen = new List<string>();
                    for (; m < Far && built == null; m += Step)
                    {
                        var here = At(p.X + ox + wx * m, p.Y + oy + wy * m, p);
                        if (here.Road != null) { across ??= here.Road; continue; }
                        if ((built = here.Built) != null) break;
                        land += Step;
                        if (land <= Near) seen.Add(here.Open);
                    }
                    string after = built != null ? FormattableString.Invariant($"{built} after {m - Step / 2:0} m") : FormattableString.Invariant($"nothing within {Far:0} m");
                    if (share == .5) first = $"{to}: {(land < Near && built == null ? $"along {across}" : after)}{(across != null && (land >= Near || built != null) ? $", across {across}" : "")}";
                    // a street that leads away from the wall is no open land
                    if (land < Near) continue;
                    free++;
                    reach = Math.Min(reach, built != null ? land : Far);
                    foreach (var k in seen) met[k] = met.GetValueOrDefault(k) + 1;
                }
                sides.Add(first);
                // grass between two houses is a garden: only what makes up a good part of the way counts
                if (free < 2) continue;
                var most = met.Where(k => k.Value * 5 >= met.Values.Sum()).OrderByDescending(k => k.Value).Select(k => k.Key).ToList();
                its.UnionWith(most);
                open.Add($"{to}: {string.Join(", ", most)}{(reach < Far ? FormattableString.Invariant($" for {reach:0} m") : "")}");
            }
            foreach (var k in its) lands[k] = lands.GetValueOrDefault(k) + 1;
            if (open.Count > 0) beside.Add((road.Name, at, $"{where}, open to the {string.Join("; ", open)}{(all ? $". All sides: {string.Join("; ", sides)}" : "")}"));

            if (floors > Most(road.Class)) kinds[Kind(road.Class)] = kinds.GetValueOrDefault(Kind(road.Class)) + 1;
            if (floors > Most(road.Class)) high.Add((road.Name, at, $"{where} on {Kind(road.Class)}, which {(floors > Tower ? "is no avenue: a tower stands on one" : $"allows {Most(road.Class)}")}"));
            else if (floors > Tower && !tall.Exists(o => o.Piece != p && o.Floors > Tower && Math.Sqrt((o.Piece.X - p.X) * (o.Piece.X - p.X) + (o.Piece.Y - p.Y) * (o.Piece.Y - p.Y)) < Together))
                high.Add((road.Name, at, FormattableString.Invariant($"{where} on an avenue, a tower without another within {Together:0} m")));
        }
        List<string> Sorted(List<(string Road, double At, string Text)> lines) => lines.OrderBy(l => l.Road, StringComparer.Ordinal).ThenBy(l => l.At).Select(l => l.Text).ToList();
        return new(Sorted(beside), Sorted(high), looked, Counts(lands), Counts(kinds));
    }

    /// <summary>Pieces of land with something on each, found by a place in them.</summary>
    sealed class Lands<T>
    {
        const double Square = 16;
        readonly Dictionary<(int, int), List<(Plot Land, T What)>> _in = new();

        public void Add(Plot land, T what)
        {
            var box = land.Around;
            for (int i = (int)Math.Floor(box.X0 / Square); i <= (int)Math.Floor(box.X1 / Square); i++)
                for (int j = (int)Math.Floor(box.Y0 / Square); j <= (int)Math.Floor(box.Y1 / Square); j++)
                {
                    if (!_in.TryGetValue((i, j), out var there)) _in[(i, j)] = there = new();
                    there.Add((land, what));
                }
        }

        public IEnumerable<T> At(double x, double y)
        {
            if (!_in.TryGetValue(((int)Math.Floor(x / Square), (int)Math.Floor(y / Square)), out var there)) yield break;
            foreach (var (land, what) in there) if (land.Contains(x, y)) yield return what;
        }
    }

    /// <summary>For a building that no lot or landmark line placed: the road before its front wall.</summary>
    static (Road? Road, int Side) Faces(Plan plan, Piece p)
    {
        (Road? Road, int Side) best = default;
        double least = 40;
        foreach (var r in plan.Roads)
            if (r.Class != "railway" && r.Locate(p.X - plan.X, p.Y - plan.Y, out _, out double off) && Math.Abs(off) - r.Front < least) (best, least) = ((r, Math.Sign(off)), Math.Abs(off) - r.Front);
        return best;
    }

    static string Compass(double x, double y) => Math.Abs(x) > Math.Abs(y) ? x > 0 ? "east" : "west" : y > 0 ? "north" : "south";

    /// <summary>What review says about them. Count: one line. Beside, High: each list under a line that says what it names, or "" for an empty one.</summary>
    public static (string Count, string Beside, string High) Text(Found f, bool all)
    {
        string List(List<string> lines, string what) => lines.Count == 0 ? "" : string.Join("\n", lines.Prepend(what));
        return (FormattableString.Invariant($"{f.Beside.Count} of {f.Tall} buildings over {Low} floors stand beside open land{(f.Open == "" ? "" : $" ({f.Open})")}, and {f.High.Count} are higher than their road allows{(f.Roads == "" ? "" : $" ({f.Roads})")}"),
            List(f.Beside, FormattableString.Invariant($"beside open land: over {Low} floors, and on a side no building or paved ground for {Near:0} m, streets not counted. \"for 40 m\": then a building follows{(all ? "" : ". With --all what every side meets")}")),
            List(f.High, FormattableString.Invariant($"higher than the road they face allows: a lane {Low} floors, a street 5, a main road {Tower}, and more only on an avenue within {Together:0} m of another tower")));
    }
}
