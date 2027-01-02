using System.Numerics;
using CityGen;

namespace Traffic;

/// <summary>Ways over roads without lanes, which only the player drives on: narrow ones, and the ends of streets on which nobody can turn around. They lead to the lanes and from them.</summary>
sealed class OffLanes
{
    const double Turns = 5;                                         // m that a road goes on, so that one can turn into it

    /// <summary>A way without lanes. Lane: where it meets the lanes and how it goes there, or null when it ends at the place that was looked for.</summary>
    public sealed record Path(List<Vector2> Way, (Vector2 At, Vector2 Goes)? Lane)
    {
        public float Length => Way.Zip(Way.Skip(1)).Sum(p => Vector2.Distance(p.First, p.Second));
    }

    readonly Plan _hub;
    readonly Network _net;
    readonly Crossings _crossings;
    readonly Road _road;
    readonly double _u;

    OffLanes(Plan hub, Network net, Road road, double u) => (_hub, _net, _crossings, _road, _u) = (hub, net, new(hub), road, u);

    /// <summary>Null when the place is on a road with lanes, or on none.</summary>
    public static OffLanes? Of(RoadMap map, Vector2 place)
    {
        for (int h = 0; h < map.Hubs; h++)
        {
            var (hub, net) = (map.Plan(h), map.Hub(h));
            foreach (var r in hub.Roads.OrderBy(r => r.Half))
                if (r.Locate(place.X - hub.X, place.Y - hub.Y, out double u, out double off) && u >= r.A && u <= r.B && Math.Abs(off) <= r.Half)
                    return hub.Roads.Exists(o => o.Locate(place.X - hub.X, place.Y - hub.Y, out double v, out double beside) && Math.Abs(beside) <= o.Half && Laned(net, hub, o, v)) ? null : new(hub, net, r, u);
        }
        return null;
    }

    /// <summary>
    /// The shortest way of a car that stands at a place and faces a way, to a goal, when one of the two is on a road without lanes. Null: both are on lanes.
    /// Fewer than two points: there is none. First, Last: m of it at both ends that have no lanes. Here: the car itself is on such a road.
    /// lanes: the way along the lanes to a goal, from a place and a heading, as Route.From gives it.
    /// </summary>
    public static (List<Vector2> Way, float First, float Last, bool Here)? Between(RoadMap map, Vector2 goal, Vector2 place, float heading, Func<Vector2, Vector2, float, List<Vector2>, bool> lanes)
    {
        var (here, there) = (Of(map, place), Of(map, goal));
        if (here == null && there == null) return null;
        var ahead = new Vector2(MathF.Cos(heading), MathF.Sin(heading));
        var firsts = here?.Ways(ahead, false, there) ?? [new([], (place, ahead))];
        var lasts = there?.Ways(null, true) ?? [new([], (goal, default))];
        var (best, least, first, last) = (new List<Vector2>(), float.MaxValue, 0f, 0f);
        foreach (var a in firsts)
        {
            if (a.Lane is not { } from)
            {
                if (a.Length < least) (best, least, first, last) = (a.Way, a.Length, a.Length, 0);
                continue;
            }
            foreach (var b in lasts)
            {
                var way = new List<Vector2>();
                if (b.Lane is not { } to || !lanes(to.At, from.At, MathF.Atan2(from.Goes.Y, from.Goes.X), way) || way.Count < 2) continue;
                // it must come to the corner from the side that the turn begins on
                if (there != null && Vector2.Dot(Vector2.Normalize(way[^1] - way[^2]), to.Goes) > 0) continue;
                List<Vector2> all = [.. a.Way, .. way.Where(p => (a.Way.Count == 0 || Vector2.Distance(p, a.Way[^1]) > 1) && (b.Way.Count == 0 || Vector2.Distance(p, b.Way[^1]) > 1)), .. Enumerable.Reverse(b.Way)];
                float length = all.Zip(all.Skip(1)).Sum(p => Vector2.Distance(p.First, p.Second));
                if (length < least) (best, least, first, last) = (all, length, a.Length, b.Length);
            }
        }
        return (best, first, last, here != null);
    }

