namespace Traffic;

/// <summary>Where a way through a network ends: at a link, at a lane of a freeway, or at either lane of one.</summary>
public readonly record struct Goal(Link? Link = null, Gate? Gate = null, bool AnyLane = false)
{
    public bool Is(Link l) => Link != null ? l == Link : l.Leaves is { } g && Gate is { } to && (AnyLane ? g.Freeway == to.Freeway && g.Forward == to.Forward : g == to);
}

/// <summary>Finds ways: the quickest one inside a network, and the freeways that lead from hub to hub.</summary>
public sealed class Router(RoadMap map)
{
    readonly PriorityQueue<Link, float> _open = new(256);
    float[] _cost = new float[2048];
    Link?[] _before = new Link?[2048];
    int[] _seen = new int[2048];
    int _search;
    readonly List<Link> _way = new(128);

    /// <summary>
    /// The quickest way on from the end of a link, without that link, to a goal, or null. It stays in the network. not: a link to do without. wide: for a delivery truck, which leaves the wide roads only when it is on a narrow one already.
    /// The list is used again by the next call.
    /// </summary>
    public List<Link>? Find(Link from, in Goal goal, out float seconds, Link? not = null, bool withFrom = false, bool wide = false)
    {
        int count = from.Network.Links.Count;
        if (_cost.Length < count)
        {
            Array.Resize(ref _cost, count);
            Array.Resize(ref _before, count);
            Array.Resize(ref _seen, count);
        }
        _search++;
        _open.Clear();
        void Reach(Link l, Link? before, float cost)
        {
            if (l == not || wide && from.Wide && !l.Wide) return;
            if (wide && !l.Wide) cost += 60;
            // a queue takes its time: this spreads cars over the lanes, and leads them around a jam
            cost += (l.Shut ? 200 : 0) + l.Load * 2.5f + l.Length / l.Fastest + (l.Kind == LinkKind.Turn ? l.Around ? 25 : l.Side == 0 ? 2 : l.Side > 0 ? 4 : 7 : 0);
            if (_seen[l.Number] == _search && _cost[l.Number] <= cost) return;
            (_seen[l.Number], _cost[l.Number], _before[l.Number]) = (_search, cost, before);
            _open.Enqueue(l, cost);
        }
        if (withFrom) Reach(from, null, 0);
        else foreach (var l in from.Next) Reach(l, null, 0);
        while (_open.TryDequeue(out var l, out seconds))
        {
            if (seconds > _cost[l.Number]) continue;
            if (goal.Is(l))
            {
                _way.Clear();
                for (Link? at = l; at != null; at = _before[at.Number]) _way.Add(at);
                _way.Reverse();
                return _way;
            }
            if (l.Kind == LinkKind.In) continue;          // a parking space is no way past a queue: somebody may stand in it
            foreach (var o in l.Next) Reach(o, l, seconds);
        }
        seconds = float.MaxValue;
        return null;
    }

    /// <summary>Seconds along a link on an empty road, for the line to a quest, see WaysTo: at the speed of its road, and what a turn takes on top of that. As Find counts them, which keeps its own sum so that the traffic drives as recorded.</summary>
    internal static float Takes(Link l) => l.Length / l.Fastest + (l.Kind == LinkKind.Turn ? l.Around ? 25 : l.Side == 0 ? 2 : l.Side > 0 ? 4 : 7 : 0);

    readonly Dictionary<(int From, int To), ((int, bool) First, bool Leads)> _toward = new(256);
    readonly Dictionary<int, double> _far = new(64);
    readonly PriorityQueue<int, double> _hubs = new(64);

    /// <summary>The first freeway on the shortest way from a hub to another one; false when no freeway leads there.</summary>
    public bool Toward(int from, int to, out (int Freeway, bool Forward) first)
    {
        if (!_toward.TryGetValue((from, to), out var known)) {
            bool leads = Shortest(from, to, out first);
            _toward[(from, to)] = known = (first, leads);
        }
        first = known.First;
        return known.Leads;
    }

    bool Shortest(int from, int to, out (int Freeway, bool Forward) first)
    {
        // backward from the goal: every freeway runs both ways
        var (far, open) = (_far, _hubs);
        far.Clear();
        open.Clear();
        far[to] = 0;
        open.Enqueue(to, 0);
        while (open.TryDequeue(out int hub, out double d))
        {
            if (d > far[hub]) continue;
            if (hub == from) break;
            foreach (var (_, _, next, length) in map.From(hub))
                if (!far.TryGetValue(next, out double old) || old > d + length)
                {
                    far[next] = d + length;
                    open.Enqueue(next, d + length);
                }
        }
        first = default;
        double meters = far.GetValueOrDefault(from, double.MaxValue);
        foreach (var (freeway, forward, next, length) in map.From(from))
            if (far.TryGetValue(next, out double rest) && Math.Abs(rest + length - meters) < 1e-6) { first = (freeway, forward); return true; }
        return false;
    }

    /// <summary>The hub at the end of a freeway.</summary>
    public int End(int freeway, bool forward) => map.HubOf(forward ? map.Way(freeway).To : map.Way(freeway).From);
}
