using System.Globalization;

namespace CityGen;

/// <summary>
/// The lengths of road that were drawn as one, from drawn.txt. A stretch's lots follow from where it begins and ends, so a new side street would draw all
/// of them anew. With their old ends known, the lots stay, and only the gaps at the new corners are filled.
/// </summary>
public sealed class Drawn
{
    public readonly record struct Length(double A, double B, Zone Zone);
    readonly Dictionary<string, List<Length>> _rows = new();

    /// <summary>One side of a road in a line: Sakura.Kita north: -5.9 to 115 houses, 137 to 195.9 oldtown kura=0</summary>
    public static Drawn Parse(string text)
    {
        var drawn = new Drawn();
        foreach (var line in text.Split('\n').Select(l => l.Split('#')[0].Trim()).Where(l => l != ""))
        {
            int colon = line.IndexOf(':');
            drawn._rows[line[..colon]] = line[(colon + 1)..].Split(',').Select(p =>
            {
                var w = p.Split(' ', 5, StringSplitOptions.RemoveEmptyEntries);
                return new Length(double.Parse(w[0], CultureInfo.InvariantCulture), double.Parse(w[2], CultureInfo.InvariantCulture), new(w[3], w.Length > 4 ? w[4] : ""));
            }).ToList();
        }
        return drawn;
    }

    /// <summary>Those along one side of a road that were in this kind of area.</summary>
    public IEnumerable<Length> Along(string hub, string road, string side, Zone zone) => _rows.GetValueOrDefault($"{hub}.{road} {side}", []).Where(l => l.Zone == zone);
}
