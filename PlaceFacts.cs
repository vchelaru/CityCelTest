using System.Numerics;
using CarPhysics;
using CityGen;
using Stories;

namespace CityCelTest;

/// <summary>
/// What the city knows of a place that a quest can name, for the sheet of "citycli talk --places": its section, its street, what is built there, and whether a car can stand in its stop.
/// Building: the type of what stands behind the street front there, or of the lot that the plan orders there when that is more than one building (farm) or none (yard), or null when nothing does within Deep. Back: how far behind the front its wall or its land begins.
/// Blocked: what is in the stop, or null when a car can stand there. Car: where the game puts a car for this place, which is the free spot in a lane closest to the stop. Sign: what its signs say, or "".
/// </summary>
public sealed record PlaceFact(QuestPlace Place, string Town, string Section, string File, string Street, double At, string Side, string? Building, double Back, string? Blocked, (Vector2 Position, float Heading) Car, string Sign)
{
    /// <summary>How far from the stop the game puts the car.</summary>
    public float Away => Vector2.Distance(Car.Position, Place.Stop);
}

/// <summary>
/// A building along a street, for the list of "citycli talk --places Town.Street". At: in front of its middle, or of another part of it where a car can stop. Floors: 0 when nothing says. Turned: what it has to the street when that is not its front, or "".
/// Parked: the cars at it, as "car", "2 taxis" or "". Blocked: as in PlaceFact, when no stop before it is free.
/// </summary>
public sealed record StreetFact(string Section, string File, string Street, int At, string Side, string Building, int Floors, string Sign, string Turned, string Parked, string? Blocked)
{
    /// <summary>For city.txt or towns/, with a name that no other building of the town gets.</summary>
    public string Line => $"place {Street.ToLowerInvariant()}_{At}_{Side} on {Street} at {At} {Side}";
}

/// <summary>No graphics.</summary>
public static class PlaceFacts
{
    /// <summary>So far behind the street front a building still counts as the one of the place, in m. The camera of a place looks 3 m behind the front.</summary>
    public const double Deep = 15;

    /// <summary>The places of a town, or of one section of it, in the order of their sections and lines. section "": those of city.txt.</summary>
    public static List<PlaceFact> Of(Region region, World world, CarValues car, string town, string? section = null)
    {
        int hub = region.Plan.Hubs.FindIndex(h => h.Name == town);
        var (plan, layout) = (region.Plan.Hubs[hub], region.Hubs[hub]);
        var stand = new Ground(plan, layout);
        var solid = Solids(layout);
        var named = StoryPlaces.Named(plan).ToArray();
        var all = new List<PlaceFact>();
        foreach (var (p, i) in plan.Places.Select((p, i) => (p, i)).Where(p => section == null || p.p.Line.Section == section).OrderBy(p => p.p.Line))
        {
            var r = p.Road;
            var built = stand.At(r, p.At, p.Side);
            string? blocked = Blocked(world, car, solid, r, p.At, named[i].Stop);
            all.Add(new(named[i], plan.Name, p.Line.Section, p.Line.File == "" ? "city.txt" : p.Line.File.Replace('\\', '/'), r.Name, p.At, CityBuilder.SideName(r, p.Side), built?.By.Type, built?.Back ?? 0, blocked,
                LaneSpots.Nearest(region, world, car, named[i].Stop), built is var (by, _) ? Sign(by) : ""));
        }
        return all;
    }

    /// <summary>So much of a building has to show along the street to count as one of it, in m. Less is the next street's, through a gap.</summary>
    const int Least = 3;

