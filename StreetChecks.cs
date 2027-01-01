using System.Numerics;
using CarPhysics;
using CityGen;
using Traffic;

namespace CityCelTest;

/// <summary>Whether the traffic can drive on the streets of a town as they are laid. CityChecks and the tests both ask here.</summary>
public static class StreetChecks
{
    static readonly CarKind Truck = CarKind.All.Single(k => k.Wide);

    /// <summary>A place where a delivery truck doesn't get through on a road that it uses. S: m along that link. Touched: the point of the truck that touches something, on the land.</summary>
    public readonly record struct Tight(Link Link, float S, string What, Vector2? Touched = null)
    {
        public Vector2 At => Link.At(S) is var p ? new((float)(Link.X + p.X), (float)(Link.Y + p.Y)) : default;
    }

    /// <summary>On its roads a delivery truck keeps its wheels on the asphalt, and touches neither parked cars nor anything at a corner, nor anything above.</summary>
    public static List<Tight> Tights(IEnumerable<Network> networks, World ground) => networks.Where(n => n.Links.Count > 0).SelectMany(n =>
    {
        var origin = Car.Near(new((float)n.Links[0].X, (float)n.Links[0].Y));
        var world = ground.From(origin);
        var before = n.Links.Where(l => l.Wide).SelectMany(l => l.Next.Select(o => (From: l, To: o))).ToLookup(p => p.To, p => p.From);
        return n.Links.Where(l => l.Wide).Select(l => (Link: l, World: world, Origin: origin, Before: before));
    }).AsParallel().AsOrdered().SelectMany(q =>
    {
        // the links before and after it matter only at its ends
        var l = q.Link;
        Vector2 from = new((float)(l.X - q.Origin.X), (float)(l.Y - q.Origin.Y));
        Link[] into = [.. q.Before[l].DefaultIfEmpty(l)], on = [.. l.Next.Where(o => o.Wide).DefaultIfEmpty(l)];
        return into.Select(b => Touches(q.World, from, l, b, on[0], 0, 4)).Append(Touches(q.World, from, l, into[0], on[0], 4, l.Length - 4)).Concat(on.Select(a => Touches(q.World, from, l, into[0], a, Math.Max(l.Length - 4, 0), l.Length))).OfType<Tight>().Distinct();
    }).ToList();

    static Tight? Touches(IWorld world, Vector2 from, Link l, Link b, Link a, float first, float last)
    {
        Vector3 At(float s) => s < 0 && b != l ? b.At(b.Length + s) : s > l.Length && a != l ? a.At(s - l.Length) : l.At(s);
        for (float s = first; s < Math.Min(last, l.Length); s += 1)
        {
            Vector3 front = At(s + Truck.Front), rear = At(s + Truck.Rear), along = Vector3.Normalize(front - rear), middle = rear - along * Truck.Rear;
            Vector2 ahead = Vector2.Normalize(new(along.X, along.Y)), left = new(-ahead.Y, ahead.X), at = from + new Vector2(middle.X, middle.Y);
            foreach (var w in Truck.Body.Wheels)
                if (world.GroundAt(at + ahead * w.X + left * w.Y, middle.Z + along.Z * w.X + .5f).Surface is not Surface.Road and var on) return new(l, s, $"drives over the {on.ToString().ToLowerInvariant()}");
            for (float x = Truck.Tail; x < Truck.Nose + .1f; x += Truck.Length / 6)
                foreach (int side in new[] { 1, -1 })
                    foreach (float z in new[] { .4f, 2.8f })
                        if (at + ahead * x + left * side * Truck.Half is var p && world.PushOut(p, .02f, middle.Z + along.Z * x + z) != default) return new(l, s, z < 1 ? "touches something" : "touches something above", p - from + new Vector2((float)l.X, (float)l.Y));
        }
        return null;
    }

