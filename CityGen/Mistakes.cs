namespace CityGen;

/// <summary>A line of the plan. File: that of a section, such as towns/Sakura/center.txt, and "" for the plan itself.</summary>
public readonly record struct Written(int Line, string File = "") : IComparable<Written>
{
    public static implicit operator Written(int line) => new(line);
    /// <summary>The section it is in, by the name of its file, or "" for what belongs to the whole town.</summary>
    public string Section => Path.GetFileNameWithoutExtension(File);
    public int CompareTo(Written o) => string.CompareOrdinal(File, o.File) is not 0 and var by ? by : Line.CompareTo(o.Line);
    public override string ToString() => File == "" ? $"{Line}" : $"{Line} of {File}";
}

/// <summary>Something wrong in the plan. Message says what to change. Line 0: not about one line.</summary>
public sealed record Mistake(Written Line, string Message)
{
    public override string ToString() => $"{(Line.File == "" ? "city.txt" : Line.File)}{(Line.Line > 0 ? $":{Line.Line}" : "")}: {Message}";
}

/// <summary>Everything that is wrong in the plan, in one message.</summary>
public sealed class PlanException(IReadOnlyList<Mistake> mistakes) : Exception(string.Join("\n", mistakes))
{
    public IReadOnlyList<Mistake> Mistakes => mistakes;
}

/// <summary>Reads and builds as far as it can, so that all mistakes come out at once.</summary>
public static class PlanCheck
{
    /// <summary>colors: the materials that walls and roofs can have, or null to leave them unchecked. region is null when there are mistakes. x, y: where its 0,0 goes.</summary>
    public static IReadOnlyList<Mistake> Run(string text, IReadOnlySet<string>? colors, out Region? region, double x = 0, double y = 0, Landscape? land = null, Drawn? drawn = null, IEnumerable<(string Name, string Text)>? sections = null)
    {
        var mistakes = new List<Mistake>();
        region = Steps(text, colors, mistakes, x, y, land, drawn, sections).Last();
        return InOrder(mistakes);
    }

    public static IReadOnlyList<Mistake> InOrder(IEnumerable<Mistake> mistakes) => mistakes.Distinct().OrderBy(m => m.Line).ToList();

    /// <summary>The same in short steps, see Beside. The last one gives the region, or null when there are mistakes.</summary>
    public static IEnumerable<Region?> Steps(string text, IReadOnlySet<string>? colors, List<Mistake> mistakes, double x = 0, double y = 0, Landscape? land = null, Drawn? drawn = null, IEnumerable<(string Name, string Text)>? sections = null)
    {
        var plan = RegionPlan.Read(text, mistakes, sections);
        plan.Land = land;
        plan.Drawn = drawn;
        plan.Move(x, y);
        Colors(plan, colors, mistakes);
        Region? region = null;
        foreach (var step in RegionBuilder.Steps(plan, mistakes))
        {
            region = step;
            if (step == null) yield return null;
        }
        yield return mistakes.Count == 0 ? region : null;
    }

    /// <summary>One hub with nothing around it, on level ground, and what is wrong in its own lines: long before the whole region is there. alone is null when it can't be built.</summary>
    public static IReadOnlyList<Mistake> Town(string name, string text, IReadOnlySet<string>? colors, out Region? alone, Drawn? drawn = null, IEnumerable<(string Name, string Text)>? sections = null)
    {
        var mistakes = new List<Mistake>();
        var plan = RegionPlan.Read(text, mistakes, sections);
        plan.Drawn = drawn;
        Colors(plan, colors, mistakes);
        var hub = plan.Hubs.Find(h => h.Name == name)!;
        int next = plan.Hubs.Select(h => h.Line.Line).Where(n => n > hub.Line.Line).DefaultIfEmpty(int.MaxValue).Min();
        mistakes.RemoveAll(m => m.Line.File == "" ? m.Line.Line < hub.Line.Line || m.Line.Line >= next : !m.Line.File.StartsWith($"{RegionPlan.Towns}{name}/"));
        alone = null;
        if (!hub.Incomplete && plan.Placed(hub))
        {
            var layout = CityBuilder.Build(hub, mistakes).Moved(hub.X, hub.Y);
            var only = new RegionPlan();
            only.Hubs.Add(hub);
            alone = new Region { Plan = only, Land = new Layout { Bounds = layout.Bounds } };
            alone.Hubs.Add(layout);
        }
        return InOrder(mistakes);
    }

    static void Colors(RegionPlan plan, IReadOnlySet<string>? colors, List<Mistake> mistakes)
    {
        if (colors != null)
        {
            void Known(Written line, IEnumerable<string>? names)
            {
                foreach (var value in names ?? [])
                    if (!colors.Contains(value)) mistakes.Add(new(line, $"there is no color '{value}'. Colors for walls and roofs: {string.Join(", ", colors.Where(c => c.StartsWith("wall_") || c.StartsWith("roof_")).Order(StringComparer.Ordinal))}. Any other of the first 72 materials in materials.txt works too"));
            }
            foreach (var hub in plan.Hubs)
            {
                foreach (var names in new[] { hub.Walls, hub.Roofs }) Known(hub.Line, names);
                foreach (var area in hub.Areas) foreach (var names in new[] { area.Walls, area.Roofs }) Known(area.Line, names);
                foreach (var lot in hub.Lots) Known(lot.Line, lot.Options.Where(o => o.Key is "wall" or "roof").Select(o => o.Value));
            }
        }
    }
}
