using System.Globalization;
using CityGen;

namespace CityCli;

/// <summary>How much the buildings of a town look alike. A twin is another building of the same model in the same colors, not farther away than Near.</summary>
static class Repeats
{
    public const double Near = 60;                          // m, from middle to middle of their front walls
    const int Most = 10;

    /// <summary>A building. Spot: where it stands, as "shot" takes it. Line: of its lot or its street.</summary>
    public sealed record House(string Model, string Colors, double X, double Y, string Spot, Written Line = default);
    /// <summary>Around a building: how many others are of its model, and how many of them in its colors.</summary>
    public readonly record struct Place(House At, int Alike, int Twins);

    /// <summary>counts: those to look at. The others are only looked at from them.</summary>
    public static (double Twins, double Alike, List<Place> Worst) Count(IReadOnlyList<House> all, Func<House, bool>? counts = null)
    {
        var places = new List<Place>();
        foreach (var model in all.GroupBy(h => h.Model))
        {
            var same = model.ToArray();
            foreach (var h in same.Where(h => counts?.Invoke(h) ?? true))
            {
                var near = same.Where(o => o != h && Close(o, h)).ToArray();
                places.Add(new(h, near.Length, near.Count(o => o.Colors == h.Colors)));
            }
        }
        // twins are the worst, then the same model in other colors. Each place is told once, not from every house in it
        var worst = new List<Place>();
        foreach (var p in places.Where(p => p.Alike > 0).OrderByDescending(p => p.Alike + 2 * p.Twins).ThenBy(p => p.At.Spot, StringComparer.Ordinal))
            if (worst.Count == Most) break;
            else if (!worst.Exists(w => w.At.Model == p.At.Model && Close(w.At, p.At))) worst.Add(p);
        double Share(Func<Place, bool> has) => places.Count == 0 ? 0 : (double)places.Count(has) / places.Count;
        return (Share(p => p.Twins > 0), Share(p => p.Alike > 0), worst);

        static bool Close(House a, House b) => (a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y) <= Near * Near;
    }

    /// <summary>The lots whose house is of the same kind as the one before it, wall to wall.</summary>
    public static IEnumerable<Layout.Section> Beside(Layout town)
    {
        static string? Kind(Layout.Section s) => s.Pieces.Find(p => Catalog.IsBuilding(p.Name)) is { } house ? Catalog.Kind(house.Name) : null;
        foreach (var row in town.Sections.Where(s => s.Title.StartsWith("lot ") && s.On != null).GroupBy(s => s.On!.Value))
        {
            var lots = row.OrderBy(s => s.Along.From).ToList();
            for (int i = 1; i < lots.Count; i++)
                if (lots[i].Along.From - lots[i - 1].Along.To < 1.5 && Kind(lots[i]) is { } kind && kind == Kind(lots[i - 1])) yield return lots[i];
        }
    }

    static (int Houses, double Twins, double Alike, List<Place> Worst, List<Layout.Section> Beside) Of(Region region, int hub, string? section)
    {
        var name = region.Plan.Hubs[hub].Name;
        var here = new HashSet<House>(ReferenceEqualityComparer.Instance);
        var all = new List<House>();
        foreach (var s in region.Hubs[hub].Sections)
            foreach (var p in s.Pieces.Where(p => Catalog.IsBuilding(p.Name)))
            {
                string spot = s.On is not var (road, side) ? FormattableString.Invariant($"{name} {p.X - region.Plan.Hubs[hub].X:0},{p.Y - region.Plan.Hubs[hub].Y:0}")
                    : FormattableString.Invariant($"{name}.{road.Name} at {s.Landmark?.At ?? (s.Along.From + s.Along.To) / 2:0.#} {CityBuilder.SideName(road, side)}");
                all.Add(new(p.Name, string.Join(' ', p.Paint), p.X, p.Y, spot, s.Order?.Line ?? s.On?.Road.Line ?? region.Plan.Hubs[hub].Line));
                if (section == null || s.On?.Road.Section == section) here.Add(all[^1]);
            }
        var (twins, alike, worst) = Count(all, here.Contains);
        return (here.Count, twins, alike, worst, Beside(region.Hubs[hub]).Where(s => section == null || s.On!.Value.Road.Section == section).ToList());
    }

    /// <summary>What stands out most: houses that have a twin near them, and streets with one beside its like.</summary>
    public static IEnumerable<Mistake> Wrong(Region region, int hub, string? section)
    {
        var (_, _, _, worst, beside) = Of(region, hub, section);
        foreach (var w in worst.Where(w => w.Twins > 0)) yield return new(w.At.Line, FormattableString.Invariant($"{w.At.Spot}: {w.Twins} more {w.At.Model} in the same colors within {Near:0} m"));
        foreach (var road in beside.GroupBy(s => s.On!.Value.Road))
            yield return new(road.Key.Line, $"{region.Plan.Hubs[hub].Name}.{road.Key.Name}: houses beside one of the same kind, at {string.Join(", ", road.Select(s => FormattableString.Invariant($"{(s.Along.From + s.Along.To) / 2:0.#} {CityBuilder.SideName(road.Key, s.On!.Value.Side)}")))}");
    }

    /// <summary>For people. section: only its streets.</summary>
    public static IEnumerable<string> Report(Region region, int hub, string? section)
    {
        var (houses, twins, alike, worst, beside) = Of(region, hub, section);
        if (houses == 0) yield break;
        yield return FormattableString.Invariant($"repeated buildings, within {Near:0} m, of {houses}: {Math.Round(twins * 100):0} % have one of the same model and colors, {Math.Round(alike * 100):0} % one of the same model{(worst.Count > 0 ? ". Worst:" : "")}");
        if (beside.Count > 0) yield return $"  beside one of the same kind: {string.Join(", ", beside.Take(Most).Select(s => FormattableString.Invariant($"{s.On!.Value.Road.Name} at {(s.Along.From + s.Along.To) / 2:0.#} {CityBuilder.SideName(s.On.Value.Road, s.On.Value.Side)}")))}{(beside.Count > Most ? $" and {beside.Count - Most} more" : "")}";
        foreach (var w in worst) yield return $"  {w.At.Spot}: {w.At.Model} with {w.Alike} more, {(w.Twins == 0 ? "none" : w.Twins.ToString(CultureInfo.InvariantCulture))} of them in its colors";
    }
}