    /// <summary>The same, each place told once, with what stands there and a way to lay the street that works. told: places that need no other word.</summary>
    public static List<Mistake> Trucks(Region region, RoadMap map, World ground, IReadOnlyList<Vector2>? told = null, CityChecks.Parts? open = null)
    {
        var found = new List<(Mistake What, Vector2 At)>();
        foreach (var t in Tights(CityChecks.Networks(map).Where(n => open?.Has(n) != false), ground))
        {
            open?.Wrong(t.Link.Network);
            var (at, net) = (t.At, t.Link.Network);
            if (found.Exists(f => Vector2.Distance(f.At, at) < 25) || told?.Any(p => Vector2.Distance(p, at) < 15) == true) continue;
            string way = t.Link.Next.FirstOrDefault(n => n.Road != t.Link.Road)?.Road is { } next ? $" that turns from {t.Link.Road} into {next}" : $" on {t.Link.Road}";
            string? better = null;
            if (net.Hub >= 0 && map.Plan(net.Hub) is var hub)
            {
                var crossings = new Crossings(hub);
                var near = hub.Roads.Where(r => r.Name == t.Link.Road).SelectMany(r => crossings[r].Select(c => (Road: r, c.U, c.Other, c.V)))
                    .Select(c => (Far: Vector2.Distance(On(hub, c.Road, c.U), at), Meeting: c)).Where(c => c.Far < 30).OrderBy(c => c.Far).Select(c => c.Meeting).FirstOrDefault();
                if (near.Road != null) better = Better(hub, near.Road, near.U, near.Other, near.V);
            }
            found.Add((new(CityChecks.LineOf(map, net, t.Link.Road), $"a delivery truck{way} {t.What} {CityChecks.Place(map, net, t.Touched ?? at)}{(t.Touched is { } p ? There(region, p) : "")}{(better == null ? ": give it more room there" : $": let that end come another way, {better}")}"), at));
        }
        return found.ConvertAll(f => f.What);
    }

    /// <summary>The piece whose solid part is at a point, and the lot it belongs to, as "lot" lines take it.</summary>
    static string There(Region region, Vector2 at)
    {
        var (s, piece) = region.All.SelectMany(l => l.Sections).SelectMany(s => s.Pieces.Select(p => (Section: s, Piece: p))).FirstOrDefault(q => Math.Abs(q.Piece.X - at.X) < 60 && Math.Abs(q.Piece.Y - at.Y) < 60 && q.Piece.Solids().Any(r => r.Grow(.1).Contains(at.X, at.Y)));
        if (piece == null) return "";
        string lot = s.On is var (road, side) ? FormattableString.Invariant($" of {road.Name} at {s.Landmark?.At ?? (s.Along.From + s.Along.To) / 2:0.#} {CityBuilder.SideName(road, side)}") : "";
        return $", the {Catalog.Kind(piece.Name)}{lot}";
    }

    static Vector2 On(Plan hub, Road r, double u) => r.At(u, 0) is var (x, y) ? new((float)(x + hub.X), (float)(y + hub.Y)) : default;

    /// <summary>Streets that two cars can use and that don't have lanes both ways: they would stand empty.</summary>
    public static IEnumerable<Mistake> Empty(RoadMap map)
    {
        for (int h = 0; h < map.Hubs; h++)
        {
            var (hub, net) = (map.Plan(h), map.Hub(h));
            foreach (var (name, line) in hub.Roads.Where(r => r.Class is not ("alley" or "narrow")).Select(r => (r.Name, r.Line)).Concat(hub.Decks.Select(d => (d.Name, d.Line))))
            {
                var ways = net.Links.Where(l => l.Kind == LinkKind.Lane && l.Road == name).Select(l => l.Way(l.Length / 2) is var w && w.X + w.Y > 0).Distinct().Count();
                if (ways < 2) yield return new(line, $"{name} in {hub.Name} has {(ways == 0 ? "no traffic" : "traffic only one way")}, since cars can't go on from its end: lead it on to another street, or on into the open, 25 m or more past its last crossing");
            }
        }
    }

