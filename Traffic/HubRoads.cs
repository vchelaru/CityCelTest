using System.Numerics;
using CityGen;

namespace Traffic;

/// <summary>
/// Makes the network of a hub from the roads and decks of its plan: lanes on the left side of every road, turns at every crossing, and spaces
/// at the curb where the city has parked no car. Alleys and roads of 3 m are left out: two cars can't pass there.
/// </summary>
static class HubRoads
{
    const double Zebra = 4.9, Line = 1.2;                       // m from the edge of a crossing to where a car waits
    const double Parked = 2.6, Shy = .85, Swing = 9;            // the middle of a car at the curb; of one that drives past it; m to get in and out
    const double Broad = 1.1;                                   // m from the middle of the road, at least, for the middle of a truck
    const double Open = 25;                                     // m from the last crossing to the end of a street, at least, for cars to go there
    const double Stop = 2;                                      // m from the rails to the line on the road, see CityBuilder.PlaceLevelCrossing
    const double Between = 28;                                  // m from one space to the next

    /// <summary>A road or a deck. U runs along it, and off is to the left of that.</summary>
    sealed class Way
    {
        public required string Name;
        public required double Half, A, B;
        public required double[] Lanes;                          // the middle of each, from the middle of the road outward
        public required int Rank;
        public required float Speed;
        public required Func<double, double, (double X, double Y)> At;
        public (double X, double Y) Along(double u)
        {
            var (p, q) = (At(u + .5, 0), At(u - .5, 0));
            double l = Math.Sqrt((p.X - q.X) * (p.X - q.X) + (p.Y - q.Y) * (p.Y - q.Y));
            return ((p.X - q.X) / l, (p.Y - q.Y) / l);
        }
        public Func<double, double>? Height;                     // of a deck
        public Func<double, double, double?>? Over;              // the same at a place, or null beside it
        public Road? Road;
        public bool Vertical;
        public Gate?[]? Out;                                     // of the short piece where a freeway begins. Null: this lane does not go on
        public Gate[]? In;
        public readonly List<(double U, int Way, Node Node)> Ends = new();        // Way: 1 where the road goes on toward +u from the node
        public List<(double U, int Side, bool Space)> Curb = new();          // parked cars and spaces; side 1 is the left
        public List<(double U, int Side)> Free = new();
        /// <summary>Where a ramp leaves or joins its outer lane, and which way that lane runs. Then: the link of that lane that ends there, and the one that begins there.</summary>
        public readonly Dictionary<(double U, int Dir), (Link? Before, Link? After)> Forks = new();
        /// <summary>Where it runs over rails, and how far from there a car waits.</summary>
        public readonly List<(double U, double Reach, Crossing Crossing)> Rails = new();
    }

    sealed class Node(double x, double y)
    {
        public double X = x, Y = y;
        public readonly List<(Way Way, double U)> Ways = new();
        public readonly List<Arm> Arms = new();
    }
    /// <summary>A road that leaves a crossing. In: the last links of its lanes toward the crossing. Out: the first ones away from it.</summary>
    sealed class Arm { public required Way Way; public required int Dir; public required double Pad; public required double From; public required bool Vertical; public Link?[] In = [], Out = []; }

    static float Kmh(double v) => (float)(v / 3.6);

