using CityGen;

namespace CityCli;

/// <summary>What is different between two plans, once both are built. Places are written the way "shot" takes them.</summary>
static class Changes
{
    /// <summary>A lot with a building, or a landmark. Look: everything on it, with its colors.</summary>
    sealed record Stand(string Type, double At, double From, double To, string Main, string Look);

    public static List<string> Between(Region was, Region now)
    {
        var found = new List<string>();
        foreach (var h in was.Plan.Hubs.Where(h => now.Plan.Hubs.All(n => n.Name != h.Name))) found.Add($"{h.Name}: hub removed, with {Holds(was, h)}");
        foreach (var h in now.Plan.Hubs)
        {
            var old = was.Plan.Hubs.Find(o => o.Name == h.Name);
            if (old == null) { found.Add($"{h.Name}: hub added, with {Holds(now, h)}"); continue; }
            if ((old.X, old.Y) != (h.X, h.Y)) found.Add(FormattableString.Invariant($"{h.Name}: hub moved, from {old.X},{old.Y} to {h.X},{h.Y}"));
            Roads(old, h, found);
            Stands(was, old, now, h, found);
        }
        foreach (var f in was.Plan.Freeways.Where(f => now.Plan.Freeways.All(n => n.Name != f.Name))) found.Add($"{f.Name}: freeway removed, {Text(f)}");
        foreach (var f in now.Plan.Freeways)
            if (was.Plan.Freeways.Find(o => o.Name == f.Name) is not { } old) found.Add($"{f.Name}: freeway added, {Text(f)}");
            else if (Text(old) != Text(f)) found.Add($"{f.Name}: freeway changed, from {Text(old)} to {Text(f)}");
        return found;
    }

    static string Holds(Region region, Plan hub)
    {
        var layout = region.Hubs[region.Plan.Hubs.IndexOf(hub)];
        int lots = layout.Sections.Count(s => s.Title.StartsWith("lot ") && s.Pieces.Count > 0);
        return $"{hub.Roads.Count} roads, {lots} buildings{string.Concat(hub.Landmarks.Select(m => $", a {m.Type}"))}";
    }

    public static string Text(Road r)
    {
        if (r.Course != null) return $"{r.Class} {string.Join(" -> ", r.Points.Select(p => FormattableString.Invariant($"{p.X},{p.Y}")))}";
        var ((ax, ay), (bx, by)) = (r.At(r.A, 0), r.At(r.B, 0));
        return FormattableString.Invariant($"{r.Class} {ax},{ay} -> {bx},{by}");
    }
    static string Text(FreewayEnd e) => $"{e.Hub.Name}.{e.Road.Name} {(e.Road.Vertical ? e.Side > 0 ? "north" : "south" : e.Side > 0 ? "east" : "west")}";
    static string Text(FreewayPlan f) => $"{Text(f.From)}{(f.Via.Count > 0 ? " via " + string.Join(' ', f.Via.Select(p => FormattableString.Invariant($"{p.X},{p.Y}"))) : "")} -> {Text(f.To)}";

    static void Roads(Plan was, Plan now, List<string> found)
    {
        foreach (var r in was.Roads.Where(r => now.Roads.All(n => n.Name != r.Name))) found.Add($"{now.Name}.{r.Name}: road removed, {Text(r)}");
        foreach (var r in now.Roads)
            if (was.Roads.Find(o => o.Name == r.Name) is not { } old) found.Add($"{now.Name}.{r.Name}: road added, {Text(r)}");
            else if (Text(old) != Text(r)) found.Add($"{now.Name}.{r.Name}: road changed, from {Text(old)} to {Text(r)}");
    }

    static void Stands(Region was, Plan old, Region now, Plan hub, List<string> found)
    {
        var (before, after) = (Of(was, old), Of(now, hub));
        foreach (var row in before.Keys.Union(after.Keys))
        {
            var gone = before.GetValueOrDefault(row, new()).ToList();
            var come = after.GetValueOrDefault(row, new()).ToList();
            var says = new List<(double At, string Text)>();
            // the closest pairs first
            void Pair(Func<Stand, Stand, bool> fits, Func<Stand, Stand, string?> say)
            {
                foreach (var (a, b) in gone.SelectMany(a => come.Where(b => fits(a, b)).Select(b => (a, b))).OrderBy(p => Math.Abs(p.a.At - p.b.At)).ToList())
                {
                    if (!gone.Contains(a) || !come.Contains(b)) continue;
                    gone.Remove(a);
                    come.Remove(b);
                    if (say(a, b) is { } text) says.Add((b.At, text));
                }
            }
            string? Looks(Stand a, Stand b) => a.Look == b.Look ? null : a.Main != b.Main ? $"{b.Main}, was {a.Main}" : $"{b.Type} with other signs, shops or small things";
            string? Moved(Stand a, Stand b) => FormattableString.Invariant($"{b.Type} moved, from {a.At:0.#}{(a.Main != b.Main ? $", and is {b.Main}, was {a.Main}" : "")}");
            Pair((a, b) => a.Type == b.Type && Math.Abs(a.At - b.At) < .06, Looks);
            Pair((a, b) => a.Type == b.Type && Math.Abs(a.At - b.At) < (b.To - b.From) / 2, Moved);
            Pair((a, b) => b.At > a.From && b.At < a.To || a.At > b.From && a.At < b.To, (a, b) => $"{b.Type}, was {a.Type}");
            Pair((a, b) => a.Type == b.Type && Math.Abs(a.At - b.At) < 30, Moved);
            says.AddRange(gone.Select(a => (a.At, $"{a.Type} removed")).Concat(come.Select(b => (b.At, $"{b.Type} added"))));
            found.AddRange(says.OrderBy(s => s.At).Select(s => FormattableString.Invariant($"{hub.Name}.{row.Road} at {s.At:0.#} {row.Side}: {s.Text}")));
        }
    }

    /// <summary>What stands along every side of every road.</summary>
    static Dictionary<(string Road, string Side), List<Stand>> Of(Region region, Plan hub)
    {
        var all = new Dictionary<(string, string), List<Stand>>();
        foreach (var s in region.Hubs[region.Plan.Hubs.IndexOf(hub)].Sections.Where(s => s.Pieces.Count > 0 && s.On != null))
        {
            var (road, side) = s.On!.Value;
            var main = s.Pieces.Find(p => s.Landmark != null ? p.Name == s.Landmark.Type : Catalog.IsBuilding(p.Name)) ?? s.Pieces[0];
            string type = s.Landmark?.Type ?? (Catalog.IsBuilding(main.Name) ? Catalog.Kind(main.Name) : "yard");
            string Name(Piece p) => string.Join(' ', p.Paint.Where(c => c != "").Prepend(p.Name));
            double at = s.Landmark?.At ?? (s.Along.From + s.Along.To) / 2;
            var key = (road.Name, CityBuilder.SideName(road, side));
            if (!all.TryGetValue(key, out var row)) all[key] = row = new();
            row.Add(new(type, Math.Round(at, 1), s.Landmark != null ? at : s.Along.From, s.Landmark != null ? at : s.Along.To, Name(main), string.Join('|', s.Pieces.Select(Name))));
        }
        return all;
    }
}
