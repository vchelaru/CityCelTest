using CityCelTest;
using CityGen;

namespace CityCli.Commands;

/// <summary>Everything that check, drive, shot and compare say about one town, of a city that is built once. What is wrong stands on top. It has nothing of its own to say.</summary>
static class ReviewCommand
{
    const int Columns = 4, Most = 16;                       // pictures beside each other, and on one sheet: the names can still be read
    const double In = 8, Night = 21;                        // m from the end of a street; o'clock

    public static (string, int) Run(string[] argv)
    {
        var args = new Arguments("review", argv, 1, 1, "before", "quick?", "plan", "land", "out");
        City.Open(args.Get("plan"), args.Get("land"));
        var (name, section, no) = City.Part(args.Positional[0]);
        if (no != null || section != null) throw args.Wrong(no ?? "review is about a whole town: write only the hub");
        var file = args.Get("before") is { } before ? CompareCommand.Earlier(args, before) : null;
        bool quick = args.Get("quick") != null;

        var early = CheckCommand.Early(name, null);
        var (region, mistakes) = CheckCommand.Mistakes();
        var (wrong, parts, code) = (mistakes.Select(m => new Flaw(Bad.Mistake, City.Text(m))).ToList(), new List<string>(), mistakes.Count > 0 ? 1 : 0);
        if (region != null)
        {
            int at = region.Plan.Hubs.FindIndex(h => h.Name == name);
            // before the places of the game are among the towns
            if (file != null) parts.Add($"---- compared with {file.Replace('\\', '/')}\n{CompareCommand.Text(City.Build(file), region)}");
            var missing = quick ? [] : City.ToExport(region);
            Blender.Export(missing);
            var built = new Lazy<BuiltRegion>(() => CityGame.Play(region));
            if (mistakes.Count == 0)
            {
                (var text, code, var more) = CheckCommand.Whole(region, built, name, null, early.GetAwaiter().GetResult());
                parts.Insert(0, $"---- check\n{text}");
                wrong.AddRange(more);
            }
            if (!quick)
            {
                var hub = region.Plan.Hubs[at];
                var (text, more) = DriveCommand.Into(built.Value, hub);
                parts.Add($"---- driven in, as fast as the traffic\n{text}");
                wrong.AddRange(more);
                parts.Add($"---- pictures\n{string.Join("\n", Pictures(built.Value, hub, args.Get("out") ?? Path.Combine(CityFiles.Root, "out", "review")))}");
            }
        }
        early.Wait();
        return ($"{(wrong.Count == 0 ? $"nothing wrong was found in {name}" : $"wrong in {name}, the worst first:\n  {string.Join("\n  ", wrong.OrderByDescending(w => w.Kind).ThenByDescending(w => w.By).Select(w => w.Text))}")}\n{string.Join("\n", parts)}".TrimEnd('\n'), code);
    }

    /// <summary>From each end of every street into it by day, and from those of the main roads and the roads out at night. The paths of the sheets.</summary>
    static IEnumerable<string> Pictures(BuiltRegion built, Plan hub, string folder)
    {
        folder = Path.GetFullPath(folder);
        Directory.CreateDirectory(folder);
        string[] Ends(Road r) => [FormattableString.Invariant($"{hub.Name}.{r.Name} at {Math.Min(r.A + In, (r.A + r.B) / 2):0} {r.Ways.Plus}"), FormattableString.Invariant($"{hub.Name}.{r.Name} at {Math.Max(r.B - In, (r.A + r.B) / 2):0} {r.Ways.Minus}")];
        var sheets = new List<(string Path, Sheet Sheet, string[] Spots, bool Night)>();
        void Add(string name, IEnumerable<Road> roads, bool night)
        {
            var all = roads.SelectMany(Ends).Chunk(Most).ToArray();
            foreach (var (spots, i) in all.Select((s, i) => (s, i)))
                if (Path.Combine(folder, $"{hub.Name}_{name}{(all.Length > 1 ? $"_{i + 1}" : "")}.png") is var path) sheets.Add((path, new(path, Math.Min(Columns, spots.Length), spots.Length), spots, night));
        }
        Add("day", hub.Roads, false);
        // some towns have only streets: there it is those that lead out of the town
        Add("night", hub.Roads.Where(r => r.Class is "main" or "avenue" || built.Region.Plan.Freeways.Exists(f => f.From.Road == r || f.To.Road == r)), true);
        var cells = sheets.SelectMany(s => s.Spots.Select((spot, i) => (s.Sheet, Cell: i, Spot: spot, s.Night))).ToArray();
        CityGame.Take(new CityRuns(cells.Select(c => Spot.Read(c.Spot, built.Region) with { Label = c.Spot, Talk = c.Night ? game => { game.At(Night); return true; } : null }), folder, null) { Built = built, Plain = true, On = i => cells[i].Sheet, Cell = i => cells[i].Cell });
        return sheets.Select(s => s.Path);
    }
}
