namespace Traffic;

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
    /// The quickest way on from the end of a link, without that link, to one of the goals, or null. It stays in the network. not: a link to do without.
    /// The list is used again by the next call.
    /// </summary>
    public List<Link>? Find(Link from, Func<Link, bool> goal, out float seconds, Link? not = null, bool withFrom = false)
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
            if (l == not) return;
            // a queue takes its time: this spreads cars over the lanes, and leads them around a jam
            cost += l.Load * 2.5f + l.Length / l.Fastest + (l.Kind == LinkKind.Turn ? l.Side == 0 ? 2 : l.Side > 0 ? 4 : 7 : 0);
            if (_seen[l.Number] == _search && _cost[l.Number] <= cost) return;
            (_seen[l.Number], _cost[l.Number], _before[l.Number]) = (_search, cost, before);
            _open.Enqueue(l, cost);
        }
        if (withFrom) Reach(from, null, 0);
        else foreach (var l in from.Next) Reach(l, null, 0);
        while (_open.TryDequeue(out var l, out seconds))
        {
            if (seconds > _cost[l.Number]) continue;
            if (goal(l))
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

    /// <summary>The first freeway on the shortest way from a hub to another one, and the meters to go; false when no freeway leads there.</summary>
    public bool Toward(int from, int to, out (int Freeway, bool Forward) first, out double meters)
    {
        // backward from the goal: every freeway runs both ways
        var far = new Dictionary<int, double> { [to] = 0 };
        var open = new PriorityQueue<int, double>();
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
        (first, meters) = (default, far.GetValueOrDefault(from, double.MaxValue));
        foreach (var (freeway, forward, next, length) in map.From(from))
            if (far.TryGetValue(next, out double rest) && Math.Abs(rest + length - meters) < 1e-6) { first = (freeway, forward); return true; }
        return false;
    }

    /// <summary>The hub at the end of a freeway.</summary>
    public int End(int freeway, bool forward) => map.HubOf(forward ? map.Way(freeway).To : map.Way(freeway).From);
}
