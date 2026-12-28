using System.Numerics;
using CarPhysics;
using CityGen;

namespace CityCelTest;

/// <summary>What only shows when the finished city is looked at or driven: "citycli check" and the tests both ask here.</summary>
public static class CityChecks
{
    const float Fast = 110 / 3.6f;

    public static List<Mistake> Run(Region region, CarValues values, Handling handling)
    {
        var world = new World(region);
        var found = Faceless(region).Concat(Blocked(region, world)).ToList();
        // a road that is closed off is most often one that is blocked, and that says more
        if (found.Count == 0) found.AddRange(Unreachable(region, world));
        found.AddRange(Drive(region, world, values, handling));
        return found.OrderBy(m => m.Line).ToList();
    }

    /// <summary>Buildings whose front is not on a sidewalk.</summary>
    public static IEnumerable<Mistake> Faceless(Region region)
    {
        for (int h = 0; h < region.Hubs.Count; h++)
        {
            var hub = region.Plan.Hubs[h];
            var walks = region.Hubs[h].Marks.Where(m => m.Kind == "walk").Select(m => m.Area).ToList();
            var bad = new List<(string Type, int Line, Piece Piece)>();
            foreach (var s in region.Hubs[h].Sections)
                foreach (var p in s.Pieces.Where(p => Catalog.IsBuilding(p.Name)))
                {
                    double reach = Catalog.Kind(p.Name) switch { "shrine" => 16, "pagoda" => 21, "school" => 24, _ when s.Landmark != null => 5 + Catalog.OwnType(p.Name)?.Front ?? 5, _ => 5 + (s.On?.Road.Green ?? 0) };      // these stand behind a gate or a yard
                    bool OnWalk(double off) => Piece.Rotate(0, -off, p.Turn) is var (dx, dy) && walks.Exists(w => w.Contains(p.X + dx, p.Y + dy));
                    if (!OnWalk(reach) && !Enumerable.Range(1, (int)reach).Any(i => OnWalk(i))) bad.Add((Catalog.Kind(p.Name), s.Order?.Line ?? s.Landmark?.Line ?? hub.Line, p));     // an alley is narrower than that
                }
            foreach (var g in bad.GroupBy(b => b.Type))
            {
                var (_, line, p) = g.First();
                string why = Catalog.Own.Any(t => t.Name == g.Key) ? $". Make 'front' smaller in buildings/{g.Key}.txt" : "";
                yield return new(line, FormattableString.Invariant($"the {g.Key} at {p.X - hub.X:0},{p.Y - hub.Y:0} in {hub.Name} has no sidewalk within 5 m of its front{(g.Count() > 1 ? $", and so have {g.Count() - 1} more" : "")}{why}"));
            }
        }
    }

    /// <summary>Lengths of road with no room for a car. Cars may be parked on one side.</summary>
    public static IEnumerable<Mistake> Blocked(Region region, World world)
    {
        for (int h = 0; h < region.Hubs.Count; h++)
        {
            var hub = region.Plan.Hubs[h];
            foreach (var road in hub.Roads)
            {
                double from = double.NaN, last = 0;
                for (double u = road.A + 1; u < road.B - 1; u += .5)
                {
                    bool room = Enumerable.Range(-20, 41).Select(i => i / 20.0 * (road.Half - 1)).Any(v => Free(world, At(hub, road, u, v)));
                    if (!room) { if (double.IsNaN(from)) from = u; last = u; }
                    else if (!double.IsNaN(from)) { yield return Say(); from = double.NaN; }
                }
                if (!double.IsNaN(from)) yield return Say();

                Mistake Say()
                {
                    var band = road.Band(from - 1, last + 1, -road.Half, road.Half);
                    band = new(band.X0 + hub.X, band.Y0 + hub.Y, band.X1 + hub.X, band.Y1 + hub.Y);
                    var there = region.All.SelectMany(l => l.Sections).Where(s => s.Pieces.Any(p => p.Solids().Any(r => r.Overlaps(band))))
                        .SelectMany(s => s.Pieces.Where(p => p.Solids().Any(r => r.Overlaps(band))).Select(p => Catalog.Kind(p.Name) + (s.Order is { } o ? $" (line {o.Line})" : ""))).Distinct().ToArray();
                    return new(road.Line, FormattableString.Invariant($"{road.Name} in {hub.Name} has no room for a car from {from:0.#} to {last:0.#}{(there.Length > 0 ? $": in the way: {string.Join(", ", there)}" : "")}"));
                }
            }
        }
    }

