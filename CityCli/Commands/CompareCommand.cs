using CityCelTest;
using CityGen;

namespace CityCli.Commands;

static class CompareCommand
{
    public static (string, int) Run(string[] argv)
    {
        var args = new Arguments("compare", argv, 1, 1000, "out", "plan");
        City.Open(args.Get("plan"));
        var file = args.Positional[0];
        if (Directory.Exists(file)) file = Path.Combine(file, "city.txt");
        if (!File.Exists(file)) throw args.Wrong($"there is no file {Path.GetFullPath(file)}. The earlier plan is a copy of city.txt from before the change");
        var spots = args.Positional.Skip(1).ToArray();
        // Sakura/center: only what changed there. Every spot has more than one word, or is "map"
        string? part = spots.Length > 0 && spots[0].Contains('/') && !spots[0].Contains(' ') ? spots[0] : null;
        var (hub, section, wrong) = City.Part(part);
        if (wrong != null) throw args.Wrong(wrong);
        if (part != null) spots = spots[1..];
        if (spots.Length == 0 && args.Get("out") != null) throw args.Wrong("--out is for pictures: name the spots to take them from");
        var now = City.Build();
        var was = City.Build(file);
        var changes = Changes.Between(was, now);
        int outside = part == null ? 0 : changes.RemoveAll(c => !In(c, was) && !In(c, now));
        bool In(string change, Region region) => region.Plan.Hubs.Find(h => h.Name == hub)!.Roads.Exists(r => r.Section == section && change.Split(' ', ':')[0] == $"{hub}.{r.Name}");
        var text = changes.Count == 0 ? "no building, road or landmark is different" : $"{string.Join("\n", changes)}\n{changes.Count} {(changes.Count == 1 ? "change" : "changes")}";
        if (part != null) text += $"\noutside of the streets of {part}: {outside} {(outside == 1 ? "change" : "changes")}";
        if (spots.Length == 0) return (text, 0);

        var after = spots.Select(s => Spot.Read(s, now)).ToArray();
        var before = spots.Select((s, i) =>
        {
            if (SameRoad(s, was, now)) return after[i];                    // the same camera, whatever stands there now
            try { return Spot.Read(s, was); }
            catch (CliError e) { throw new CliError($"in {file}, {e.Message}"); }
        }).ToArray();
        var missing = City.ToExport(was).Concat(City.ToExport(now)).Distinct().ToArray();
        Blender.Export(missing);
        var path = Path.GetFullPath(args.Get("out") ?? Path.Combine(CityFiles.Root, "out", "compare.png"));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var sheet = new Sheet(path, 2, spots.Length * 2);
        foreach (var (shots, name, city, column) in new[] { (before, "BEFORE", was, 0), (after, "AFTER", now, 1) })
            CityGame.Take(new CityRuns(shots.Select((s, i) => s with { Label = $"{name} {spots[i]}" }), Path.GetDirectoryName(path)!, null) { City = city, Sheet = sheet, Cell = i => i * 2 + column });
        return ($"{text}\n{(missing.Length > 0 ? $"exported first: {string.Join(", ", missing)}\n" : "")}{path}", 0);
    }

    /// <summary>Is the road of this spot where it was? Freeway spots, and hubs from above, are worked out in each plan.</summary>
    static bool SameRoad(string spot, Region was, Region now)
    {
        var name = spot.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)[0].Split('.');
        (double, double, string)? Place(Region r) =>
            r.Plan.Hubs.Find(h => h.Name == name[0]) is { } h && name.Length == 2 && h.Roads.Find(o => o.Name == name[1]) is { } o ? (h.X, h.Y, Changes.Text(o)) : null;
        return Place(was) is { } a && Place(now) is { } b && a == b;
    }
}
