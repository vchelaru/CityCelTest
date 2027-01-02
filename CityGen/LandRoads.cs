namespace CityGen;

/// <summary>A road over the land: a point every 10 m or so, with the height of the road there. Kind: "" on the ground, bridge or tunnel.</summary>
public sealed record LandRoad(Land.RoadPlan Plan, (Spot At, double Z, string Kind)[] Points)
{
    public double Length { get { double l = 0; for (int i = 1; i < Points.Length; i++) l += (Points[i].At - Points[i - 1].At).Length; return l; } }
    /// <summary>All meters up along it, and all meters down.</summary>
    public (double Up, double Down) Climb { get { double u = 0, d = 0; for (int i = 1; i < Points.Length; i++) { double z = Points[i].Z - Points[i - 1].Z; if (z > 0) u += z; else d -= z; } return (u, d); } }
    public double Steepest { get { double g = 0; for (int i = 10; i < Points.Length; i++) { double l = 0; for (int k = i - 9; k <= i; k++) l += (Points[k].At - Points[k - 1].At).Length; g = Math.Max(g, Math.Abs(Points[i].Z - Points[i - 10].Z) / l); } return g; } }
    public double In(string kind) { double l = 0; for (int i = 1; i < Points.Length; i++) if (Points[i].Kind == kind) l += (Points[i].At - Points[i - 1].At).Length; return l; }
}

/// <summary>Finds the way of a road over the land: the cheapest one that never climbs steeper than it may, so on steep ground it goes back and forth.</summary>
public static class LandRoads
{
    static readonly (int X, int Y)[] Ways = Enumerable.Range(0, 16).Select(i => { (int, int)[] q = [(1, 0), (2, 1), (1, 1), (1, 2)]; var (x, y) = q[i % 4]; return (i / 4) switch { 0 => (x, y), 1 => (-y, x), 2 => (-x, -y), _ => (y, -x) }; }).ToArray();