    /// <summary>
    /// The buildings along one street in its order, or those of one type in the whole town or a section of it, each once, by section. A building belongs to what Of finds for a place there, so each line, copied, is a place with that building.
    /// Kinds: every type that stands there with how many, whatever type was asked for.
    /// </summary>
    public static (List<StreetFact> Found, List<(string Type, int Count)> Kinds) Along(Region region, World world, CarValues car, string town, string? section, string? street, string? type)
    {
        int hub = region.Plan.Hubs.FindIndex(h => h.Name == town);
        var (plan, layout) = (region.Plan.Hubs[hub], region.Hubs[hub]);
        var ground = new Ground(plan, layout);
        var seen = new List<(Stand By, Road Road, int Side, List<int> At, double Back, string Turned, string Section, string File)>();
        foreach (var r in plan.Roads.Where(r => r.Class != "railway" && (street == null ? section == null || r.Section == "" || r.Section == section : r.Name == street)))
            foreach (int side in new[] { -1, 1 })
            {
                var here = new Dictionary<object, (Stand By, List<int> At, double Back)>();
                for (int u = (int)Math.Ceiling(r.A); u <= r.B; u++)
                {
                    if (ground.At(r, u, side) is not var (by, back)) continue;
                    if (!here.TryGetValue(by.Key, out var so)) so = (by, [], back);
                    so.At.Add(u);
                    here[by.Key] = so with { Back = Math.Min(so.Back, back) };
                }
                foreach (var (by, at, back) in here.Values.Where(h => h.At.Count >= Least))
                {
                    var line = r.Section != "" ? r.Line : by.Of.Landmark?.Line ?? by.Of.Order?.Line ?? r.Line;
                    if (line.Section == "" && r.At(at[at.Count / 2], side * (r.Front + 1)) is var (x, y) && plan.Areas.Find(a => a.Line.Section != "" && a.Land.Contains(x, y)) is { } area) line = area.Line;
                    if (street == null && section != null && line.Section != section) continue;
                    seen.Add((by, r, side, at, back, Turned(by, r, at[at.Count / 2], side), line.Section, line.File == "" ? "city.txt" : line.File.Replace('\\', '/')));
                }
            }
        // one on a corner is along two streets, and counts for the one that it faces
        if (street == null) seen = [.. seen.GroupBy(s => s.By.Key).Select(g => g.OrderBy(s => s.Turned != "").ThenBy(s => s.Back).First())];
        var kinds = seen.GroupBy(s => s.By.Type).Select(g => (g.Key, g.Count())).OrderByDescending(k => k.Item2).ThenBy(k => k.Key, StringComparer.Ordinal).ToList();
        var solid = Solids(layout);
        var all = new List<StreetFact>();
        foreach (var s in seen.Where(s => type == null || s.By.Type.Equals(type, StringComparison.OrdinalIgnoreCase)).OrderBy(s => street == null ? plan.Sections.IndexOf(s.Section) : 0).ThenBy(s => plan.Roads.IndexOf(s.Road)).ThenBy(s => s.At[s.At.Count / 2]))
        {
            int middle = s.At[s.At.Count / 2];
            string? Why(int u) => Blocked(world, car, solid, s.Road, u, StoryPlaces.Of(plan, "", s.Road, u, s.Side).Stop);
            int free = s.At.OrderBy(u => Math.Abs(u - middle)).Cast<int?>().FirstOrDefault(u => Why(u!.Value) == null) ?? -1;
            bool stops = s.At.Contains(free);
            all.Add(new(s.Section, s.File, s.Road.Name, stops ? free : middle, CityBuilder.SideName(s.Road, s.Side), s.By.Type, Floors(s.By), Sign(s.By), s.Turned, Parked(s.By), stops ? null : Why(middle)));
        }
        return (all, kinds);
    }

    /// <summary>The building that stands at a place, for a quest that lights it: its model and where that stands, which is what the picture knows a house by. Null: none within Deep behind the street front.</summary>
    public static (string Model, Vector2 At)? House(Region region, QuestPlace place)
    {
        Vector2 back = Vector2.Normalize(place.Front - place.Stop), front = place.Front - back * 3;                    // Front is 3 m behind the street front, see StoryPlaces.Named
        var near = region.Hubs.SelectMany(h => h.Pieces).Where(p => Catalog.IsBuilding(p.Name) && Vector2.Distance(new((float)p.X, (float)p.Y), place.Front) < 80).Select(p => (Piece: p, Plot: p.ToPlot(Catalog.Footprint(p.Name)))).ToArray();
        for (float deep = 0; deep <= Deep; deep += .5f)
            foreach (var (piece, plot) in near)
                if (front + back * deep is var at && plot.Contains(at.X, at.Y)) return (piece.Name, new((float)piece.X, (float)piece.Y));
        return null;
    }

