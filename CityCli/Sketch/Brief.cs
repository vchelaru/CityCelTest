using System.Globalization;
using CityGen;

namespace CityCli.Sketch;

/// <summary>What a sketch begins with: the few lines that "sketch --help" explains.</summary>
sealed class Brief
{
    public sealed record Arrival(string Name, (double X, double Y) At, (double X, double Y) Way);
    public static readonly string[] Kinds = ["city", "oldtown", "station", "suburb", "grown"];

    public string Name = "Town", Kind = "";
    public Rect Box;
    public readonly List<Arrival> Arrivals = new();
    public List<(double X, double Y)>? OldRoad;
    /// <summary>The station, a shrine: what the first roads lead to.</summary>
    public readonly List<(string Sort, (double X, double Y) At)> Places = new();
    /// <summary>Rivers and the feet of slopes. Only the first roads cross them.</summary>
    public readonly List<(string Sort, List<(double X, double Y)> Line)> Barriers = new();

    /// <summary>For a grown city. Its first roads in the order of their age, each through places that it has to pass. Rim: a lane at the edge, of which only parts stay. Long: whether the view along the piece after that place may be a long one.</summary>
    public sealed record FirstRoad(string Name, string Type, List<((double X, double Y) At, bool Long)> Through, bool Rim);
    public readonly List<FirstRoad> Ways = new();
    /// <summary>What a part of it is, by the place closest to it, and how the streets there lie in degrees, or as its roads do.</summary>
    public readonly List<(string Sort, (double X, double Y) At, double? Turned)> Quarters = new();
    /// <summary>Where it is densest, the meters to where the fields begin, and how much of the tallest it reaches.</summary>
    public readonly List<((double X, double Y) At, double Reach, double Top)> Centers = new();
    /// <summary>Pieces of land with corners, which only the first roads enter.</summary>
    public readonly List<(string Sort, List<(double X, double Y)> Edge)> Gaps = new();
    public List<(double X, double Y)>? Rail;
    /// <summary>Lines for city.txt that the sketch doesn't think about, such as the railway and a ramp.</summary>
    public readonly List<string> Also = new();

