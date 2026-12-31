using CityGen;

namespace CityCli;

/// <summary>What is different between two lands with their towns and roads on them, once both are built.</summary>
static class LandChanges
{
    const double Side = .15, High = .1, Gap = 100;           // m that count as another place or height; two changed parts closer than this are one

    public static List<string> Between(Region was, Region now)
    {
        var found = new List<string>();
        var (before, after) = (was.Plan.Land!.Land, now.Plan.Land!.Land);
        // a town that is new or gone is among the changes of the plan
        foreach (var t in after.Towns)
            if (before.Towns.Find(o => o.Name == t.Name) is { } old && Text(old) != Text(t)) found.Add($"{t.Name}: level ground changed, from {Text(old)} to {Text(t)}");
        foreach (var f in now.Freeways)
            if (was.Freeways.Find(o => o.Plan.Name == f.Plan.Name) is { } old)
            {
                var says = Differ(Points(old), Points(f), (a, b) => FormattableString.Invariant($"{a.S:0} to {b.S:0} m"), p => FormattableString.Invariant($"{p.S:0} m"));
                if (Math.Abs(old.Half - f.Half) > .01) says.Add(FormattableString.Invariant($"{f.Half * 2:0.#} m wide, was {old.Half * 2:0.#}"));
                if (says.Count > 0) found.Add($"{f.Plan.Name}: road {string.Join("; ", says)}");
            }
        foreach (var name in before.Streams.Select(s => s.Name).Except(after.Streams.Select(s => s.Name))) found.Add($"{name}: river removed");
        foreach (var s in after.Streams)
            if (before.Streams.Find(o => o.Name == s.Name) is not { } old) found.Add($"{s.Name}: river added");
            else if (Differ(Points(old), Points(s), (a, b) => $"{Place(a)} to {Place(b)}", Place) is { Count: > 0 } says) found.Add($"{s.Name}: river {string.Join("; ", says)}");
        foreach (var name in before.Lakes.Select(l => l.Name).Except(after.Lakes.Select(l => l.Name))) found.Add($"{name}: lake removed");
        foreach (var l in after.Lakes)
        {
            if (before.Lakes.Find(o => o.Name == l.Name) is not { } old) { found.Add($"{l.Name}: lake added"); continue; }
            if (old.Z != l.Z) found.Add(FormattableString.Invariant($"{l.Name}: lake {Math.Abs(l.Z - old.Z):0.##} m {(l.Z > old.Z ? "higher" : "lower")}, at {l.Z:0.##} m"));
            if (!old.Edge.SequenceEqual(l.Edge)) found.Add($"{l.Name}: lake with another shore");
        }
        return found;
    }

    static string Text(Land.Town t) => FormattableString.Invariant($"{t.Z:0.##} m high, {t.Level.X0 - t.At.X:0.#},{t.Level.Y0 - t.At.Y:0.#} {t.Level.X1 - t.At.X:0.#},{t.Level.Y1 - t.At.Y:0.#} slope={t.Slope:0.#}");

    /// <summary>S: meters from the beginning of its line.</summary>
    readonly record struct Point(double S, double X, double Y, double Z, double Half, string Kind);
    static string Place(Point p) => FormattableString.Invariant($"{p.X:0},{p.Y:0}");

    static Point[] Points(Freeway f)
    {
        int n = (int)Math.Ceiling(f.Line.Length / 5);
        return Enumerable.Range(0, n + 1).Select(i => f.Line.Length * i / n).Select(s => new Point(s, f.Line.At(s).X, f.Line.At(s).Y, f.Z(s), 0, f.Over?.Kind(s) ?? "")).ToArray();
    }

    static Point[] Points(Land.Stream s)
    {
        double at = 0;
        return s.Points.Select((p, i) => new Point(at += i == 0 ? 0 : (p.At - s.Points[i - 1].At).Length, p.At.X, p.At.Y, p.Level, p.Half, "")).ToArray();
    }

    /// <summary>In words, with the places along the line as it is now. part: from one point to another. place: one of them.</summary>
    static List<string> Differ(Point[] was, Point[] now, Func<Point, Point, string> part, Func<Point, string> place)
    {
        var old = now.Select(p => Closest(was, p)).ToArray();
        var says = new List<string>();
        Tell(Side, i => old[i].Off, most => FormattableString.Invariant($"moved by up to {most:0.0} m"));
        Tell(High, i => now[i].Z - old[i].At.Z, most => FormattableString.Invariant($"up to {most:0.0} m higher"));
        Tell(High, i => old[i].At.Z - now[i].Z, most => FormattableString.Invariant($"up to {most:0.0} m lower"));
        Tell(High, i => Math.Abs(now[i].Half - old[i].At.Half) * 2, most => FormattableString.Invariant($"up to {most:0.0} m wider or narrower"));
        // where they end
        if (Math.Abs(was[^1].S - now[^1].S) > 1) says.Add(FormattableString.Invariant($"{now[^1].S:0} m long, was {was[^1].S:0}"));
        double tunnels = Long(now, "tunnel") - Long(was, "tunnel"), bridges = Long(now, "bridge") - Long(was, "bridge");
        foreach (var (kind, more) in new[] { ("tunnels", tunnels), ("bridges", bridges) }) if (Math.Abs(more) > 10) says.Add(FormattableString.Invariant($"{Math.Abs(more):0} m {(more > 0 ? "more" : "less")} on {kind}").Replace("on tunnels", "in tunnels"));
        return says;

        void Tell(double least, Func<int, double> by, Func<double, string> say)
        {
            var parts = new List<(int From, int To)>();
            int top = 0;
            for (int i = 0; i < now.Length; i++)
            {
                if (by(i) <= least) continue;
                if (parts.Count == 0 || by(i) > by(top)) top = i;
                if (parts.Count > 0 && now[i].S - now[parts[^1].To].S <= Gap) parts[^1] = (parts[^1].From, i);
                else parts.Add((i, i));
            }
            if (parts.Count > 0) says.Add($"{say(by(top))} at {place(now[top])}{(parts is [var only] && only.From == only.To ? "" : ", " + string.Join(" and ", parts.Select(p => p.From == p.To ? "at " + place(now[p.From]) : "from " + part(now[p.From], now[p.To]))))}");
        }

        static double Long(Point[] line, string kind) => line.Skip(1).Zip(line).Where(p => p.Second.Kind == kind).Sum(p => p.First.S - p.Second.S);
    }

    /// <summary>The closest place on a line, with what it is there, and how far away.</summary>
    static (Point At, double Off) Closest(Point[] line, Point p)
    {
        var (best, at) = (double.MaxValue, default(Point));
        for (int i = 0; i + 1 < line.Length; i++)
        {
            var (a, b) = (line[i], line[i + 1]);
            double wx = b.X - a.X, wy = b.Y - a.Y, t = Math.Clamp(((p.X - a.X) * wx + (p.Y - a.Y) * wy) / Math.Max(wx * wx + wy * wy, 1e-9), 0, 1);
            double dx = a.X + wx * t - p.X, dy = a.Y + wy * t - p.Y, d = dx * dx + dy * dy;
            if (d >= best) continue;
            (best, at) = (d, new(a.S + (b.S - a.S) * t, a.X + wx * t, a.Y + wy * t, a.Z + (b.Z - a.Z) * t, a.Half + (b.Half - a.Half) * t, a.Kind));
        }
        return (at, Math.Sqrt(best));
    }
}
