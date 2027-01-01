using CityCelTest;
using CityGen;

namespace CityCli.Commands;

static class CompareCommand
{
    public static (string, int) Run(string[] argv)
    {
        var args = new Arguments("compare", argv, 1, 1000, "out", "plan", "land");
        City.Open(args.Get("plan"));
        // here it is the earlier land, as the first word is the earlier plan
        if (args.Get("land") != null && args.Get("plan") != null) throw args.Wrong("--land is an earlier land.txt of the city itself, and a plan from --plan has none");
        if (args.Get("land") is { } old && !File.Exists(old)) throw args.Wrong($"there is no file {Path.GetFullPath(old)}. The earlier land is a copy of land.txt from before the change");
        var land = args.Get("land") is { } earlier ? File.ReadAllText(earlier) : null;
        var file = Earlier(args, args.Positional[0]);
        var spots = args.Positional.Skip(1).ToArray();
        // Sakura/center: only what changed there. Every spot has more than one word, or is "map"
        string? part = spots.Length > 0 && spots[0].Contains('/') && !spots[0].Contains(' ') ? spots[0] : null;
        var (hub, section, wrong) = City.Part(part);
        if (wrong != null) throw args.Wrong(wrong);
        if (part != null) spots = spots[1..];
        if (spots.Length == 0 && args.Get("out") != null) throw args.Wrong("--out is for pictures: name the spots to take them from");
        var now = City.Build();
        if (land != null && now.Plan.Land == null) throw args.Wrong("--land needs a land.txt beside city.txt to compare with");
        var was = land == null ? City.Build(file) : CityFiles.Aside(() => City.Build(file, land));
        var text = Text(was, now, hub, section, part, land != null);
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
        {
            Kept.Writes = city == now && args.Get("plan") == null;
            // on the land of the game, so that it is the one that is kept
            Take(city == was && land != null, new CityRuns(shots.Select((s, i) => s with { Label = $"{name} {spots[i]}" }), Path.GetDirectoryName(path)!, null) { City = city, Built = CityGame.Play(city), Sheet = sheet, Cell = i => i * 2 + column });
        }
        static CityGame Take(bool aside, CityRuns runs) => aside ? CityFiles.Aside(() => CityGame.Take(runs)) : CityGame.Take(runs);
        return ($"{text}\n{(missing.Length > 0 ? $"exported first: {string.Join(", ", missing)}\n" : "")}{path}", 0);
    }

    /// <summary>The file of an earlier plan, or of the folder that it is in.</summary>
    public static string Earlier(Arguments args, string file)
    {
        if (Directory.Exists(file)) file = Path.Combine(file, "city.txt");
        return File.Exists(file) ? file : throw args.Wrong($"there is no file {Path.GetFullPath(file)}. The earlier plan is a copy of city.txt from before the change");
    }

    /// <summary>What is different. part: hub and section as they were asked for, or null. land: the land may differ too.</summary>
    public static string Text(Region was, Region now, string? hub = null, string? section = null, string? part = null, bool land = false)
    {
        var changes = Changes.Between(was, now);
        if (land) changes.AddRange(LandChanges.Between(was, now));
        bool all = land && part == null;                       // then it is about everything
        var outside = part == null ? [] : changes.Where(c => !In(c, was) && !In(c, now)).ToList();
        changes.RemoveAll(outside.Contains);
        bool In(string change, Region region) => region.Plan.Hubs.Find(h => h.Name == hub)!.Roads.Exists(r => r.Section == section && change.Split(' ', ':')[0] == $"{hub}.{r.Name}");
        var text = changes.Count == 0 ? $"no building, road or landmark is different{(all ? ", and no town, river or lake" : "")}" : $"{string.Join("\n", changes)}\n{changes.Count} {(changes.Count == 1 ? "change" : "changes")}{(all ? ". Nothing else changed: no other town, building, road, river or lake" : "")}";
        if (part != null) text += $"\noutside of the streets of {part}: {outside.Count} {(outside.Count == 1 ? "change" : "changes")}{(outside.Count == 0 ? "" : $": {string.Join(", ", outside.GroupBy(c => c.Split(' ', ':')[0]).OrderByDescending(g => g.Count()).Select(g => $"{g.Key} {g.Count()}"))}")}";
        return text;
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