    /// <summary>In short steps, see Beside.</summary>
    public static IEnumerable<Network?> Build(int index, Plan plan, Layout layout, IReadOnlyList<Freeway> freeways, int firstFreeway)
    {
        var net = new Network(plan.Name, index, -1);
        double Ground(double x, double y) => (layout.Relief?.At(x + plan.X, y + plan.Y) ?? 0) + layout.Rise;
        var crossings = new Crossings(plan);
        var ways = plan.Roads.Where(r => r.Class is not ("alley" or "narrow")).Select(r => Of(r, plan, layout, crossings)).ToList();
        foreach (var rails in layout.Railways)
            foreach (var (c, i) in rails.Crossings.Select((c, i) => (c, i)))
            {
                if (ways.Find(w => w.Road?.Name == c.Road.Name) is not { } w) continue;
                var (x, y) = c.Road.At(c.U, 0);
                var crossing = new Crossing(x + plan.X, y + plan.Y, true, false, net.Crossings.Count, (rails.Times, i));
                net.Crossings.Add(crossing);
                w.Rails.Add((c.U, c.Reach + Stop, crossing));
            }
        var nodes = new List<Node>();
        Node NodeAt(double x, double y)
        {
            var n = nodes.Find(n => Math.Abs(n.X - x) <= 1 && Math.Abs(n.Y - y) <= 1);
            if (n == null) nodes.Add(n = new(x, y));
            return n;
        }
        void Join(Node n, Way w, double u) { if (!n.Ways.Exists(o => o.Way == w)) n.Ways.Add((w, u)); }

        foreach (var v in ways.Where(w => w.Vertical))
            foreach (var h in ways.Where(w => !w.Vertical))
                if (v.Road!.C >= h.A - 1 && v.Road.C <= h.B + 1 && h.Road!.C >= v.A - 1 && h.Road.C <= v.B + 1)
                {
                    var n = NodeAt(v.Road.C, h.Road.C);
                    Join(n, v, h.Road.C);
                    Join(n, h, v.Road.C);
                }
        // and where a road bends or runs at an angle
        foreach (var w in ways.Where(w => w.Road != null).ToList())
        {
            void Meet(double u, Road other, double v)
            {
                if (ways.Find(o => o.Road == other) is not { } o) return;
                // the end of a road may lie a little beside the middle of the other one, and the two still meet only once
                var n = nodes.Find(n => n.Ways.Exists(m => m.Way == w && Math.Abs(m.U - u) < 4 || m.Way == o && Math.Abs(m.U - v) < 4)) ?? (w.Road!.At(u, 0) is var (x, y) ? NodeAt(x, y) : null!);
                Join(n, w, u);
                Join(n, o, v);
            }
            foreach (var c in crossings[w.Road!]) if (w.Road!.Course != null || c.Other.Course != null) Meet(c.U, c.Other, c.V);
            foreach (var j in crossings.Joints.Where(j => j.A == w.Road)) Meet(j.U, j.B, j.V);
        }
        foreach (var d in plan.Decks)
        {
            // the deck of the layout, moved back to the coordinates of the plan
            var deck = layout.Decks.First(o => o.Name == d.Name).Moved(-plan.X, -plan.Y);
            var way = new Way
            {
                Name = d.Name, Half = d.Half, A = 0, B = deck.Line.Length, Lanes = [d.Half > 3.9 ? d.Half / 2 : 1.6], Rank = 1, Speed = Kmh(d.Half > 3.9 ? 50 : 30),
                At = (s, off) => deck.Line.At(s, off), Height = s => deck.At(s).Z + layout.Rise, Over = (x, y) => deck.Over(x, y) + layout.Rise,
            };
            ways.Add(way);
            foreach (double s in new[] { 0, deck.Line.Length })
            {
                var p = deck.Line.At(s);
                foreach (var r in ways.Where(w => w.Road is { Course: null }))
                {
                    double u = r.Vertical ? p.Y : p.X, off = r.Vertical ? p.X - r.Road!.C : p.Y - r.Road!.C;
                    if (u < r.A - 1 || u > r.B + 1 || Math.Abs(off) > r.Half + 1) continue;
                    var (x, y) = r.Road.At(u, 0);
                    var n = NodeAt(x, y);
                    Join(n, r, u);
                    Join(n, way, s);
                    break;
                }
            }
        }
        foreach (var (f, i) in freeways.Select((f, i) => (f, firstFreeway + i)))
            foreach (bool from in new[] { true, false })
            {
                var e = from ? f.Plan.From : f.Plan.To;
                if (e.Hub != plan) continue;
                double end = e.Place().U, road = e.Side > 0 ? e.Road.B : e.Road.A;
                var main = ways.First(w => w.Road == e.Road);
                bool street = e.Road.Class == "street";
                var stub = new Way
                {
                    Name = main.Name, Half = main.Half, A = e.Side > 0 ? end : end - FreewayShape.Mouth, B = e.Side > 0 ? end + FreewayShape.Mouth : end, Lanes = street ? main.Lanes : [FreewayShape.Lane(0, 0), FreewayShape.Lane(1, 0)],
                    Rank = main.Rank, Speed = main.Speed, At = main.At, Vertical = main.Vertical, Out = street ? [new(i, from, 0)] : [new(i, from, 0), f.Lanes == 1 ? null : new(i, from, 1)], In = street ? [new(i, !from, 0)] : [new(i, !from, 0), new(i, !from, 1)],
                };
                ways.Add(stub);
                var (x, y) = e.Road.At(road, 0);
                var n = nodes.Find(n => n.Ways.Exists(w => w.Way == main && Math.Abs(w.U - road) <= 1)) ?? NodeAt(x, y);
                Join(n, main, road);
                Join(n, stub, end);
                // past the last crossing nobody parks: they would have to come from the freeway, or leave over it
                double last = nodes.SelectMany(n => n.Ways).Where(o => o.Way == main).Select(o => o.U).Where(u => Math.Abs(u - road) > 1).DefaultIfEmpty(road).MaxBy(u => u * e.Side);
                main.Free.RemoveAll(f => (f.U - last) * e.Side > 0);
                main.Curb.RemoveAll(o => o.Space && (o.U - last) * e.Side > 0);
            }

        // ---- where ramps leave and join: the lane is cut there, and nobody parks beside it
        foreach (var r in layout.Ramps)
            foreach (var (end, back) in new[] { (r.From, 0.0), (r.To, Ramp.Lane) })
            {
                if (ways.Find(w => w.Name == end.Name && w.Out == null) is not { } w) continue;
                w.Forks[(end.At, end.Way)] = default;
                double a = end.At - end.Way * back, b = a + end.Way * Ramp.Lane;
                w.Free.RemoveAll(f => f.Side == end.Way && f.U > Math.Min(a, b) - Swing - 6 && f.U < Math.Max(a, b) + Swing + 6);
                w.Curb.RemoveAll(o => o.Space && o.Side == end.Way && o.U > Math.Min(a, b) - Swing - 6 && o.U < Math.Max(a, b) + Swing + 6);
            }

        // a street or a main road that ends in the open: cars turn around there. A lane is too narrow for a taxi to do that, and an avenue is too wide
        foreach (var w in ways.Where(w => w.Road is { Class: "street" or "main" }))
            foreach (double end in new[] { w.A, w.B })
            {
                var met = nodes.SelectMany(n => n.Ways).Where(o => o.Way == w).ToList();
                if (met.Count == 0 || met.Select(o => o.U).Concat(w.Rails.Select(o => o.U)).Min(u => Math.Abs(u - end)) < Open) continue;
                var (x, y) = w.At(end, 0);
                var n = new Node(x, y);
                n.Ways.Add((w, end));
                nodes.Add(n);
                // nobody parks where they need the room
                w.Free.RemoveAll(f => Math.Abs(f.U - end) < Open + 5);
                w.Curb.RemoveAll(o => o.Space && Math.Abs(o.U - end) < Open + 5);
            }

        yield return null;
        // ---- the roads that leave each crossing, and where on them a car waits
        foreach (var n in nodes)
        {
            foreach (var (w, u) in n.Ways)
            {
                bool Across(Way o, double v) => w.Along(u) is var a && o.Along(v) is var b && Math.Abs(a.X * b.X + a.Y * b.Y) < (Bent(w, o) ? .85 : .5);
                Meeting? With(Way o) => w.Road == null || o.Road == null ? null : crossings[w.Road].Find(c => c.Other == o.Road && Math.Abs(c.U - u) < 1);
                var across = n.Ways.Where(o => Across(o.Way, o.U)).Select(o => o.Way).ToList();
                foreach (int dir in new[] { 1, -1 })
                {
                    if (dir > 0 ? w.B < u + 6 : w.A > u - 6) continue;
                    // a deck and a freeway begin at the edge of the crossing already
                    double edge = w.Road == null || across.Count == 0 ? 0 : across.Max(o => With(o)?.Half ?? o.Half);
                    double pad = across.Count == 0 ? 4 : w.Out != null ? 5 : (w.Road?.Zebras ?? w.Rank < 2) && across.Exists(o => o.Road is { Zebras: true }) ? Zebra : Line;
                    n.Arms.Add(new() { Way = w, Dir = dir, Pad = pad, From = u + dir * edge, Vertical = across.Select(o => With(o)?.NorthSouth).FirstOrDefault(v => v != null) ?? w.Vertical });
                    w.Ends.Add((u + dir * (edge + pad), dir, n));
                }
            }
        }

        foreach (var w in ways.Where(w => w.Road != null))
        {
            var on = nodes.SelectMany(n => n.Ways.Where(o => o.Way == w).Select(o => (Node: n, o.U))).OrderBy(o => o.U).ToList();
            foreach (var (a, b) in on.Zip(on.Skip(1)))
            {
                double room = w.Ends.Find(e => e.Node == b.Node && e.Way < 0).U - w.Ends.Find(e => e.Node == a.Node && e.Way > 0).U;
                string Others(Node n) => string.Join(" and ", n.Ways.Where(o => o.Way != w).Select(o => o.Way.Name).Distinct());
                if (room < 1) net.TooClose.Add((w.Road!, (Others(a.Node), a.U), (Others(b.Node), b.U), b.U - a.U + 1 - room));
            }
        }

        // ---- lanes
        foreach (var w in ways)
            foreach (int dir in new[] { 1, -1 })
                for (int lane = 0; lane < w.Lanes.Length; lane++)
                {
                    foreach (var (first, start, last, stop) in Runs(w, dir))
                        Lay(net, plan, w, dir, lane, first, start, last, stop, Ground);
                    yield return null;
                }

        foreach (var r in layout.Ramps) Lay(net, plan, layout, r, ways, Ground);

        // ---- turns
        foreach (var n in nodes)
        {
            bool lights = n.Ways.Exists(a => a.Way.Road is { } r && crossings[r].Exists(c => (r.Course != null || c.Other.Course != null) && Math.Abs(c.U - a.U) < 1 && Crossings.Lit(r, c.Other))) || n.Ways.Exists(a => a.Way.Road is { Vertical: true } v && n.Ways.Exists(b => b.Way.Road is { Vertical: false } h && Crossings.Lit(v, h)));
            var c = new Crossing(n.X + plan.X, n.Y + plan.Y, lights, n.Arms.Count <= 2, net.Crossings.Count);
            net.Crossings.Add(c);
            if (n.Arms.Count == 1) Around(net, plan, c, n.Arms[0]);
            else foreach (var a in n.Arms) Turns(net, plan, c, n, a, Ground);
            yield return null;
        }
        foreach (var _ in net.Finish()) yield return null;
        yield return net;
    }

