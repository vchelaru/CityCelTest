using CarPhysics;
using CityGen;

namespace CityCelTest;

/// <summary>Where the city's files are, and which models it needs.</summary>
public static class CityFiles
{
    public static string Root { get; set; } = "";

    /// <summary>The closest folder above with a city.txt.</summary>
    public static string FindRoot()
    {
        foreach (var start in new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory })
            for (var d = new DirectoryInfo(start); d != null; d = d.Parent)
                if (File.Exists(Path.Combine(d.FullName, "city.txt"))) return Root = d.FullName;
        throw new FileNotFoundException("city.txt was not found: run this from the CityCelTest folder");
    }

    public static string Buildings => Path.Combine(Root, "buildings");
    public static string Models => Path.Combine(Root, "Content", "Models", "City");
    public static string Model(string piece) => Path.Combine(Models, piece + ".mesh");

    /// <summary>The names of the palette, or null before the first export.</summary>
    public static HashSet<string>? Colors()
    {
        var palette = Path.Combine(Models, "palette.txt");
        return File.Exists(palette) ? File.ReadLines(palette).Select(l => l.Split(' ')[0]).ToHashSet() : null;
    }

    /// <summary>Every model that this city and this car are drawn with.</summary>
    public static string[] Pieces(Region region, CarValues car) => region.All.SelectMany(l => l.Pieces).Select(p => p.Name).Distinct()
        .SelectMany(n => HasFar(n) ? new[] { n, "far_" + n } : new[] { n }).Append("mountain").Append(car.Body).Append(car.Wheel).Distinct().Order(StringComparer.Ordinal).ToArray();

    public static bool HasFar(string piece) => Catalog.Kind(piece) is "tree" or "grove";

    /// <summary>Those without a model, and those of the buildings folder whose files are newer than the model.</summary>
    public static string[] ToExport(IEnumerable<string> pieces) => pieces.Where(n =>
    {
        var model = new FileInfo(Model(n));
        return !model.Exists || Catalog.OwnType(n) != null && new[] { ".py", ".txt" }.Any(e => File.GetLastWriteTimeUtc(Path.Combine(Buildings, n + e)) > model.LastWriteTimeUtc);
    }).ToArray();
}
