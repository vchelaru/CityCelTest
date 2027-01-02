using CityGen;

namespace CityCli.Commands;

/// <summary>What one railway over the land is like, in one short answer: its way, heights, bends, bridges, trains and crossings, and where it is under the standard.</summary>
static class RailsCommand
{
    public static (string, int) Run(string[] argv)
    {
        var args = new Arguments("rails", argv, 0, 1, "plan", "land");
        City.Open(args.Get("plan"), args.Get("land"));
        var texts = CityCelTest.CityFiles.CityTexts();
        // before the land is made, which takes long
        var names = RegionPlan.Read(texts[0].Text, [], CityCelTest.CityFiles.Sections(texts)).Rails.Select(r => r.Name).ToList();
        // a line with a mistake in it is not among them, and that mistake is told below
        if (names.Count == 0 && !texts[0].Text.Split('\n').Any(l => l.StartsWith("rails "))) throw new CliError($"{City.PlanName} has no railway over the land: a line 'rails <name> <name on signs> <passenger|freight|both> <hub or x,y> -> ...' makes one");
        var asked = args.Positional.FirstOrDefault();
        if (asked != null && names.Count > 0 && !names.Contains(asked)) throw args.Wrong($"there is no railway '{asked}'. Railways: {string.Join(", ", names)}");
        var region = City.Build();
        var told = region.Rails.Where(r => asked == null || r.Plan.Name == asked).Select(r => (Text: Tell(region, r, out int under), Under: under)).ToList();
        return (string.Join("\n\n", told.Select(t => t.Text)), told.Exists(t => t.Under > 0) ? 1 : 0);
    }

    static string F(FormattableString s) => FormattableString.Invariant(s);
    static string Time(double s) => F($"{Math.Floor(s / 60):0}:{Math.Floor(s % 60):00}");
    static string Few(List<string> all, int most) => string.Join(", ", all.Take(most)) + (all.Count > most ? $", and {all.Count - most} more" : "");

