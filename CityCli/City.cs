using CarPhysics;
using CityCelTest;
using CityGen;

namespace CityCli;

/// <summary>The plan, read and built the way the app does it.</summary>
static class City
{
    /// <summary>Finds the folder and loads its own building types. Every command starts with it.</summary>
    public static void Open()
    {
        CityFiles.FindRoot();
        Catalog.Use(BuildingType.Load(CityFiles.Buildings));
    }

    public static IReadOnlyList<Mistake> Check(out Region? region)
    {
        var colors = Colors();
        return PlanCheck.Run(File.ReadAllText(Path.Combine(CityFiles.Root, "city.txt")), colors, out region);
    }

    /// <summary>The names of the palette, or null before the first export.</summary>
    static HashSet<string>? Colors()
    {
        var palette = Path.Combine(CityFiles.Models, "palette.txt");
        return File.Exists(palette) ? File.ReadLines(palette).Select(l => l.Split(' ')[0]).ToHashSet() : null;
    }

    /// <summary>For commands that need a plan without mistakes.</summary>
    public static Region Build() => Check(out var region) is { Count: > 0 } mistakes ? throw new CliError("city.txt can't be drawn yet:\n" + string.Join("\n", mistakes)) : region!;

    public static string[] ToExport(Region region) => CityFiles.ToExport(CityFiles.Pieces(region, Car().Values));

    /// <summary>The car that the game drives.</summary>
    public static (CarValues Values, Handling Handling) Car()
    {
        string Read(params string[] file) => File.ReadAllText(Path.Combine(file.Prepend(CityFiles.Root).ToArray()));
        var handling = Handling.Parse(Read("handling.txt"));
        return (CarValues.Parse(Read("cars", handling.Car + ".txt")), handling);
    }
}