    public static LandRoad Find(Land land, Land.RoadPlan plan)
    {
        bool freeway = plan.Kind == "freeway";
        // a point in a river: beside it, on the lowest bank
        plan = plan with { Through = plan.Through.Select(t => t.How != "" || !Wet(land, t.At) ? t : t with { At = Enumerable.Range(0, 160).Select(i => t.At + new Spot(Math.Cos(i * .3927), Math.Sin(i * .3927)) * (6 + i / 16 * 6)).Where(p => !Wet(land, p)).DefaultIfEmpty(t.At).MinBy(p => land.Height(p.X, p.Y) + (p - t.At).Length * .3)! }).ToArray() };
        var all = new List<(Spot At, string Kind)> { (plan.Through[0].At, "") };
        Spot? heading = null;                                     // on through a point, the road keeps its direction
        for (int i = 1; i < plan.Through.Length; i++)
        {
            if (all.Count > 3) heading = (all[^1].At - all[^3].At).Unit;
            else if (i > 1 && plan.Through[i - 1].How == "straight") heading = (all[^1].At - all[^2].At).Unit;
            var (to, how, within) = plan.Through[i];
            var from = plan.Through[i - 1].At;
            Spot? arrive = i + 1 < plan.Through.Length && plan.Through[i + 1].How == "straight" ? (plan.Through[i + 1].At - to).Unit : null;
            if (how == "hairpins") { foreach (var p in Hairpins(land, from, to, plan.Grade)) all.Add((p, "")); }
            else if (how == "straight") all.Add((to, ""));
            else if (how != "") { all.Add((from, how)); all.Add((to, how)); }
            else foreach (var p in Way(land, from, to, plan, freeway ? 40 : plan.Kind == "mountain" ? 18 : within < 200 ? 12 : 25, i == 1, i == plan.Through.Length - 1, heading, arrive, within)) all.Add((p, ""));
        }
        // even steps of 10 m
        var line = new List<(Spot At, string Kind)> { all[0] };
        for (int i = 1; i < all.Count; i++)
        {
            var w = all[i].At - all[i - 1].At;
            int n = (int)Math.Ceiling(w.Length / 10 - 1e-4);      // 70 m are 7 steps, whatever the last bits of the ends are
            for (int k = 1; k <= n; k++) line.Add((all[i - 1].At + w * ((double)k / n), all[i].Kind == all[i - 1].Kind ? all[i].Kind : ""));
        }
        var at = Soft(line.Select(l => l.At.X).ToArray(), freeway ? 14 : plan.Kind == "mountain" ? 2.2 : 4.5).Zip(Soft(line.Select(l => l.At.Y).ToArray(), freeway ? 14 : plan.Kind == "mountain" ? 2.2 : 4.5), (x, y) => new Spot(x, y)).ToArray();
        double tightest = freeway ? 160 : plan.Kind == "mountain" ? 16 : 45;
        if (plan.Through[1].How == "straight")
        {
            for (int i = 1; i < 3; i++) (at[i], at[^(i + 1)]) = (line[i].At, line[^(i + 1)].At);
            var whole = at.Zip(line, (p, l) => (At: p, l.Kind)).ToList();
            for (int end = 0; end < 2; end++) { Leave(whole, tightest * 1.15, freeway); whole.Reverse(); }
            (line, at) = (whole, whole.Select(w => w.At).ToArray());
        }
        Widen(at, tightest);
        // over the sea: a road along it stands on a wall. Away from the shore it lies as high as the land, or it would stand on a bank over a plain
        double least = plan.Kind == "coast" ? 5 : 2.5;
        var z = at.Select(p => Math.Max(land.Height(p.X, p.Y), least * (1 - Smooth((land.Shore(p.X, p.Y) - 40) / 40)))).ToArray();
        for (int i = 1; i < z.Length;)
        {
            if (line[i].Kind == "") { i++; continue; }
            int k = i;
            while (k < z.Length && line[k].Kind == line[i].Kind) k++;
            double a = z[i - 1], b = z[Math.Min(k, z.Length - 1)], length = (k - i) * 10, rise = line[i].Kind == "bridge" && length > 1000 ? Math.Min(length * plan.Grade / 5, 22) : 0;
            for (int j = i; j < k; j++) { double t = (double)(j - i + 1) / (k - i + 1); z[j] = a + (b - a) * t + 4 * rise * t * (1 - t); }
            i = k;
        }
        double z0 = land.Height(at[0].X, at[0].Y), z1 = land.Height(at[^1].X, at[^1].Y);
        z = Soft(z, freeway ? 12 : 5);
        // no steeper than it may: cut where it is too high, fill where too low
        bool more = true;
        for (int turn = 0; turn < 3000 && more; turn++)
        {
            more = false;
            (z[0], z[^1]) = (z0, z1);
            for (int pass = 0; pass < 2; pass++)
                for (int j = 1; j < z.Length; j++)
                {
                    int o = (pass == 0 ? j : z.Length - j) - 1;
                    double most = (at[o + 1] - at[o]).Length * plan.Grade, over = Math.Abs(z[o + 1] - z[o]) - most;
                    if (over <= 1e-4) continue;
                    more = true;
                    double s = Math.Sign(z[o + 1] - z[o]) * over / 2;
                    z[o] += s; z[o + 1] -= s;
                }
        }
        // over a river on a bridge, however low. A ravine is dry: a road crosses it on a bank, and on a bridge only where it lies this deep under the road
        const double drop = 6.2;
        bool River(Spot p) => land.Shore(p.X, p.Y) > 0 && land.Shaped(p.X, p.Y).Bank < 0;
        var wet = at.Select(River).ToArray();
        // a river that crosses at a slant is under one side of the road before it is under the middle
        var beside = at.Select((p, i) =>
        {
            var way = (at[Math.Min(i + 1, at.Length - 1)] - at[Math.Max(i - 1, 0)]).Unit;
            var side = new Spot(-way.Y, way.X) * plan.Half;
            return River(p + side) || River(p - side);
        }).ToArray();
        for (int i = 1; i < wet.Length; i++) wet[i] |= beside[i] && wet[i - 1];
        for (int i = wet.Length - 2; i >= 0; i--) wet[i] |= beside[i] && wet[i + 1];
        z = Over(land, at, wet, z, plan);
        z = Above(land, at, z, plan);
        (z[0], z[^1]) = (z0, z1);                                   // as high as the town at both ends, also beside water
        var deep = at.Select((p, i) => land.Ground(p.X, p.Y, true) is var (g, water) && water > g && land.Shore(p.X, p.Y) > 0 && z[i] - land.Shaped(p.X, p.Y).Z > drop).ToArray();
        var kinds = at.Select((p, i) =>
        {
            for (int k = Math.Max(i - 1, 0); k <= Math.Min(i + 1, wet.Length - 1); k++) if (wet[k] && z[i] - land.Height(p.X, p.Y) > -6) return "bridge";
            for (int k = Math.Max(i - 1, 0); k <= Math.Min(i + 1, deep.Length - 1); k++) if (deep[k]) return "bridge";
            double off = z[i] - land.Height(p.X, p.Y);
            return off > 9 ? "bridge" : off < -17 ? "tunnel" : "";
        }).ToArray();
        // two bridges with a few meters of ground between them are one
        for (int i = 1; i < kinds.Length; i++)
            if (kinds[i] == "" && kinds[i - 1] == "bridge" && Array.IndexOf(kinds, "bridge", i, Math.Min(3, kinds.Length - i)) is var next and > 0) Array.Fill(kinds, "bridge", i, next - i);
        return new(plan, at.Select((p, i) => (p, z[i], kinds[i])).ToArray());
    }