    public static Brief Read(string file)
    {
        var b = new Brief();
        int n = 0;
        foreach (var line in File.ReadAllLines(file))
        {
            n++;
            var w = line.Split('#')[0].Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (w.Length == 0) continue;
            CliError Wrong(string shape) => new($"{file}:{n}: write it as: {shape}");
            (double X, double Y) Point(string s, string shape) => s.Split(',') is { Length: 2 } p && double.TryParse(p[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var x) && double.TryParse(p[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var y) ? (x, y) : throw Wrong(shape);
            List<(double X, double Y)> Line(string shape) => w.Skip(1).Where(s => s != "->").Select(s => Point(s, shape)).ToList() is { Count: >= 2 } l ? l : throw Wrong(shape);
            switch (w[0])
            {
                case "town":
                    const string town = "town <name> <city|oldtown|station|suburb|grown> <x,y> -> <x,y>";
                    if (w.Length != 6 || !Kinds.Contains(w[2])) throw Wrong(town);
                    var (p, q) = (Point(w[3], town), Point(w[5], town));
                    (b.Name, b.Kind, b.Box) = (w[1], w[2], Rect.Of(p.X, p.Y, q.X, q.Y));
                    if (Math.Min(b.Box.X1 - b.Box.X0, b.Box.Y1 - b.Box.Y0) < 250) throw new CliError($"{file}:{n}: a town needs 250 m or more each way");
                    break;
                case "arrives":
                    const string arrives = "arrives <name of its street> <x,y> <north|south|east|west, the side of the town that it comes from>";
                    if (w.Length != 4) throw Wrong(arrives);
                    b.Arrivals.Add(new(w[1], Point(w[2], arrives), w[3] switch { "north" => (0, -1), "south" => (0, 1), "east" => (-1, 0), "west" => (1, 0), _ => throw Wrong(arrives) }));
                    break;
                case "old": b.OldRoad = Line("old <x,y> -> <x,y> [-> <x,y> ...]"); break;
                case "way" or "rim":
                    string way = $"{w[0]} <name> <avenue|main|street|quiet|old> <x,y> -> <x,y> [-> <x,y> ...], with => in place of -> where the view may be long";
                    if (w.Length < 6 || w.Length % 2 == 1 || w[2] is not ("avenue" or "main" or "street" or "quiet" or "old")) throw Wrong(way);
                    b.Ways.Add(new(w[1], w[2], [.. Enumerable.Range(0, (w.Length - 2) / 2).Select(i => (Point(w[3 + 2 * i], way), 4 + 2 * i < w.Length && w[4 + 2 * i] == "=>"))], w[0] == "rim"));
                    break;
                case "quarter":
                    const string quarter = "quarter <planned|old|station|offices|amusement|market|homes|village> <x,y> [turned=<degrees>]";
                    if (w.Length is not (3 or 4) || w.Length == 4 && !w[3].StartsWith("turned=")) throw Wrong(quarter);
                    b.Quarters.Add((w[1], Point(w[2], quarter), w.Length == 4 && double.TryParse(w[3][7..], NumberStyles.Float, CultureInfo.InvariantCulture, out double turned) ? turned : null));
                    break;
                case "also": b.Also.Add(line.Split('#')[0].Trim()["also".Length..].Trim()); break;
                case "gap":
                    const string gap = "gap <what it is> <x,y> -> <x,y> -> <x,y> [-> ...], its corners";
                    if (w.Length < 7 || w[1].Contains(',')) throw Wrong(gap);
                    b.Gaps.Add((w[1], [.. w.Skip(2).Where(s => s != "->").Select(s => Point(s, gap))]));
                    break;
                case "center":
                    const string center = "center <x,y> <m to the fields> [top=<0 to 1: how tall it gets there>]";
                    double top = 1;
                    if (w.Length is not (3 or 4) || !double.TryParse(w[2], NumberStyles.Float, CultureInfo.InvariantCulture, out double reach) || w.Length == 4 && !(w[3].StartsWith("top=") && double.TryParse(w[3][4..], NumberStyles.Float, CultureInfo.InvariantCulture, out top))) throw Wrong(center);
                    b.Centers.Add((Point(w[1], center), reach, top));
                    break;
                case "rail": b.Rail = Line("rail <x,y> -> <x,y> [-> <x,y> ...]"); b.Barriers.Add(("rail", b.Rail)); break;
                case "river" or "slope": b.Barriers.Add((w[0], Line($"{w[0]} <x,y> -> <x,y> [-> <x,y> ...]"))); break;
                case "station" or "shrine":
                    if (w.Length != 2) throw Wrong($"{w[0]} <x,y>");
                    b.Places.Add((w[0], Point(w[1], $"{w[0]} <x,y>")));
                    break;
                default: throw new CliError($"{file}:{n}: '{w[0]}' is not one of: town, arrives, old, river, slope, station, shrine, and for a grown city way, rim, quarter, center, gap, rail, also");
            }
        }
        if (b.Kind == "") throw new CliError($"{file}: it needs a line town <name> <{string.Join('|', Kinds)}> <x,y> -> <x,y>");
        if (b.Kind == "grown" && (b.Ways.Count < 2 || b.Quarters.Count == 0 || b.Centers.Count == 0)) throw new CliError($"{file}: a grown city needs two or more lines that begin with way, and one or more with quarter and with center");
        if (b.Kind != "grown" && b.Arrivals.Count < 2) throw new CliError($"{file}: it needs two or more lines that begin with arrives");
        if (b.Arrivals.GroupBy(a => a.Name).FirstOrDefault(g => g.Count() > 1) is { } twice) throw new CliError($"{file}: two roads arrive at a street named {twice.Key}");
        return b;
    }
}
