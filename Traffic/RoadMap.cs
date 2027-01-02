using System.Numerics;
using CityGen;

namespace Traffic;

/// <summary>
/// The lanes of the world and how they are joined, from the roads, decks and freeways of its regions. It comes in networks, one for each hub and
/// one for each freeway, numbered through all regions. Those of a region are made on another thread when somebody comes near it, and let go
/// far away from it. No freeway leads from region to region. No graphics.
/// </summary>
public sealed class RoadMap
{
    /// <summary>No lane is longer; long ones are several links.</summary>
    public const double Longest = 100;
    const double Cell = 500, Early = 3000, Gone = 3500;              // m from a region: they are made from here on, and until here they stay

    /// <summary>What there is of one region.</summary>
    sealed class Part
    {
        public readonly Region Region;
        public readonly Network[] Hubs, Freeways;
        public readonly Dictionary<(int, int), List<Network>> Near = new();

        /// <summary>In short steps, see Beside.</summary>
        public static IEnumerable<Part?> Steps(Task<Region> asked, int firstHub, int firstFreeway)
        {
            while (Beside.Alone && !asked.IsCompleted) yield return null;
            var region = asked.GetAwaiter().GetResult();
            List<Network> hubs = new(), freeways = new();
            for (int i = 0; i < region.Hubs.Count; i++)
                foreach (var net in HubRoads.Build(firstHub + i, region.Plan.Hubs[i], region.Hubs[i], region.Freeways, firstFreeway))
                {
                    if (net != null) hubs.Add(net);
                    yield return null;
                }
            foreach (var f in region.Freeways)
            {
                freeways.Add(RoadMap.Build(f, firstFreeway + freeways.Count, region.Rails));
                yield return null;
            }
            // a town in which nobody can turn around has no lanes, and then no freeway leads there either
            for (bool more = true; more;)
            {
                more = false;
                foreach (var net in hubs) more |= net.Close(Freeway, Freeway);
                foreach (var net in freeways) more |= net.Close(g => Town(g, g.Forward), g => Town(g, !g.Forward));
                yield return null;
            }
            // where trucks can go: all that is wide and leads over wide links out of its network, to one where it is so too. A truck never parks,
            // so a round of wide streets with only narrow ways out would be a trap
            foreach (var l in hubs.Concat(freeways).SelectMany(n => n.Links)) l.Wide = !l.Narrow && l.Kind is not (LinkKind.In or LinkKind.Out);
            var leads = new HashSet<Link>();
            var open = new Stack<Link>();
            var before = new Dictionary<Link, List<Link>>();
            for (bool more = true; more;)
            {
                more = false;
                foreach (var net in hubs.Concat(freeways))
                {
                    leads.Clear();
                    before.Clear();
                    foreach (var l in net.Links.Where(l => l.Wide))
                    {
                        if (l.Leaves is { } g && ((net.Hub >= 0 ? Freeway(g) : Town(g, g.Forward))?.Enter[g].Wide ?? true) && leads.Add(l)) open.Push(l);
                        foreach (var o in l.Next.Where(o => o.Wide)) (before.TryGetValue(o, out var list) ? list : before[o] = new()).Add(l);
                    }
                    while (open.TryPop(out var l))
                        foreach (var b in before.GetValueOrDefault(l) ?? []) if (leads.Add(b)) open.Push(b);
                    foreach (var l in net.Links.Where(l => l.Wide && !leads.Contains(l))) (l.Wide, more) = (false, true);
                }
                yield return null;
            }
            yield return new(region, hubs.ToArray(), freeways.ToArray());
            Network Freeway(Gate g) => freeways[g.Freeway - firstFreeway];
            Network? Town(Gate g, bool second) { var f = region.Freeways[g.Freeway - firstFreeway].Plan; return region.Plan.Hubs.IndexOf((second ? f.To : f.From).Hub) is >= 0 and var i ? hubs[i] : null; }
        }