    /// <summary>
    /// The heights of a road that leaves room for the water below its bridges: where one is too low, the road climbs to it and goes down again, no steeper than it may, over a long rounded top.
    /// Otherwise the ground kept free below the bridge lies under the water, and the river ends at the road. A road that already climbs as steeply as it may would lie higher for kilometers:
    /// it stays, and the river goes lower, see Landscape.Pass.
    /// </summary>
    static double[] Over(Land land, Spot[] at, bool[] wet, double[] z, Land.RoadPlan plan)
    {
        const double round = 3000, soft = 3, far = 300;              // the radius of the top; how gently the climb begins; how far from a bridge it can begin
        double bend = plan.Grade * round;
        var s = new double[at.Length];
        for (int i = 1; i < s.Length; i++) s[i] = s[i - 1] + (at[i] - at[i - 1]).Length;
        double Least((double S, double Z) l, int i) => Math.Abs(l.S - s[i]) is var d && d < bend ? l.Z - d * d / (2 * round) : l.Z - plan.Grade * (d - bend / 2);
        var under = Enumerable.Range(0, z.Length).Where(i => wet[i]).Select(i => (I: i, To: land.ToStream(at[i].X, at[i].Y)))
            .Where(o => o.To.Bank <= plan.Half + Landscape.Verge && z[o.I] < o.To.Level + Landscape.Clear).ToArray();
        if (under.Length == 0) return z;
        z = Rounded(s, z, under.Select(o => s[o.I]).ToArray());
        var low = new List<(double S, double Z)>();
        foreach (var (i, (_, level)) in under)
        {
            var over = (S: s[i], Z: level + Landscape.Clear);
            bool away = Enumerable.Range(0, z.Length).Any(k => Math.Abs(s[k] - s[i]) > far && Least(over, k) > z[k]);
            if (!away || land.Streams[land.StreamBy(at[i].X, at[i].Y)].Points[^1].Level > z[i] - Landscape.Clear - .5) low.Add(over);
        }
        if (low.Count == 0) return z;
        return z.Select((now, i) =>
        {
            double least = low.Max(l => Least(l, i)), h = Math.Max(soft - Math.Abs(now - least), 0);
            return Math.Max(now, least) + h * h / soft / 4;
        }).ToArray();
    }

    /// <summary>
    /// The heights of a road that lies over the water beside it: where a river, a lake or the sea stands higher, the road climbs over its level sooner and stays there.
    /// A river falls more steeply than the road may in places, so a road that only keeps to its grade sinks below the river it runs along.
    /// It may climb a quarter more steeply for this: a road up a valley climbs as steeply as it may nearly all the way, and would lie higher for kilometers.
    /// </summary>
    static double[] Above(Land land, Spot[] at, double[] z, Land.RoadPlan plan)
    {
        double grade = plan.Grade * 1.25;
        var s = new double[at.Length];
        for (int i = 1; i < s.Length; i++) s[i] = s[i - 1] + (at[i] - at[i - 1]).Length;
        // a road that rises can leave its tunnel, and has water beside it there
        for (int turn = 0; turn < 20; turn++)
        {
            var low = new List<(int I, double Z)>();
            for (int i = 1; i < at.Length - 1; i++)
                if (z[i] - land.Height(at[i].X, at[i].Y) >= -17 && land.Beside(at[i], (at[i + 1] - at[i - 1]).Unit, plan.Half) + Landscape.Above is var needs && z[i] < needs - .01) low.Add((i, needs + .05));
            if (low.Count == 0) break;
            var least = new double[z.Length];
            foreach (var (l, level) in low)
                foreach (int way in new[] { -1, 1 })
                {
                    // where the road gets as high soon anyway, it doesn't go down again before
                    int k = l;
                    while (k >= 0 && k < z.Length && z[k] < level && Math.Abs(s[k] - s[l]) < 500) k += way;
                    bool rises = k >= 0 && k < z.Length && z[k] >= level;
                    for (int i = l; i >= 0 && i < z.Length; i += way)
                        if (rises && i == k) break; else least[i] = Math.Max(least[i], level - (rises ? 0 : grade * Math.Abs(s[i] - s[l])));
                }
            // softened as a whole, so that it begins and ends without a bend and its top is round
            var more = Soft(z.Select((now, i) => Math.Max(least[i] - now, 0)).ToArray(), 3);
            z = z.Zip(more, (now, up) => now + up).ToArray();
        }
        return z;
    }