    static bool Laned(Network net, Plan hub, Road r, double u)
    {
        if (u < r.A || u > r.B) return false;
        var (x, y) = r.At(u, 0);
        return net.Links.Exists(l => l.Kind == LinkKind.Lane && l.Road == r.Name && l.Closest((float)(x + hub.X), (float)(y + hub.Y)) is var (s, far) && far < r.Half + 1 && s > 0 && s < l.Length);
    }

    /// <summary>
    /// The shortest ways from here to each place where lanes begin, and to another place without lanes. goes: only the way that the car faces, or null for both.
    /// arrives: the car comes from there, so the ways are those of a car that drives them the other way around, on its own side of the road.
    /// </summary>
    public List<Path> Ways(Vector2? goes, bool arrives, OffLanes? to = null)
    {
        var found = new List<Path>();
        foreach (int way in new[] { 1, -1 })
            if (goes is not { } g || _road.Way(_u) is var (x, y) && (g.X * x + g.Y * y) * way >= 0) Follow(_road, _u, way, [], [_road]);
        return found;

        void Follow(Road r, double from, int way, List<Vector2> before, Road[] past)
        {
            // on straight to the place, or to where its own lanes begin, if those come first: a crossing has none, and a street may end in one
            bool there = to != null && to._hub == _hub && to._road == r && (to._u - from) * way >= 0;
            for (double u = from; u > r.A && u < r.B && (!there || (to!._u - u) * way > 0); u += way)
                if (Laned(_net, _hub, r, u)) { End(r, u, way, [.. before, .. Along(r, from, u)]); return; }
            if (there) { found.Add(new([.. before, .. Along(r, from, to!._u)], null)); return; }
            foreach (var c in _crossings[r].Where(c => (c.U - from) * way > 0))
                foreach (int side in new[] { 1, -1 })
                {
                    if (past.Contains(c.Other) || (side > 0 ? c.Other.B - c.V : c.V - c.Other.A) < Turns) continue;
                    if (Corner(r, c, way, side) is not { } line) continue;
                    // the turn begins some meters before the corner
                    var turn = line.SkipWhile(p => r.Locate(p.X, p.Y, out double at, out _) && (at - from) * way <= 0).ToList();
                    if (turn.Count == 0) continue;
                    List<Vector2> all = [.. before, .. Along(r, from, r.Locate(turn[0].X, turn[0].Y, out double begins, out _) ? begins : c.U), .. turn.Select(p => new Vector2((float)(p.X + _hub.X), (float)(p.Y + _hub.Y)))];
                    double on = c.Other.Locate(line[^1].X, line[^1].Y, out double v, out _) ? v : c.V;
                    if (Laned(_net, _hub, c.Other, on)) End(c.Other, on, side, all);
                    else Follow(c.Other, on, side, all, [.. past, c.Other]);
                }
        }

        void End(Road r, double u, int way, List<Vector2> all) => found.Add(new(all, (all[^1], r.Way(u) is var (x, y) ? new Vector2((float)x, (float)y) * way : default)));

        List<Vector2>? Corner(Road r, Meeting c, int way, int side)
        {
            foreach (double radius in new[] { 4.0, 3.2 })
                foreach (double early in new[] { 1.0, 2, 0 })
                    if (Mouth.Way(r, c.U, way, c.Other, c.V, side, radius, early, arrives) is { } line) return line;
            return null;
        }
        IEnumerable<Vector2> Along(Road r, double a, double b)
        {
            int n = Math.Max((int)Math.Abs(b - a), 1);
            for (int i = 0; i <= n; i++) if (r.At(a + (b - a) * i / n, 0) is var (x, y)) yield return new((float)(x + _hub.X), (float)(y + _hub.Y));
        }
    }
}
