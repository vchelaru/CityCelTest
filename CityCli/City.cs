using CarPhysics;
using CityCelTest;
using CityGen;

namespace CityCli;

/// <summary>The plan, read and built the way the app does it.</summary>
static class City
{
    static string _name = "city.txt";
    /// <summary>The file that the plan is read from, as it was given.</summary>
    public static string PlanName => _name;
    /// <summary>A mistake with its place in that file.</summary>
    public static string Says(Mistake m) => m.Line > 0 ? $"{_name}:{m.Line}: {m.Message}" : $"{_name}: {m.Message}";

    /// <summary>Finds the folder and loads its own building types. Every command starts with it. plan: a file to read in place of city.txt.</summary>
    public static void Open(string? plan = null)
    {
        if (plan != null && !File.Exists(plan)) throw new CliError($"there is no file {Path.GetFullPath(plan)}");
        (_name, CityFiles.OtherPlan) = (plan ?? "city.txt", plan == null ? null : Path.GetFullPath(plan));
        CityFiles.FindRoot();
        Catalog.Use(BuildingType.Load(CityFiles.Buildings));
        var colors = CityFiles.Colors();
        foreach (var t in Catalog.Own)
            if (t.Walls.Concat(t.Roofs).Concat(t.Things.Select(p => p.Color)).FirstOrDefault(c => c != "" && !colors.Contains(c)) is { } odd)
                throw new CliError($"buildings/{t.Name}.txt: there is no color '{odd}'. The names are in {CityFiles.Materials}, and only the first 72 can be used here");
    }

    public static IReadOnlyList<Mistake> Check(out Region? region, string? file = null)
    {
        var colors = CityFiles.Colors();
        var texts = CityFiles.CityTexts();
        return PlanCheck.Run(file == null ? texts[0].Text : File.ReadAllText(file), colors, out region, land: CityFiles.Land(texts), drawn: CityFiles.Drawn(texts));
    }

    /// <summary>For commands that need a plan without mistakes. file: another one than city.txt.</summary>
    public static Region Build(string? file = null) => Check(out var region, file) is { Count: > 0 } mistakes
        ? throw new CliError($"{file ?? _name} can't be drawn yet:\n" + string.Join("\n", mistakes.Select(m => file == null ? Says(m) : $"{file}:{m.Line}: {m.Message}"))) : region!;

    public static string[] ToExport(Region region) => CityFiles.ToExport(CityFiles.Pieces(region, CityFiles.Cars().Select(f => CarValues.Parse(File.ReadAllText(Path.Combine(CityFiles.Root, f)))).ToArray()));

    /// <summary>The car that the game drives.</summary>
    public static (CarValues Values, Handling Handling) Car()
    {
        string Read(params string[] file) => File.ReadAllText(Path.Combine(file.Prepend(CityFiles.Root).ToArray()));
        var handling = Handling.Parse(Read("handling.txt"));
        return (CarValues.Parse(Read("cars", handling.Car + ".txt")), handling);
    }
}