    static Way Of(Road r, Plan plan, Layout layout, Crossings crossings)
    {
        var w = new Way
        {
            Name = r.Name, Half = r.Half, A = r.A, B = r.B, Rank = r.Rank, Road = r, Vertical = r.Vertical,
            Lanes = r.Class switch { "avenue" => [1.9, 5.3, 8.7], "main" => [FreewayShape.Lane(0, 0), FreewayShape.Lane(1, 0)], "street" => [1.6], "quiet" or "old" => [1.25], _ => [.95] },
            Speed = Kmh(r.Class switch { "avenue" => 50, "main" => 40, "street" => 30, "old" => 25, _ => 20 }),
            At = (u, off) => r.At(u, r.Vertical ? -off : off),
        };
        if (r.Rank != 1 || r.Flush) return w;                    // where people walk on the edge of the road nobody parks
        int left = r.Vertical ? -1 : 1;                          // the side of the plan's coordinates that is left of +u
        foreach (var p in layout.Sections.Where(s => s.Title == $"road {r.Name}").SelectMany(s => s.Pieces).Where(p => p.Name is "car" or "truck"))
        {
            double x = p.X - plan.X, y = p.Y - plan.Y;
            if (r.Locate(x, y, out double at, out double off)) w.Curb.Add((at, Math.Sign(off) * left, false));
        }
        var across = crossings[r];
        foreach (int side in new[] { 1, -1 })
        {
            double last = double.MinValue;
            for (double u = Math.Ceiling(r.A / 14) * 14 + 7; u <= r.B; u += 14)          // where the city parks its cars too
            {
                if (u - last < Between || u < r.A + 16 || u > r.B - 16 || across.Exists(o => Math.Abs(u - o.U) < o.Half + 16) || layout.LevelCrossings.Exists(c => c.Road == r && Math.Abs(u - c.U) < c.Reach + Stop + Swing + 1)) continue;
                if (w.Curb.Exists(c => c.Side == side && Math.Abs(c.U - u) < 12) || plan.Landmarks.Exists(l => l.Road == r && Math.Abs(l.At - u) < 10)) continue;
                w.Free.Add((u, side));
                last = u;
            }
        }
        w.Curb.AddRange(w.Free.Select(f => (f.U, f.Side, true)));
        return w;
    }

