using System.Globalization;
using CityGen;

namespace CityCli.Sketch;

/// <summary>What a sketch begins with: the few lines that "sketch --help" explains.</summary>
sealed class Brief
{
    public sealed record Arrival(string Name, (double X, double Y) At, (double X, double Y) Way);
    public static readonly string[] Kinds = ["city", "oldtown", "station", "suburb"];

    public string Name = "Town", Kind = "";
    public Rect Box;
    public readonly List<Arrival> Arrivals = new();
    public List<(double X, double Y)>? OldRoad;
    /// <summary>The station, a shrine: what the first roads lead to.</summary>
    public readonly List<(string Sort, (double X, double Y) At)> Places = new();
    /// <summary>Rivers and the feet of slopes. Only the first roads cross them.</summary>
    public readonly List<(string Sort, List<(double X, double Y)> Line)> Barriers = new();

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
                    const string town = "town <name> <city|oldtown|station|suburb> <x,y> -> <x,y>";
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
                case "river" or "slope": b.Barriers.Add((w[0], Line($"{w[0]} <x,y> -> <x,y> [-> <x,y> ...]"))); break;
                case "station" or "shrine":
                    if (w.Length != 2) throw Wrong($"{w[0]} <x,y>");
                    b.Places.Add((w[0], Point(w[1], $"{w[0]} <x,y>")));
                    break;
                default: throw new CliError($"{file}:{n}: '{w[0]}' is not one of: town, arrives, old, river, slope, station, shrine");
            }
        }
        if (b.Kind == "") throw new CliError($"{file}: it needs a line town <name> <{string.Join('|', Kinds)}> <x,y> -> <x,y>");
        if (b.Arrivals.Count < 2) throw new CliError($"{file}: it needs two or more lines that begin with arrives");
        if (b.Arrivals.GroupBy(a => a.Name).FirstOrDefault(g => g.Count() > 1) is { } twice) throw new CliError($"{file}: two roads arrive at a street named {twice.Key}");
        return b;
    }
}