    static Vector2 At(Plan hub, Road road, double u, double v) { var (x, y) = road.At(u, v); return new((float)(x + hub.X), (float)(y + hub.Y)); }
    static bool Free(World world, Vector2 p) => world.GroundAt(p).Surface == Surface.Road && world.PushOut(p, .85f) == Vector2.Zero;

    /// <summary>Roads that a car can't get to from the first one.</summary>
    public static IEnumerable<Mistake> Unreachable(Region region, World world)
    {
        // spread over the road, wherever half a car's width is free
        var seen = new HashSet<(int, int)>();
        var next = new Queue<(int, int)>();
        bool Try(int x, int y)
        {
            var p = new Vector2(x, y);
            if (world.GroundAt(p).Surface != Surface.Road || world.PushOut(p, .8f) != Vector2.Zero || !seen.Add((x, y))) return false;
            next.Enqueue((x, y));
            return true;
        }
        IEnumerable<(int, int)> Across(Plan hub, Road road, double u) => Enumerable.Range(-4, 9).Select(i => At(hub, road, u, i / 4.0 * (road.Half - 1))).Select(p => ((int)MathF.Round(p.X), (int)MathF.Round(p.Y)));
        var (first, start) = (region.Plan.Hubs[0], region.Plan.Hubs[0].Roads[0]);
        for (double u = start.A + 1; u < start.B && !Across(first, start, u).Any(c => Try(c.Item1, c.Item2)); u++) { }
        while (next.TryDequeue(out var c))
        {
            Try(c.Item1 + 1, c.Item2);
            Try(c.Item1 - 1, c.Item2);
            Try(c.Item1, c.Item2 + 1);
            Try(c.Item1, c.Item2 - 1);
        }
        foreach (var hub in region.Plan.Hubs)
        {
            var lost = hub.Roads.Where(r => !Enumerable.Range(0, (int)(r.B - r.A)).Any(i => Across(hub, r, r.A + i + .5).Any(seen.Contains))).ToList();
            if (lost.Count == hub.Roads.Count) yield return new(hub.Line, $"no road leads from {first.Name} to {hub.Name}");
            else foreach (var r in lost) yield return new(r.Line, $"{r.Name} in {hub.Name} joins no road that leads to {first.Name}'s {start.Name}");
        }
    }

    /// <summary>Drives every freeway both ways in both lanes, faster than the car can go.</summary>
    public static IEnumerable<Mistake> Drive(Region region, World world, CarValues values, Handling handling)
    {
        foreach (var f in region.Freeways)
            foreach (bool forward in new[] { true, false })
            {
                var trouble = new[] { 1, 0 }.Select(lane => Drive(region, world, values, handling, f, forward, lane)).FirstOrDefault(t => t != null);
                if (trouble != null) { yield return new(f.Plan.Line, trouble); break; }
            }
    }

    static string? Drive(Region region, World world, CarValues values, Handling handling, Freeway f, bool forward, int lane)
    {
        var tour = new Tour(region, forward, lane, f);
        var watched = new Watched(world);
        var car = new Car(values, watched, handling);
        var leg = tour.Legs[0];
        tour.Begin(0);
        car.Place(tour.Path[0], tour.Heading(0));
        string who = $"a car on {f.Plan.Name} toward {(forward ? f.Plan.To : f.Plan.From).Hub.Name}, in the {(lane == 1 ? "outer" : "inner")} lane,";
        for (float time = 0; tour.At < leg.To; time += 1 / 60f)
        {
            car.Advance(tour.Follow(car.State, Fast), 1 / 60f);
            if (watched.Trouble != null) return $"{who} {watched.Trouble}";
            if (time > 30 + f.Line.Length / 10) return $"{who} doesn't get past {car.State.InWorld.X:0},{car.State.InWorld.Y:0}";
        }
        return null;
    }

    /// <summary>The world, which notes the first thing that goes wrong.</summary>
    public sealed class Watched(World world) : IWorld
    {
        public string? Trouble;
        public Vector2 PushOut(Vector2 c, float r)
        {
            var push = world.PushOut(c, r);
            if (push != Vector2.Zero) Trouble ??= $"hits something at {c.X:0},{c.Y:0}";
            return push;
        }
        public (float Height, Surface Surface) GroundAt(Vector2 p)
        {
            var g = world.GroundAt(p);
            if (g.Surface != Surface.Road) Trouble ??= $"leaves the road at {p.X:0},{p.Y:0}";
            return g;
        }
    }
}
