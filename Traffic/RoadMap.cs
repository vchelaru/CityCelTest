using System.Numerics;
using CityGen;

namespace Traffic;

/// <summary>
/// The lanes of a region and how they are joined, from the roads, decks and freeways of its plan. It comes in networks, one for each hub and
/// one for each freeway, which are made when somebody first asks for them. No graphics.
/// </summary>
public sealed class RoadMap
{
    /// <summary>No lane is longer; long ones are several links.</summary>
    public const double Longest = 100;
    const double Cell = 500;
    readonly Region _region;
    readonly Network?[] _hubs, _freeways;
    readonly Dictionary<(int, int), List<(bool Hub, int Index)>> _near = new();
    readonly List<(int Freeway, bool Forward)>[] _out;

    public RoadMap(Region region)
    {
        _region = region;
        _hubs = new Network?[region.Hubs.Count];
        _freeways = new Network?[region.Freeways.Count];
        _from = new (int, bool, int, double)[]?[region.Hubs.Count];
        _out = region.Hubs.Select(_ => new List<(int, bool)>()).ToArray();
        void Enter(double x0, double y0, double x1, double y1, (bool, int) what)
        {
            for (int x = Index(x0); x <= Index(x1); x++)
                for (int y = Index(y0); y <= Index(y1); y++)
                {
                    if (!_near.TryGetValue((x, y), out var list)) _near[(x, y)] = list = new();
                    if (!list.Contains(what)) list.Add(what);
                }
        }
        for (int i = 0; i < _hubs.Length; i++)
            if (region.Plan.Hubs[i].Roads.Count > 0 && region.Hubs[i].Bounds is var b) Enter(b.X0, b.Y0, b.X1, b.Y1, (true, i));
        for (int i = 0; i < _freeways.Length; i++)
        {
            var f = region.Freeways[i];
            _out[HubOf(f.Plan.From)].Add((i, true));
            _out[HubOf(f.Plan.To)].Add((i, false));
            for (double s = 0; s < f.Line.Length; s += 50) if (f.Line.At(s) is var p) Enter(p.X - 60, p.Y - 60, p.X + 60, p.Y + 60, (false, i));
        }
    }

    static int Index(double v) => (int)Math.Floor(v / Cell);
    public int HubOf(FreewayEnd e) => _region.Plan.Hubs.IndexOf(e.Hub);

    public int Hubs => _hubs.Length;
    public int Freeways => _freeways.Length;
    public Plan Plan(int hub) => _region.Plan.Hubs[hub];
    public FreewayPlan Way(int freeway) => _region.Freeways[freeway].Plan;
    public Network Hub(int i) => _hubs[i] ??= HubRoads.Build(i, _region.Plan.Hubs[i], _region.Hubs[i], _region.Freeways);
    public Network Freeway(int i) => _freeways[i] ??= Build(i);

    /// <summary>Makes all of them, which otherwise happens when a car first needs one.</summary>
    public void All()
    {
        for (int i = 0; i < Hubs; i++) Hub(i);
        for (int i = 0; i < Freeways; i++) Freeway(i);
    }

    /// <summary>The networks that reach into the surroundings of a place.</summary>
    public void Near(double x, double y, double reach, List<Network> found)
    {
        found.Clear();
        for (int i = Index(x - reach); i <= Index(x + reach); i++)
            for (int k = Index(y - reach); k <= Index(y + reach); k++)
                if (_near.TryGetValue((i, k), out var list))
                    foreach (var what in list)
                        if ((what.Hub ? Hub(what.Index) : Freeway(what.Index)) is var net && !found.Contains(net)) found.Add(net);
    }

    /// <summary>The freeways that begin in a hub, with the hub at their other end and their length.</summary>
    public (int Freeway, bool Forward, int To, double Length)[] From(int hub) => _from[hub] ??= _out[hub]
        .Select(o => (o.Item1, o.Item2, HubOf(o.Item2 ? _region.Freeways[o.Item1].Plan.To : _region.Freeways[o.Item1].Plan.From), _region.Freeways[o.Item1].Line.Length + 2 * FreewayShape.Mouth)).ToArray();
    readonly (int, bool, int, double)[]?[] _from;

    /// <summary>The link of another network that a link leads on to at its gate.</summary>
    public Link Over(Link l)
    {
        var gate = l.Leaves!.Value;
        if (l.Network.Hub >= 0) return Freeway(gate.Freeway).Enter[gate];
        var plan = _region.Freeways[gate.Freeway].Plan;
        return Hub(HubOf(gate.Forward ? plan.To : plan.From)).Enter[gate];
    }

    Network Build(int index)
    {
        var f = _region.Freeways[index];
        var net = new Network(f.Plan.Name, -1, index);
        double length = f.Line.Length;
        var (ox, oy) = f.Line.At(length / 2);
        (ox, oy) = (Math.Round(ox), Math.Round(oy));
        int parts = (int)Math.Ceiling(length / Longest);
        foreach (bool forward in new[] { true, false })
        {
            Link New(LinkKind kind, int part, Func<double, double> off, Gate? leaves)
            {
                double a = length * part / parts, b = length * (part + 1) / parts, end = Math.Min((a + b) / 2, length - (a + b) / 2);
                int n = (int)Math.Ceiling((b - a) / 2);
                var points = Enumerable.Range(0, n + 1).Select(k =>
                {
                    double s = a + (b - a) * k / n;
                    if (!forward) s = length - s;
                    double share = (double)k / n, e = Math.Min(s, length - s), lane = off(share * share * (3 - 2 * share));
                    var (x, y) = f.Line.At(s, (forward ? 1 : -1) * (FreewayShape.Lane(0, e) * (1 - lane) + FreewayShape.Lane(1, e) * lane));
                    return new Vector3((float)(x - ox), (float)(y - oy), 0);
                }).ToArray();
                var l = new Link(kind, f.Plan.Name, (float)((end < 60 ? 45 : end < 160 ? 60 : 80) / 3.6), ox, oy, points) { Leaves = leaves };
                net.Links.Add(l);
                return l;
            }
            var lanes = new Link[2][];
            for (int lane = 0; lane < 2; lane++)
            {
                var gate = new Gate(index, forward, lane);
                lanes[lane] = Enumerable.Range(0, parts).Select(i => New(LinkKind.Lane, i, _ => lane, i == parts - 1 ? gate : null)).ToArray();
                for (int i = 1; i < parts; i++) lanes[lane][i - 1].Next.Add(lanes[lane][i]);
                net.Enter[gate] = lanes[lane][0];
            }
            // where a car can get into the lane that it needs at the end
            for (int i = 1; i + 1 < parts; i += 3)
                foreach (int lane in new[] { 0, 1 })
                {
                    var shift = New(LinkKind.Shift, i, t => lane == 0 ? t : 1 - t, null);
                    lanes[lane][i - 1].Next.Add(shift);
                    shift.Next.Add(lanes[1 - lane][i + 1]);
                }
        }
        net.Finish();
        return net;
    }
}
