namespace CityGen;

/// <summary>
/// The shape of a town's streets in numbers, from the plan alone: how much of them is a grid, how far they run straight, whether a road overhead has a way of its own. WORLD.md, rules 28 to 31.
/// Nothing is built for it: TownShape.Of(Plan.Parse(text)).
/// </summary>
public sealed class TownShape
{
    /// <summary>What a town may have, from ten real districts: Shibuya has 22 % in one direction, Yanaka 27, Shinjuku 33, Kanazawa 47, Takayama 50. Everything that judges a town asks here.</summary>
    public static class Limits
    {
        public const double GridOfCity = .35, Grid = .5, Straight = .15, Mirrored = .25;    // shares at most, see below. A city is a town with an avenue
        public const double Forks = .5;                                                     // share at least
        public const double Run = 250, Longest = 400;                                       // m: one street may run straight for more than the first, none for more than the second
        public const double Least = 1500;                                                   // m of streets. A smaller town isn't judged
    }

    /// <summary>A part of a street or of a road overhead. From and To: along it, for a road overhead from its first point. Beside: the street that it follows.</summary>
    public sealed record Part(string Name, Written Line, double From, double To, string Beside = "") { public double Long => To - From; }

    const double Step = 5;                                                      // m
    const double Way = 10, Same = 23;                                           // degrees: that one direction of a grid takes in; between two roads that go the same way
    const double Near = 25, Joins = 30;                                         // m from a road overhead to the middle of the street that it follows; from its foot to the one that it joins

    /// <summary>Of all streets, in meters.</summary>
    public double Length { get; private init; }
    /// <summary>The share of them that runs in one direction or square to it, and that direction, 0 to 90 degrees.</summary>
    public double Grid { get; private init; }
    public double Angle { get; private init; }
    /// <summary>The share of them in straight runs over Limits.Run, and those runs, the longest first.</summary>
    public double Straight { get; private init; }
    public IReadOnlyList<Part> Runs { get; private init; } = [];
    /// <summary>The share of the crossings where a street ends at another one, or null without any crossing.</summary>
    public double? Forks { get; private init; }
    public bool Judged => Length >= Limits.Least;
    public double MostGrid => _plan.Roads.Exists(r => r.Class == "avenue") ? Limits.GridOfCity : Limits.Grid;
    /// <summary>The longest run of all, or null without any street.</summary>
    public Part? Longest { get; private init; }
    /// <summary>The streets with the most meters in the grid.</summary>
    public IReadOnlyList<(string Name, double Meters)> InGrid { get; private init; } = [];
    /// <summary>The share of the roads overhead that runs beside or above a street that goes the same way, or null without any, and where.</summary>
    public double? Mirrored { get; private init; }
    public IReadOnlyList<Part> Mirrors { get; private init; } = [];
    /// <summary>Roads overhead whose foot meets a street like a side street does. From: the end of it, Beside: the street.</summary>
    public IReadOnlyList<Part> Feet { get; private init; } = [];
    readonly Plan _plan;
    TownShape(Plan plan) => _plan = plan;

    static double Degrees((double X, double Y) way) => Math.Atan2(way.Y, way.X) * 180 / Math.PI;
    /// <summary>Between two directions, whichever way along them, 0 to 90.</summary>
    static double Between(double a, double b) => Math.Abs(Math.IEEERemainder(a - b, 180));