    /// <summary>Near these places the tops of a road are cut so round that a fast car keeps its wheels on the road.</summary>
    static double[] Rounded(double[] s, double[] z, double[] near)
    {
        const double round = 900, reach = 300;
        // an arc pushed up from below until it touches the road, at every place; the road is what all these arcs reach
        double[] Arcs(double[] of, int sign) => s.Select(c =>
        {
            double best = -1e9;
            for (int k = 0; k < s.Length; k++) if (Math.Abs(s[k] - c) < reach) best = Math.Max(best, sign * of[k] - (s[k] - c) * (s[k] - c) / (2 * round));
            return sign * best;
        }).ToArray();
        var cut = Arcs(Arcs(z, -1), 1);
        // not where it begins and ends: there it is as high as the town
        return z.Select((now, i) => i == 0 || i == z.Length - 1 ? now : now + (cut[i] - now) * (1 - Smooth((near.Min(n => Math.Abs(n - s[i])) - 150) / 100))).ToArray();
    }
    static double Smooth(double t) { t = Math.Clamp(t, 0, 1); return t * t * (3 - 2 * t); }

    /// <summary>From the straight out of a town, the way turns toward its further course with a bend of this radius.</summary>
    static void Leave(List<(Spot At, string Kind)> line, double radius, bool freeway)
    {
        var p = line[2].At;
        var way = (p - line[1].At).Unit;
        int to = line.FindIndex(3, l => (l.At - p).Length > 2.2 * radius);
        var target = line[to].At;
        var bend = new List<(Spot, string)>();
        while ((target - p).Length > 14)
        {
            var w = target - p;
            double turn = Math.Clamp(Math.Atan2(way.X * w.Y - way.Y * w.X, way.X * w.X + way.Y * w.Y), -10 / radius, 10 / radius), c = Math.Cos(turn), s = Math.Sin(turn);
            way = new(way.X * c - way.Y * s, way.X * s + way.Y * c);
            p += way * 10;
            bend.Add((p, ""));
        }
        // a large bridge that the plan asks for reaches as far as before. On other roads the land alone says where the last one ends
        var kept = bend.Select(b => (b.Item1, freeway ? line.GetRange(3, to - 2).MinBy(l => (l.At - b.Item1).Length).Kind : "")).ToList();
        line.RemoveRange(3, to - 3);
        line.InsertRange(3, kept);
    }

    /// <summary>Softens the bends that are tighter than this radius. The ends keep their direction.</summary>
    static void Widen(Spot[] at, double radius)
    {
        bool more = true;
        for (int turn = 0; turn < 20000 && more; turn++)
        {
            more = false;
            for (int i = 1; i < at.Length - 1; i++)
            {
                Spot a = at[i] - at[i - 1], b = at[i + 1] - at[i];
                if (Math.Abs(Math.Atan2(a.X * b.Y - a.Y * b.X, a.X * b.X + a.Y * b.Y)) <= (a.Length + b.Length) / 2 / radius) continue;
                more = true;
                // the first and the last three lie straight out of a town
                if (i > 2 && i < at.Length - 3) at[i] += (at[i - 1] + at[i + 1] - at[i] * 2) * .25;
                else if (i == 2) at[3] += (at[2] + a - at[3]) * .25;
                else if (i == at.Length - 3) at[i - 1] += (at[i] - b - at[i - 1]) * .25;
            }
        }
    }

    static double[] Soft(double[] v, double reach)
    {
        int n = (int)(reach * 3);
        return v.Select((_, i) =>
        {
            int m = Math.Min(n, Math.Min(i, v.Length - 1 - i));              // the ends stay where they are
            double sum = 0, all = 0;
            for (int k = -m; k <= m; k++) { double w = Math.Exp(-k * k / (2 * reach * reach)); sum += w * v[i + k]; all += w; }
            return sum / all;
        }).ToArray();
    }

