using CityCelTest;
using CityCli.Sketch;
using CityGen;

namespace CityCli.Commands;

static class SketchCommand
{
    /// <summary>One plan that passes the check of a town, with its number.</summary>
    sealed record Drawn(int Number, string Text, Region Town);

    public static (string, int) Run(string[] argv)
    {
        var args = new Arguments("sketch", argv, 1, 1, "seed", "count", "beside", "out", "to");
        int Number(string option, int otherwise, int most) => args.Get(option) is not { } s ? otherwise : int.TryParse(s, out int n) && n >= 1 && n <= most ? n : throw args.Wrong($"--{option} takes a number from 1 to {most}");
        if (args.Get("to") != null && (args.Get("count") ?? args.Get("beside") ?? args.Get("out")) != null) throw args.Wrong("--to writes one sketch and draws none, so it only goes with --seed");
        int first = Number("seed", 1, 1_000_000), count = args.Get("to") != null ? 1 : Number("count", 6, 12);
        if (!File.Exists(args.Positional[0])) throw new CliError($"there is no file {Path.GetFullPath(args.Positional[0])}");
        City.Open();
        var brief = Brief.Read(args.Positional[0]);
        var beside = args.Get("beside") is not { } name ? null
            : RegionPlan.Read(CityFiles.CityTexts()[0].Text, [], CityFiles.Sections(CityFiles.CityTexts())) is var city && city.Hubs.Find(h => h.Name == name && h.Roads.Count > 0) is { } hub ? hub
            : throw args.Wrong($"there is no town '{name}'. Towns: {string.Join(", ", city.Hubs.Where(h => h.Roads.Count > 0).Select(h => h.Name))}");

        var sketches = Grow(brief, first, count);
        if (args.Get("to") is { } to)
        {
            var path = Path.GetFullPath(to);
            // never over a plan that somebody has worked on
            if (File.Exists(path)) throw new CliError($"{path} is there already: name a new file");
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, sketches[0].Text);
            return ($"{path}\nsketch {first}, {TownShape.Of(sketches[0].Town.Plan.Hubs[0]).Line}\nNext: citycli check {brief.Name} --town-only --plan {to}", 0);
        }

        var cells = sketches.Select(s => new SketchMap.Cell($"SKETCH {s.Number}", Facts(s.Town.Plan.Hubs[0]), s.Town.Plan.Hubs[0], brief.Barriers.ConvertAll(b => (b.Sort, (IReadOnlyList<(double, double)>)b.Line)), brief.Places.ConvertAll(p => (p.Sort, p.At.X, p.At.Y)), brief.Arrivals.ConvertAll(a => (a.Name, a.At.X, a.At.Y)))).ToList();
        if (beside != null) cells.Add(new($"TODAY: {beside.Name}", Facts(beside), beside, [], [], []));
        var picture = Path.GetFullPath(args.Get("out") ?? Path.Combine(CityFiles.Root, "out", "sketch.png"));
        Directory.CreateDirectory(Path.GetDirectoryName(picture)!);
        CityGame.Take(new CityGame.MapOrder(null, picture, Built: CityGame.Play(sketches[0].Town), Sketches: cells));
        return (string.Join("\n", sketches.Select(s => $"sketch {s.Number}: {string.Join(", ", Facts(s.Town.Plan.Hubs[0]))}").Append($"To write one: citycli sketch {args.Positional[0]} --seed <its number> --to <new file>").Prepend(picture)), 0);
    }

    /// <summary>For each number its first try that passes. All threads take the next try of the sketch that has had the fewest, so that none waits for another.</summary>
    static List<Drawn> Grow(Brief brief, int first, int count)
    {
        const int tries = 60;
        string wrong = "";
        var (begun, found, sync) = (new int[count], new SortedList<int, Drawn>[count], new object());
        for (int i = 0; i < count; i++) found[i] = [];
        Parallel.For(0, Math.Max(Environment.ProcessorCount - 2, 1), _ =>
        {
            while (true)
            {
                int i, t;
                lock (sync)
                {
                    // one that passes ends it: those before it have begun already, and the earliest counts
                    var open = Enumerable.Range(0, count).Where(k => found[k].Count == 0 && begun[k] < tries).ToList();
                    if (open.Count == 0) return;
                    i = open.MinBy(k => begun[k]);
                    t = begun[i]++;
                }
                if (Growth.Try(brief, first + i, t, out var why) is { } g && Checked(brief, first + i, g) is { } good) lock (sync) found[i].Add(t, good);
                else if (why != "") lock (sync) wrong = why;
            }
        });
        int none = Array.FindIndex(found, f => f.Count == 0);
        return none < 0 ? [.. found.Select(f => f.Values[0])]
            : throw new CliError($"sketch {first + none} finds no plan: {(brief.Kind != "grown" ? "put the arriving roads further apart, or the river and the slope further from them" : wrong != "" ? wrong : "check finds mistakes in each, so give its first roads more room")}, or take another --seed");
    }

    /// <summary>Null when "check --town-only" would find a mistake in it.</summary>
    static Drawn? Checked(Brief brief, int number, Growth plan)
    {
        var text = $"# sketch {number}\nhub {brief.Name} {brief.Name} at 0,0\n{plan.Lines()}\n";
        if (City.Town(brief.Name, out var town, text).Count > 0 || town == null) return null;
        return Tight.Town.Of(town.Plan.Hubs[0], town.Hubs[0], new()).Mistakes().Any() ? null : new(number, text, town);
    }

    static string[] Facts(Plan plan)
    {
        var s = TownShape.Of(plan);
        return [FormattableString.Invariant($"{s.Length / 1000:0.0} km of streets, {s.Grid * 100:0} % in one grid"), FormattableString.Invariant($"{s.Straight * 100:0} % in straight runs over {TownShape.Limits.Run:0} m, the longest {s.Longest?.Long ?? 0:0} m"), FormattableString.Invariant($"{(s.Forks ?? 0) * 100:0} % of the crossings are T-junctions")];
    }
}
