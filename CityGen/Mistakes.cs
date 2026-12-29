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
    /// <summary>colors: the names of the palette, or null to leave them unchecked. region is null when there are mistakes. x, y: where its 0,0 goes.</summary>
    public static IReadOnlyList<Mistake> Run(string text, IReadOnlySet<string>? colors, out Region? region, double x = 0, double y = 0)
    {
        var mistakes = new List<Mistake>();
        var plan = RegionPlan.Read(text, mistakes);
        plan.Move(x, y);
        if (colors != null)
            foreach (var lot in plan.Hubs.SelectMany(h => h.Lots))
                foreach (var (key, value) in lot.Options)
                    if (key is "wall" or "roof" && !colors.Contains(value)) mistakes.Add(new(lot.Line, $"there is no color '{value}'. Colors for walls and roofs: {string.Join(", ", colors.Where(c => c.StartsWith("wall_") || c.StartsWith("roof_")).Order(StringComparer.Ordinal))}. Any other color of palette.txt works too"));
        region = RegionBuilder.Build(plan, mistakes);
        if (mistakes.Count == 0) return mistakes;
        region = null;
        return mistakes.Distinct().OrderBy(m => m.Line).ToList();
    }
}
