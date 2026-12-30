using CarPhysics;
using CityCelTest;
using CityGen;

namespace CityCli;

/// <summary>The plan, read and built the way the app does it.</summary>
static class City
{
    /// <summary>Finds the folder and loads its own building types. Every command starts with it. plan: another one than city.txt.</summary>
    public static void Open(string? plan = null)
    {
        CityFiles.FindRoot();
        if (plan != null && !File.Exists(plan)) throw new CliError($"there is no file {Path.GetFullPath(plan)}");
        CityFiles.OtherPlan = plan;
        Catalog.Use(BuildingType.Load(CityFiles.Buildings));
        var colors = CityFiles.Colors();
        foreach (var t in Catalog.Own)
            if (t.Walls.Concat(t.Roofs).Concat(t.Things.Select(p => p.Color)).FirstOrDefault(c => c != "" && !colors.Contains(c)) is { } odd)
                throw new CliError($"buildings/{t.Name}.txt: there is no color '{odd}'. The names are in {CityFiles.Materials}, and only the first 72 can be used here");
    }

    /// <summary>file: an earlier plan, with its sections beside it, on the land that there is now.</summary>
    public static IReadOnlyList<Mistake> Check(out Region? region, string? file = null)
    {
        var colors = CityFiles.Colors();
        var texts = CityFiles.CityTexts();
        var plan = file == null ? texts : CityFiles.PlanTexts(file);
        return PlanCheck.Run(plan[0].Text, colors, out region, land: CityFiles.Land(texts), drawn: CityFiles.Drawn(texts), sections: CityFiles.Sections(plan));
    }

    /// <summary>For commands that need a plan without mistakes. file: as for Check.</summary>
    public static Region Build(string? file = null) => Check(out var region, file) is { Count: > 0 } mistakes
        ? throw new CliError($"{file ?? CityFiles.OtherPlan ?? "city.txt"} can't be drawn yet:\n" + string.Join("\n", mistakes.Select(m => Text(m, file)))) : region!;

    /// <summary>A mistake, with the path of its file when that isn't one of the city's own.</summary>
    public static string Text(Mistake m, string? file = null)
    {
        if ((file ?? CityFiles.OtherPlan) is not { } plan) return $"{m}";
        return $"{(m.Line.File == "" ? plan : Path.Combine(Path.GetDirectoryName(plan)!, m.Line.File))}{(m.Line.Line > 0 ? $":{m.Line.Line}" : "")}: {m.Message}";
    }

    /// <summary>A hub, or one section of it as Sakura/center. Null when there is no such one, and why.</summary>
    public static (string? Hub, string? Section, string? Wrong) Part(string? asked)
    {
        if (asked == null) return default;
        var plan = RegionPlan.Read(CityFiles.CityTexts()[0].Text, [], CityFiles.Sections(CityFiles.CityTexts()));
        var name = asked.Split('/');
        if (plan.Hubs.Find(h => h.Name == name[0]) is not { } hub) return (null, null, $"there is no hub '{name[0]}'. Hubs: {string.Join(", ", plan.Hubs.Select(h => h.Name))}");
        if (name.Length == 1) return (hub.Name, null, null);
        return hub.Sections.Contains(name[1]) ? (hub.Name, name[1], null)
            : (null, null, hub.Sections.Count == 0 ? $"{hub.Name} has no sections" : $"{hub.Name} has no section '{name[1]}'. Its sections: {string.Join(", ", hub.Sections)}");
    }

    public static string[] ToExport(Region region) => CityFiles.ToExport(CityFiles.Pieces(region, CityFiles.Cars().Select(f => CarValues.Parse(File.ReadAllText(Path.Combine(CityFiles.Root, f)))).ToArray()));

    /// <summary>The car that the game drives.</summary>
    public static (CarValues Values, Handling Handling) Car()
    {
        string Read(params string[] file) => File.ReadAllText(Path.Combine(file.Prepend(CityFiles.Root).ToArray()));
        var handling = Handling.Parse(Read("handling.txt"));
        return (CarValues.Parse(Read("cars", handling.Car + ".txt")), handling);
    }
}
