using CityCelTest;
using CityGen;

namespace CityCli.Commands;

static class CheckCommand
{
    public static (string, int) Run(string[] argv)
    {
        var args = new Arguments("check", argv, 0, 1, "plan", "land", "sees", "fits", "town-only?");
        City.Open(args.Get("plan"), args.Get("land"));
        var (only, section, wrong) = City.Part(args.Positional.FirstOrDefault());
        if (wrong != null) throw args.Wrong(wrong);
        if (args.Get("sees") is { } what) return (Look(only ?? throw args.Wrong("--sees needs a hub"), section, what), 0);
        if (args.Get("fits") is { } line) return Fits.Report(only ?? throw args.Wrong("--fits needs a hub"), section, line);
        if (args.Get("town-only") != null)
        {
            var (its, right) = Itself(only ?? throw args.Wrong("--town-only needs a hub"), section);
            return ($"{its}\nNOT THE WHOLE CHECK: only {args.Positional[0]} by itself, {Since()}. Not looked at: the roads that lead there and driving on them, land and water around it, the models, the draws, and all other towns. \"check {args.Positional[0]}\" does", right ? 0 : 1);
        }
        var early = Early(only, section);
        var (region, mistakes, models) = Mistakes();
        var told = early.GetAwaiter().GetResult();
        if (mistakes.Count == 0 && args.Get("plan") == null && Quests(region!) is { } lost) return (lost, 1);
        if (mistakes.Count > 0) return (Text(mistakes, only, section), 1);
        var built = new Lazy<BuiltRegion>(() => CityGame.Play(region!));
        var (text, code, _) = Whole(region!, built, only, section, told, models);
        // the last of the files in Content/Land. Otherwise the next picture or drive would change it after a clean check
        if (args.Get("plan") == null && args.Get("land") == null && region!.Plan.Land != null) Took.Of("far land", () => LandFar.Of(new(built.Value.Region), built.Value.Region));
        return (text, code);
    }

    /// <summary>What is wrong in talks/ and quests/, such as a place that no plan names any more, or a spot that opens a shop without saying what the player does there. Null: nothing.</summary>
    static string? Quests(Region region)
    {
        try { SceneActions.Read(Stories.StoryBook.Parse(StoryPlaces.Texts(), p => StoryPlaces.Find(region.Plan, p), StoryPlaces.Played()), region.Plan.Hubs); }
        catch (FormatException e) { return e.Message; }
        return null;
    }

    /// <summary>Tells what is known of a town by itself, if somebody waits for it, and gives its lines.</summary>
    public static Task<HashSet<string>> Early(string? only, string? section) => Cli.Early is { } tell && only != null ? Task.Run(() =>
    {
        var its = Itself(only, section);
        tell($"{only}{(section == null ? "" : $"/{section}")} by itself, {Since()}:\n{its.Text}\nThe whole city follows:");
        return its.Text.Split('\n').ToHashSet();
    }) : Task.FromResult(new HashSet<string>());

    /// <summary>What isn't exported yet, and the lines about models that look open and stop a car.</summary>
    public sealed record Models(string[] Missing, string[] Open)
    {
        public static Models Of(Region region)
        {
            var missing = Took.Of("models to export", () => City.ToExport(region));
            var materials = new Palette(CityFiles.Materials);
            return new(missing, Took.Of("looks open", () => LowGround.LooksOpen(region.All.SelectMany(l => l.Pieces).Select(p => p.Name), name => File.Exists(CityFiles.Model(name)) && !missing.Contains(name) ? new CelModel(null, CityFiles.Model(name), materials) : null).ToArray()));
        }
    }

    /// <summary>All that is wrong in the plan or shows in the finished city. region is null when it can't be built, and so is Models, which are read beside the rest.</summary>
    public static (Region? Region, IReadOnlyList<Mistake> Mistakes, Task<Models>? Models) Mistakes()
    {
        Region? region = null;
        var mistakes = Took.Of("region", () => City.Check(out region));
        if (region is not { } built) return (null, mistakes, null);
        var models = Task.Run(() => Models.Of(built));
        // one town after the other: side by side they weren't faster, see PERFORMANCE-TRIED.md
        var narrow = Task.Run(() => Took.Of("narrow roads", () => built.Plan.Hubs.Zip(built.Hubs).SelectMany(h => Tight.Town.Of(h.First, h.Second, new()).Mistakes()).ToList()));
        var driven = DrivesKept.Of(built);
        var wrong = Took.Of("checks", () => CityChecks.Run(built, City.Car().Values, City.Car().Handling, driven, ChecksKept.Of(built, driven)));
        return (built, PlanCheck.InOrder([.. wrong, .. narrow.GetAwaiter().GetResult()]), models);
    }