    public static TownShape Of(Plan plan)
    {
        var streets = plan.Roads.Where(r => r.Class != "railway" && r.B > r.A).Select(r =>
        {
            int n = Math.Max((int)Math.Round((r.B - r.A) / Step), 1);
            double each = (r.B - r.A) / n;
            return (Road: r, Each: each, Ways: Enumerable.Range(0, n).Select(i => Degrees(r.Way(r.A + (i + .5) * each))).ToArray());
        }).ToList();
        double length = streets.Sum(s => s.Road.B - s.Road.A);
        if (length == 0) return new(plan);

        // the direction with the most meters
        bool Along(double way, double angle) => Math.Abs(Math.IEEERemainder(way - angle, 90)) <= Way / 2;
        double Meters((Road Road, double Each, double[] Ways) s, double angle) => s.Ways.Count(w => Along(w, angle)) * s.Each;
        double best = Enumerable.Range(0, 90).MaxBy(a => streets.Sum(s => Meters(s, a)));

        var runs = streets.SelectMany(s => Straights(s.Road, s.Each, s.Ways.Length).Select(p => new Part(s.Road.Name, s.Road.Line, s.Road.A + p.From * s.Each, s.Road.A + p.To * s.Each))).OrderByDescending(p => p.Long).ToList();
        var far = runs.Where(p => p.Long > Limits.Run).ToList();

        // the roads overhead, in steps, each with the street beside it
        var (mirrors, feet) = (new List<Part>(), new List<Part>());
        double overhead = 0;
        foreach (var d in plan.Decks)
        {
            Road? beside = null;
            double s = 0, from = 0;
            void End() { if (beside != null) mirrors.Add(new(d.Name, d.Line, from, s, beside.Name)); }
            foreach (var (a, b) in d.Through.Zip(d.Through.Skip(1)))
            {
                double leg = Math.Sqrt((b.X - a.X) * (b.X - a.X) + (b.Y - a.Y) * (b.Y - a.Y)), way = Degrees((b.X - a.X, b.Y - a.Y));
                int n = Math.Max((int)Math.Round(leg / Step), 1);
                for (int i = 0; i < n; i++, s += leg / n)
                {
                    double t = (i + .5) / n;
                    var now = Close(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t, Near, r => way, true);
                    if (now == beside) continue;
                    End();
                    (beside, from) = (now, s);
                }
            }
            End();
            overhead += s;
            foreach (var (foot, next, at) in new[] { (d.Through[0], d.Through[1], 0), (d.Through[^1], d.Through[^2], s) })
                if (foot.Z < 1 && Degrees((next.X - foot.X, next.Y - foot.Y)) is var way && Close(foot.X, foot.Y, Joins, _ => way, false) is { } street && Between(Heading(street, foot.X, foot.Y), way) > Crossings.GoesOn) feet.Add(new(d.Name, d.Line, at, at, street.Name));
        }
        return new(plan)
        {
            Forks = Ends(plan), Length = length, Angle = best, Grid = streets.Sum(s => Meters(s, best)) / length, Straight = far.Sum(p => p.Long) / length, Runs = far, Longest = runs[0],
            InGrid = streets.Select(s => (s.Road.Name, Meters: Meters(s, best))).Where(s => s.Meters > 0).OrderByDescending(s => s.Meters).ToList(),
            Mirrored = overhead > 0 ? mirrors.Sum(m => m.Long) / overhead : null, Mirrors = mirrors.OrderByDescending(m => m.Long).ToList(), Feet = feet,
        };

        double Heading(Road r, double x, double y) => r.Locate(x, y, out double u, out _) ? Degrees(r.Way(u)) : 0;

        // the closest street within so many meters, same: of those that go this way
        Road? Close(double x, double y, double within, Func<Road, double> way, bool same) => streets.Select(s => (s.Road, Off: s.Road.Locate(x, y, out _, out double off) ? Math.Abs(off) : 1e9))
            .Where(s => s.Off < within && (!same || Between(Heading(s.Road, x, y), way(s.Road)) < Same)).OrderBy(s => s.Off).FirstOrDefault().Road;
    }

    /// <summary>
    /// As a driver sees it: the longest part whose middle stays as close to the straight line between its ends as the houses are to the middle, so that one can look along all of it.
    /// Then the same on both sides of it.
    /// </summary>
    static IEnumerable<(int From, int To)> Straights(Road r, double each, int n)
    {
        var at = Enumerable.Range(0, n + 1).Select(i => r.At(r.A + i * each, 0)).ToArray();
        bool Clear(int a, int b)
        {
            double dx = at[b].X - at[a].X, dy = at[b].Y - at[a].Y, far = Math.Sqrt(dx * dx + dy * dy);
            for (int i = a + 1; i < b; i++) if (Math.Abs((at[i].X - at[a].X) * dy - (at[i].Y - at[a].Y) * dx) > r.Front * far) return false;
            return true;
        }
        var open = new Stack<(int From, int To)>([(0, n)]);
        while (open.TryPop(out var o))
        {
            if (o.To <= o.From) continue;
            var best = (From: o.From, To: o.From + 1);
            for (int a = o.From; a < o.To; a++)
                while (a + best.To - best.From < o.To && Clear(a, a + best.To - best.From + 1)) best = (a, a + best.To - best.From + 1);
            yield return best;
            open.Push((o.From, best.From));
            open.Push((best.To, o.To));
        }
    }