    /// <summary>The stretches of a road between two crossings, in one direction. A freeway's lanes go on at the end where no crossing is.</summary>
    static IEnumerable<(Node? First, double Start, Node? Last, double Stop)> Runs(Way w, int dir)
    {
        if (w.Out != null)
        {
            var (u, way, node) = w.Ends[0];
            double far = way > 0 ? w.B : w.A;
            yield return dir == way ? (node, u, null, far) : (null, far, node, u);
            yield break;
        }
        foreach (var (start, way, node) in w.Ends.Where(e => e.Way == dir))
        {
            var next = w.Ends.Where(e => e.Way == -dir && (e.U - start) * dir > 0).OrderBy(e => Math.Abs(e.U - start)).ToList();
            if (next.Count > 0) yield return (node, start, next[0].Node, next[0].U);
        }
    }

    static double Smooth(double t) { t = Math.Clamp(t, 0, 1); return t * t * (3 - 2 * t); }

    static void Lay(Network net, Plan plan, Way w, int dir, int lane, Node? first, double start, Node? last, double stop, Func<double, double, double> ground)
    {
        if (last == null && w.Out![lane] == null) return;
        // closer to the middle beside parked cars
        double Off(double u)
        {
            double off = w.Lanes[lane];
            if (w.Curb.Count == 0) return dir * off;
            double before = 999, after = 999;                       // m to the parked car on each side
            foreach (var c in w.Curb)
                if (c.Side != dir) continue;
                else if (c.U <= u) before = Math.Min(before, u - c.U);
                else after = Math.Min(after, c.U - u);
            // between two that are close it goes back only as far as it can without a sharp corner, for which traffic would brake
            double room = Math.Clamp((before + after) / 2 - Swing, .1, 8);
            return dir * (Shy + (off - Shy) * Math.Pow(room / 8, 3) * Smooth((Math.Min(before, after) - Swing) / room));
        }
        Vector3 Point(double u, double off)
        {
            var (x, y) = w.At(u, off);
            return new((float)x, (float)y, (float)(w.Height?.Invoke(u) ?? ground(x, y)));
        }
        // beside a parked car, or where even two small ones only just pass each other
        bool Narrow(double a, double b) => w.Rank > 1 || Enumerable.Range(0, (int)Math.Abs(b - a) + 2).Any(i => Math.Abs(Off(a + (b - a) * i / ((int)Math.Abs(b - a) + 1))) < Broad);
        Vector3[] Points(double a, double b, Func<double, double> off, double step)
        {
            int n = Math.Max((int)Math.Ceiling(Math.Abs(b - a) / step), 1);
            return Enumerable.Range(0, n + 1).Select(i => a + (b - a) * i / n).Select(u => Point(u, off(u))).ToArray();
        }
        Link New(LinkKind kind, Vector3[] points, Gate? leaves = null, bool narrow = false)
        {
            var l = new Link(kind, w.Name, kind == LinkKind.Lane ? w.Speed : Kmh(15), plan.X, plan.Y, points) { Leaves = leaves, Rank = w.Rank, Vertical = w.Vertical, Side = kind == LinkKind.In ? 1 : kind == LinkKind.Out ? -1 : 0, Narrow = narrow };
            net.Links.Add(l);
            return l;
        }

        var free = w.Free.Where(f => f.Side == dir && (f.U - start) * dir > Swing && (stop - f.U) * dir > Swing).Select(f => f.U).OrderBy(u => u * dir).ToList();
        var cuts = new List<double> { start };
        foreach (double u in free) { cuts.Add(u - dir * Swing); cuts.Add(u + dir * Swing); }
        var rails = w.Rails.Where(r => (r.U - start) * dir > 0 && (stop - r.U) * dir > 0).ToList();
        foreach (var r in rails) { cuts.Add(r.U - dir * r.Reach); cuts.Add(r.U + dir * r.Reach); }
        var forks = lane == w.Lanes.Length - 1 ? w.Forks.Keys.Where(f => f.Dir == dir && (f.U - start) * dir > 1 && (stop - f.U) * dir > 1).ToList() : [];
        cuts.AddRange(forks.Select(f => f.U));
        cuts.Add(stop);
        cuts.Sort((a, b) => (a * dir).CompareTo(b * dir));
        var links = new List<(double A, double B, Link Link)>();
        for (int i = 0; i + 1 < cuts.Count; i++)
        {
            double a = cuts[i], b = cuts[i + 1];
            if (rails.Find(r => a < r.U != b < r.U).Crossing is { } over)
            {
                // straight on through a crossing of its own
                var from = links[^1].Link;
                var turn = new Link(LinkKind.Turn, w.Name, w.Speed, plan.X, plan.Y, Points(a, b, Off, .5)) { From = from, Rank = w.Rank, Vertical = w.Vertical, Narrow = Narrow(a, b) };
                from.Next.Add(turn);
                net.Links.Add(turn);
                over.Turns.Add(turn);
                links.Add((a, b, turn));
                continue;
            }
            int parts = (int)Math.Ceiling(Math.Abs(b - a) / RoadMap.Longest);
            for (int k = 0; k < parts; k++)
            {
                double p = a + (b - a) * k / parts, q = k + 1 == parts ? b : a + (b - a) * (k + 1) / parts;
                var l = New(LinkKind.Lane, Points(p, q, Off, 1), q == stop && last == null ? w.Out![lane] : null, Narrow(p, q));
                if (links.Count > 0) links[^1].Link.Next.Add(l);
                links.Add((p, q, l));
            }
        }
        foreach (double u in free)
        {
            double a = u - dir * Swing, b = u + dir * Swing;
            // with both axles at the curb: a taxi that stands at an angle leaves no room for another one
            double axle = dir * 1.4;
            var into = New(LinkKind.In, Points(a, u, v => Off(a) + (dir * Parked - Off(a)) * Smooth((v - a) / (u - axle - a)), .5));
            var away = New(LinkKind.Out, Points(u, b, v => dir * Parked + (Off(b) - dir * Parked) * Smooth((v - u - axle) / (b - u - axle)), .5));
            into.Next.Add(away);
            links.First(l => l.B == a).Link.Next.Add(into);
            away.Next.Add(links.First(l => l.A == b).Link);
            net.Spaces.Add(new(into, away));
        }

        foreach (var f in forks) w.Forks[f] = (links.Find(l => l.B == f.U).Link, links.Find(l => l.A == f.U).Link);

        if (first != null) Set(first.Arms.Find(m => m.Way == w && m.Dir == dir)!, true, links[0].Link);
        else net.Enter[w.In![lane]] = links[0].Link;
        if (last != null) Set(last.Arms.Find(m => m.Way == w && m.Dir == -dir)!, false, links[^1].Link);
        void Set(Arm arm, bool isOut, Link l)
        {
            if (arm.In.Length == 0) (arm.In, arm.Out) = (new Link?[w.Lanes.Length], new Link?[w.Lanes.Length]);
            (isOut ? arm.Out : arm.In)[lane] = l;
        }
    }

