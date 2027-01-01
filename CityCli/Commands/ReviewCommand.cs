using CityCelTest;
using CityGen;

namespace CityCli.Commands;

/// <summary>Everything that check, drive, shot and compare say about one town or one section of it, of a city that is built once. What is wrong stands on top. It has nothing of its own to say.</summary>
static class ReviewCommand
{
    const int Columns = 4, Most = 16;                       // pictures beside each other, and on one sheet: the names can still be read
    const double In = 8, Night = 21;                        // m from the end of a street; o'clock

    public static (string, int) Run(string[] argv)
    {
        var args = new Arguments("review", argv, 1, 1, "before", "quick?", "all?", "plan", "land", "out");
        City.Open(args.Get("plan"), args.Get("land"));
        var (name, section, no) = City.Part(args.Positional[0]);
        if (no != null) throw args.Wrong(no);
        string part = section == null ? name! : $"{name}_{section}";          // of its files
        var file = args.Get("before") is { } before ? CompareCommand.Earlier(args, before) : null;
        bool quick = args.Get("quick") != null, all = args.Get("all") != null;

        var folder = Path.GetFullPath(args.Get("out") ?? Path.Combine(CityFiles.Root, "out", "review"));
        var (region, mistakes, models) = CheckCommand.Mistakes();
        var (wrong, parts, code) = (mistakes.Select(m => new Flaw(Bad.Mistake, City.Text(m))).ToList(), new List<string>(), mistakes.Count > 0 ? 1 : 0);
        if (region != null)
        {
            Task.WaitAny(models!);               // what follows writes models and puts more places into the region. What went wrong with them is said where they are used
            int at = region.Plan.Hubs.FindIndex(h => h.Name == name);
            // before the places of the game are among the towns
            if (file != null) parts.Add($"---- compared with {file.Replace('\\', '/')}\n{Short(CompareCommand.Text(City.Build(file), region, name, section, section == null ? null : args.Positional[0]), Lines, all, part + "_changes.txt", folder)}");
            var missing = quick ? [] : City.ToExport(region);
            Blender.Export(missing);
            var built = new Lazy<BuiltRegion>(() => CityGame.Play(region));
            if (mistakes.Count == 0)
            {
                (var text, code, var more) = CheckCommand.Whole(region, built, name, section, [], missing.Length > 0 ? null : models);
                // lots, tight places, free lots and repeats are lists to work with, not results
                parts.Insert(0, $"---- check\n{(all ? text : string.Join("\n", text.Split('\n').Where(l => l.StartsWith("shape: ") || l.StartsWith("draws")).Append(text.Split('\n')[^1])))}");
                wrong.AddRange(more);
            }
            var hub = region.Plan.Hubs[at];
            var roads = Streets(region, at, section);
            if (section != null) parts.Add($"---- not looked at\nthe roads into the town: \"drive --quick {name}\" does");
            else if (!quick)
            {
                var (text, more) = DriveCommand.Into(built.Value, hub);
                parts.Add($"---- driven in\n{text}");
                wrong.AddRange(more);
            }
            if (quick && models!.GetAwaiter().GetResult().Missing.Length > 0) parts.Add("---- boring streets\nnot looked at, because models are not exported yet");
            else
            {
                var boring = DriveCommand.Sights(region, new World(built.Value)).Streets(hub, roads);
                parts.Add($"---- boring streets\n{(boring.Count == 0 ? FormattableString.Invariant($"none: something new comes into view every {Dull.Quiet:0} s") : FormattableString.Invariant($"{boring.Sum(b => b.Seconds):0} of {roads.Sum(r => (r.B - r.A) / r.Kmh * 3.6):0} s of driving, once along every street{(section == null ? "" : " of the section")}, in stretches of {Dull.Quiet:0} s or more without anything new in view"))}");
                // a section is read whole after each edit; of a town the beginning, as of its other lists
                if (boring.Count > 0) parts.Add(Short($"why, each street both ways, the worse first{(all ? "" : ", and with --all every thing by name")}:\n" + string.Join("\n", boring.SelectMany(b => all ? b.All : b.Why)), Lines, all || section != null, part + "_boring.txt", folder));
                wrong.AddRange(boring.Select(b => new Flaw(Bad.Dull, City.Text(new(b.Road.Line, FormattableString.Invariant($"{b.Road.Name} is boring for {b.Seconds:0} s, the longest {b.Longest:0} s from {b.From} to {b.To}"))), b.Seconds)));
            }
            // facts for whoever plans the town: they fail nothing
            var waters = region.Plan.Land?.Land;
            var tall = Heights.Text(Heights.Find(region, at, section == null ? null : roads, (x, y) => waters == null ? null : waters.StreamAt(x, y) >= 0 ? "river" : waters.Ground(x, y, false).Water > -1e8 ? "water" : null, all), all);
            parts.Add($"---- tall buildings\n{string.Join("\n", new[] { tall.Count, Short(tall.Beside, Few, all, part + "_tall.txt", folder), Short(tall.High, Few, all, part + "_high.txt", folder) }.Where(t => t != ""))}");
            if (!quick) parts.Add($"---- pictures\n{string.Join("\n", Pictures(built.Value, hub, roads, part, folder))}");
        }
        if (name != null && CityFiles.OtherPlan == null)
            foreach (var old in Stale(folder, name, part, (Directory.Exists(Path.Combine(CityFiles.Root, RegionPlan.Towns, name)) ? Directory.GetFiles(Path.Combine(CityFiles.Root, RegionPlan.Towns, name), "*.txt") : []).Append(Path.Combine(CityFiles.Root, "city.txt")).Max(File.GetLastWriteTimeUtc)))
                parts.Add($"removed {old}: it was the list of a review from before the plan was last changed");
        int repeats = all ? 0 : wrong.RemoveAll(w => w.Kind == Bad.Repeats);
        if (repeats > 0) parts.Add($"{repeats} {(repeats == 1 ? "line" : "lines")} about houses that repeat, with --all");
        var worst = wrong.OrderByDescending(w => w.Kind).ThenByDescending(w => w.By).Select(w => $"  {w.Text}").Distinct().ToList();
        var first = Short(string.Join("\n", worst), Lines, all, part + "_wrong.txt", folder);
        return ($"{(worst.Count == 0 ? $"nothing wrong was found in {args.Positional[0]}" : $"wrong in {args.Positional[0]}, the worst first:\n{first}")}\n{string.Join("\n", parts)}".TrimEnd('\n'), code);
    }