    /// <summary>Of the places where three or more ways leave: the share with exactly three.</summary>
    static double? Ends(Plan plan)
    {
        var crossings = new Crossings(plan);
        var places = new List<(double X, double Y, Dictionary<Road, int> Ways)>();
        foreach (var r in plan.Roads.Where(r => r.Class != "railway"))
            foreach (var m in crossings[r].Where(m => m.Other.Class != "railway"))
            {
                var (x, y) = r.At(m.U, 0);
                int i = places.FindIndex(p => Math.Abs(p.X - x) + Math.Abs(p.Y - y) < 6);
                if (i < 0) { i = places.Count; places.Add((x, y, new())); }
                places[i].Ways[r] = m.U - r.A < m.Other.Half + 1 || r.B - m.U < m.Other.Half + 1 ? 1 : 2;
            }
        var all = places.Select(p => p.Ways.Values.Sum()).Where(n => n > 2).ToList();
        return all.Count == 0 ? null : all.Count(n => n == 3) / (double)all.Count;
    }

    static string Text(FormattableString s) => FormattableString.Invariant(s);

    /// <summary>The measures in a line, each with what it may be, or null for a town that isn't judged.</summary>
    public string? Line => !Judged ? null : Text($"shape: {Grid:0%} of the streets in one grid (at most {MostGrid:0%}), {Straight:0%} in straight runs over {Limits.Run:0} m (at most {Limits.Straight:0%}), the longest {Longest!.Long:0} m on {Longest.Name} (at most {Limits.Longest:0})")
        + (Forks is { } t ? Text($", {t:0%} of the crossings are T-junctions (at least {Limits.Forks:0%})") : "") + (Mirrored is { } m ? Text($", {m:0%} of the road overhead follows a street (at most {Limits.Mirrored:0%})") : "");

    /// <summary>What a driver would find dull or odd, with the worst streets. A town may have it, so it is no mistake.</summary>
    public IEnumerable<Mistake> Warnings()
    {
        const int named = 3;
        if (!Judged) yield break;
        if (Grid > MostGrid)
            yield return new(_plan.Line, Text($"{_plan.Name} is a grid: {Grid:0%} of its streets run at {Angle:0} degrees or square to that, most of all {string.Join(", ", InGrid.Take(named).Select(s => Text($"{s.Name} ({s.Meters:0} m)")))}. Lay a part of the town at another angle, or let these bend"));
        // one may be long
        if (Runs.Count > 1 || Straight > Limits.Straight || Longest!.Long > Limits.Longest)
            foreach (var (r, i) in Runs.Take(named).Select((r, i) => (r, i)))
                yield return new(r.Line, Text($"{r.Name} runs straight for {r.Long:0} m, from {r.From:0} to {r.To:0}{(i == named - 1 && Runs.Count > named ? $", and {Runs.Count - named} more do for over {Limits.Run:0} m" : "")}. Let it bend, or end at another street"));
        if (Forks < Limits.Forks) yield return new(_plan.Line, Text($"only {Forks:0%} of the crossings in {_plan.Name} are T-junctions: let more streets end at the one that they meet"));
        if (Mirrored > Limits.Mirrored)
            foreach (var d in Mirrors.GroupBy(m => m.Name))
                yield return new(d.First().Line, Text($"{d.Key} follows the streets below it, {string.Join(", ", d.Take(named).Select(p => Text($"{p.Beside} for {p.Long:0} m from {p.From:0}")))}: give it a way of its own, across them"));
        foreach (var f in Feet) yield return new(f.Line, Text($"{f.Name} comes down onto {f.Beside} like a side street, at its {(f.From == 0 ? "beginning" : "end")}: let its ramp leave the side of a road in the same direction"));
    }
}