    /// <summary>Lanes of streets with a corner for which traffic brakes though the road is free, each street once.</summary>
    public static IEnumerable<Mistake> Slow(RoadMap map) => Enumerable.Range(0, map.Hubs).Select(map.Hub).SelectMany(n => n.Links).Where(l => l.Kind == LinkKind.Lane && l.Fastest < .8f * 30 / 3.6f && map.Plan(l.Network.Hub).Roads.Exists(r => r.Name == l.Road && r.Class == "street"))
        .GroupBy(l => (l.Network, l.Road)).Select(g => g.MinBy(l => l.Fastest)!).Select(l => l.At(l.Length / 2) is var p ? new Mistake(CityChecks.LineOf(map, l.Network, l.Road),
            $"the lane of {l.Road} has a corner for which traffic slows down to {l.Fastest * 3.6f:0} km/h, {CityChecks.Place(map, l.Network, new((float)(l.X + p.X), (float)(l.Y + p.Y)))}: make the bend there wider") : null!);

    /// <summary>Traffic lights closer together on one road than this, in meters, stop a driver again and again. A town may have them, so they are no mistake.</summary>
    public const double Lights = 60;
    public static IEnumerable<Mistake> CloseLights(Plan hub)
    {
        var crossings = new Crossings(hub);
        foreach (var r in hub.Roads)
        {
            var lit = new List<(double U, string Name)>();
            foreach (var c in crossings[r])
                if (Crossings.Lit(r, c.Other) && !lit.Exists(l => Math.Abs(l.U - c.U) < 4)) lit.Add((c.U, c.Other.Name));
            foreach (var (a, b) in lit.Zip(lit.Skip(1)))
                if (b.U - a.U < Lights && r.At(a.U, 0) is var (x, y)) yield return new(r.Line, FormattableString.Invariant($"{r.Name} has traffic lights at {a.Name} and {b.Name}, only {b.U - a.U:0} m apart, near {x:0},{y:0}: {Lights:0} m or more is better"));
        }
    }

    /// <summary>What would work is added to those mistakes that say that two streets meet at too sharp an angle.</summary>
    public static IEnumerable<Mistake> WithBetter(IReadOnlyList<Mistake> known, Plan hub, Crossings crossings)
    {
        foreach (var m in known)
            yield return crossings.Wrong.Find(w => w.Why == m.Message && w.Road.Line == m.Line) is { Road: { } road } w && !Crossings.Apart(road, w.Other) && Better(hub, road, w.U, w.Other, w.V) is { } better ? m with { Message = $"{m.Message}, {better}" } : m;
    }

