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

    /// <summary>Finds the folder and loads its own building types. Every command starts with it. plan: a file to read in place of city.txt. land: one in place of land.txt.</summary>
    public static void Open(string? plan = null, string? land = null)
    {
        foreach (var file in new[] { plan, land }) if (file != null && !File.Exists(file)) throw new CliError($"there is no file {Path.GetFullPath(file)}");
        (_name, CityFiles.OtherPlan) = (plan ?? "city.txt", plan == null ? null : Path.GetFullPath(plan));
        Kept.Writes = plan == null;
        CityFiles.OtherLand = land == null ? null : Path.GetFullPath(land);
        CityFiles.FindRoot();
        Catalog.Use(BuildingType.Load(CityFiles.Buildings));
        var colors = CityFiles.Colors();
        foreach (var t in Catalog.Own)
            if (t.Walls.Concat(t.Roofs).Concat(t.Things.Select(p => p.Color)).FirstOrDefault(c => c != "" && !colors.Contains(c)) is { } odd)
                throw new CliError($"buildings/{t.Name}.txt: there is no color '{odd}'. The names are in {CityFiles.Materials}, and only the first 72 can be used here");
    }

    /// <summary>file: an earlier plan, with its sections beside it, on the land that there is now, or on an earlier one: land, the text of its land.txt.</summary>
    public static IReadOnlyList<Mistake> Check(out Region? region, string? file = null, string? land = null)
    {
        var colors = CityFiles.Colors();
        var texts = CityFiles.CityTexts();
        var plan = file == null ? texts : CityFiles.PlanTexts(file);
        return PlanCheck.Run(plan[0].Text, colors, out region, land: land != null ? new Landscape(new Land(land)) : Took.Of("land read", () => CityFiles.Land(texts)), drawn: CityFiles.Drawn(texts), sections: CityFiles.Sections(plan));
    }

    /// <summary>One hub by itself and what is wrong in its lines, before the rest is built. plan: lines to read in place of the file, without sections.</summary>
    public static IReadOnlyList<Mistake> Town(string hub, out Region? alone, string? plan = null)
    {
        var texts = CityFiles.CityTexts();
        return Streets(texts, Lines(hub, texts, out alone, plan), alone);
    }

    /// <summary>The first half of Town: what reading and building the hub says. texts: the files of the city, which Fits changes by a line.</summary>
    public static IReadOnlyList<Mistake> Lines(string hub, (string Name, string Text)[] texts, out Region? alone, string? plan = null, Action<Plan>? first = null) =>
        PlanCheck.Town(hub, plan ?? texts[0].Text, CityFiles.Colors(), out alone, CityFiles.Drawn(texts), plan != null ? [] : CityFiles.Sections(texts), first);

    /// <summary>The second half: with what its finished streets show.</summary>
    public static IReadOnlyList<Mistake> Streets((string Name, string Text)[] texts, IReadOnlyList<Mistake> mistakes, Region? alone) =>
        // of the land only the lines of the towns count here, and without small rivers and ravines it is there at once
        alone == null ? mistakes : CityChecks.Town(alone, texts.FirstOrDefault(t => t.Name == "land.txt").Text is { } land ? new Land(land, 1) : null, mistakes);

    /// <summary>For commands that need a plan without mistakes. file, land: as for Check.</summary>
    public static Region Build(string? file = null, string? land = null) => Check(out var region, file, land) is { Count: > 0 } mistakes
        ? throw new CliError($"{file ?? _name} can't be drawn yet:\n" + string.Join("\n", mistakes.Select(m => Text(m, file)))) : region!;

    /// <summary>A mistake, with the path of its file when that isn't one of the city's own.</summary>
    public static string Text(Mistake m, string? file = null)
    {
        string plan = file ?? _name;
        return $"{(m.Line.File == "" ? plan : Path.Combine(Path.GetDirectoryName(plan)!, m.Line.File).Replace('\\', '/'))}{(m.Line.Line > 0 ? $":{m.Line.Line}" : "")}: {m.Message}";
    }

    /// <summary>The line of the road that a spot begins with, such as "Minami at 40 toward Sakura" or "Sakura.Ekimae at 10 ahead". That of nothing for a place on the land.</summary>
    public static Written LineOf(Region region, string spot)
    {
        var name = spot.Split(' ')[0].Split('.');
        return region.Plan.Freeways.Find(f => f.Name == name[0])?.Line ?? (name.Length == 2 ? region.Plan.Hubs.Find(h => h.Name == name[0])?.Roads.Find(r => r.Name == name[1])?.Line : null) ?? 0;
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
        var texts = CarTexts();
        return (CarValues.Parse(texts[1]), Handling.Parse(texts[0]));
    }

    /// <summary>handling.txt and the file of that car.</summary>
    public static string[] CarTexts()
    {
        string Read(params string[] file) => File.ReadAllText(Path.Combine(file.Prepend(CityFiles.Root).ToArray()));
        var handling = Read("handling.txt");
        return [handling, Read("cars", Handling.Parse(handling).Car + ".txt")];
    }
}