    /// <summary>Something built. Piece: null for the land of a landmark or an ordered lot, which is one thing with all that stands on it. Of: the part of the town that has its signs and its cars.</summary>
    sealed record Stand(string Type, Plot Plot, Piece? Piece, Layout.Section Of)
    {
        public object Key => Of.Landmark != null || Piece == null ? Of : Piece;
    }

    /// <summary>What counts as built in a part of the town: its buildings and the land of its landmark. A lot that the plan orders and that is no single building, such as a farm with its house and storehouse beside an open yard, or a yard with containers only: its land is what is built there.</summary>
    static IEnumerable<Stand> Stands(Layout.Section s)
    {
        if (s is { Order: { } order, Land: { } lot } && !s.Pieces.Exists(p => Catalog.IsBuilding(p.Name) && p.Name.StartsWith(order.Type.Split('_')[0]))) return [new(order.Type, lot, null, s)];
        return s.Pieces.Where(p => Catalog.IsBuilding(p.Name)).Select(p => new Stand(Type(p.Name), p.ToPlot(Catalog.Footprint(p.Name)), p, s)).Concat(s is { Landmark: { } m, Land: { } land } ? [new(m.Type, land, null, s)] : []);
    }

    /// <summary>All that is built in a town, by squares of the ground, so that looking along every street takes no time.</summary>
    sealed class Ground
    {
        const double Square = 20;
        readonly Plan _plan;
        readonly Dictionary<(int, int), List<Stand>> _in = new();

        public Ground(Plan plan, Layout layout)
        {
            _plan = plan;
            foreach (var s in layout.Sections.SelectMany(Stands))
            {
                var box = s.Plot.Around;
                for (int x = Of(box.X0); x <= Of(box.X1); x++)
                    for (int y = Of(box.Y0); y <= Of(box.Y1); y++)
                        (_in.TryGetValue((x, y), out var list) ? list : _in[(x, y)] = []).Add(s);
            }
        }

        static int Of(double d) => (int)Math.Floor(d / Square);

        /// <summary>What stands behind the street front there, and how far behind it, or null when nothing does within Deep.</summary>
        public (Stand By, double Back)? At(Road r, double at, int side)
        {
            for (double back = 0; back <= Deep; back += .5)
            {
                var (x, y) = r.At(at, side * (r.Front + back));
                (x, y) = (_plan.X + x, _plan.Y + y);
                if (_in.TryGetValue((Of(x), Of(y)), out var near) && near.Find(s => s.Plot.Contains(x, y)) is { } by) return (by, back);
            }
            return null;
        }
    }

    static (string Name, Plot Plot)[] Solids(Layout layout) => layout.Pieces.SelectMany(p => p.Solids().Select(s => (p.Name, Plot: s))).ToArray();

    /// <summary>What is in the stop of a place, or null when a car can stand there.</summary>
    static string? Blocked(World world, CarValues car, (string Name, Plot Plot)[] solid, Road r, double at, Vector2 stop)
    {
        var ((ax, ay), (bx, by)) = (r.At(at - .5, 0), r.At(at + .5, 0));
        float heading = MathF.Atan2((float)(by - ay), (float)(bx - ax));
        return LaneSpots.Taken(world, car, stop, heading) switch
        {
            null => null,
            LaneSpots.Solid => In(solid, car, stop, heading) is { } thing ? $"a {thing} stands in the stop" : "something solid stands in the stop",
            var why => $"the stop {why}",
        };
    }

    /// <summary>What a building has to this side of a street when that is not its front, or "". A landmark or an ordered lot has all its land to the street.</summary>
    static string Turned(Stand s, Road r, double at, int side)
    {
        if (s.Piece == null || s.Of.Landmark != null) return "";
        var ((x, y), (bx, by), (fx, fy)) = (r.At(at, 0), r.At(at, side), Piece.Rotate(0, -1, s.Piece.Turn));
        return ((x - bx) * fx + (y - by) * fy) switch { > .7 => "", < -.7 => "its back to the street", _ => "its side to the street" };
    }

