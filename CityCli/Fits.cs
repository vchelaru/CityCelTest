using System.Globalization;
using CityCelTest;
using CityGen;

namespace CityCli;

/// <summary>
/// Whether a lot or a landmark has room, asked before its line is written into the plan. It adds the line to the texts of the town and lets
/// "check --town-only" read and build them, so the two can't disagree. Where that has something new to say, the builder tells for every place
/// along the road what it would say there (Probe), and the closest places without a complaint are checked in the same way as the first.
/// </summary>
static class Fits
{
    const int Doubts = 3;               // places that the builder's lots accept and the whole town doesn't, before it stops looking that way

    /// <summary>One try: the town with the line at a position. New: what check says that it doesn't say without the line.</summary>
    sealed record Try(double At, List<Mistake> New, IReadOnlyList<Mistake> Said, Layout.Section? Stands, Region? Alone, (string Name, string Text)[] Texts)
    {
        public bool Right => New.Count == 0 && Stands != null;
    }

    public static (string Text, int Code) Report(string hub, string? section, string line)
    {
        var words = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        int at = Array.IndexOf(words, "at") + 1;
        if (words.Length == 0 || words[0] is not ("lot" or "landmark") || at == 0 || at == words.Length || !double.TryParse(words[at], NumberStyles.Float, CultureInfo.InvariantCulture, out double asked))
            throw new CliError("--fits takes a lot or landmark line as it would stand in the plan, in quotes: --fits \"lot on Fuji centered at 40 right = bathhouse\"");
        var texts = CityFiles.CityTexts();
        string file = section == null ? "city.txt" : $"{RegionPlan.Towns}{hub}/{section}.txt";
        int where = Array.FindIndex(texts, t => t.Name == file);
        Written ours = default;
        (string Name, string Text)[] With(double u)
        {
            string l = string.Join(' ', words.Select((w, i) => i == at ? u.ToString("0.#", CultureInfo.InvariantCulture) : w));
            var with = texts.ToArray();
            var (text, n) = section == null ? Under(hub, texts[0].Text, l) : (texts[where].Text + "\n" + l + "\n", texts[where].Text.Split('\n').Length + 1);
            (with[where], ours) = ((file, text), new(n, section == null ? "" : file));
            return with;
        }

        // the town without the line, and what the builder would say of it at every place
        var probe = new Probe();
        var with = With(asked);
        Region? before = null;
        var without = Task.Run(() => Took.Of("fits: without", () => City.Lines(hub, with, out before, first: plan =>
        {
            (probe.Lot, probe.Landmark) = (plan.Lots.Find(o => o.Line == ours), plan.Landmarks.Find(m => m.Line == ours));
            plan.Lots.Remove(probe.Lot!);
            plan.Landmarks.Remove(probe.Landmark!);
            plan.Probe = probe;
        })));
        Try At(double u)
        {
            var with = With(u);
            Region? alone = null;
            var said = Took.Of("fits: lines", () => City.Lines(hub, with, out alone));
            var known = without.GetAwaiter().GetResult();
            return new(u, said.Where(m => m.Line == ours || !known.Contains(m)).ToList(), said, alone?.Hubs[0].Sections.Find(s => (s.Order?.Line ?? s.Landmark?.Line) == ours), alone, with);
        }
        var first = At(asked);
        string head = string.Join(' ', words);
        var road = probe.Lot?.Road ?? probe.Landmark?.Road;
        // a line that can't be read, such as an unknown type or road, is wrong everywhere
        if (road == null) return ($"{head}\n{Told(first.Said.Where(m => m.Line == ours))}\nThe line itself is wrong, or {hub} can't be built yet, so no place was looked for.", 1);

        // what the finished streets and the narrow roads say without the line
        var whole = Task.Run(() => Whole(texts, without.Result.Where(m => m.Line != ours).ToList(), before!, new()));
        var shapes = new Shapes();
        // the same as "check --town-only" says of the line there, or null when that is nothing
        List<Mistake>? Later(Try t) { lock (shapes) return Whole(t.Texts, t.Said, t.Alone!, shapes).Except(whole.GetAwaiter().GetResult()).ToList() is { Count: > 0 } more ? more : null; }
        if (first.Right)
        {
            if (Later(first) is not { } late) return ($"{head}\nfits: {Place(first, road)}\n{Note(hub, section)}", 0);
            first = first with { New = late };
        }

        var found = new[] { -1, 1 }.AsParallel().AsOrdered().Select(way =>
        {
            var lines = new List<string>();
            int doubts = 0;
            foreach (var p in probe.Found.Where(p => p.Why == null && Math.Sign(p.At - asked) == way).OrderBy(p => Math.Abs(p.At - asked)))
            {
                var t = At(p.At);
                if (t.Right && Later(t) is { } more) t = t with { New = more };
                if (t.Right) { lines.Add(FormattableString.Invariant($"  at {t.At:0.#}, {Math.Abs(t.At - asked):0.#} m away: {Place(t, road)}")); return lines; }
                lines.Add(FormattableString.Invariant($"  not at {t.At:0.#}: {string.Join("; ", t.New.Select(m => City.Text(m)).DefaultIfEmpty("no lot came of the line"))}"));
                if (++doubts == Doubts) { lines.Add($"  not looked further {(way < 0 ? "below" : "above")} {t.At:0.#}"); return lines; }
            }
            lines.Add(way < 0 ? $"  nowhere below, down to the beginning of {road.Name} at {road.A:0.#}" : $"  nowhere above, up to the end of {road.Name} at {road.B:0.#}");
            return lines;
        }).ToList();
        return (string.Join("\n", [head, $"does not fit at {asked.ToString("0.#", CultureInfo.InvariantCulture)}:", Told(first.New), $"closest places for it on this side of {road.Name}, looked for every {Probe.Step.ToString(CultureInfo.InvariantCulture)} m:", .. found.SelectMany(l => l), Note(hub, section)]), 1);
    }

    static string Told(IEnumerable<Mistake> mistakes) => string.Join("\n", mistakes.Select(m => $"  {City.Text(m)}").DefaultIfEmpty("  no lot or landmark came of the line"));

    static string Note(string hub, string? section) => $"Looked at as \"check {hub}{(section == null ? "" : $"/{section}")} --town-only\" does: the town by itself, with the line at the end of {(section == null ? "the hub in city.txt" : $"towns/{hub}/{section}.txt")}. Nothing was written.";

    /// <summary>Where it stands, in the words of check for a lot.</summary>
    static string Place(Try t, Road road)
    {
        var s = t.Stands!;
        if (s.Landmark is { } m) return FormattableString.Invariant($"the {m.Building ?? m.Type} stands at {m.At:0.#} on {road.Name} {CityBuilder.SideName(road, m.Side)}");
        return FormattableString.Invariant($"{s.Order!.Type} on {road.Name} {CityBuilder.SideName(road, s.Order.Side)}, its lot runs from {s.Along.From:0.#} to {s.Along.To:0.#}, middle {(s.Along.From + s.Along.To) / 2:0.#}");
    }

    /// <summary>All that "check --town-only" counts as a mistake: the lines, the finished streets, and the narrow roads.</summary>
    static HashSet<Mistake> Whole((string Name, string Text)[] texts, IReadOnlyList<Mistake> lines, Region alone, Shapes shapes) =>
        [.. Took.Of("fits: streets", () => City.Streets(texts, lines, alone)), .. Took.Of("fits: narrow", () => Tight.Town.Of(alone.Plan.Hubs[0], alone.Hubs[0], shapes).Mistakes().ToList())];

    /// <summary>The plan with a line as the last one of a hub: before the next hub begins, so the lines of this hub keep their numbers. And the number of the new one.</summary>
    static (string Text, int Line) Under(string hub, string plan, string line)
    {
        var lines = plan.Split('\n').ToList();
        bool Hub(string l, out string name) => (name = l.Split(' ', StringSplitOptions.RemoveEmptyEntries) is ["hub", var n, ..] ? n : "") != "";
        int own = lines.FindIndex(l => Hub(l, out string n) && n == hub), next = lines.FindIndex(own + 1, l => Hub(l, out _));
        if (next < 0) next = lines.Count;
        lines.Insert(next, line);
        return (string.Join('\n', lines), next + 1);
    }
}
