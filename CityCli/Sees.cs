using System.Numerics;
using CityGen;

namespace CityCli;

/// <summary>From which streets of a town a landmark, or what "stands" on the land, is in the driver's view. From the plan alone, with the line of sight of Dull.</summary>
static class Sees
{
    const double Step = 5;                                  // m between two looks
    /// <summary>From this part of its height up it has to be over the roofs and hills in front of it.</summary>
    const float Upper = .5f;
    const float Tall = 2 * Dull.Lens * 9 / 16;              // the picture's height at 1 m

    /// <summary>One street in one direction. From, To: the lengths where it is seen. Best: where it is largest, and Size: how much of the picture's height it has there. By: what hides it most often where it is ahead.</summary>
    public sealed record View(Road Road, string Way, double Seen, IReadOnlyList<(double From, double To)> Along, double Best, float Far, float Size, string? By);

    /// <summary>Of the landmarks of the town or, when none has that name, of the land. Throws a CliError that names the others.</summary>
    public static Sight Find(Dull dull, Plan hub, string what)
    {
        Sight[] Named(string start) => dull.Landmarks.Where(s => s.Kind == start + what || s.Kind.StartsWith($"{start}{what} at ", StringComparison.Ordinal) || s.Kind.StartsWith($"{start}{what} on ", StringComparison.Ordinal)).ToArray();
        var found = Named(hub.Name + " ") is { Length: > 0 } own ? own : Named("");
        if (found.Length == 1) return found[0];
        var near = (found.Length > 0 ? found : dull.Landmarks).OrderBy(s => Vector2.Distance(new(s.At.X, s.At.Y), new((float)hub.X, (float)hub.Y))).Select(s => $"\"{s.Kind}\"").Distinct().Take(8);
        throw new CliError($"{(found.Length > 0 ? $"there are {found.Length} of '{what}'" : $"there is no landmark or stands '{what}'")}. The closest to {hub.Name}: {string.Join(", ", near)}");
    }

    public static List<View> Of(Dull dull, Plan hub, IEnumerable<Road> roads, Func<Vector2, float> ground, Sight what)
    {
        var top = what.At + new Vector3(0, 0, what.High * Upper);
        return roads.SelectMany(r => new[] { (Road: r, Side: 1), (Road: r, Side: -1) }).AsParallel().AsOrdered().Select(d =>
        {
            var (road, side) = d;
            var along = new List<(double From, double To)>();
            var by = new List<string>();
            var (seen, best, near) = (0.0, 0.0, float.MaxValue);
            int looks = Math.Max((int)Math.Round((road.B - road.A) / Step), 1);
            double step = (road.B - road.A) / looks;
            for (int i = 0; i < looks; i++)
            {
                double u = road.A + (i + .5) * step;
                var ((x, y), (wx, wy)) = (road.At(u, side * road.Half / 2), road.Way(u));             // on the left, as cars drive
                var at = new Vector2((float)(x + hub.X), (float)(y + hub.Y));
                var to = new Vector2(what.At.X, what.At.Y) - at;
                if (!Dull.Ahead(to, new((float)wx * side, (float)wy * side))) continue;
                if (dull.Hides(new(at, ground(at) + Dull.Eye), top, what.Walls, dull.Near(at)) is { } hides)
                {
                    by.Add(hides.Walls is { } plot ? dull.Names.GetValueOrDefault(plot, "a building") : "a hill");
                    continue;
                }
                seen += step;
                double from = u - step / 2;
                if (along.Count > 0 && from - along[^1].To < .1) along[^1] = (along[^1].From, from + step);
                else along.Add((from, from + step));
                if (to.Length() < near) (best, near) = (u, to.Length());
            }
            return new View(road, side > 0 ? road.Ways.Plus : road.Ways.Minus, seen, along, best, seen > 0 ? near : 0, seen > 0 ? what.High / near / Tall : 0, by.GroupBy(b => b).MaxBy(g => g.Count())?.Key);
        }).ToList();
    }

    /// <summary>For people: the streets that show the most first, and for the others why not.</summary>
    public static IEnumerable<string> Report(Dull dull, Plan hub, IReadOnlyList<Road> roads, Func<Vector2, float> ground, string name)
    {
        var what = Find(dull, hub, name);
        var views = Of(dull, hub, roads, ground, what);
        static string Text(FormattableString s) => FormattableString.Invariant(s);
        double Share(View v) => v.Seen / (v.Road.B - v.Road.A);
        yield return Text($"{what.Kind}, {what.High:0} m high, from the streets of {hub.Name}: where its middle is ahead of the driver and in view from half its height up, over all roofs and hills. Trees count as open:");
        var seen = views.Where(v => v.Seen > 0).OrderByDescending(v => v.Seen).ToList();
        foreach (var v in seen)
            yield return Text($"  {v.Road.Name} {v.Way} (line {v.Road.Line}): {v.Seen:0} of {v.Road.B - v.Road.A:0} m, {Share(v) * 100:0} %, from {string.Join(", ", v.Along.Select(a => Text($"{a.From:0} to {a.To:0}")))}. Largest at {v.Best:0}: {v.Far:0} m away, {v.Size * 100:0} % of the picture's height{(Share(v) < .5 && v.By != null ? $". Elsewhere hidden most often by {v.By}" : "")}");
        foreach (var v in views.Where(v => v.Seen == 0 && v.By != null)) yield return $"  {v.Road.Name} {v.Way} (line {v.Road.Line}): never, though it is ahead. Hidden most often by {v.By}";
        if (views.Where(v => v.Seen == 0 && v.By == null).Select(v => $"{v.Road.Name} {v.Way}").ToList() is { Count: > 0 } aside) yield return $"  not ahead on {string.Join(", ", aside)}";
        yield return seen.Count > 0 ? Text($"To look at it: citycli shot \"{hub.Name}.{seen[0].Road.Name} at {seen[0].Best:0} {seen[0].Way}\"")
            : "No street shows it. Lead one straight toward it, or lower or move what hides it";
    }
}