    /// <summary>
    /// The lane of a ramp. It leaves the outer lane of one road without a crossing, and at its end it changes into the outer lane of the other one as
    /// a car changes lanes on a freeway: whoever is in that lane goes first.
    /// </summary>
    static void Lay(Network net, Plan plan, Layout layout, Ramp ramp, List<Way> ways, Func<double, double, double> ground)
    {
        Way? Of(string name) => ways.Find(w => w.Name == name && w.Out == null);
        if (Of(ramp.From.Name) is not { } from || Of(ramp.To.Name) is not { } to) return;
        if (!from.Forks.TryGetValue((ramp.From.At, ramp.From.Way), out var leaves) || leaves.Before == null || !to.Forks.TryGetValue((ramp.To.At, ramp.To.Way), out var joins) || joins.After == null) return;
        // the deck of the layout, moved back to the coordinates of the plan
        var deck = ramp.Deck.Moved(-plan.X, -plan.Y);
        double length = deck.Line.Length;
        // on the ramp, or so far on the way from it to the lane beside it
        Vector3 Point(double s, Way? beside = null, double u = 0, int dir = 0, double share = 0)
        {
            var (x, y) = deck.Line.At(s);
            if (beside != null && beside.At(u, dir * beside.Lanes[^1]) is var (bx, by)) (x, y) = (x + (bx - x) * share, y + (by - y) * share);
            return new((float)x, (float)y, (float)(deck.At(s).Z + layout.Rise));
        }
        Link New(LinkKind kind, IEnumerable<Vector3> points)
        {
            var l = new Link(kind, ramp.Deck.Name, Kmh(60), plan.X, plan.Y, points.ToArray()) { Rank = 1, Side = kind == LinkKind.Shift ? -1 : 0 };
            net.Links.Add(l);
            return l;
        }
        // across without a bend where it begins and ends, since the ramp may bend right up to there
        static double Gently(double t) => t * t * t * (10 - 15 * t + 6 * t * t);
        int n = (int)Ramp.Lane, parts = (int)Math.Ceiling((length - 2 * Ramp.Lane) / RoadMap.Longest);
        var last = New(LinkKind.Lane, Enumerable.Range(0, n + 1).Select(i => Point(i, from, ramp.From.At + ramp.From.Way * i, ramp.From.Way, 1 - Gently((double)i / n))));
        leaves.Before.Next.Add(last);
        for (int k = 0; k < parts; k++)
        {
            double a = Ramp.Lane + (length - 2 * Ramp.Lane) * k / parts, b = Ramp.Lane + (length - 2 * Ramp.Lane) * (k + 1) / parts;
            int steps = (int)Math.Ceiling(b - a);
            var next = New(LinkKind.Lane, Enumerable.Range(0, steps + 1).Select(i => Point(a + (b - a) * i / steps)));
            last.Next.Add(next);
            last = next;
        }
        var merge = New(LinkKind.Shift, Enumerable.Range(0, n + 1).Select(i => Point(length - Ramp.Lane + i, to, ramp.To.At - ramp.To.Way * (n - i), ramp.To.Way, Gently((double)i / n))));
        last.Next.Add(merge);
        merge.Next.Add(joins.After);
    }