    /// <summary>under: how many things of this line are under the standard.</summary>
    internal static string Tell(Region region, RailLine r, out int under)
    {
        var (plan, times, text, low) = (r.Plan, r.Times, new List<string>(), new List<string>());
        int n = (int)Math.Round(r.Length);
        string Hub(int hub) => region.Plan.Hubs[hub].Name;
        string At(double s) => r.Line.At(r.Within(s)) is var (x, y) ? F($"{r.Within(s):0} m ({x:0},{y:0})") : "";
        // stretches with something in common, over the start of a loop too
        List<(double From, double To, T What)> Parts<T>(Func<double, T> what, T none) where T : notnull
        {
            var all = new List<(double From, double To, T What)>();
            for (int s = 0; s < n; s++)
            {
                var now = what(s + .5);
                if (now.Equals(none)) continue;
                if (all.Count > 0 && all[^1].To == s && all[^1].What.Equals(now)) all[^1] = (all[^1].From, s + 1, now); else all.Add((s, s + 1, now));
            }
            if (plan.Loop && all.Count > 1 && all[0].From == 0 && all[^1].To == n && all[0].What.Equals(all[^1].What)) { all[^1] = (all[^1].From, n + all[0].To, all[0].What); all.RemoveAt(0); }
            return all;
        }

        text.Add(F($"{plan.Name}: {(plan.Loop ? "a loop" : "a line with two ends")} of {r.Length:0} m for {(plan.Use == "both" ? "passengers and freight" : plan.Use == "freight" ? "freight" : "passengers")}, {plan.Speed:0} km/h at most. Places are meters along it, with x,y"));
        text.Add("Towns: " + string.Join(", ", r.Towns.Select(t => F($"{Hub(t.Hub)} {t.From:0} to {t.To:0}{(region.Hubs[t.Hub].Railways[0].Stop == null ? " without a station" : "")}"))));

        // ---- heights
        var z = Enumerable.Range(0, n + 1).Select(s => r.Over.At(Math.Min(s, r.Length)).Z).ToArray();
        int lowest = Array.IndexOf(z, z.Min()), highest = Array.IndexOf(z, z.Max());
        text.Add(F($"Heights: {z[lowest]:0} m at {lowest} to {z[highest]:0} m at {highest}. Along it: ") + string.Join(", ", Enumerable.Range(0, 13).Select(i => i * n / 12).Select(s => F($"{s}: {z[s]:0}"))));
        double Grade(double s) => Math.Abs(r.Over.At(r.Within(s)).Slope);
        double steepest = Enumerable.Range(0, n).MaxBy(s => Grade(s)), grade = Grade(steepest), most = plan.Use == "passenger" ? RailRules.Passenger : RailRules.Freight;
        text.Add(F($"Steepest grade: {grade * 1000:0} per mille at {At(steepest)}"));
        if (grade > most + .0005) low.Add(F($"grade of {grade * 1000:0} per mille at {At(steepest)}: {most * 1000:0} at most for {(plan.Use == "passenger" ? "passenger trains" : "freight")}"));

        // ---- bends
        double tightest = Enumerable.Range(0, n).MaxBy(s => Math.Abs(r.Bend(s))), radius = 1 / Math.Max(Math.Abs(r.Bend(tightest)), 1e-6);
        text.Add(radius > 5000 ? "Bends: none" : F($"Tightest bend: {radius:0} m at {At(tightest)}, good for {Math.Min(RailRules.SpeedIn(radius), plan.Speed):0} km/h"));
        foreach (var (from, to, _) in Parts(s => Math.Abs(r.Bend(s)) > 1 / (RailRules.Radius - 1), false))
            if (Enumerable.Range((int)from, (int)(to - from)).MaxBy(s => Math.Abs(r.Bend(s))) is var s) low.Add(F($"bend of {1 / Math.Abs(r.Bend(s)):0} m at {At(s)}: {RailRules.Radius:0} m or more"));

        // ---- what it lies on, and the roads over the land
        var built = Parts(s => r.Over.Kind(r.Within(s)), "");
        foreach (var (kind, title) in new[] { ("bridge", "Bridges"), ("tunnel", "Tunnels") })
            if (built.Where(b => b.What == kind).Select(b => F($"{b.To - b.From:0} m from {At(b.From)}")).ToList() is { Count: > 0 } all) text.Add($"{title}: {Few(all, 6)}");
        if (r.Meets.Count > 0) text.Add("Roads over the land: " + Few(r.Meets.Select(m => $"{m.Road.Plan.Name} {(m.How switch { "over" => "under its bridge", "under" => "on a bridge over it", "level" => "level with it", _ => "far above or below its tunnel" })} at {At(m.S)}").ToList(), 8));

        // ---- trains
        if (times == null) text.Add("Trains: none. Its line can say trains=" + string.Join(" or ", TrainKind.All.Select(k => k.Name)));
        else
        {
            text.Add("Trains: " + string.Join(", ", times.Trains.GroupBy(t => (t.Kind, t.Dir)).Select(g => F($"{g.Count()} {g.Key.Kind.Name} ({g.Key.Kind.Cars.Length} cars, {g.Key.Kind.Length:0} m){(plan.Loop ? g.Key.Dir > 0 ? " along it" : " against it" : "")}")))
                + F($". Each is {(plan.Loop ? "around" : "there and back")} in {Time(times.Period)}"));
            var waits = new List<(int Part, double S, TrainKind Kind)>();
            for (int k = 0; k < (int)Math.Round(times.Period / times.Pulse); k++)
                for (int t = 0; t < times.Trains.Count; t++)
                    if (r.Within(times.At(t, k * times.Pulse + .001).S) is var s && r.Doubles.FindIndex(d => s > d.From && s < d.To || s + r.Length < d.To) is >= 0 and var part) waits.Add((part, s, times.Trains[t].Kind));
            for (int d = 0; d < r.Doubles.Count; d++)
            {
                var (from, to) = r.Doubles[d];
                var kinds = waits.Where(w => w.Part == d).Select(w => w.Kind.Name).Distinct().ToList();
                text.Add(F($"Two tracks: {to - from:0} m from {At(from)}, ") + (kinds.Count == 0 ? "where no trains pass each other" : $"where trains pass: {string.Join(", ", kinds)}"));
                if (waits.Where(w => w.Part == d).SelectMany(w => new[] { -1, 0, 1 }.Select(e => w.S + e * w.Kind.Length / 2)).Select(s => Grade(s)).DefaultIfEmpty().Max() is var steep && steep > 2 * RailRules.Stop + .0005)
                    low.Add(F($"grade of {steep * 1000:0} per mille where trains wait, in the two tracks from {At(from)}: {2 * RailRules.Stop * 1000:0} at most"));
            }
            if (times.Longest() is var (a, b, slow, takes)) text.Add(F($"Slowest way between two places to pass: {a:0} to {b:0}, {Time(takes)} for the {slow.Name} train. A place between them, or more speed there, lets trains come more often"));
        }

        // ---- level crossings, in the towns and of the roads over the land
        var shut = new List<(double Share, string Text)>();
        void Shut(IWarns warns, int i, string name)
        {
            const double step = .25;
            int all = (int)(times.Period / step), now = 0, longest = 0, sum = 0, first = -1;
            // twice around, and only the second time counts, so that a wait over the end of the period is whole
            for (int k = 0; k < 2 * all; k++)
            {
                bool on = warns.At(i, k * step) != default;
                if (on && k >= all) sum++;
                if (on && now == 0 && first < 0 && k > 0) first = k;
                now = on ? now + 1 : 0;
                if (k >= all) longest = Math.Max(longest, now);
            }
            shut.Add(((double)sum / all, F($"{name} {100.0 * sum / all:0} %, {longest * step:0} s, first after {first * step:0} s")));
        }
        for (int i = 0; i < r.Crossings.Count && times != null; i++) Shut(r.Warns, i, F($"{r.Crossings[i].Meet.Road.Plan.Name} at {r.Crossings[i].Meet.At:0}"));
        foreach (var t in r.Towns)
        {
            var way = region.Hubs[t.Hub].Railways[0];
            for (int i = 0; i < way.Crossings.Count; i++)
            {
                var c = way.Crossings[i];
                string name = $"{Hub(t.Hub)}.{c.Road.Name} at {F($"{c.U:0}")}";
                var (p, q) = (c.Road.Way(c.U), way.Line.Way(c.V));
                double angle = Math.Asin(Math.Min(Math.Abs(p.X * q.Y - p.Y * q.X), 1)) * 180 / Math.PI;
                if (angle < RailRules.Angle - .5) low.Add(F($"{name} crosses at {angle:0} degrees: {RailRules.Angle:0} or more"));
                if (way.Through is { } warns && times != null) Shut(warns, i, name);
            }
        }
        if (shut.Count > 0)
        {
            text.Add("Level crossings, share of the time that cars wait, the longest wait, and when they first shut in a drive: " + Few(shut.OrderByDescending(s => s.Share).Select(s => s.Text).ToList(), 8));
            text.Add(F($"Every crossing of the game: lamps {Warning.Before:0} s before a train, and barriers down {Warning.Closed:0} s before it. The standard asks for {RailRules.Lamps:0} and {RailRules.Barriers:0} at least"));
        }
        under = low.Count;
        text.Add(low.Count == 0 ? "Under the standard: nothing" : "UNDER THE STANDARD, which is allowed:\n" + string.Join("\n", low.Select(l => "  " + l)));
        return string.Join("\n", text);
    }
}
