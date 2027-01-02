using System.Numerics;
using CarPhysics;
using CityGen;
using Traffic;

namespace CityCelTest;

/// <summary>What only shows when the finished city is looked at or driven: "citycli check" and the tests both ask here.</summary>
public static class CityChecks
{
    const float Fast = 110 / 3.6f;

    /// <summary>driven: roads that need no drive. known: parts of the city in which nothing was wrong, as they are now. What is said is the same with them and without.</summary>
    public static List<Mistake> Run(Region region, CarValues values, Handling handling, IDriven? driven = null, IKnown? known = null)
    {
        var world = Took.Of("world", () => new World(region));
        var map = new RoadMap(region);
        var roads = Task.Run(() => Took.Of("roads known", () => Open(region, driven)));                        // needs no ground, so it begins at once
        Took.Of("networks", () => Networks(map).Count());                         // makes them, before several checks ask for them at once
        var open = Took.Of("parts known", () => known?.Open(map)) ?? new Parts(region);
        Took.Of("land made", () => world.Make(Middles(region.Freeways.Where((f, i) => open.Roads[i] || roads.GetAwaiter().GetResult().Contains(f)))));
        // none needs another, so all go at once
        Task<List<Mistake>> Ask(Func<IEnumerable<Mistake>> check, [System.Runtime.CompilerServices.CallerArgumentExpression(nameof(check))] string what = "") => Task.Run(() => Took.Of(what[6..].Split('(')[0], () => check().ToList()));
        IEnumerable<Mistake> OfLand(Func<IEnumerable<Mistake>> check)
        {
            var wrong = open.Land ? check().ToList() : [];
            if (wrong.Count > 0) open.LandWrong();
            return wrong;
        }
        var first = new[] { Ask(() => Dropped(region)), Ask(() => RailCheck.Run(region)), Ask(() => Faceless(region, open)), Ask(() => OffLevel(region.Plan)), Ask(() => Lifted(region.Plan)), Ask(() => Raised(region.Plan)), Ask(() => Buried(region)), Ask(() => Blocked(region, world, open)), Ask(() => Standing(region, map, world, open)), Ask(() => CloseCrossings(map)),
            Ask(() => CutOff(map)), Ask(() => StreetChecks.Slow(map)), Ask(() => StreetChecks.Trucks(region, map, world, null, open)), Ask(() => OnRoads(region)), Ask(() => OfLand(() => OverNothing(region))), Ask(() => OfLand(() => ShortRows(region))), Ask(() => OfLand(() => Banks(region))), Ask(() => Jumps(region, map, open).ToList() is var jumps ? jumps.Select(j => j.What).Concat(Uneven(region, map, world, jumps.ConvertAll(j => j.At), open)) : []) };
        Task<List<Mistake>> unreachable = Ask(() => Joined(region, world, open) ? [] : Unreachable(region, world)), escapes = Ask(() => Escapes(region, world, open)), drive = Ask(() => Drive(region, world, values, handling, driven, roads.GetAwaiter().GetResult()));
        var found = first.SelectMany(t => t.GetAwaiter().GetResult()).ToList();
        // a road that is closed off is most often one that is blocked, and that says more
        var closed = unreachable.GetAwaiter().GetResult();
        if (found.Count == 0) found.AddRange(closed);
        found.AddRange(Took.Of("Empty", () => StreetChecks.Empty(map).ToList()));
        found.AddRange(escapes.GetAwaiter().GetResult());
        known?.Keep(open);
        found.AddRange(drive.GetAwaiter().GetResult());
        return found.OrderBy(m => m.Line).ToList();
    }

    /// <summary>Which parts of the city were without a mistake when they were as they are now.</summary>
    public interface IKnown
    {
        Parts Open(RoadMap map);
        /// <summary>Notes those that were looked at now and had nothing wrong.</summary>
        void Keep(Parts looked);
    }

    /// <summary>The parts of a city that are looked at: its towns and the roads between them, each with its lanes, and the land. What was wrong in one is noted before anything that says the same twice is left out.</summary>
    public sealed class Parts(bool land, bool[] hubs, bool[] roads)
    {
        public Parts(Region region) : this(true, [.. region.Hubs.Select(_ => true)], [.. region.Freeways.Select(_ => true)]) { }
        public readonly bool Land = land;
        public readonly bool[] Hubs = hubs, Roads = roads, WrongHubs = new bool[hubs.Length], WrongRoads = new bool[roads.Length];
        public bool WrongLand { get; private set; }
        public void LandWrong() => WrongLand = true;
        internal bool Has(Network n) => n.Hub >= 0 ? Hubs[n.Hub] : Roads[n.Freeway];
        internal void Wrong(Network n) => (n.Hub >= 0 ? WrongHubs : WrongRoads)[n.Hub >= 0 ? n.Hub : n.Freeway] = true;
        internal void Wrong(Plan hub, Region region) => WrongHubs[region.Plan.Hubs.IndexOf(hub)] = true;
    }

    /// <summary>What shows when a town is looked at by itself, see PlanCheck.Town. Run finds all of it too. land: that of the whole plan, of which only the town lines count. known: what is wrong in its lines, to which this adds what would work.</summary>
    public static IReadOnlyList<Mistake> Town(Region alone, Land? land, IReadOnlyList<Mistake> known)
    {
        var (hub, crossings) = (alone.Plan.Hubs[0], new Crossings(alone.Plan.Hubs[0]));
        var (world, map) = (new World(alone), new RoadMap(alone));
        // where two streets can't meet as they do, all else that is wrong comes from that
        var told = crossings.Wrong.SelectMany(w => new[] { (w.Road, w.U), (Road: w.Other, U: w.V) }).SelectMany(e => Enumerable.Range(-5, 11).Select(i => e.U + i * 10).Where(u => u >= e.Road.A && u <= e.Road.B).Append(e.U).Select(u => At(hub, e.Road, u, 0))).ToList();
        var jumps = Jumps(alone, map).ToList();
        var close = CloseCrossings(map).ToList();
        bool apart = close.Count + told.Count > 0 || crossings.Short(hub).Any();
        var cut = CutOff(map).Concat(StreetChecks.Empty(map)).Select(m => apart ? m with { Message = m.Message + ". This may only come from the streets that don't join as they should" } : m);
        return PlanCheck.InOrder([.. StreetChecks.WithBetter(known, hub, crossings), .. Faceless(alone), .. OffLevel(alone.Plan, land), .. Blocked(alone, world), .. Standing(alone, map, world), .. close, .. cut, .. jumps.Where(j => !told.Exists(t => Vector2.Distance(t, j.At) < 15)).Select(j => j.What),
            .. Uneven(alone, map, world, [.. told, .. jumps.ConvertAll(j => j.At)]), .. StreetChecks.Slow(map), .. StreetChecks.Trucks(alone, map, world, told)]);
    }

