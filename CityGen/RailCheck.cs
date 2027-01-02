namespace CityGen;

/// <summary>
/// Goes along every track of a railway over the land, meter by meter, and says where a train could not: a gap, a kink, a step, water, ground or a building in the way.
/// It looks at where the rails really lie: in a town those of the town, elsewhere those of the line. It knows nothing of how the line was made.
/// </summary>
public static class RailCheck
{
    /// <summary>A place on a track. Kind: "", bridge or tunnel.</summary>
    public readonly record struct Place(double X, double Y, double Z, string Kind, double S);

    /// <summary>The track of one side, a place about every meter. In a loop the last one is the first one again.</summary>
    public static Place[] Track(Region region, RailLine rail, int side)
    {
        int n = (int)Math.Round(rail.Length);
        var track = new Place[n + 1];
        for (int i = 0; i <= n; i++)
        {
            double s = rail.Length * i / n, to = i == n && rail.Plan.Loop ? 0 : s;
            var (x, y, z) = rail.At(to, side);
            foreach (var (hub, from, until, way) in rail.Towns)
            {
                if (to < from || to > until) continue;
                var (town, its) = (region.Plan.Hubs[hub], region.Hubs[hub].Railways[0].Line);
                double v = (to - from) / (until - from) * (its.B - its.A);
                ((x, y), z) = (its.At(way > 0 ? its.A + v : its.B - v, 0), town.Rise);
                (x, y) = (x + town.X, y + town.Y);
            }
            track[i] = new(x, y, z, rail.Over.Kind(to), s);
        }
        return track;
    }

    public static IEnumerable<Mistake> Run(Region region)
    {
        foreach (var rail in region.Rails)
            foreach (int side in rail.Doubles.Count > 0 ? new[] { -1, 1 } : [1])
                foreach (var m in Run(region, rail.Plan, Track(region, rail, side))) yield return m;
    }

    /// <summary>At most one of each sort: the first place of it.</summary>
    public static IEnumerable<Mistake> Run(Region region, RailPlan plan, Place[] track)
    {
        const double gap = .1, tightest = 95, round = 1500, deep = 17.5, high = 9.5, half = 1.4;               // half of what a car is wide
        var land = region.Plan.Land!.Land;
        var said = new HashSet<string>();
        Mistake? Say(string sort, Place at, FormattableString why) => said.Add(sort) ? new(plan.Line, FormattableString.Invariant($"{plan.Name} {FormattableString.Invariant(why)} at {at.X:0},{at.Y:0} ({at.S:0} m along it)")) : null;
        int n = track.Length - 1;
        bool loop = plan.Loop;
        Place? Next(int i) => i < n ? track[i + 1] : loop ? track[1] : null;
        double even = track.Length > 1 ? track[^1].S / n : 1;
        for (int i = 0; i <= n; i++)
        {
            var p = track[i];
            if (Next(i) is not { } q) break;
            double dx = q.X - p.X, dy = q.Y - p.Y, far = Math.Sqrt(dx * dx + dy * dy);
            if (Math.Abs(far - even) > gap && Say("gap", p, $"has a gap of {far:0.0} m") is { } g) yield return g;
            if (Math.Abs(q.Z - p.Z) > (plan.Grade + .01) * Math.Max(far, even) && Say("step", p, $"has a step of {q.Z - p.Z:0.00} m in its height") is { } h) yield return h;
            Place? before = i > 0 ? track[i - 1] : loop ? track[n - 1] : null;
            if (before is not { } o) continue;
            double ex = p.X - o.X, ey = p.Y - o.Y, turn = Math.Abs(Math.Atan2(ex * dy - ey * dx, ex * dx + ey * dy));
            // a curve is drawn in straight pieces of 2 m, so all of its turn over 2 m can lie in one place
            if (turn > 2 * even / tightest && Say("kink", p, $"has a kink of {turn * 180 / Math.PI:0.0} degrees") is { } k) yield return k;
            double bend = Math.Abs(q.Z - 2 * p.Z + o.Z) / (even * even);
            if (bend > 1 / round && Math.Abs(q.Z - p.Z) <= (plan.Grade + .01) * even && Math.Abs(p.Z - o.Z) <= (plan.Grade + .01) * even && Say("edge", p, $"has an edge in its height") is { } e) yield return e;
        }

        // what is in the way. In a town, its own rules keep its rails clear of water, and the ground is level
        var solids = region.All.SelectMany(l => l.Pieces).Where(p => p.Name is not ("track" or "train")).SelectMany(p => p.Solids().Select(s => (p.Name, Plot: s))).ToArray();
        var near = new Dictionary<(int, int), List<int>>();
        const double cell = 32;
        for (int i = 0; i < solids.Length; i++)
        {
            var b = solids[i].Plot.Around;
            for (int x = (int)Math.Floor((b.X0 - half) / cell); x <= (int)Math.Floor((b.X1 + half) / cell); x++)
                for (int y = (int)Math.Floor((b.Y0 - half) / cell); y <= (int)Math.Floor((b.Y1 + half) / cell); y++)
                    (near.TryGetValue((x, y), out var list) ? list : near[(x, y)] = []).Add(i);
        }
        foreach (var p in track)
        {
            bool town = region.Hubs.Exists(h => h.Bounds.Contains(p.X, p.Y));
            if (!town && land.Shaped(p.X, p.Y) is var (z, water, bank))
            {
                if (bank < 0 && p.Kind != "tunnel" && p.Z < water + .5 && Say("water", p, $"runs through water") is { } w) yield return w;
                if (p.Kind == "" && bank < 0 && p.Z >= water + .5 && Say("water", p, $"runs over water without a bridge") is { } b) yield return b;
                if (p.Kind == "" && (p.Z < z - deep || p.Z > z + high) && Say("ground", p, $"lies {Math.Abs(p.Z - z):0} m {(p.Z < z ? "deep in the ground without a tunnel" : "over the ground without a bridge")}") is { } g) yield return g;
                // it reaches up to two pieces of 5 m past the water, and may end there in a high bank: the ground is dug out under it
                if (p.Kind == "bridge" && bank >= 10 && p.Z < z - 1 && Say("ground", p, $"is a bridge that lies {z - p.Z:0} m deep in the ground") is { } d) yield return d;
                if (p.Kind == "tunnel" && p.Z > z - 1 && Say("ground", p, $"is a tunnel that lies {p.Z - z:0} m over the ground") is { } t) yield return t;
            }
            if (p.Kind != "tunnel" && near.TryGetValue(((int)Math.Floor(p.X / cell), (int)Math.Floor(p.Y / cell)), out var close))
            {
                var bed = new Rect(p.X - half, p.Y - half, p.X + half, p.Y + half);
                foreach (int i in close)
                    if (solids[i].Plot.Overlaps(bed, .05) && Say("building", p, $"runs through a {solids[i].Name}") is { } hit) yield return hit;
            }
        }
    }
}