    const int Lines = 15;                                   // of one list
    const int Few = 8;                                      // of each of two lists that stand together

    /// <summary>The streets of a town, or of a section: its own, and those of city.txt on which it has ordered something.</summary>
    static List<Road> Streets(Region region, int hub, string? section)
    {
        var roads = region.Plan.Hubs[hub].Roads;
        if (section == null) return roads;
        var ordered = region.Hubs[hub].Sections.Where(s => (s.Order?.Line ?? s.Landmark?.Line)?.Section == section).Select(s => s.Order?.Road ?? s.Landmark!.Road).ToHashSet();
        return roads.Where(r => r.Section == section || ordered.Contains(r)).ToList();
    }

    /// <summary>Removes the long lists of other reviews of a town, of all of it or of a section, that are older than its plan: they name what may be mended. Those that it removed.</summary>
    internal static List<string> Stale(string folder, string hub, string part, DateTime plan)
    {
        var old = Directory.Exists(folder) ? Directory.GetFiles(folder, "*.txt").Where(f => Path.GetFileName(f) is var n && (n.StartsWith(hub + "_") && !n.StartsWith(part + "_") || part != hub && n is var whole && (whole == hub + "_wrong.txt" || whole == hub + "_boring.txt" || whole == hub + "_changes.txt" || whole == hub + "_tall.txt" || whole == hub + "_high.txt")) && File.GetLastWriteTimeUtc(f) < plan).ToList() : [];
        old.ForEach(File.Delete);
        return old;
    }

    /// <summary>The beginning of a long list, and where all of it is.</summary>
    static string Short(string text, int most, bool all, string file, string folder)
    {
        var lines = text.Split('\n');
        Directory.CreateDirectory(folder);
        if (all || lines.Length <= most)
        {
            File.Delete(Path.Combine(folder, file));        // that of an earlier review would look like this one's
            return text;
        }
        File.WriteAllText(Path.Combine(folder, file), text);
        return $"{string.Join("\n", lines[..most])}\n  and {lines.Length - most} more lines, all in {Path.Combine(folder, file)}";
    }

    /// <summary>From each end of every street into it by day, and from one end of the main roads and the roads out at night. The paths of the sheets.</summary>
    static IEnumerable<string> Pictures(BuiltRegion built, Plan hub, List<Road> streets, string part, string folder)
    {
        Directory.CreateDirectory(folder);
        string[] Ends(Road r) => [FormattableString.Invariant($"{hub.Name}.{r.Name} at {Math.Min(r.A + In, (r.A + r.B) / 2):0} {r.Ways.Plus}"), FormattableString.Invariant($"{hub.Name}.{r.Name} at {Math.Max(r.B - In, (r.A + r.B) / 2):0} {r.Ways.Minus}")];
        var sheets = new List<(string Path, Sheet Sheet, string[] Spots, bool Night)>();
        void Add(string name, IEnumerable<Road> roads, bool night)
        {
            var all = roads.SelectMany(r => Ends(r)[..(night ? 1 : 2)]).Chunk(Most).ToArray();
            foreach (var (spots, i) in all.Select((s, i) => (s, i)))
                if (Path.Combine(folder, $"{part}_{name}{(all.Length > 1 ? $"_{i + 1}" : "")}.png") is var path) sheets.Add((path, new(path, Math.Min(Columns, spots.Length), spots.Length), spots, night));
        }
        Add("day", streets, false);
        // some towns have only streets: there it is those that lead out of the town
        Add("night", streets.Where(r => r.Class is "main" or "avenue" || built.Region.Plan.Freeways.Exists(f => f.From.Road == r || f.To.Road == r)), true);
        var cells = sheets.SelectMany(s => s.Spots.Select((spot, i) => (s.Sheet, Cell: i, Spot: spot, s.Night))).ToArray();
        CityGame.Take(new CityRuns(cells.Select(c => Spot.Read(c.Spot, built.Region) with { Label = c.Spot, Talk = c.Night ? game => { game.At(Night); return true; } : null }), folder, null) { Built = built, Plain = true, On = i => cells[i].Sheet, Cell = i => cells[i].Cell });
        return sheets.Select(s => s.Path);
    }
}
