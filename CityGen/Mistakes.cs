namespace CityGen;

/// <summary>Something wrong in the plan. Message says what to change. Line 0: not about one line.</summary>
public sealed record Mistake(int Line, string Message)
{
    public override string ToString() => Line > 0 ? $"city.txt:{Line}: {Message}" : $"city.txt: {Message}";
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
    public static IReadOnlyList<Mistake> Run(string text, IReadOnlySet<string>? colors, out Region? region, double x = 0, double y = 0, Landscape? land = null, Drawn? drawn = null)
    {
        var mistakes = new List<Mistake>();
        region = Steps(text, colors, mistakes, x, y, land, drawn).Last();
        return InOrder(mistakes);
    }

    public static IReadOnlyList<Mistake> InOrder(IEnumerable<Mistake> mistakes) => mistakes.Distinct().OrderBy(m => m.Line).ToList();

    /// <summary>The same in short steps, see Beside. The last one gives the region, or null when there are mistakes.</summary>
    public static IEnumerable<Region?> Steps(string text, IReadOnlySet<string>? colors, List<Mistake> mistakes, double x = 0, double y = 0, Landscape? land = null, Drawn? drawn = null)
    {
        var plan = RegionPlan.Read(text, mistakes);
        plan.Land = land;
        plan.Drawn = drawn;
        plan.Move(x, y);
        if (colors != null)
            foreach (var lot in plan.Hubs.SelectMany(h => h.Lots))
                foreach (var (key, value) in lot.Options)
                    if (key is "wall" or "roof" && !colors.Contains(value)) mistakes.Add(new(lot.Line, $"there is no color '{value}'. Colors for walls and roofs: {string.Join(", ", colors.Where(c => c.StartsWith("wall_") || c.StartsWith("roof_")).Order(StringComparer.Ordinal))}. Any other of the first 72 materials in materials.txt works too"));
        Region? region = null;
        foreach (var step in RegionBuilder.Steps(plan, mistakes))
        {
            region = step;
            if (step == null) yield return null;
        }
        yield return mistakes.Count == 0 ? region : null;
    }
}