    /// <summary>
    /// Up a slope in switchbacks: straights that nearly follow the hillside, each to one side of the straight way and back, with tight bends between them.
    /// The bends climb the slope itself, so the straights climb less than the road as a whole.
    /// </summary>
    static List<Spot> Hairpins(Land land, Spot from, Spot to, double grade)
    {
        const double Aside = 105, Radius = 15, Step = 5;
        bool down = land.Height(from.X, from.Y) > land.Height(to.X, to.Y);
        if (down) (from, to) = (to, from);
        double Z(Spot p) { double sum = 0; for (int i = 0; i < 8; i++) sum += land.Height(p.X + Math.Cos(i * Math.PI / 4) * 30, p.Y + Math.Sin(i * Math.PI / 4) * 30); return sum / 8; }
        Spot Up(Spot p) => new Spot(Z(p + new Spot(20, 0)) - Z(p - new Spot(20, 0)), Z(p + new Spot(0, 20)) - Z(p - new Spot(0, 20))) * (1 / 40.0);
        var axis = (to - from).Unit;
        var line = new List<Spot> { from };
        var p = from;
        double side = 1, top = Z(to), length = Aside * 2, bend = Math.PI * Radius;
        var heading = axis;
        for (int n = 0; n < 3000 && Z(p) < top - 9 && (to - p).Length > 45; n++)
        {
            Spot Leg()
            {
                var up = Up(p);
                double slope = Math.Max(up.Length, .05), g = Math.Clamp((grade * .95 * (length + bend) - slope * 2 * Radius) / length, .02, grade) / slope;
                var u = up.Unit;
                var level = new Spot(-u.Y, u.X);
                if (level.X * axis.Y - level.Y * axis.X < 0) level *= -1;       // toward the right of the way up
                g = Math.Min(g, .95);
                return (u * g + level * (side * Math.Sqrt(1 - g * g))).Unit;
            }
            var off = p - from;
            double right = off.X * axis.Y - off.Y * axis.X;
            heading = (heading * 1.5 + Leg()).Unit;
            p += heading * Step;
            line.Add(p);
            if (right * side < Aside) continue;
            side = -side;
            // the bend: on a circle toward the slope, until the next straight's direction
            var above = Up(p);
            double turn = heading.X * above.Y - heading.Y * above.X > 0 ? 1 : -1, a = Step / Radius * turn;
            for (int k = 0; k < 14; k++)
            {
                heading = new Spot(heading.X * Math.Cos(a) - heading.Y * Math.Sin(a), heading.X * Math.Sin(a) + heading.Y * Math.Cos(a));
                p += heading * Step;
                line.Add(p);
                var next = Leg();
                if (heading.X * next.X + heading.Y * next.Y > .93) break;
            }
        }
        line.Add(to);
        if (down) line.Reverse();
        return line;
    }

    /// <summary>Is there water at a place, or closer to it than half a road and its bank?</summary>
    static bool Wet(Land land, Spot p)
    {
        for (int i = 0; i < 9; i++)
        {
            double x = p.X + (i == 8 ? 0 : 13 * Math.Cos(i * Math.PI / 4)), y = p.Y + (i == 8 ? 0 : 13 * Math.Sin(i * Math.PI / 4));
            var (z, water) = land.Ground(x, y, false);
            if (water > z) return true;
        }
        return false;
    }