        Part(Region region, Network[] hubs, Network[] freeways)
        {
            (Region, Hubs, Freeways) = (region, hubs, freeways);
            void Enter(double x0, double y0, double x1, double y1, Network what)
            {
                for (int x = Index(x0); x <= Index(x1); x++)
                    for (int y = Index(y0); y <= Index(y1); y++)
                    {
                        if (!Near.TryGetValue((x, y), out var list)) Near[(x, y)] = list = new();
                        if (!list.Contains(what)) list.Add(what);
                    }
            }
            for (int i = 0; i < Hubs.Length; i++)
                if (region.Plan.Hubs[i].Roads.Count > 0 && region.Hubs[i].Bounds is var b) Enter(b.X0, b.Y0, b.X1, b.Y1, Hubs[i]);
            for (int i = 0; i < Freeways.Length; i++)
                for (double s = 0; s < region.Freeways[i].Line.Length; s += 50) if (region.Freeways[i].Line.At(s) is var p) Enter(p.X - 60, p.Y - 60, p.X + 60, p.Y + 60, Freeways[i]);
        }
    }

    readonly IReadOnlyList<(RegionPlan Plan, Rect Land)> _regions;
    readonly Func<int, Task<Region>> _ask;
    readonly Task<Part>?[] _parts;
    readonly int[] _firstHub, _firstFreeway;                         // of each region
    readonly (int Region, Plan Plan)[] _hubs;
    readonly (int Region, FreewayPlan Plan)[] _freeways;
    readonly Dictionary<Plan, int> _number;                          // of a hub in the plans of _regions
    readonly List<(int Freeway, bool Forward)>[] _out;

    /// <summary>A world that is only this region.</summary>
    public RoadMap(Region region) : this([(region.Plan, new(-1e9, -1e9, 1e9, 1e9))], _ => Task.FromResult(region)) { }

    /// <summary>regions: their plans, and the land that they take up. ask: builds one, beside the game.</summary>
    public RoadMap(IReadOnlyList<(RegionPlan Plan, Rect Land)> regions, Func<int, Task<Region>> ask)
    {
        (_regions, _ask, _parts) = (regions, ask, new Task<Part>?[regions.Count]);
        _hubs = regions.SelectMany((r, i) => r.Plan.Hubs.Select(h => (i, h))).ToArray();
        _freeways = regions.SelectMany((r, i) => r.Plan.Freeways.Select(f => (i, f))).ToArray();
        _number = _hubs.Select((h, i) => (h.Plan, i)).ToDictionary(h => h.Plan, h => h.i);
        (_firstHub, _firstFreeway) = (regions.Select((_, i) => Array.FindIndex(_hubs, h => h.Region == i)).ToArray(), regions.Select((_, i) => Array.FindIndex(_freeways, f => f.Region == i)).ToArray());
        _from = new (int, bool, int, double)[]?[_hubs.Length];
        _out = _hubs.Select(_ => new List<(int, bool)>()).ToArray();
        for (int i = 0; i < _freeways.Length; i++)
        {
            if (!Joined(i)) continue;
            _out[HubOf(Way(i).From)].Add((i, true));
            _out[HubOf(Way(i).To)].Add((i, false));
        }
    }

    static int Index(double v) => (int)Math.Floor(v / Cell);
    /// <summary>Whether both of its towns are here. In a town that is looked at by itself no road leads to another one, and traffic comes and goes at the far end, see PlanCheck.Town.</summary>
    public bool Joined(int freeway) => _number.ContainsKey(Way(freeway).From.Hub) && _number.ContainsKey(Way(freeway).To.Hub);
    public int HubOf(FreewayEnd e) => _number[e.Hub];

    public int Hubs => _hubs.Length;
    public int Freeways => _freeways.Length;
    public Plan Plan(int hub) => _hubs[hub].Plan;
    public FreewayPlan Way(int freeway) => _freeways[freeway].Plan;
    public Network Hub(int i) => Of(_hubs[i].Region).Hubs[i - _firstHub[_hubs[i].Region]];
    public Network Freeway(int i) => Of(_freeways[i].Region).Freeways[i - _firstFreeway[_freeways[i].Region]];
    public Layout Layout(int hub) => Of(_hubs[hub].Region).Region.Hubs[hub - _firstHub[_hubs[hub].Region]];

    /// <summary>Waits when it isn't made yet, so that the traffic never depends on how fast that is.</summary>
    Part Of(int region) => Beside.Wait(Begin(region));