    /// <summary>The ways through a crossing for the cars that come in on one road: left from the outer lane, right from the inner one, straight on from all.</summary>
    static void Turns(Network net, Plan plan, Crossing c, Node n, Arm a, Func<double, double, double> ground)
    {
        int count = a.In.Length;
        for (int lane = 0; lane < count; lane++)
        {
            if (a.In[lane] is not { } link) continue;
            var end = link.At(link.Length);
            var way = link.Way(link.Length);
            var to = new List<(Arm Arm, int Side)>();
            foreach (var b in n.Arms)
            {
                if (b == a || b.Out.Length == 0 || b.Out[0] == null) continue;
                var o = b.Out[0]!.Way(0);
                float angle = MathF.Atan2(way.X * o.Y - way.Y * o.X, Vector2.Dot(way, o));
                to.Add((b, MathF.Abs(angle) < .5f ? 0 : MathF.Sign(angle)));
            }
            var allowed = to.Where(t => t.Side == 0 || t.Side > 0 && lane == count - 1 || t.Side < 0 && lane == 0).ToList();
            // a middle lane that can't go on straight goes wherever it can
            if (allowed.Count == 0) allowed = to;
            foreach (var (arm, side) in allowed)
                for (int k = 0; k < arm.Out.Length; k++)
                {
                    int m = arm.Way.Out is { } gates && Array.IndexOf(gates, null) is > 0 and var some ? some : arm.Out.Length;       // both lanes go into the one of a narrow road
                    if (side == 0 && !(k == Math.Min(lane, m - 1) || lane == count - 1 && k > lane)) continue;
                    if (arm.Out[k] is not { } next) continue;
                    var start = next.At(0);
                    var (from, onto) = (a.Way.Over, arm.Way.Over);
                    bool deck = from != null || onto != null;
                    // on a bent road the turn begins and ends at the crossing itself: a line straight on from the stop line would run over the curb
                    var (before, after) = (Edge(a, new(end.X, end.Y), way), Edge(arm, new(start.X, start.Y), next.Way(0)));
                    var points = Path(before[^1].At, before[^1].Way, after[^1].At, after[^1].Way, side, side < 0 && n.Arms.Count == 2 ? 7 : 12, side > 0 ? Corner(n, a, way, arm, next.Way(0)) : null);
                    points = before.SkipLast(1).Select(p => p.At).Concat(points).Concat(after.SkipLast(1).Reverse().Select(p => p.At)).ToList();
                    // a deck begins at the edge of the crossing, so the car is on the road first and then on its ramp
                    var solid = points.Select(p => new Vector3(p.X, p.Y, (float)(from?.Invoke(p.X, p.Y) ?? onto?.Invoke(p.X, p.Y) ?? ground(p.X, p.Y)))).ToArray();
                    var turn = new Link(LinkKind.Turn, a.Way.Name, Math.Min(a.Way.Speed, arm.Way.Speed), plan.X, plan.Y, solid) { From = link, Side = side, Across = side == 0 ? Math.Sign(k - lane) : 0, Rank = a.Way.Rank, Vertical = a.Vertical,
                        Narrow = side > 0 && deck };                // its wall begins at the corner
                    turn.Next.Add(next);
                    link.Next.Add(turn);
                    net.Links.Add(turn);
                    c.Turns.Add(turn);
                }
        }
    }