    /// <summary>more: what else a place costs, for each meter of the way.</summary>
    internal static List<Spot> Way(Land land, Spot from, Spot to, Land.RoadPlan plan, double cell, bool first, bool last, Spot? heading, Spot? arrive, double within, Func<double, double, double>? more = null)
    {
        double margin = within;
        var straight = to - from;
        double x0 = Math.Min(from.X, to.X) - margin, y0 = Math.Min(from.Y, to.Y) - margin;
        int nx = (int)((Math.Abs(from.X - to.X) + 2 * margin) / cell) + 1, ny = (int)((Math.Abs(from.Y - to.Y) + 2 * margin) / cell) + 1;
        var z = new double[nx * ny];
        var extra = new double[nx * ny];
        Parallel.For(0, ny, j =>
        {
            for (int i = 0; i < nx; i++)
            {
                double x = x0 + i * cell, y = y0 + j * cell;
                var (h, water) = land.Ground(x, y, false);
                z[j * nx + i] = h;
                var off = new Spot(x, y) - from;
                double along = Math.Clamp((off.X * straight.X + off.Y * straight.Y) / (straight.Length * straight.Length), 0, 1);
                extra[j * nx + i] = land.Shore(x, y) < (plan.Kind == "coast" ? 14 : 25) || (off - straight * along).Length > within ? 1e9 : (water > h || Wet(land, new(x, y)) ? 9 : 0) + (plan.Kind == "coast" ? Math.Clamp((h - 14) / 12, 0, 6) : 0);
                if (more != null) { if (extra[j * nx + i] < 1e9) extra[j * nx + i] += more(x, y); continue; }
                foreach (var t in land.Towns)
                    if (t.Level.Contains(x, y) && !(first && t.Level.Contains(from.X, from.Y)) && !(last && t.Level.Contains(to.X, to.Y))) extra[j * nx + i] += 6;
            }
        });
        // a road doesn't follow every hump: it finds its way over softer ground, and cuts through the rest
        bool rails = plan.Kind == "railway";
        int soft = plan.Kind is "freeway" or "railway" ? 3 : plan.Kind == "mountain" ? 1 : 2;
        var exact = z;
        z = new double[exact.Length];
        Parallel.For(0, ny, j =>
        {
            for (int i = 0; i < nx; i++)
            {
                double sum = 0, all = 0;
                for (int b = Math.Max(j - soft, 0); b <= Math.Min(j + soft, ny - 1); b++) for (int a = Math.Max(i - soft, 0); a <= Math.Min(i + soft, nx - 1); a++) { sum += Math.Max(exact[b * nx + a], 1); all++; }
                z[j * nx + i] = sum / all;
            }
        });
        int Index(Spot p) => (int)Math.Round((p.Y - y0) / cell) * nx + (int)Math.Round((p.X - x0) / cell);
        int start = Index(from), end = Index(to);
        double bend = plan.Kind is "freeway" or "railway" ? 420 : plan.Kind == "mountain" ? 26 : 70;
        var best = new double[nx * ny * 16];
        Array.Fill(best, double.MaxValue);
        var back = new int[best.Length];
        var open = new PriorityQueue<int, double>();
        double Rest(int c) { double dx = (c % nx - end % nx) * cell, dy = (c / nx - end / nx) * cell; return Math.Max(Math.Sqrt(dx * dx + dy * dy), rails ? 0 : Math.Abs(z[c] - z[end]) / plan.Grade); }
        for (int d = 0; d < 16; d++) if (heading is not { } h0 || (new Spot(Ways[d].X, Ways[d].Y).Unit is var u && u.X * h0.X + u.Y * h0.Y > .7)) { best[start * 16 + d] = 0; back[start * 16 + d] = -1; open.Enqueue(start * 16 + d, Rest(start)); }
        while (open.TryDequeue(out int s, out double p))
        {
            int c = s / 16, d = s % 16;
            if (p > best[s] + Rest(c) + 1e-6) continue;
            if (c == end && (arrive is not { } a0 || new Spot(Ways[d].X, Ways[d].Y).Unit is var into && into.X * a0.X + into.Y * a0.Y > .7))
            {
                var way = new List<Spot>();
                for (int k = s; k >= 0; k = back[k]) way.Add(new(x0 + k / 16 % nx * cell, y0 + k / 16 / nx * cell));
                way.Reverse();
                (way[0], way[^1]) = (from, to);
                return way;
            }
            for (int t = -4; t <= 4; t++)
            {
                if (t is -3 or 3 && plan.Kind == "freeway" || t is < -1 or > 1 && plan.Kind == "railway") continue;
                int e = (d + t + 16) % 16, i = c % nx + Ways[e].X, j = c / nx + Ways[e].Y;
                if (i < 0 || j < 0 || i >= nx || j >= ny) continue;
                int to2 = j * nx + i;
                double length = Math.Sqrt(Ways[e].X * Ways[e].X + Ways[e].Y * Ways[e].Y) * cell, g = Math.Abs(z[to2] - z[c]) / length / plan.Grade;
                double steep = .5 * g * g + (g > 1 ? (plan.Kind == "mountain" ? 60 : 20) * (g - 1) : 0);
                if (rails) steep = Math.Min(steep, 4);              // a railway goes through a hill rather than winding up it
                double cost = best[s] + length * (1 + steep + extra[to2]) + bend * t * t / 4;
                int n = to2 * 16 + e;
                if (cost >= best[n]) continue;
                (best[n], back[n]) = (cost, s);
                open.Enqueue(n, cost + Rest(to2));
            }
        }
        throw new InvalidOperationException($"{plan.Name} finds no way from {from.X},{from.Y} to {to.X},{to.Y}");
    }
}
