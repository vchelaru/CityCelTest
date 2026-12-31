using System.Numerics;
using CarPhysics;
using CityGen;
using Traffic;

namespace CityCelTest;

/// <summary>What only shows when the finished city is looked at or driven: "citycli check" and the tests both ask here.</summary>
public static class CityChecks
{
    const float Fast = 110 / 3.6f;

    public static List<Mistake> Run(Region region, CarValues values, Handling handling)
    {
        var world = new World(region);
        var found = Dropped(region).Concat(Faceless(region)).Concat(OffLevel(region.Plan)).Concat(Lifted(region.Plan)).Concat(Raised(region.Plan)).Concat(Buried(region)).Concat(Reaching(region)).Concat(Blocked(region, world)).Concat(CloseCrossings(region)).ToList();
        // a road that is closed off is most often one that is blocked, and that says more
        if (found.Count == 0) found.AddRange(Unreachable(region, world));
        found.AddRange(Escapes(region, world));
        found.AddRange(Drive(region, world, values, handling));
        return found.OrderBy(m => m.Line).ToList();
    }

    /// <summary>What the plan asks for on a road over the land. The city loads without it.</summary>
    public static IEnumerable<Mistake> Dropped(Region region) => region.Dropped;

    /// <summary>Buildings whose front is not on a sidewalk.</summary>
    public static IEnumerable<Mistake> Faceless(Region region)
    {
        for (int h = 0; h < region.Hubs.Count; h++)
        {
            var hub = region.Plan.Hubs[h];
            var walks = region.Hubs[h].Lands("walk").ToList();
            var bad = new List<(string Type, Written Line, Piece Piece)>();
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

    /// <summary>Streets that run past the ground that land.txt makes level for their town.</summary>
    public static IEnumerable<Mistake> OffLevel(RegionPlan plan)
    {
        foreach (var hub in plan.Hubs)
        {
            if (plan.Land?.Town(hub.Name)?.Level is not { } land) continue;
            // as the plan and the town line count
            var level = new Rect(land.X0 - hub.X, land.Y0 - hub.Y, land.X1 - hub.X, land.Y1 - hub.Y);
            foreach (var road in hub.Roads)
            {
                var needs = road.Band(road.A, road.B, -road.Half - road.Walk, road.Half + road.Walk);
                var (far, way) = new[] { (needs.X1 - level.X1, "east"), (level.X0 - needs.X0, "west"), (needs.Y1 - level.Y1, "north"), (level.Y0 - needs.Y0, "south") }.Max();
                if (far > .05) yield return new(road.Line, FormattableString.Invariant($"{road.Name} runs {far:0.#} m past the level ground of {hub.Name} in the {way}. Shorten it, or make that ground larger in the line 'town {hub.Name}' of land.txt: it goes from {level.X0:0.#},{level.Y0:0.#} to {level.X1:0.#},{level.Y1:0.#}, and this street needs {needs.X0:0.#},{needs.Y0:0.#} to {needs.X1:0.#},{needs.Y1:0.#}"));
            }
        }
    }

    /// <summary>Rivers that the slope around a town lifts: there the ground 10 or 15 m from the water lies lower than it. A river finds its bed on the land with the towns on it.</summary>
    public static IEnumerable<Mistake> Lifted(RegionPlan plan)
    {
        if (plan.Land?.Land is not { } land) yield break;
        // also the farms, which are no town of the plan
        foreach (var town in land.Towns)
        {
            double Far(Spot p) => new Spot(Math.Max(Math.Max(town.Level.X0 - p.X, p.X - town.Level.X1), 0), Math.Max(Math.Max(town.Level.Y0 - p.Y, p.Y - town.Level.Y1), 0)).Length;
            foreach (var river in land.Streams)
            {
                var near = Enumerable.Range(1, Math.Max(river.Points.Length - 2, 0)).Where(i => Far(river.Points[i].At) < town.Slope).ToList();
                if (near.Count == 0) continue;
                var (over, worst) = near.Select(i => (Over(land, river, i), river.Points[i].At)).MaxBy(o => o.Item1);
                if (over > .5) yield return new(plan.Hubs.FirstOrDefault(h => h.Name == town.Name)?.Line ?? 0, FormattableString.Invariant($"the river {river.Name} stands {over:0.0} m over the ground beside it at {worst.X - town.At.X:0},{worst.Y - town.At.Y:0} in {town.Name}: the slope around the town lifts it. End the slope before the river, with slope={Math.Floor(near.Min(i => Far(river.Points[i].At) - river.Points[i].Half)):0} or less in the line 'town {town.Name}' of land.txt, or move the level ground away from it"));
            }
        }
    }

    /// <summary>How far the water of a river stands over the ground 10 or 15 m from it, on the lower side.</summary>
    static double Over(Land land, Land.Stream river, int i)
    {
        var (at, level, half) = river.Points[i];
        var way = (river.Points[i + 1].At - river.Points[i - 1].At).Unit;
        return new[] { -10, -15, 10, 15 }.Max(off => at + new Spot(-way.Y, way.X) * (off + Math.Sign(off) * half) is var p && land.Shaped(p.X, p.Y) is { Bank: > 5 } ground ? level - ground.Z : 0);
    }

    /// <summary>Rivers that stand over the ground on one side of them, anywhere along their way. Not where one ends: there it has the level of the water that it runs into.</summary>
    public static IEnumerable<Mistake> Raised(RegionPlan plan)
    {
        if (plan.Land?.Land is not { } land) yield break;
        const int end = 5;
        foreach (var river in land.Streams)
        {
            var high = Enumerable.Range(1, Math.Max(river.Points.Length - 1 - end, 0)).Select(i => (Over: Over(land, river, i), river.Points[i].At)).Where(o => o.Over > .7).ToList();
            if (high.Count == 0) continue;
            var (over, worst) = high.MaxBy(o => o.Over);
            yield return new(0, FormattableString.Invariant($"the river {river.Name} stands up to {over:0.0} m over the ground beside it, most at {worst.X:0},{worst.Y:0} of the land, and in {high.Count} places 8 m apart: Land.Lower should have led it lower"));
        }
    }

    /// <summary>Roads out of an open town that begin inside its ground, a rectangle around all of its streets: its fields lie over them there.</summary>
    public static IEnumerable<Mistake> Buried(Region region)
    {
        const double edge = 12;                                                      // the short piece at the town reaches about as far as its ground
        foreach (var f in region.Freeways)
            foreach (var (e, from) in new[] { (f.Plan.From, true), (f.Plan.To, false) })
            {
                if (!region.Plan.Open(e.Hub)) continue;
                var ground = region.Hubs[region.Plan.Hubs.IndexOf(e.Hub)].Bounds.Grow(-1);
                double s = 0;
                while (s < f.Line.Length && f.Line.At(from ? s : f.Line.Length - s) is var (x, y) && ground.Contains(x, y)) s++;
                if (s > edge) yield return new(f.Plan.Line, FormattableString.Invariant($"{f.Plan.Name} runs {s:0} m over the ground of {e.Hub.Name}, which covers it: lead {e.Road.Name} on to the edge of the town, {s:0} m farther"));
            }
    }

    /// <summary>What "stands" in land.txt with a part of it on a road or in a town. The city loads with it, and a car hits it.</summary>
    public static IEnumerable<Mistake> Reaching(Region region)
    {
        foreach (var s in region.Stands)
        {
            string title = FormattableString.Invariant($"{s.What} at {s.At.X:0},{s.At.Y:0}");
            // around the edges of all that is solid, every meter or closer
            var edges = region.Land.Sections.Where(l => l.Title == title).SelectMany(l => l.Pieces).SelectMany(p => p.Solids()).SelectMany(p => p.Corners is var c ? Enumerable.Range(0, 4).SelectMany(i =>
            {
                var (a, b) = (new Spot(c[i].X, c[i].Y), new Spot(c[(i + 1) % 4].X, c[(i + 1) % 4].Y));
                int n = (int)Math.Ceiling((b - a).Length);
                return Enumerable.Range(0, n).Select(k => a + (b - a) * ((double)k / n));
            }) : []).ToArray();
            var into = region.Freeways.Where(f => Array.Exists(edges, e => f.Line.Distance(e.X, e.Y, f.Half) < f.Half)).Select(f => f.Plan.Name)
                .Concat(region.Hubs.Zip(region.Plan.Hubs).Where(h => Array.Exists(edges, e => h.First.Bounds.Contains(e.X, e.Y))).Select(h => h.Second.Name)).ToArray();
            if (into.Length > 0) yield return new(new(s.Line, "land.txt"), $"the {title} reaches into {string.Join(" and ", into)}: {(s.Road == "" ? $"move it away, or let the tool find the place with stands {s.What} on <road> at <m> <left|right>" : $"choose another place along {s.Road}, or its other side")}");
        }
    }

    /// <summary>Crossings so close together that traffic has no lanes between them.</summary>
    public static IEnumerable<Mistake> CloseCrossings(Region region)
    {
        var map = new RoadMap(region);
        for (int h = 0; h < map.Hubs; h++)
            foreach (var (road, first, second, apart, least) in map.Hub(h).TooClose)
                yield return new(road.Line, FormattableString.Invariant($"{first} and {second} meet {road.Name} in {region.Plan.Hubs[h].Name} {apart:0.#} m apart, and traffic has no room between them: put them {Math.Ceiling(least):0} m apart or more"));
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
                    var band = road.Plots(from - 1, last + 1, -road.Half, road.Half).Select(b => b.Moved(hub.X, hub.Y)).ToArray();
                    bool On(Piece p) => p.Solids().Any(r => band.Any(b => r.Overlaps(b)));
                    var there = region.All.SelectMany(l => l.Sections).Where(s => s.Pieces.Any(On))
                        .SelectMany(s => s.Pieces.Where(On).Select(p => Catalog.Kind(p.Name) + (s.Order is { } o ? $" (line {o.Line})" : ""))).Distinct().ToArray();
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
            float over = world.StreetAt(p) + 1;                                          // in a tunnel, not on the hill
            if (world.GroundAt(p, over).Surface != Surface.Road || world.PushOut(p, .8f, over) != Vector2.Zero || !seen.Add((x, y))) return false;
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

    /// <summary>
    /// Gaps through which a car gets out of a town or off a freeway. Out of a town means that it reaches the invisible wall behind the last trees. Every spot that a car can get to from the roads
    /// is tried, over grass too, so this finds a gap wherever it is. Each is told once, where the car leaves the town's sidewalks.
    /// </summary>
    public static IEnumerable<Mistake> Escapes(Region region, World world)
    {
        const float half = .7f;                                                          // of a small car
        foreach (var f in region.Freeways.Where(f => f.Over == null))                   // on a land a car may leave the road
            for (double s = .5; s < f.Line.Length; s++)
                if (new[] { -1, 1 }.Any(side => f.Line.At(s, side * (f.RailAt(s) - .2)) is var (x, y) && world.PushOut(new((float)x, (float)y), half) == Vector2.Zero))
                {
                    yield return new(f.Plan.Line, $"a car can leave {f.Plan.Name} through its rail, {s:0} m from {f.Plan.From.Hub.Name}");
                    break;
                }
        for (int h = 0; h < region.Plan.Hubs.Count; h++)
        {
            var hub = region.Plan.Hubs[h];
            if (region.Plan.Open(hub) || !region.Plan.Freeways.Exists(f => f.From.Hub == hub || f.To.Hub == hub)) continue;
            var end = TownEdge.End(region.Hubs[h]);
            int x0 = (int)Math.Ceiling(end.X0), y0 = (int)Math.Ceiling(end.Y0), nx = (int)end.X1 - x0 + 1, ny = (int)end.Y1 - y0 + 1;
            var from = new int[nx * ny];                                                 // where a car came from, plus 2. 0: not seen, 1: a road
            var next = new Queue<int>();
            Vector2 Spot(int i) => new(x0 + i % nx, y0 + i / nx);
            foreach (var road in hub.Roads)
                for (double u = road.A + 1; u < road.B; u++)
                {
                    var p = At(hub, road, u, 0);
                    int i = ((int)MathF.Round(p.Y) - y0) * nx + (int)MathF.Round(p.X) - x0;
                    if (from[i] == 0 && Free(world, Spot(i))) { from[i] = 1; next.Enqueue(i); }
                }
            var gaps = new List<Vector2>();
            while (next.TryDequeue(out int i))
            {
                var p = Spot(i);
                bool atEnd = p.X - end.X0 < 1.8 || end.X1 - p.X < 1.8 || p.Y - end.Y0 < 1.8 || end.Y1 - p.Y < 1.8;
                if (atEnd)
                {
                    // on a freeway it is meant to go on
                    if (region.Freeways.Any(f => f.Line.Locate(p.X, p.Y, out double s, out double off) && Math.Abs(off) < f.RailAt(s))) continue;
                    int k = i;
                    while (from[k] > 1 && world.GroundAt(Spot(k)).Surface == Surface.Grass) k = from[k] - 2;
                    if (!gaps.Exists(g => Vector2.Distance(g, Spot(k)) < 15)) gaps.Add(Spot(k));
                    continue;
                }
                if (region.Freeways.Any(f => f.Over != null && f.Line.Locate(p.X, p.Y, out double s, out double off) && Math.Abs(off) < f.RailAt(s) + 2.5)) continue;      // out of the town
                foreach (int k in new[] { i - 1, i + 1, i - nx, i + nx })
                    if (from[k] == 0 && world.PushOut(Spot(k), half) == Vector2.Zero) { from[k] = i + 2; next.Enqueue(k); }
            }
            if (gaps.Count > 0) yield return new(hub.Line, $"a car can leave {hub.Name} over open ground, from {string.Join(" and ", gaps.Select(g => FormattableString.Invariant($"{g.X - hub.X:0},{g.Y - hub.Y:0}")))}");
        }
    }

    /// <summary>Drives every freeway both ways in both lanes, faster than the car can go.</summary>
    public static IEnumerable<Mistake> Drive(Region region, World world, CarValues values, Handling handling)
    {
        // the inner lane is the only one of some roads
        return region.Freeways.SelectMany(f => new[] { true, false }.SelectMany(forward => (f.Lanes == 1 ? new[] { 0 } : new[] { 1, 0 }).Select(lane => (Freeway: f, Forward: forward, Lane: lane)))).AsParallel().AsOrdered()
            .Select(d => (d.Freeway, Trouble: Drive(region, world, values, handling, d.Freeway, d.Forward, d.Lane))).Where(d => d.Trouble != null).ToList()
            .DistinctBy(d => d.Freeway).Select(d => new Mistake(d.Freeway.Plan.Line, d.Trouble!));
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
            car.Advance(tour.Follow(car.State, f.Over == null ? Fast : tour.Fast(f.Narrow ? 25 : Fast)), 1 / 60f);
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
        public Vector2 PushOut(Vector2 c, float r, float height)
        {
            var push = world.PushOut(c, r, height);
            if (push != Vector2.Zero) Trouble ??= $"hits something at {c.X:0},{c.Y:0}";
            return push;
        }
        public (float Height, Surface Surface) GroundAt(Vector2 p) => GroundAt(p, float.MaxValue) is var g ? (g.Height, g.Surface) : default;
        public GroundPoint GroundAt(Vector2 p, float below)
        {
            var g = world.GroundAt(p, below);
            if (g.Surface != Surface.Road) Trouble ??= $"leaves the road at {p.X:0},{p.Y:0}";
            return g;
        }
    }
}