    /// <summary>
    /// Another way for the end of a street to come to a crossing, as close to its own as one can be on which cars and trucks get through. It is tried on the two streets alone, without the rest of the town.
    /// Null when the two have no trouble alone, when neither ends there, or when nothing helps.
    /// </summary>
    static string? Better(Plan hub, Road r, double u, Road o, double v)
    {
        const double reach = 150, near = 45;
        bool Ends(Road road, double at) => at < road.A + 1 || at > road.B - 1;
        // of two that end there the later one moves
        if (!Ends(r, u) || Ends(o, v) && hub.Roads.IndexOf(o) > hub.Roads.IndexOf(r)) (r, u, o, v) = (o, v, r, u);
        if (!Ends(r, u) || r.Class is "alley" or "narrow") return null;
        var end = r.At(u, 0);
        int back = u > r.B - 1 ? -1 : 1;
        double turnAt = r.Rank == 0 ? 35 : 25;
        if (r.B - r.A < near + 10) return null;
        // both only near the crossing, with the end of the street last
        List<(double X, double Y)> Cut(Road road, double from, double to) =>
            [road.At(from, 0), .. road.Points.Where(p => road.Locate(p.X, p.Y, out double at, out _) && at > Math.Min(from, to) + 5 && at < Math.Max(from, to) - 5).OrderBy(p => road.Locate(p.X, p.Y, out double at, out _) ? at * Math.Sign(to - from) : 0), road.At(to, 0)];
        double far = back < 0 ? Math.Max(r.A, u - reach) : Math.Min(r.B, u + reach);
        var (side, other) = (Cut(r, far, back < 0 ? r.B : r.A), Cut(o, Math.Max(o.A, v - reach), Math.Min(o.B, v + reach)));
        if (Works(side)) return null;
        var before = r.At(u + back * turnAt, 0);
        double way = Math.Atan2(before.Y - end.Y, before.X - end.X), length = Math.Sqrt((before.X - end.X) * (before.X - end.X) + (before.Y - end.Y) * (before.Y - end.Y));
        var kept = side.SkipLast(1).Where((p, i) => i == 0 || Math.Sqrt((p.X - end.X) * (p.X - end.X) + (p.Y - end.Y) * (p.Y - end.Y)) > near).ToList();
        foreach (int turn in Enumerable.Range(1, 10).SelectMany(i => new[] { i * 5, -i * 5 }))
        {
            double a = way + turn * Math.PI / 180;
            (double X, double Y) by = (Math.Round(end.X + Math.Cos(a) * length), Math.Round(end.Y + Math.Sin(a) * length));
            if (hub.Roads.Exists(q => q != r && q != o && q.Locate(by.X, by.Y, out _, out double off) && Math.Abs(off) < q.Half + q.Walk + r.Half + r.Walk)) continue;
            if (Works([.. kept, by, end])) return FormattableString.Invariant($"for example with {by.X:0},{by.Y:0} as the point of {r.Name} next to {Math.Round(end.X, 1) + 0.0},{Math.Round(end.Y, 1) + 0.0}");
        }
        return null;

        bool Works(List<(double X, double Y)> line)
        {
            static string Line(IEnumerable<(double X, double Y)> p) => string.Join(" -> ", p.Select(q => FormattableString.Invariant($"{q.X:0.##},{q.Y:0.##}")));
            string plan = $"hub A A at 0,0\nroad {o.Name} {o.Class} {Line(other)}\nroad {r.Name} {r.Class} {Line(line)}\n", ends = "";
            // cars come and go at the ends that were cut
            var roads = RegionPlan.Parse(plan).Hubs[0].Roads;
            foreach (var road in roads)
                foreach (int e in new[] { 1, -1 })
                {
                    double u = e > 0 ? road.B : road.A;
                    if (road.Class is not ("main" or "avenue" or "street") || road.At(u, 0) is var (x, y) && Math.Abs(x - end.X) + Math.Abs(y - end.Y) < 20) continue;
                    var (on, side) = (road.Name, e > 0 ? road.Ways.Plus : road.Ways.Minus);
                    if (road.Class == "avenue")
                    {
                        // a road out begins only at a main road
                        var way = road.Way(u);
                        plan += $"road {on = $"Out{ends.Length}"} main {Line([road.At(u, 0), (x + way.X * e * 60, y + way.Y * e * 60)])}\n";
                        side = RegionPlan.Parse(plan).Hubs[0].Roads[^1] is { Course: not null } ? "ahead" : way.X * e > .5 ? "east" : way.X * e < -.5 ? "west" : way.Y * e > 0 ? "north" : "south";
                    }
                    ends += $"freeway F{ends.Length} f A.{on} {side} -> Z.P{ends.Length} west\n";
                }
            string others = "hub Z Z at 9000,0\n" + string.Concat(ends.Split('\n').Where(l => l != "").Select((l, i) => $"road {l.Split(' ')[^2][2..]} main 0,{i * 60} -> 100,{i * 60}\n"));
            if (PlanCheck.Town("A", plan + others + ends, null, out var alone).Count > 0 || alone == null) return false;
            var (world, map) = (new World(alone), new RoadMap(alone));
            bool Close(Vector2 p) => Vector2.Distance(p, new((float)end.X, (float)end.Y)) < 60;
            if (roads.TrueForAll(q => q.Class is "main" or "avenue" or "street") && !roads.TrueForAll(q => map.Hub(0).Links.Exists(l => l.Wide && l.Road == q.Name))) return false;
            return map.Hub(0).TooClose.Count == 0 && !CityChecks.Jumps(alone, map).Any(j => Close(j.At)) && !Tights([map.Hub(0)], world).Exists(t => Close(t.At));
        }
    }
}
