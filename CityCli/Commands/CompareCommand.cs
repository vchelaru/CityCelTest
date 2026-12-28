using CityCelTest;
using CityGen;

namespace CityCli.Commands;

static class CompareCommand
{
    public static (string, int) Run(string[] argv)
    {
        var args = new Arguments("compare", argv, 1, 1000, "out");
        City.Open();
        var file = args.Positional[0];
        if (!File.Exists(file)) throw args.Wrong($"there is no file {Path.GetFullPath(file)}. The earlier plan is a copy of city.txt from before the change");
        var spots = args.Positional.Skip(1).ToArray();
        if (spots.Length == 0 && args.Get("out") != null) throw args.Wrong("--out is for pictures: name the spots to take them from");
        var now = City.Build();
        var was = City.Build(file);
        var changes = Changes.Between(was, now);
        var text = changes.Count == 0 ? "no building, road or landmark is different" : $"{string.Join("\n", changes)}\n{changes.Count} {(changes.Count == 1 ? "change" : "changes")}";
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
        (double, double, double, double, double, bool, string)? Place(Region r) =>
            r.Plan.Hubs.Find(h => h.Name == name[0]) is { } h && name.Length == 2 && h.Roads.Find(o => o.Name == name[1]) is { } o ? (h.X, h.Y, o.A, o.B, o.C, o.Vertical, o.Class) : null;
        return Place(was) is { } a && Place(now) is { } b && a == b;
    }
}
