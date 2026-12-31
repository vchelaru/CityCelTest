using Microsoft.Xna.Framework;

namespace CityCelTest;

/// <summary>
/// Buildings of several floors, put together from parts that all heights share: a floor and a roof, cut out of one of their models while loading. The plan, the collisions and the boxes
/// of faraway towns still know the building as a whole. The wall of a floor reaches down behind the one below it, so that no gap can open between two of them.
/// </summary>
static class Floors
{
    /// <summary>Which types: none, zakkyo or all. For comparisons.</summary>
    internal static string Types = Environment.GetEnvironmentVariable("CITY_FLOORS") ?? "";

    /// <summary>First: where the first shared floor begins, High: of each one. Alike: so many floors at the bottom are not shared ones, 1: none, as the ground floor is a plain wall.</summary>
    readonly record struct Kind(double First, double High, int Alike);
    static Kind? Of(string piece) => piece.Split('_')[0] switch
    {
        "zakkyo" when Types is "zakkyo" or "all" or "sunk" => new(3.6, 3, 1),
        "office" when Types == "all" => new(7.9, 3.3, 2),
        "apartment" when Types == "all" => new(3.3, 2.9, 1),
        _ => null,
    };

    /// <summary>The name without its floors, their number, and the style of an office.</summary>
    static (string Name, int Count, string Style) Read(string piece)
    {
        int x = piece.LastIndexOf('x');
        var rest = piece[(x + 1)..];
        var style = rest.TrimStart("0123456789".ToCharArray());
        return (piece[..x], int.Parse(rest[..^style.Length]), style);
    }

    static bool HasBase(string piece) => !piece.StartsWith("zakkyo");

    /// <summary>The parts of a piece and how high each stands on it, or null for one that is a model of its own.</summary>
    public static (string Part, float Up)[]? Parts(string piece)
    {
        if (Of(piece) is not { } kind || piece.Contains("xfloor") || piece.Contains("xroof") || piece.Contains("xbase") || Types == "sunk" && piece.EndsWith("x9")) return null;
        var (name, count, style) = Read(piece);
        if (Types == "sunk") return [($"{name}x9", (float)((count - 9) * kind.High))];
        int source = Source(name, style).Count;
        var parts = Enumerable.Range(kind.Alike, count - kind.Alike).Select(i => ($"{name}xfloor{style}", (float)((i - kind.Alike) * kind.High))).Append(($"{name}xroof{style}", (float)((count - source) * kind.High)));
        return (HasBase(piece) ? parts.Prepend(($"{name}xbase{style}", 0)) : parts).ToArray();
    }

    /// <summary>The lowest model of this width and style that has a shared floor. All parts come from it.</summary>
    static (string Piece, int Count) Source(string name, string style) =>
        Directory.GetFiles(CityFiles.Models, $"{name}x*{style}.mesh").Select(Path.GetFileNameWithoutExtension).Where(f => char.IsDigit(f![f.LastIndexOf('x') + 1]) && Read(f).Style == style).Select(f => (f!, Read(f!).Count)).Where(f => f.Item2 > 2).MinBy(f => f.Item2);

    /// <summary>The radius that all parts of a type count as where they turn into a box, see Batch.End: that of its highest building. 0: it has no parts.</summary>
    public static float Whole(string piece) => Of(piece) == null ? 0 : piece.StartsWith("zakkyo") ? 16.5f : piece.StartsWith("office") ? 30 : 10;

    /// <summary>As NightPaint.Rooms, of the whole building.</summary>
    public static IEnumerable<Vector3> Rooms(string piece) => Parts(piece)?.SelectMany(p => NightPaint.Rooms.GetValueOrDefault(p.Part, []).Select(r => r + new Vector3(0, 0, p.Up))) ?? NightPaint.Rooms.GetValueOrDefault(piece, []);

    /// <summary>The model of a part, or null if it isn't one.</summary>
    public static MeshFile? Cut(string piece, Palette palette)
    {
        int x = piece.LastIndexOf('x');
        string? what = x < 0 || Of(piece) == null ? null : new[] { "floor", "roof", "base" }.FirstOrDefault(p => piece[(x + 1)..].StartsWith(p));
        if (what == null) return null;
        var kind = Of(piece)!.Value;
        var source = Source(piece[..x], piece[(x + 1 + what.Length)..]);
        var file = new MeshFile(CityFiles.Model(source.Piece), palette);
        float first = (float)kind.First, high = (float)kind.High, top = first + (source.Count - kind.Alike) * high;
        var (from, to, wall) = what switch
        {
            "floor" => (first, first + high, first - (HasBase(piece) ? high : first)),
            "roof" => (top, float.MaxValue, float.MaxValue),
            _ => (float.MinValue, first, float.MinValue),
        };
        return file.Slice(from, to, wall, high * 1.4f);
    }
}
