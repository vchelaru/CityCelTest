namespace CityGen;

/// <summary>A line of the plan. File: that of a section, such as towns/Sakura/center.txt, and "" for the plan itself.</summary>
public readonly record struct Written(int Line, string File = "") : IComparable<Written>
{
    public static implicit operator Written(int line) => new(line);
    /// <summary>"" for the plan itself, also when nobody gave any.</summary>
    public string File { get => field ?? ""; init; } = File;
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

    /// <summary>One hub with nothing around it but the first meters of the roads that lead there, on level ground, and what is wrong in its own lines: long before the whole region is there. alone is null when it can't be built.</summary>
    public static IReadOnlyList<Mistake> Town(string name, string text, IReadOnlySet<string>? colors, out Region? alone, Drawn? drawn = null, IEnumerable<(string Name, string Text)>? sections = null, Action<Plan>? first = null)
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
            first?.Invoke(hub);
            var layout = CityBuilder.Build(hub, mistakes).Moved(hub.X, hub.Y);
            var only = new RegionPlan();
            only.Hubs.Add(hub);
            alone = new Region { Plan = only, Land = new Layout { Bounds = layout.Bounds } };
            alone.Hubs.Add(layout);
            foreach (var f in plan.Freeways) RoadOut(alone, hub, f);
        }
        return InOrder(mistakes);
    }

    /// <summary>Straight on from the end of its street. So the traffic of a hub by itself goes on there, as it does in the whole city, see RoadMap.Joined.</summary>
    static void RoadOut(Region alone, Plan hub, FreewayPlan f)
    {
        const double far = 400;
        bool from = f.From.Hub == hub;
        if (from == (f.To.Hub == hub)) return;
        var end = from ? f.From : f.To;
        var (_, _, at, way) = end.Place();
        (double, double) On(double s) => (at.X + way.X * s, at.Y + way.Y * s);
        bool street = end.Road.Class == "street";
        alone.Plan.Freeways.Add(f);
        alone.Freeways.Add(new(f, from ? new([On(FreewayShape.Mouth), On(far)], way, way) : new([On(far), On(FreewayShape.Mouth)], (-way.X, -way.Y), (-way.X, -way.Y))) { Narrow = street, Lanes = street ? 1 : 2, Over = null });
        // houses, trees and parked cars make room for it, as in RegionBuilder.Clear. What a line of the plan put there is left, for the whole city to say
        var land = new Plot(new(0, -end.Road.Half - .5, far, end.Road.Half + .5), at.X, at.Y, way.X, way.Y);
        alone.Hubs[0].Sections.RemoveAll(s => s.Order == null && s.Title.StartsWith("lot ") && s.Pieces.Exists(p => Catalog.IsBuilding(p.Name) && p.ToPlot(Catalog.Footprint(p.Name)).Grow(.8).Overlaps(land)));
        foreach (var s in alone.Hubs[0].Sections.Where(s => s.Order == null && s.Landmark == null)) s.Pieces.RemoveAll(p => land.Contains(p.X, p.Y) || p.Solids().Any(q => q.Overlaps(land)));
        double back = end.Road.Half + 2;
        alone.Land.Add($"road {f.Name}").Strips.Add(new("road", new([On(-back), On(far)], way, way), 0, far + back, -end.Road.Half, end.Road.Half, -end.Road.Half, end.Road.Half));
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