    /// <summary>Back out of the end of a street. On a main road only from the outer lane into the other outer one: the inner ones leave no room for that.</summary>
    static void Around(Network net, Plan plan, Crossing c, Arm a)
    {
        const int steps = 12;
        Link link = a.In[^1]!, next = a.Out[^1]!;
        var (p, q, way) = (link.At(link.Length), next.At(0), link.Way(link.Length));
        Vector3 middle = (p + q) / 2, side = p - middle, ahead = new Vector3(way.X, way.Y, 0) * side.Length();
        var points = Enumerable.Range(0, steps + 1).Select(i => MathF.SinCos(MathF.PI * i / steps) is var (sin, cos) ? middle + side * cos + ahead * sin : default).ToArray();
        var turn = new Link(LinkKind.Turn, a.Way.Name, a.Way.Speed, plan.X, plan.Y, points) { From = link, Side = -1, Around = true, Narrow = true, Rank = a.Way.Rank, Vertical = a.Vertical };
        turn.Next.Add(next);
        link.Next.Add(turn);
        net.Links.Add(turn);
        c.Turns.Add(turn);
    }

    static bool Bent(Way a, Way b) => a.Road?.Course != null || b.Road?.Course != null;

    /// <summary>From where a lane ends beside a crossing to the edge of that crossing, along a road that bends. On a straight one only the first place.</summary>
    static List<(Vector2 At, Vector2 Way)> Edge(Arm a, Vector2 at, Vector2 way)
    {
        var all = new List<(Vector2 At, Vector2 Way)> { (at, way) };
        if (a.Way.Road is not { Course: not null } r || !r.Locate(at.X, at.Y, out double u, out double off)) return all;
        int n = (int)(Math.Abs(a.From - u) / .5), to = Math.Sign(Vector2.Dot(way, r.Way(u) is var (x, y) ? new((float)x, (float)y) : default));
        for (int i = 1; i <= n; i++)
        {
            double v = u + (a.From - u) * i / n;
            var ((px, py), (wx, wy)) = (r.At(v, off), r.Way(v));
            all.Add((new((float)px, (float)py), new Vector2((float)wx, (float)wy) * to));
        }
        return all;
    }