    /// <summary>The rest of what check says, of a city without mistakes. told: lines that are known already. models: when they are being read already. Wrong: what somebody should look at.</summary>
    public static (string Text, int Code, List<Flaw> Wrong) Whole(Region region, Lazy<BuiltRegion> built, string? only, string? section, HashSet<string> told, Task<Models>? models = null)
    {
        var (missing, open) = models?.GetAwaiter().GetResult() ?? Models.Of(region);
        if (open.Length > 0) return (string.Join("\n", open), 1, [.. open.Select(o => new Flaw(Bad.Models, o))]);

        var (lines, wrong) = (new List<string>(), new List<Flaw>());
        // before the estimate puts the places of the game among them
        string all = FormattableString.Invariant($"{region.Hubs.Count} hubs, {region.Freeways.Count} freeways, {region.Hubs.SelectMany(h => h.Pieces).Count(p => Catalog.IsBuilding(p.Name))} buildings in the hubs");
        var shapes = new Shapes();
        for (int i = 0; i < region.Hubs.Count; i++)
        {
            if (only != null && region.Plan.Hubs[i].Name != only) continue;
            lines.AddRange((only == null ? Lots(region, i, section) : Facts(region, i, section, Tight.Town.Of(region.Plan.Hubs[i], region.Hubs[i], shapes), shapes)).Where(l => !told.Contains(l)));
            if (only == null) continue;
            string[] draws = missing.Length == 0 ? [.. Took.Of("draw estimate", () => DrawEstimate.Report(built.Value, i, section).ToArray())] : ["draws: not estimated, because models are not exported yet"];
            lines.AddRange(draws);
            if (draws.Length > 1) wrong.Add(new(Bad.Draws, City.Text(new(region.Plan.Hubs[i].Line, string.Join(". ", draws)))));
            wrong.AddRange(TownShape.Of(region.Plan.Hubs[i]).Warnings().Where(m => section == null || m.Line.Section == section).Select(m => new Flaw(Bad.Shape, City.Text(m))));
            wrong.AddRange(Repeats.Wrong(region, i, section).Select(m => new Flaw(Bad.Repeats, City.Text(m))));
        }
        lines.Add(missing.Length > 0
            ? $"{City.PlanName} has no mistakes.\n{missing.Length} {(missing.Length == 1 ? "model is" : "models are")} not exported yet, or older than the files in buildings/: {string.Join(", ", missing)}\nThe shot command exports them before it takes a picture."
            : $"{City.PlanName} has no mistakes, and all its models are exported: {all}.");
        if (missing.Length > 0) wrong.Add(new(Bad.Models, lines[^1].Split('\n')[1]));
        return (string.Join("\n", lines), missing.Length > 0 ? 1 : 0, wrong);
    }

    static string Since() => FormattableString.Invariant($"after {(DateTime.Now - System.Diagnostics.Process.GetCurrentProcess().StartTime).TotalSeconds:0.0} s");

    /// <summary>The mistakes one by one and how many. section: only its own.</summary>
    static string Text(IReadOnlyList<Mistake> mistakes, string? only, string? section)
    {
        string Count(int n) => n == 1 ? "1 mistake" : $"{n} mistakes";
        var here = mistakes.Where(m => section == null || m.Line.File == $"{RegionPlan.Towns}{only}/{section}.txt").ToList();
        return string.Join("\n", here.Select(m => City.Text(m)).Append(section == null ? Count(here.Count) : $"{Count(here.Count)} in {only}/{section}, {mistakes.Count - here.Count} outside of it"));
    }

    /// <summary>What is known of a town without the rest of the city: its mistakes or, without any, its lots and repeats.</summary>
    static (string Text, bool Right) Itself(string only, string? section)
    {
        var wrong = City.Town(only, out var alone);
        if (alone == null) return wrong.Count > 0 ? (Text(wrong, only, section), false) : ("no mistakes in the town itself", true);
        var shapes = new Shapes();
        var narrow = Tight.Town.Of(alone.Plan.Hubs[0], alone.Hubs[0], shapes);
        wrong = PlanCheck.InOrder([.. wrong, .. narrow.Mistakes()]);
        return wrong.Count > 0 ? (string.Join("\n", Warnings(alone, 0, section, shapes).Append(Text(wrong, only, section))), false)
            : (string.Join("\n", Facts(alone, 0, section, narrow, shapes).Append("no mistakes in the town itself")), true);
    }

    static IEnumerable<string> Lots(Region region, int hub, string? section) => region.Hubs[hub].Sections.Where(s => s.Order != null && (section == null || s.Order.Line.Section == section)).OrderBy(s => s.Order!.Line)
        .Select(s => FormattableString.Invariant($"line {s.Order!.Line}: {region.Plan.Hubs[hub].Name}.{s.Order.Road.Name} {CityBuilder.SideName(s.Order.Road, s.Order.Side)}, {s.Order.Type} asked at {s.Order.At:0.#}: its lot runs from {s.Along.From:0.#} to {s.Along.To:0.#}, middle {(s.Along.From + s.Along.To) / 2:0.#}"));