    /// <summary>Places along all roads between the towns.</summary>
    static IEnumerable<Vector2> Middles(IEnumerable<Freeway> roads) => roads.SelectMany(f => Enumerable.Range(0, (int)(f.Line.Length / 8) + 1).Select(i => f.Line.At(i * 8) is var (x, y) ? new Vector2((float)x, (float)y) : default));

    /// <summary>What the plan asks for on a road over the land. The city loads without it.</summary>
    public static IEnumerable<Mistake> Dropped(Region region) => region.Dropped;

    /// <summary>Buildings whose front is not on a sidewalk.</summary>
    public static IEnumerable<Mistake> Faceless(Region region, Parts? open = null)
    {
        for (int h = 0; h < region.Hubs.Count; h++)
        {
            if (open?.Hubs[h] == false) continue;
            var hub = region.Plan.Hubs[h];
            var walks = region.Hubs[h].Lands("walk").ToList();
            var roads = region.Hubs[h].Lands("road").ToList();
            var bad = new List<(string Type, Written Line, Piece Piece)>();
            foreach (var s in region.Hubs[h].Sections)
                foreach (var p in s.Pieces.Where(p => Catalog.IsBuilding(p.Name)))
                {
                    // some roads have none, and people walk on their edge
                    var ways = s.On?.Road.Flush == true ? roads : walks;
                    double reach = Catalog.Kind(p.Name) switch { "shrine" => 16, "pagoda" => 21, "school" => 24, _ when s.Landmark != null => 5 + Catalog.OwnType(p.Name)?.Front ?? 5, _ => 5 + (s.On?.Road.Green ?? 0) };      // these stand behind a gate or a yard
                    bool OnWalk(double off) => Piece.Rotate(0, -off, p.Turn) is var (dx, dy) && ways.Exists(w => w.Contains(p.X + dx, p.Y + dy))
                        // some homes show the street a side, 3.7 or 4.3 m from their middle, and have their door in the garden
                        || Catalog.Kind(p.Name) == "home" && new[] { -1, 1 }.Any(k => Piece.Rotate(k * (Catalog.Width(p.Name) / 2 + off), 3.5, p.Turn) is var (hx, hy) && ways.Exists(w => w.Contains(p.X + hx, p.Y + hy)));
                    if (!OnWalk(reach) && !Enumerable.Range(4, (int)reach * 4 - 3).Any(i => OnWalk(i / 4.0))) bad.Add((Catalog.Kind(p.Name), s.Order?.Line ?? s.Landmark?.Line ?? hub.Line, p));     // an alley is narrower than that
                }
            if (bad.Count > 0) open?.Wrong(hub, region);
            foreach (var g in bad.GroupBy(b => b.Type))
            {
                var (_, line, p) = g.First();
                string why = Catalog.Own.Any(t => t.Name == g.Key) ? $". Make 'front' smaller in buildings/{g.Key}.txt" : "";
                yield return new(line, FormattableString.Invariant($"the {g.Key} at {p.X - hub.X:0},{p.Y - hub.Y:0} in {hub.Name} has no sidewalk within 5 m of its front{(g.Count() > 1 ? $", and so have {g.Count() - 1} more" : "")}{why}"));
            }
        }
    }

    /// <summary>Streets that run past the ground that land.txt makes level for their town.</summary>
    public static IEnumerable<Mistake> OffLevel(RegionPlan plan) => OffLevel(plan, plan.Land?.Land);