    /// <summary>The corner of the sidewalk between two roads, for a car that turns left from one into the other.</summary>
    static Vector2 Corner(Node n, Arm a, Vector2 aWay, Arm b, Vector2 bWay)
    {
        if (a.Way.Road is not { } r || b.Way.Road is not { } o || r.Course == null && o.Course == null) return new Vector2((float)n.X, (float)n.Y) - aWay * (float)b.Way.Half + bWay * (float)a.Way.Half;
        // left of the way that the car drives: toward the crossing on the first road, and away from it on the second
        double Left(Arm m, int way) => way * m.Dir * m.Way.Half * (m.Way.Road!.Vertical ? -1 : 1);
        var (u, _) = Crossings.Where(r, Left(a, -1), o, Left(b, 1), n.Ways.Find(w => w.Way == a.Way).U, n.Ways.Find(w => w.Way == b.Way).U);
        return r.At(u, Left(a, -1)) is var (x, y) ? new((float)x, (float)y) : default;
    }

    static List<Vector2> Path(Vector2 p, Vector2 pWay, Vector2 q, Vector2 qWay, int side, float widest, Vector2? corner)
    {
        var path = new List<Vector2>();
        float cross = pWay.X * qWay.Y - pWay.Y * qWay.X;
        if (side == 0)
        {
            float l = Vector2.Distance(p, q);
            int n = Math.Max((int)(l / .5f), 2);
            for (int i = 0; i <= n; i++)
            {
                float t = (float)i / n, u = 1 - t;
                path.Add(p * (u * u * (1 + 2 * t)) + pWay * (l * t * u * u) + q * (t * t * (3 - 2 * t)) - qWay * (l * t * t * u));
            }
            return path;
        }
        var d = q - p;
        float a = (d.X * qWay.Y - d.Y * qWay.X) / cross, b = (d.X * pWay.Y - d.Y * pWay.X) / cross;       // from p forward and from q back to where the two lines meet
        var meet = p + pWay * a;
        b = Vector2.Dot(q - meet, qWay);
        float half = MathF.Acos(Math.Clamp(Vector2.Dot(pWay, qWay), -1, 1)) / 2, tan = MathF.Tan(half);
        float most = Math.Min(a, b) / tan, r = Math.Min(most, widest);
        Vector2 In() => p + pWay * (a - r * tan) + new Vector2(-pWay.Y, pWay.X) * (r * side);                                        // the middle of the arc
        if (corner is { } edge)
            while (r > 2.5f && r - Vector2.Distance(In(), edge) < .95f) r -= .1f;
        var middle = In();
        path.Add(p);
        var from = p + pWay * (a - r * tan) - middle;
        int steps = Math.Max((int)(2 * half * r / .4f), 4);
        for (int i = 0; i <= steps; i++)
        {
            var (sin, cos) = MathF.SinCos(side * 2 * half * i / steps);
            path.Add(middle + new Vector2(from.X * cos - from.Y * sin, from.X * sin + from.Y * cos));
        }
        path.Add(q);
        for (int i = path.Count - 1; i > 0; i--) if (Vector2.Distance(path[i], path[i - 1]) < .01f) path.RemoveAt(i);
        return path;
    }
}