    Task<Part> Begin(int region) => _parts[region] ??= Beside.Do(Part.Steps(_ask(region), _firstHub[region], _firstFreeway[region]));

    /// <summary>The region that a place is in, or the closest one.</summary>
    public int RegionAt(double x, double y)
    {
        int best = 0;
        double least = double.MaxValue;
        for (int r = 0; r < _regions.Count; r++)
        {
            var land = _regions[r].Land;
            double dx = Math.Max(Math.Max(land.X0 - x, x - land.X1), 0), dy = Math.Max(Math.Max(land.Y0 - y, y - land.Y1), 0), far = dx * dx + dy * dy;
            if (far < least) (best, least) = (r, far);
        }
        return best;
    }

    /// <summary>All networks of a region, or null while they are being made: this never waits.</summary>
    public Network[]? There(int region) => Begin(region) is { IsCompletedSuccessfully: true } made ? [.. made.Result.Hubs, .. made.Result.Freeways] : null;

    /// <summary>Is all there that Near needs for a place? What isn't is begun: this never waits.</summary>
    public bool Has(double x, double y, double reach)
    {
        bool all = true;
        for (int r = 0; r < _regions.Count; r++)
        {
            var land = _regions[r].Land;
            double dx = Math.Max(Math.Max(land.X0 - x, x - land.X1), 0), dy = Math.Max(Math.Max(land.Y0 - y, y - land.Y1), 0);
            if (Math.Sqrt(dx * dx + dy * dy) <= reach + 2 * Cell) all &= Begin(r).IsCompleted;
        }
        return all;
    }

    /// <summary>The networks that reach into the surroundings of a place.</summary>
    public void Near(double x, double y, double reach, List<Network> found)
    {
        found.Clear();
        for (int r = 0; r < _regions.Count; r++)
        {
            var land = _regions[r].Land;
            double dx = Math.Max(Math.Max(land.X0 - x, x - land.X1), 0), dy = Math.Max(Math.Max(land.Y0 - y, y - land.Y1), 0), far = Math.Sqrt(dx * dx + dy * dy);
            if (far > Gone) _parts[r] = null;
            else if (far < Early) Begin(r);
            if (far > reach + 2 * Cell) continue;
            var near = Of(r).Near;
            for (int i = Index(x - reach); i <= Index(x + reach); i++)
                for (int k = Index(y - reach); k <= Index(y + reach); k++)
                    if (near.TryGetValue((i, k), out var list))
                        foreach (var net in list) if (!found.Contains(net)) found.Add(net);
        }
    }

    /// <summary>The freeways that begin in a hub, with the hub at their other end and their length.</summary>
    public (int Freeway, bool Forward, int To, double Length)[] From(int hub) => _from[hub] ??= Leading(hub);
    (int, bool, int, double)[] Leading(int hub) => _out[hub]
        .Select(o => (o.Freeway, o.Forward, HubOf(o.Forward ? Way(o.Freeway).To : Way(o.Freeway).From), Of(_hubs[hub].Region).Region.Freeways[o.Freeway - _firstFreeway[_hubs[hub].Region]].Line.Length + 2 * FreewayShape.Mouth)).ToArray();
    readonly (int, bool, int, double)[]?[] _from;

    /// <summary>The link of another network that a link leads on to at its gate.</summary>
    public Link Over(Link l)
    {
        var gate = l.Leaves!.Value;
        if (l.Network.Hub >= 0) return Freeway(gate.Freeway).Enter[gate];
        var plan = Way(gate.Freeway);
        return Hub(HubOf(gate.Forward ? plan.To : plan.From)).Enter[gate];
    }