    static IEnumerable<Mistake> OffLevel(RegionPlan plan, Land? on)
    {
        foreach (var hub in plan.Hubs)
        {
            if (on?.Towns.Find(t => t.Name == hub.Name)?.Level is not { } land) continue;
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

    /// <summary>Crossings so close together that traffic has no lanes between them.</summary>
    public static IEnumerable<Mistake> CloseCrossings(RoadMap map)
    {
        for (int h = 0; h < map.Hubs; h++)
            foreach (var (road, first, second, least) in map.Hub(h).TooClose)
            {
                string[] places = [.. new[] { (first.Name, U: second.U - Math.Ceiling(least)), (second.Name, U: first.U + Math.Ceiling(least)) }.Where(p => p.U >= road.A && p.U <= road.B).Select(p => road.At(p.U, 0) is var (x, y) ? FormattableString.Invariant($"{p.Name} at {x:0.#},{y:0.#}") : "")];
                yield return new(road.Line, FormattableString.Invariant($"{first.Name} and {second.Name} meet {road.Name} in {map.Plan(h).Name} {second.U - first.U:0.#} m apart, and traffic has no room between them: put them {Math.Ceiling(least):0} m apart or more{(places.Length > 0 ? $", with {string.Join(" or ", places)}" : "")}"));
            }
    }

    /// <summary>
    /// Roads that traffic can't get to from the rest of their town, or can't get away from, without leaving it: such a car would drive over the land and back to get across town.
    /// One for each town. Looked at from every parking place and every road into the town, to every parking place and every road out. Of the two lanes of a freeway one is enough, since cars take the right one before they arrive.
    /// </summary>
    public static IEnumerable<Mistake> CutOff(RoadMap map)
    {
        for (int h = 0; h < map.Hubs; h++)
        {
            var (hub, town) = (map.Hub(h), map.Plan(h).Name);
            var lost = new HashSet<(string From, string To)>();
            foreach (var starts in hub.Spaces.Select(s => new[] { s.Out }).Concat(hub.Enter.GroupBy(e => e.Key.Freeway).Select(g => g.Select(e => e.Value).ToArray())))
            {
                var seen = new bool[hub.Links.Count];
                var open = new Stack<Link>(starts);
                foreach (var l in starts) seen[l.Number] = true;
                while (open.TryPop(out var l)) foreach (var o in l.Next) if (!seen[o.Number]) { seen[o.Number] = true; open.Push(o); }
                foreach (var s in hub.Spaces) if (!seen[s.In.Number]) lost.Add((starts[0].Road, s.In.Road));
                foreach (var g in hub.Links.Where(l => l.Leaves != null).GroupBy(l => l.Leaves!.Value.Freeway)) if (!g.Any(l => seen[l.Number])) lost.Add((starts[0].Road, g.First().Road));
            }
            if (lost.Count == 0) continue;
            // only the road that most others are cut off from: one place to turn around often mends all
            string road = lost.SelectMany(p => new[] { p.From, p.To }.Distinct()).GroupBy(r => r).MaxBy(g => g.Count())!.Key;
            static string Names(IEnumerable<string> all) => all.Order().ToList() is var n && n.Count > 3 ? $"{n[0]}, {n[1]} and {n.Count - 2} other roads" : n.Count == 1 ? n[0] : $"{string.Join(", ", n.SkipLast(1))} and {n[^1]}";
            var ways = new List<string>();
            if (lost.Where(p => p.To == road).Select(p => p.From).ToList() is { Count: > 0 } from) ways.Add($"from {Names(from)} to {road}");
            if (lost.Where(p => p.From == road && p.To != road).Select(p => p.To).ToList() is { Count: > 0 } to) ways.Add($"from {road} to {Names(to)}");
            yield return new(LineOf(map, hub, road), $"traffic can't get {string.Join(", nor ", ways)} without leaving {town}: lead a short street from {road} into the open, where cars turn around, or one that leads back into the town");
        }
    }

    internal static IEnumerable<Network> Networks(RoadMap map) => Enumerable.Range(0, map.Hubs).Select(map.Hub).Concat(Enumerable.Range(0, map.Freeways).Where(map.Joined).Select(map.Freeway));

    internal static Written LineOf(RoadMap map, Network net, string road)
    {
        if (net.Freeway >= 0) return map.Way(net.Freeway).Line;
        var hub = map.Plan(net.Hub);
        return hub.Roads.Find(r => r.Name == road)?.Line ?? hub.Decks.Find(d => d.Name == road)?.Line ?? hub.Line;
    }

    /// <summary>A place in the numbers that the plan of its town counts in, or those of the land.</summary>
    internal static string Place(RoadMap map, Network net, Vector2 at) => net.Hub < 0 ? FormattableString.Invariant($"at {at.X:0},{at.Y:0} of the land")
        : map.Plan(net.Hub) is var hub ? FormattableString.Invariant($"at {at.X - hub.X:0},{at.Y - hub.Y:0} in {hub.Name}") : "";

    /// <summary>Where a lane jumps or turns sharply on its way into the next one: a car twitches there. Most often a road over the land that begins lower or higher than its town. Each two roads are told once.</summary>
    public static IEnumerable<(Mistake What, Vector2 At)> Jumps(Region region, RoadMap map, Parts? open = null)
    {
        var told = new HashSet<(Written, Written)>();
        foreach (var l in Networks(map).Where(n => open?.Has(n) != false).SelectMany(n => n.Links))
            foreach (var o in l.Leaves is not { } gate ? l.Next : map.Joined(gate.Freeway) ? [map.Over(l)] : [])
            {
                Vector3 a = l.At(l.Length), b = o.At(0);
                double aside = Math.Sqrt(Math.Pow(l.X + a.X - o.X - b.X, 2) + Math.Pow(l.Y + a.Y - o.Y - b.Y, 2)), step = Math.Abs(a.Z - b.Z);
                float turn = MathF.Acos(Math.Clamp(Vector2.Dot(l.Way(l.Length), o.Way(0)), -1, 1)) * 180 / MathF.PI;
                // a line has a point every 2 m, which is 8 degrees in a hairpin or a street that bends. Nobody drives along the line at an open end, see Link.Around
                bool bends = l.Network.Freeway >= 0 ? region.Freeways[l.Network.Freeway].Narrow : new[] { l, o }.Any(x => x.Network.Hub >= 0 && map.Plan(x.Network.Hub).Roads.Exists(r => r.Course != null));
                bool turns = !l.Around && !o.Around && turn > (bends ? 9 : 6);
                if (aside + step <= .05 && !turns) continue;
                open?.Wrong(l.Network);
                // the road over the land is what a change of land.txt moves
                var (road, other) = o.Network.Freeway >= 0 ? (o, l) : (l, o);
                var (line, second) = (LineOf(map, road.Network, road.Road), LineOf(map, other.Network, other.Road));
                if (!told.Add((line, second)) || line != second && !told.Add((second, line))) continue;
                var at = new Vector2((float)(l.X + a.X), (float)(l.Y + a.Y));
                string where = Place(map, other.Network, at);
                bool begins = road.Network.Freeway >= 0 && other.Network.Hub >= 0;
                double up = (road == l ? a.Z - b.Z : b.Z - a.Z) * 100;
                yield return (new(line, begins && step > .05
                    ? FormattableString.Invariant($"{road.Road} begins {Math.Abs(up):0} cm {(up < 0 ? "lower" : "higher")} than the street {other.Road}, {where}: in the line 'town {map.Plan(other.Network.Hub).Name}' of land.txt, make the level ground reach past there, or the slope around it longer with 'slope='")
                    : FormattableString.Invariant($"the lane of {road.Road} {(turns ? $"turns by {turn:0} degrees" : $"jumps by {(aside + step) * 100:0} cm")} where it meets {(line == second ? "its next piece" : other.Road)}, {where}: let the two meet in a straighter line and at one height")), at);
            }
    }

    /// <summary>Lanes on which a car doesn't stand on the asphalt, at the height where the player's car would, or where something solid is in its way. Trucks are the widest. Each road is told once. told: places that need no other word.</summary>
    public static List<Mistake> Uneven(Region region, RoadMap map, World ground, IReadOnlyList<Vector2>? told = null, Parts? open = null)
    {
        return Networks(map).Where(n => n.Links.Count > 0 && open?.Has(n) != false).ToList().AsParallel().AsOrdered().SelectMany(Look).ToList();

        IEnumerable<Mistake> Look(Network net)
        {
            var origin = Car.Near(new((float)net.Links[0].X, (float)net.Links[0].Y));
            var world = ground.From(origin);
            // nobody drives along the line at an open end, see Link.Around
            var ends = net.Links.Where(l => l.Around).SelectMany(l => new[] { 0, l.Length }.Select(s => l.At(s) + new Vector3((float)(l.X - origin.X), (float)(l.Y - origin.Y), 0))).ToList();
            return net.Links.GroupBy(l => l.Road).Select(road => road.SelectMany(l => Along(l)).FirstOrDefault()).OfType<Mistake>().ToList();

            IEnumerable<Mistake> Along(Link l)
            {
                if (l.Around) yield break;
                for (float s = 0; s <= l.Length; s += 1)
                {
                    var p = l.At(s);
                    var at = new Vector2((float)(l.X - origin.X) + p.X, (float)(l.Y - origin.Y) + p.Y);
                    var g = world.GroundAt(at, p.Z + .5f);
                    bool hits = world.PushOut(at, .82f, p.Z + .3f) != Vector2.Zero && !ends.Exists(e => Vector2.Distance(new(e.X, e.Y), at) < 1);
                    bool off = g.Surface != Surface.Road, step = Math.Abs(g.Height - p.Z) > .06f;
                    if (!off && !step && !hits) continue;
                    open?.Wrong(net);
                    var (x, y) = (l.X + p.X, l.Y + p.Y);
                    var here = new Vector2((float)x, (float)y);
                    if (told?.Any(t => Vector2.Distance(t, here) < 15) == true) continue;
                    string where = Place(map, net, here);
                    var there = region.All.SelectMany(q => q.Sections).SelectMany(q => q.Pieces.Where(i => i.Solids().Any(r => r.Grow(1).Contains(x, y))).Select(i => Catalog.Kind(i.Name) + (q.Order is { } o ? $" (line {o.Line})" : ""))).Distinct();
                    yield return new(LineOf(map, net, l.Road), off ? $"a lane of {l.Road} runs over {g.Surface.ToString().ToLowerInvariant()} {where}: something else is laid over the road there, so move one of the two"
                        : step ? FormattableString.Invariant($"{l.Road} is {Math.Abs(g.Height - p.Z) * 100:0} cm {(g.Height < p.Z ? "lower" : "higher")} than its lanes {where}: another road or the land is laid over it there, so move one of the two")
                        : $"a car on {l.Road} hits something {where}: move it or the road. In the way: {string.Join(", ", there)}");
                }
            }
        }
    }

    /// <summary>Rows of trees along a part of a road, "trees &lt;road&gt; &lt;sort&gt; from= to=" in land.txt, that aren't there or have gaps, with the reason.</summary>
    public static IEnumerable<Mistake> ShortRows(Region region)
    {
        const double beside = 15, gap = 30;                                     // m from the middle of the road, and between two trees of a row: they stand 13 or 22 m apart
        if (region.Plan.Land == null || region.Plan.Land.Land.Rows.All(r => r.Value is (_, 0, 1e9))) yield break;
        var tiles = new LandTiles(region);
        var ground = tiles.Look.Ground;
        foreach (var (name, (sort, from, to)) in region.Plan.Land.Land.Rows)
        {
            if ((from, to) is (0, 1e9) || region.Freeways.FirstOrDefault(f => f.Plan.Name == name) is not { } f) continue;
            double end = Math.Min(to, f.Line.Length);
            var way = Enumerable.Range(0, Math.Max((int)((end - from) / 10), 0) + 1).Select(i => f.Line.At(from + i * 10)).ToList();
            var trees = Enumerable.Range(0, tiles.Count).Where(k => tiles.At(k).Grow(20) is var at && way.Exists(p => at.Contains(p.X, p.Y))).AsParallel().SelectMany(k => tiles[k].Trees).Where(t => t.Model.Contains(sort))
                .Select(t => f.Line.Locate(t.X, t.Y, out double s, out double off) && Math.Abs(off) < beside ? (S: s, Off: off) : (S: -1, Off: 0)).ToList();
            foreach (int side in new[] { 1, -1 })
            {
                var row = trees.Where(t => t.Off * side > 0 && t.S >= from && t.S <= end).Select(t => t.S).Order().ToList();
                foreach (var (a, b) in row.Prepend(from).Zip(row.Append(end)))
                    if (b - a > gap) yield return new(new(0, "land.txt"), FormattableString.Invariant($"trees {name} {sort}: none stand on the {(side > 0 ? "left" : "right")} from {a:0} to {b:0}{Why(f, side, a, b)}. End the row there, or begin it behind that"));
            }
        }

        // what LandTrees keeps free, as most of the places there have it
        string Why(Freeway f, int side, double a, double b)
        {
            var why = Enumerable.Range(1, 9).Select(i => a + (b - a) * i / 10).Select(s =>
            {
                var (x, y) = f.Line.At(s, side * (f.HalfAt(s) + Landscape.Verge + 4.2));
                var g = ground.At(x, y);
                return f.Over!.Kind(s) is not "" and var over ? $"the road is on a {over}" : Playground.Near(x, y) ? "the ground around the playground stays free" : ground.InTown(x, y, 14) ? "that is in a town" : ground.InYard(x, y) ? "something else of land.txt stands there"
                    : g.Beside < Landscape.Verge + 1.5 ? "another road is there" : g.Bank < 4.5 ? "there is water" : g.Land > g.High - .2 ? "the road cuts into the hill there" : "";
            }).GroupBy(w => w).MaxBy(g => (g.Key != "", g.Count()))!.Key;
            return why == "" ? ", in a wood or on a steep bank" : $", because {why}";
        }
    }

    /// <summary>Bridges of roads over the land with nothing under them that has to be crossed: no water, no other road, no town, and nowhere a drop of more than 6 m.</summary>
    public static IEnumerable<Mistake> OverNothing(Region region)
    {
        if (region.Plan.Land == null) yield break;
        const double drop = 6;
        var ground = new LandGround(region);
        foreach (var f in region.Freeways)
        {
            bool Crosses(double s)
            {
                for (double off = -f.HalfAt(s); off <= f.HalfAt(s) + .01; off += f.HalfAt(s) / 2)
                {
                    var (x, y) = f.Line.At(s, off);
                    var (z, _, bank) = ground.Natural(x, y);
                    if (bank < 0 || f.Z(s) - z > drop || ground.InTown(x, y) || region.Ways.Any(o => o != f && (o.Rail != null ? o.Line.Distance(x, y, Railway.Half) < Railway.Half : o.Line.Distance(x, y, o.Half) < o.Half))) return true;
                }
                return false;
            }
            for (double s = 0; s < f.Line.Length; s++)
            {
                if (f.Over!.Kind(s) != "bridge") continue;
                double from = s;
                bool some = false;
                for (; s < f.Line.Length && f.Over.Kind(s) == "bridge"; s++) some |= Crosses(s);
                if (!some) yield return new(f.Plan.Line, FormattableString.Invariant($"{f.Plan.Name} has a bridge over nothing from {from:0} to {s:0} m: no water, no road and no drop of over {drop:0} m under it. A road there runs on a bank"));
            }
        }
    }

    /// <summary>
    /// Stretches of road on the ground that stand on a bank for no reason that a driver can see: 4 m beside its strip the ground lies over 1.6 m lower on both sides, steeper than the bank that a car can drive down,
    /// with no bridge that it is as high as within 300 m, no other road within 30 m, no water within 60 m, no sea within 80 m, no ravine under it, no town, no hillside that it runs along, no hollow that it crosses, and not as steep as it may be. From, to and the highest in meters.
    /// </summary>
    public static IEnumerable<(Freeway Road, double From, double To, double High)> HighBanks(Region region)
    {
        if (region.Plan.Land == null) yield break;
        const double beside = 4, most = 1.6, step = 2, ramp = 300, sea = 80;
        var (ground, land) = (new LandGround(region), region.Plan.Land.Land);
        foreach (var f in region.Freeways)
        {
            double grade = region.Plan.Land.Land.Roads.Find(r => r.Name == f.Plan.Name)?.Grade ?? 1;
            double Bank(double s)
            {
                if (f.Over!.Kind(s) != "") return 0;
                double z = f.Z(s), out_ = f.HalfAt(s) + Landscape.Verge + beside, low = 1e9;
                foreach (int side in new[] { -1, 1 })
                {
                    var (x, y) = f.Line.At(s, side * out_);
                    low = Math.Min(low, z - ground.At(x, y).Z);
                    if (low <= most || ground.InTown(x, y, f.Narrow ? 0 : 100)) return 0;       // a freeway comes to its town on a ramp
                }
                // it runs along a hillside: a little further out the land on one side is as high as the road
                foreach (int side in new[] { -1, 1 }) if (f.Line.At(s, side * (out_ + 16)) is var (x, y) && ground.Natural(x, y).Z > z - .5) return 0;
                // it crosses a hollow: within 60 m before and after, the land under it is as high as the road
                bool High(int way) { for (double t = 8; t <= 60; t += 4) if (f.Line.At(Math.Clamp(s + way * t, 0, f.Line.Length)) is var (x, y) && ground.Natural(x, y).Z > f.Z(s + way * t) - .5) return true; return false; }
                if (High(-1) && High(1)) return 0;
                // the ramp of a bridge: close to it, or no lower than it
                for (double t = -ramp; t <= ramp; t += 4)
                    if (s + t > 0 && s + t < f.Line.Length && f.Over.Kind(s + t) == "bridge" && (Math.Abs(t) <= 60 || f.Z(s + t) > z - .5)) return 0;
                // it climbs as steeply as it may, and the land is steeper
                if (Math.Abs(f.Over.At(s).Slope) > .8 * grade) return 0;
                var (px, py) = f.Line.At(s);
                foreach (var o in region.Freeways) if (o != f && o.Line.Distance(px, py, 30) < 30) return 0;
                for (double off = -60; off <= 60; off += 3) { var (x, y) = f.Line.At(s, off); if (land.Shaped(x, y).Bank < 0) return 0; }
                if (land.Shore(px, py) < sea) return 0;
                for (double t = -10; t <= 10; t += 2) if (f.Line.At(Math.Clamp(s + t, 0, f.Line.Length)) is var (x, y) && land.Ground(x, y, true) is var (g, water) && water > g) return 0;
                return low;
            }
            double from = -1, high = 0;
            for (double s = 0; s <= f.Line.Length + step; s += step)
            {
                double bank = s <= f.Line.Length ? Bank(s) : 0;
                if (bank > 0) { if (from < 0) from = s; high = Math.Max(high, bank); }
                else if (from >= 0) { yield return (f, from, s, high); (from, high) = (-1, 0); }
            }
        }
    }

    public static IEnumerable<Mistake> Banks(Region region) => HighBanks(region).Where(b => b.To - b.From >= 6)
        .Select(b => new Mistake(b.Road.Plan.Line, FormattableString.Invariant($"{b.Road.Plan.Name} stands on a bank up to {b.High:0.0} m high from {b.From:0} to {b.To:0} m, with nothing beside it that it has to be higher than: no water, no road, no ravine. A road over the land lies as high as the land beside it")));

    /// <summary>Things that stand in a road over the land or in its edge, and what "stands" in land.txt with a part of it in a town. The city loads with them, and a car hits them. Lamps and gantries stand on the barrier.</summary>
    public static IEnumerable<Mistake> OnRoads(Region region)
    {
        var roads = new GroundMap(region.Land);
        static IEnumerable<double> Steps(double from, double to) { for (double at = from; at < to; at++) yield return at; yield return to; }
        foreach (var layout in region.All)
            foreach (var s in layout.Sections)
            {
                var bad = new List<(string Name, Freeway? Road, double Deep, Vector2 Away)>();
                foreach (var p in s.Pieces.Where(p => Catalog.Kind(p.Name) is not ("lamp" or "gantry")))
                    foreach (var r in Catalog.IsBuilding(p.Name) ? [Catalog.Footprint(p.Name)] : Catalog.Solids(p.Name).Append(new Rect(-.2, -.2, .2, .2)))
                        foreach (double x in Steps(r.X0, r.X1))
                            foreach (double y in Steps(r.Y0, r.Y1))
                            {
                                var (dx, dy) = Piece.Rotate(x, y, p.Turn);
                                if (!roads.IsRoad(p.X + dx, p.Y + dy)) continue;
                                var (deep, aside) = (0.0, Vector2.Zero);
                                var under = region.Freeways.Find(f =>
                                {
                                    if (!f.Line.Locate(p.X + dx, p.Y + dy, out double at, out double off) || Math.Abs(off) > f.HalfAt(at)) return false;
                                    var (a, b) = (f.Line.At(at), f.Line.At(at, Math.Sign(off)));
                                    (deep, aside) = (f.HalfAt(at) - Math.Abs(off), new((float)(b.X - a.X), (float)(b.Y - a.Y)));
                                    return true;
                                });
                                bad.Add((Catalog.Kind(p.Name), under, deep, aside));
                            }
                var stand = layout == region.Land ? region.Stands.Find(t => s.Title == FormattableString.Invariant($"{t.What} at {t.At.X:0},{t.At.Y:0}")) : null;
                if (stand != null)
                {
                    var corners = s.Pieces.SelectMany(p => p.Solids()).SelectMany(p => p.Corners).ToArray();
                    int town = region.Hubs.FindIndex(h => corners.Any(c => h.Bounds.Contains(c.X, c.Y)));
                    if (town >= 0)
                    {
                        var b = region.Hubs[town].Bounds;
                        var (far, way) = new[] { (b.X1 - corners.Min(c => c.X), "east"), (corners.Max(c => c.X) - b.X0, "west"), (b.Y1 - corners.Min(c => c.Y), "north"), (corners.Max(c => c.Y) - b.Y0, "south") }.Min();
                        yield return new(new(stand.Line, "land.txt"), FormattableString.Invariant($"the {s.Title} reaches into {region.Plan.Hubs[town].Name}: {(stand.Road == "" ? $"move it {Math.Ceiling(far + .3):0} m or more to the {way}" : $"choose another place along {stand.Road}, or its other side")}"));
                        continue;
                    }
                }
                if (bad.Count == 0) continue;
                var (name, on, most, away) = bad.MaxBy(b => b.Deep);
                string road = on?.Plan.Name ?? "a road";
                if (stand != null && on != null)
                {
                    static double Out(double from, double by) => Math.Abs(by) < .1 ? from : by > 0 ? Math.Ceiling(from + by) : Math.Floor(from + by);
                    double far = most + .3;
                    bool beside = on.Line.Locate(stand.At.X, stand.At.Y, out double at, out double off);
                    yield return new(new(stand.Line, "land.txt"), FormattableString.Invariant($"the {s.Title} has a {name} {most:0.0} m deep in the edge of {road}: {(stand.Road != "" ? $"choose another place along {stand.Road}, or its other side"
                        : $"move it to {Out(stand.At.X, away.X * far)},{Out(stand.At.Y, away.Y * far)}{(beside ? $", or write 'stands {stand.What} on {road} at {at:0} {(off > 0 ? "left" : "right")}', which finds the place" : "")}")}"));
                }
                else yield return new(s.Order?.Line ?? s.Landmark?.Line ?? on?.Plan.Line ?? 0, FormattableString.Invariant($"{s.Title}: a {name} stands {most:0.0} m deep in the edge of {road}: move it {Math.Ceiling(most + .3):0} m or more away from the road"));
            }
    }

    /// <summary>Lengths of road with no room for a car. Cars may be parked on one side.</summary>
    public static IEnumerable<Mistake> Blocked(Region region, World world, Parts? open = null) => region.Plan.Hubs.Where((_, i) => open?.Hubs[i] != false).SelectMany(h => h.Roads.Select(r => (Hub: h, Road: r))).AsParallel().AsOrdered().SelectMany(r =>
    {
        var wrong = Blocked(region, world, r.Hub, r.Road).ToList();
        if (wrong.Count > 0) open?.Wrong(r.Hub, region);
        return wrong;
    });

    static IEnumerable<Mistake> Blocked(Region region, World world, Plan hub, Road road)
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

    /// <summary>
    /// What stops a car anywhere on a carriageway, also beside the lanes and where there is still room to pass: every street of a town to .3 m from its curbs, every elevated road, and the lanes between the towns. Parked cars and what else gives way
    /// don't count. Each is told once for each road.
    /// </summary>
    public static IEnumerable<Mistake> Standing(Region region, RoadMap map, World ground, Parts? open = null)
    {
        const double edge = .3, goods = .5, across = .5;                       // in a lane that has hardly a sidewalk the goods of a shop stand on its edge, up to .3 m in
        var ways = new List<(string Road, Written Line, Plan? Hub, double Length, Func<double, double, (double X, double Y, double? Z)> At, double Half, Network? On)>();
        for (int h = 0; h < region.Hubs.Count; h++)
        {
            if (open?.Hubs[h] == false) continue;
            var (hub, rise) = (region.Plan.Hubs[h], region.Hubs[h].Rise);
            foreach (var r in hub.Roads) ways.Add((r.Name, r.Line, hub, r.B - r.A, (s, v) => r.At(r.A + s, v) is var (x, y) ? (x + hub.X, y + hub.Y, null) : default, r.Half - (r.Walk < 1 ? goods : edge), null));
            foreach (var d in region.Hubs[h].Decks) ways.Add((d.Name, hub.Decks.Find(p => p.Name == d.Name)?.Line ?? default, hub, d.Line.Length, (s, v) => d.Line.At(s, Math.Min(v, d.Left(s) - edge)) is var (x, y) ? (x, y, rise + d.At(s).Z) : default, d.Half - edge, null));
        }
        foreach (var l in Networks(map).Where(n => n.Hub < 0 && open?.Has(n) != false).SelectMany(n => n.Links).Where(l => !l.Around))
            ways.Add((l.Road, LineOf(map, l.Network, l.Road), null, l.Length, (s, v) => l.At((float)s) is var p && l.Way((float)s) is var w ? (l.X + p.X - w.Y * v, l.Y + p.Y + w.X * v, p.Z) : default, 1.5, l.Network));
        return ways.AsParallel().AsOrdered().SelectMany(Look).ToList().DistinctBy(m => m.Message);

        IEnumerable<Mistake> Look((string Road, Written Line, Plan? Hub, double Length, Func<double, double, (double X, double Y, double? Z)> At, double Half, Network? On) way)
        {
            var origin = Car.Near(way.At(0, 0) is var o ? new((float)o.X, (float)o.Y) : default);
            var world = ground.From(origin).Fixed;
            var hits = new List<(double S, double X, double Y)>();
            int n = (int)Math.Ceiling(way.Half / across);
            for (double s = 1; s < way.Length - 1; s += 1)
                for (int i = -n; i <= n; i++)
                {
                    var (x, y, z) = way.At(s, way.Half * i / n);
                    var at = new Vector2((float)(x - origin.X), (float)(y - origin.Y));
                    if (world.PushOut(at, .05f, (float)(z ?? ground.StreetAt(new((float)x, (float)y))) + .3f) != Vector2.Zero) hits.Add((s, x, y));
                }
            if (hits.Count > 0 && way.On is { } net) open?.Wrong(net);
            else if (hits.Count > 0) open?.Wrong(way.Hub!, region);
            for (int i = 0, from = 0; i < hits.Count; i++)
            {
                if (i + 1 < hits.Count && hits[i + 1].S - hits[i].S < 5) continue;
                var these = hits[from..(i + 1)];
                from = i + 1;
                var middle = these[these.Count / 2];
                var there = region.All.SelectMany(l => l.Sections).SelectMany(q => q.Pieces.Where(p => p.Solids().Any(r => these.Exists(t => r.Grow(.1).Contains(t.X, t.Y)))).Select(p => Catalog.Kind(p.Name) + (q.Order is { } order ? $" (line {order.Line})" : ""))).Distinct().ToList();
                yield return new(way.Line, FormattableString.Invariant($"{(there.Count > 0 ? string.Join(", ", there) : "a wall, a fence or a pillar")} on the carriageway of {way.Road} at {middle.X - (way.Hub?.X ?? 0):0},{middle.Y - (way.Hub?.Y ?? 0):0} {(way.Hub is { } hub ? $"in {hub.Name}" : "of the land")}, where it stops a car: move it or the road"));
            }
        }
    }

    static Vector2 At(Plan hub, Road road, double u, double v) { var (x, y) = road.At(u, v); return new((float)(x + hub.X), (float)(y + hub.Y)); }
    static bool Free(World world, Vector2 p) => world.GroundAt(p).Surface == Surface.Road && world.PushOut(p, .85f) == Vector2.Zero;

    /// <summary>The squares of a meter across a road at a place.</summary>
    static IEnumerable<(int, int)> Across(Plan hub, Road road, double u) => Enumerable.Range(-4, 9).Select(i => At(hub, road, u, i / 4.0 * (road.Half - 1))).Select(p => ((int)MathF.Round(p.X), (int)MathF.Round(p.Y)));
    static IEnumerable<(int, int)> Along(Plan hub) => hub.Roads.SelectMany(r => Enumerable.Range(0, Math.Max((int)Math.Ceiling(r.B - r.A), 0)).SelectMany(i => Across(hub, r, r.A + i + .5).Concat(Across(hub, r, r.A + 1 + i))));
    static IEnumerable<(int, int)> Along(IEnumerable<Freeway> roads) => Middles(roads).Select(p => ((int)MathF.Round(p.X), (int)MathF.Round(p.Y)));
    /// <summary>Half a car's width is free there, on a road.</summary>
    static bool Drivable(World world, Vector2 p)
    {
        float over = world.StreetAt(p) + 1;                                              // in a tunnel, not on the hill
        return world.GroundAt(p, over).Surface == Surface.Road && world.PushOut(p, .8f, over) == Vector2.Zero;
    }
    /// <summary>What hangs together with the first free place of its first road.</summary>
    static int First(Spread ground, Plan hub)
    {
        int from = -1;
        var start = hub.Roads[0];
        for (double u = start.A + 1; u < start.B && from < 0; u++) from = Across(hub, start, u).Select(ground.Part).FirstOrDefault(p => p >= 0, -1);
        return from;
    }
    static List<Road> Lost(Spread ground, Plan hub, int from) => hub.Roads.Where(r => !Enumerable.Range(0, (int)(r.B - r.A)).Any(i => Across(hub, r, r.A + i + .5).Any(c => from >= 0 && ground.Part(c) == from))).ToList();

    /// <summary>Roads that a car can't get to from the first one.</summary>
    public static IEnumerable<Mistake> Unreachable(Region region, World world)
    {
        // spread over the road, wherever half a car's width is free. It begins everywhere at once, so that all processors have something to do
        var (first, start) = (region.Plan.Hubs[0], region.Plan.Hubs[0].Roads[0]);
        var ground = new Spread(p => Drivable(world, p), region.Plan.Hubs.SelectMany(Along).Concat(Along(region.Freeways)));
        int from = First(ground, first);
        foreach (var hub in region.Plan.Hubs)
        {
            var lost = Lost(ground, hub, from);
            if (lost.Count == hub.Roads.Count) yield return new(hub.Line, $"no road leads from {first.Name} to {hub.Name}");
            else foreach (var r in lost) yield return new(r.Line, $"{r.Name} in {hub.Name} joins no road that leads to {first.Name}'s {start.Name}");
        }
    }

    /// <summary>
    /// Whether Unreachable has nothing to say, found part by part: in each town all roads hang together with the beginnings of the roads that lead out, each of those from one end to the other, and they join all towns.
    /// It looks at the same squares as Unreachable and at no others, so what hangs together here does there too. False: nobody knows, and Unreachable has to look.
    /// </summary>
    internal static bool Joined(Region region, World world, Parts open)
    {
        const double past = 16;                                                          // m from the end of a road, behind its mouth
        static (int, int) Square(Freeway f, bool first) => (int)(past / 8) * 8 is var s && f.Line.At(first ? s : Math.Floor((f.Line.Length - past) / 8) * 8) is var (x, y) ? ((int)MathF.Round((float)x), (int)MathF.Round((float)y)) : default;
        var hubs = Enumerable.Range(0, region.Hubs.Count).Where(h => open.Hubs[h]).AsParallel().Select(h =>
        {
            var hub = region.Plan.Hubs[h];
            if (hub.Roads.Count == 0) return (h, false);
            var ends = region.Freeways.Where(f => f.Plan.From.Hub == hub || f.Plan.To.Hub == hub).Select(f => Square(f, f.Plan.From.Hub == hub)).ToArray();
            var starts = Along(hub).Concat(ends).Distinct().ToArray();
            int x0 = starts.Min(s => s.Item1) - 2, x1 = starts.Max(s => s.Item1) + 2, y0 = starts.Min(s => s.Item2) - 2, y1 = starts.Max(s => s.Item2) + 2;
            var ground = new Spread(p => p.X >= x0 && p.X <= x1 && p.Y >= y0 && p.Y <= y1 && Drivable(world, p), starts);
            int from = First(ground, hub);
            return (h, from >= 0 && Array.TrueForAll(ends, e => ground.Part(e) == from) && Lost(ground, hub, from).Count == 0);
        }).ToArray();
        var roads = Enumerable.Range(0, region.Freeways.Count).Where(i => open.Roads[i]).AsParallel().Select(i =>
        {
            var f = region.Freeways[i];
            if (f.Line.Length < 4 * past) return (i, false);
            var ground = new Spread(p => f.Line.Locate(p.X, p.Y, out _, out double off) && Math.Abs(off) < f.Half + 2 && Drivable(world, p), Along([f]));
            return (i, ground.Part(Square(f, true)) is >= 0 and var from && ground.Part(Square(f, false)) == from);
        }).ToArray();
        foreach (var (h, joined) in hubs) if (!joined) open.WrongHubs[h] = true;
        foreach (var (i, joined) in roads) if (!joined) open.WrongRoads[i] = true;
        if (hubs.Concat(roads).Any(p => !p.Item2)) return false;
        var seen = new HashSet<Plan> { region.Plan.Hubs[0] };
        for (bool more = true; more;)
        {
            more = false;
            foreach (var f in region.Freeways) if (seen.Contains(f.Plan.From.Hub) != seen.Contains(f.Plan.To.Hub)) more = seen.Add(f.Plan.From.Hub) | seen.Add(f.Plan.To.Hub);
        }
        return seen.Count == region.Hubs.Count;
    }

    /// <summary>
    /// Gaps through which a car gets out of a town or off a freeway. Out of a town means that it reaches the invisible wall behind the last trees. Every spot that a car can get to from the roads
    /// is tried, over grass too, so this finds a gap wherever it is. Each is told once, where the car leaves the town's sidewalks.
    /// </summary>
    public static IEnumerable<Mistake> Escapes(Region region, World world, Parts? open = null)
    {
        const float half = .7f;                                                          // of a small car
        foreach (var f in region.Freeways.Where(f => f.Over == null))                   // on a land a car may leave the road
            for (double s = .5; s < f.Line.Length; s++)
                if (new[] { -1, 1 }.Any(side => f.Line.At(s, side * (f.RailAt(s) - .2)) is var (x, y) && world.PushOut(new((float)x, (float)y), half) == Vector2.Zero))
                {
                    if (open != null) open.WrongRoads[region.Freeways.IndexOf(f)] = true;
                    yield return new(f.Plan.Line, $"a car can leave {f.Plan.Name} through its rail, {s:0} m from {f.Plan.From.Hub.Name}");
                    break;
                }
        for (int h = 0; h < region.Plan.Hubs.Count; h++)
        {
            var hub = region.Plan.Hubs[h];
            if (open?.Hubs[h] == false || region.Plan.Open(hub) || !region.Plan.Freeways.Exists(f => f.From.Hub == hub || f.To.Hub == hub)) continue;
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
                // and along the rails, from where they are no more the town's own
                if (region.Rails.Exists(r => r.Line.Locate(p.X, p.Y, out double s, out double off) && Math.Abs(off) < r.Bed.RailAt(s) + 2.5 && !r.Towns.Exists(t => s >= t.From && s <= t.To))) continue;
                foreach (int k in new[] { i - 1, i + 1, i - nx, i + nx })
                    if (from[k] == 0 && world.PushOut(Spot(k), half) == Vector2.Zero) { from[k] = i + 2; next.Enqueue(k); }
            }
            if (gaps.Count > 0) open?.Wrong(hub, region);
            if (gaps.Count > 0) yield return new(hub.Line, $"a car can leave {hub.Name} over open ground, from {string.Join(" and ", gaps.Select(g => FormattableString.Invariant($"{g.X - hub.X:0},{g.Y - hub.Y:0}")))}");
        }
    }

    /// <summary>Which roads were driven without trouble, by this car, as they and all beside them are now.</summary>
    public interface IDriven
    {
        bool Has(Freeway road);
        void Keep(Freeway road);
    }

    /// <summary>Drives every freeway both ways in both lanes, faster than the car can go. driven: it leaves those out, and learns which others had no trouble.</summary>
    public static IEnumerable<Mistake> Drive(Region region, World world, CarValues values, Handling handling, IDriven? driven = null) => Drive(region, world, values, handling, driven, Open(region, driven));

    static List<Freeway> Open(Region region, IDriven? driven) => region.Freeways.Where(f => driven?.Has(f) != true).ToList();

    static IEnumerable<Mistake> Drive(Region region, World world, CarValues values, Handling handling, IDriven? driven, List<Freeway> roads)
    {
        // the inner lane is the only one of some roads
        var troubles = roads.SelectMany(f => new[] { true, false }.SelectMany(forward => (f.Lanes == 1 ? new[] { 0 } : new[] { 1, 0 }).Select(lane => (Freeway: f, Forward: forward, Lane: lane)))).AsParallel().AsOrdered()
            .Select(d => (d.Freeway, Trouble: Drive(region, world, values, handling, d.Freeway, d.Forward, d.Lane))).Where(d => d.Trouble != null).ToList()
            .DistinctBy(d => d.Freeway).ToList();
        if (driven != null) foreach (var f in roads.Except(troubles.Select(t => t.Freeway))) driven.Keep(f);
        return troubles.Select(d => new Mistake(d.Freeway.Plan.Line, d.Trouble!));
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