    static IEnumerable<string> Facts(Region region, int hub, string? section, Tight.Town narrow, Shapes shapes) =>
        [.. Lots(region, hub, section), .. Warnings(region, hub, section, shapes), .. Narrow(narrow, section), .. Free(region.Hubs[hub], region.Hubs[hub].Sections.Where(s => s.Order != null).ToList(), section), .. Repeats.Report(region, hub, section)];

    static IEnumerable<string> Narrow(Tight.Town narrow, string? section) =>
        narrow.Lines(section).ToList() is { Count: > 0 } lines ? lines.Prepend("tightest places of the narrow roads, in cm that a car has left:") : [];

    /// <summary>The shape of the streets in numbers, and what is allowed and still often a fault: a grid, long straight streets, lights close together, and what reaches into a road on columns.</summary>
    static IEnumerable<string> Warnings(Region region, int hub, string? section, Shapes shapes)
    {
        var shape = TownShape.Of(region.Plan.Hubs[hub]);
        var all = shape.Warnings().Concat(StreetChecks.CloseLights(region.Plan.Hubs[hub])).Concat(IntoDecks.Find(region, hub, shapes)).Concat(Bare(region, hub)).Where(m => section == null || m.Line.Section == section).Select(m => $"  {City.Text(m)}").Distinct().ToList();
        return [.. section == null && shape.Line is { } line ? new[] { line } : [], .. all.Count == 0 ? [] : all.Prepend("look at these, though they are no mistakes:")];
    }

    /// <summary>Where a town of sections has houses that no area line asked for, a line for each street.</summary>
    static IEnumerable<Mistake> Bare(Region region, int hub) => region.Plan.Hubs[hub].Sections.Count == 0 ? [] : region.Hubs[hub].Stretches.Where(t => t.Bare && t.B - t.A >= 10).GroupBy(t => t.Road)
        .Select(r => new Mistake(r.Key.Line, $"{r.Key.Name} has no area at {string.Join(", ", r.OrderBy(t => t.A).Select(t => FormattableString.Invariant($"{(int)Math.Round(t.A)} to {(int)Math.Round(t.B)} {CityBuilder.SideName(t.Road, t.Side)}")))}: modern houses can come there"));

    /// <summary>Only that, since it is asked again and again while the streets are laid. A model that isn't there yet counts as flat.</summary>
    static string Look(string only, string? section, string what)
    {
        var region = City.Build();
        var hub = region.Plan.Hubs.Find(h => h.Name == only)!;
        var materials = new Palette(CityFiles.Materials);
        var flat = new SortedSet<string>();
        var highs = new Dictionary<string, float>();
        float High(string name)
        {
            if (highs.TryGetValue(name, out float high)) return high;
            if (Catalog.InCode(name) || File.Exists(CityFiles.Model(name))) return highs[name] = new MeshFile(CityFiles.Model(name), materials).Box.Max.Z;
            flat.Add(name);
            return highs[name] = 0;
        }
        var world = new World(region);
        float Ground(System.Numerics.Vector2 p) => world.GroundAt(p).Height;
        var lines = Sees.Report(Dull.Of(region, Ground, High), hub, hub.Roads.Where(r => section == null || r.Section == section).ToList(), Ground, what).ToList();
        if (flat.Count > 0) lines.Add($"These hide nothing here, because their models are not exported yet: {string.Join(", ", flat)}");
        return string.Join("\n", lines);
    }

    /// <summary>The lengths where buildings stand that no lot line asked for.</summary>
    static IEnumerable<string> Free(Layout layout, List<Layout.Section> lots, string? section)
    {
        yield return "free for lot lines, by road and side:";
        foreach (var side in layout.Stretches.Where(t => section == null || t.Road.Section == section).GroupBy(t => (t.Road, t.Side)))
        {
            var free = new List<string>();
            foreach (var t in side.OrderBy(t => t.A))
            {
                double from = t.A;
                foreach (var (a, b) in lots.Where(s => s.Order!.Road == t.Road && s.Order.Side == t.Side && s.Along.From >= t.A - .1 && s.Along.To <= t.B + .1).Select(s => s.Along).OrderBy(l => l.From).Append((t.B, t.B)))
                {
                    if (a - from > 1) free.Add(FormattableString.Invariant($"{from:0.#} to {a:0.#} ({t.Area}, {a - from:0.#} m)"));
                    from = b;
                }
            }
            if (free.Count > 0) yield return $"  {side.Key.Road.Name} {CityBuilder.SideName(side.Key.Road, side.Key.Side)}: {string.Join(", ", free)}";
        }
    }
}