    static Network Build(Freeway f, int index, IEnumerable<RailLine> rails)
    {
        var net = new Network(f.Plan.Name, -1, index) { Divided = !f.Narrow };
        double length = f.Line.Length;
        var (ox, oy) = f.Line.At(length / 2);
        (ox, oy) = (Math.Round(ox), Math.Round(oy));
        // where it runs over rails: a link of its own from the one line where cars stop to the other
        var over = new List<(double From, double To, Crossing Crossing)>();
        foreach (var rail in rails)
            foreach (var (c, i) in rail.Crossings.Select((c, i) => (c, i)).Where(o => o.c.Meet.Road.Line == f.Line))
            {
                var (x, y) = f.Line.At(c.Meet.At);
                net.Crossings.Add(new(x, y, true, false, net.Crossings.Count, (rail.Warns, i)));
                over.Add((c.Meet.At - c.Reach - RoadCrossing.Stop, c.Meet.At + c.Reach + RoadCrossing.Stop, net.Crossings[^1]));
            }
        over.Sort((a, b) => a.From.CompareTo(b.From));
        // where its parts begin and end
        var ahead = new List<double> { 0 };
        void Until(double to)
        {
            double from = ahead[^1];
            int n = (int)Math.Ceiling((to - from) / Longest);
            for (int i = 1; i <= n; i++) ahead.Add(i == n ? to : from + (to - from) * i / n);
        }
        // the lanes of the town's road come together and part in the first and the last one, which are as long as that takes
        if (over.Count > 0) ahead.Add(FreewayShape.Merge);
        foreach (var o in over) { Until(o.From); ahead.Add(o.To); }
        if (over.Count > 0) Until(length - FreewayShape.Merge);
        Until(length);
        int parts = ahead.Count - 1;
        foreach (bool forward in new[] { true, false })
        {
            var cuts = forward || over.Count == 0 ? ahead : ahead.Select(s => length - s).Reverse().ToList();
            Crossing? Over(int part) => over.Find(o => o.From == ahead[forward ? part : parts - 1 - part]).Crossing;
            Link New(LinkKind kind, int part, Func<double, double> off, Gate? leaves, int side = 0, Link? from = null)
            {
                double a = cuts[part], b = cuts[part + 1], end = Math.Min((a + b) / 2, length - (a + b) / 2);
                int n = (int)Math.Ceiling((b - a) / (kind == LinkKind.Turn ? .5 : 2));
                var points = Enumerable.Range(0, n + 1).Select(k =>
                {
                    double s = a + (b - a) * k / n;
                    if (!forward) s = length - s;
                    double share = (double)k / n, lane = off(share * share * (3 - 2 * share));
                    var (x, y) = f.Line.At(s, (forward ? 1 : -1) * (f.Lane(0, s) * (1 - lane) + f.Lane(1, s) * lane));
                    return new Vector3((float)(x - ox), (float)(y - oy), (float)f.Z(s));
                }).ToArray();
                var l = new Link(kind, f.Plan.Name, (float)((f.Speed ?? (end < 60 ? 45 : end < 160 || f.Narrow ? 60 : 80)) / 3.6), ox, oy, points) { Leaves = leaves, Side = side, From = from };
                net.Links.Add(l);
                return l;
            }
            var lanes = new Link[2][];
            for (int lane = 0; lane < 2; lane++)
            {
                var gate = new Gate(index, forward, lane);
                lanes[lane] = new Link[parts];
                for (int i = 0; i < parts; i++)
                {
                    var rail = lane < f.Lanes ? Over(i) : null;
                    lanes[lane][i] = New(rail != null ? LinkKind.Turn : LinkKind.Lane, i, _ => lane, i == parts - 1 ? gate : null, 0, rail != null ? lanes[lane][i - 1] : null);
                    rail?.Turns.Add(lanes[lane][i]);
                }
                for (int i = 1; i < parts; i++) lanes[lane][i - 1].Next.Add(lanes[lane][i]);
                net.Enter[gate] = lanes[lane][0];
            }
            if (f.Lanes == 1)
            {
                // one lane, which parts into two where it arrives. At a street, which has no second lane, that part is taken away again
                foreach (var l in lanes[1][..^1]) net.Links.Remove(l);
                net.Enter.Remove(new(index, forward, 1));
                lanes[0][^2].Next.Add(lanes[1][^1]);
                continue;
            }
            // where a car can get into the lane that it needs at the end
            for (int i = 1; i + 1 < parts; i += 3)
                foreach (int lane in new[] { 0, 1 })
                {
                    var shift = New(LinkKind.Shift, i, t => lane == 0 ? t : 1 - t, null, lane == 0 ? 1 : -1);
                    lanes[lane][i - 1].Next.Add(shift);
                    shift.Next.Add(lanes[1 - lane][i + 1]);
                }
        }
        foreach (var _ in net.Finish()) { }
        return net;
    }
}