    /// <summary>The buildings of a part of the town that this one is, and what stands closer to it than to another one there.</summary>
    static IEnumerable<Piece> Own(Stand s)
    {
        if (s.Key == s.Of) return s.Of.Pieces;
        var others = s.Of.Pieces.Where(p => p != s.Piece && Catalog.IsBuilding(p.Name)).Select(p => p.ToPlot(Catalog.Footprint(p.Name))).ToArray();
        return s.Of.Pieces.Where(p => p == s.Piece || !Catalog.IsBuilding(p.Name) && others.All(o => s.Plot.Beside(p.X, p.Y) <= o.Beside(p.X, p.Y)));
    }

    /// <summary>The storeys of the tallest part. The models of the small houses have them without a number in their name.</summary>
    static int Floors(Stand s) => Own(s).Where(p => Catalog.IsBuilding(p.Name)).Select(p => Catalog.Kind(p.Name) switch { "house" or "home" => 2, "townhouse" or "rowhome" => 3, _ => Catalog.Floors(p.Name) }).DefaultIfEmpty().Max();

    static string Parked(Stand s) => string.Join(", ", Own(s).Where(p => p.Name is "car" or "taxi" or "truck").GroupBy(p => p.Name).Select(g => g.Count() == 1 ? g.Key : $"{g.Count()} {g.Key}s"));

    /// <summary>What the signs of a building say: the letters that the plan puts on it, and those that its model in buildings/ has. A shop on the ground floor is said by its kind.</summary>
    static string Sign(Stand s)
    {
        var own = Own(s).ToArray();
        var words = own.Select(p => (Kind: Catalog.Kind(p.Name), Part: p.Name.Split('_'))).SelectMany(p => p.Kind switch { "lettering" => [p.Part[3]], "blade" => [p.Part[1]], "trade" => p.Part[1..], "shop" => [$"{p.Part[1]} shop"], _ => Array.Empty<string>() })
            .Concat(own.Where(p => Catalog.OwnType(p.Name) != null).SelectMany(p => Letters(p.Name))).Distinct().ToArray();
        return string.Join(" ", words.Where(w => !words.Any(o => o != w && o.Contains(w))));
    }

    static readonly System.Collections.Concurrent.ConcurrentDictionary<string, string[]> _letters = new();

    /// <summary>The Japanese texts in the script of a model of buildings/, without those of its comments.</summary>
    static string[] Letters(string type) => _letters.GetOrAdd(type, t => Path.Combine(CityFiles.Buildings, t + ".py") is var file && File.Exists(file) ? InScript(File.ReadAllText(file)) : []);
    static string[] InScript(string script) => [.. System.Text.RegularExpressions.Regex.Matches(script, "\"\"\"[\\s\\S]*?\"\"\"|#[^\n]*|\"([^\"\n]*)\"").Select(m => m.Groups[1].Value).Where(w => w.Any(c => c is >= '\u3040' and <= '\u9fff'))];

    /// <summary>As a person calls it: the type of the plan, without the numbers of the model.</summary>
    static string Type(string piece) => Catalog.OwnType(piece) != null ? piece : Catalog.Kind(piece) switch { "home" => "house", "rowhome" => "townhouse", var kind => kind };

    /// <summary>The piece of the town that reaches into a car there, or null when it is something else, such as a fence or a railing.</summary>
    static string? In((string Name, Plot Plot)[] solid, CarValues car, Vector2 at, float heading)
    {
        Vector2 ahead = new(MathF.Cos(heading), MathF.Sin(heading));
        float radius = car.Width / 2 + LaneSpots.Room, reach = car.Length / 2 - car.Width / 2;
        foreach (var (name, plot) in solid)
            for (int i = -4; i <= 4; i++)
                if (at + ahead * (reach * i / 4) is var p && plot.Grow(radius).Contains(p.X, p.Y)) return name is "car" or "taxi" or "truck" ? $"parked {name}" : Catalog.OwnType(name) != null ? name : Catalog.Kind(name);
        return null;
    }
}
