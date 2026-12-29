namespace CityGen;

/// <summary>How high a road lies along its way, as a smooth line through points, and what it runs on: "" is the ground, bridge or tunnel.</summary>
public sealed class Profile
{
    readonly double[] _s, _z, _m;
    readonly string[] _kinds;

    public Profile(double[] s, double[] z, string[] kinds)
    {
        (_s, _z, _kinds) = (s, z, kinds);
        _m = new double[s.Length];                                       // the slope at each point: level at both ends
        for (int i = 1; i + 1 < s.Length; i++) _m[i] = (z[i + 1] - z[i - 1]) / (s[i + 1] - s[i - 1]);
    }

    int Spot(double s)
    {
        int i = Array.BinarySearch(_s, s);
        return Math.Clamp(i < 0 ? ~i - 1 : i, 0, _s.Length - 2);
    }

    public (double Z, double Slope) At(double s)
    {
        s = Math.Clamp(s, 0, _s[^1]);
        int i = Spot(s);
        double h = _s[i + 1] - _s[i], t = (s - _s[i]) / h, u = 1 - t;
        return (_z[i] * (1 + 2 * t) * u * u + _z[i + 1] * (3 - 2 * t) * t * t + _m[i] * h * t * u * u - _m[i + 1] * h * t * t * u,
            6 * t * u * (_z[i + 1] - _z[i]) / h + _m[i] * u * (1 - 3 * t) + _m[i + 1] * t * (3 * t - 2));
    }

    public string Kind(double s) => _kinds[Spot(s)];

    /// <summary>The places where a tunnel begins or ends, and whether it lies ahead of there.</summary>
    public IEnumerable<(double S, bool Ahead)> Portals()
    {
        for (int i = 1; i + 1 < _kinds.Length; i++)
            if (_kinds[i] == "tunnel" != (_kinds[i - 1] == "tunnel")) yield return (_s[i], _kinds[i] == "tunnel");
    }
}

/// <summary>The land of land.txt with the towns and roads of a plan on it: the ground as it is with the roads cut into it. From any thread. No graphics.</summary>
public sealed class Landscape(Land land)
{
    public readonly Land Land = land;
    /// <summary>What the ground keeps free below a bridge; how much room there is in a tunnel; half its width beside the road.</summary>
    public const double Beam = 2.2, Room = 6.5, Aside = 1.2;
    /// <summary>The strip beside a road that still belongs to it.</summary>
    public const double Verge = 1.6;

    public Land.Town? Town(string hub) => Land.Towns.Find(t => t.Name == hub);

    LandRoad Road(Land.RoadPlan plan)
    {
        var kept = Kept.Get("road_" + plan.Name, [Land.Made, FormattableString.Invariant($"{plan.Name} {plan.Kind} {plan.Grade} "), .. plan.Through.Select(t => FormattableString.Invariant($"{t.At.X} {t.At.Y} {t.How} {t.Within}"))], () => Kept.Bytes(w =>
        {
            foreach (var (at, z, kind) in LandRoads.Find(Land, plan).Points) { w.Write(at.X); w.Write(at.Y); w.Write(z); w.Write(kind); }
        }));
        using var r = new BinaryReader(new MemoryStream(kept));
        var points = new List<(Spot, double, string)>();
        while (r.BaseStream.Position < kept.Length) points.Add((new(r.ReadDouble(), r.ReadDouble()), r.ReadDouble(), r.ReadString()));
        return new(plan, points.ToArray());
    }

    /// <summary>The road of this name in land.txt, from the end of one town's main road to that of another's.</summary>
    public Freeway Lay(FreewayPlan f, (double X, double Y) a, (double X, double Y) aOut, (double X, double Y) b, (double X, double Y) bOut)
    {
        const double straight = 70;                                      // out of a town
        var plan = Land.Roads.Find(r => r.Name == f.Name)!;
        Spot from = new(a.X, a.Y), to = new(b.X, b.Y);
        var last = plan.Through[^1];
        var through = plan.Through[1..^1].Prepend((new Spot(a.X + aOut.X * straight, a.Y + aOut.Y * straight), "straight", 0)).Prepend((from, "", 0))
            .Append((new Spot(b.X + bOut.X * straight, b.Y + bOut.Y * straight), last.How, last.Within)).Append((to, "straight", 0)).ToArray();
        var road = Road(plan with { Through = through });
        var line = new Curve(road.Points.Select(p => (p.At.X, p.At.Y)).ToArray(), aOut, (-bOut.X, -bOut.Y));
        var s = new double[road.Points.Length];
        for (int i = 1; i + 1 < s.Length; i++)
        {
            var step = road.Points[i].At - road.Points[i - 1].At;
            s[i] = line.Near(road.Points[i].At.X, road.Points[i].At.Y, s[i - 1] + step.Length);
        }
        s[^1] = line.Length;
        // level for as long as it is in the town, whose ground is
        double Level(double at, double z)
        {
            const double level = 60, slope = 100;
            foreach (var (off, end) in new[] { (at, road.Points[0].Z), (line.Length - at, road.Points[^1].Z) })
                if (off < level + slope) { double t = Math.Max(off - level, 0) / slope; z = end + (z - end) * t * t * (3 - 2 * t); }
            return z;
        }
        return new(f, line) { Over = new(s, road.Points.Select((p, i) => Level(s[i], p.Z)).ToArray(), road.Points.Select(p => p.Kind).ToArray()), Narrow = plan.Kind != "freeway" };
    }
}

/// <summary>The ground between the towns of a region that lies on a land.</summary>
public sealed class LandGround(Region region)
{
    readonly Land _land = region.Plan.Land!.Land;
    readonly Freeway[] _roads = region.Freeways.ToArray();
    readonly (Rect At, double Rise)[] _towns = region.Hubs.Select(h => (h.Bounds, h.Rise)).ToArray();
    public Rect Bounds => _land.Bounds;
    /// <summary>The short pieces of road between the end of a town's main road and the road over the land.</summary>
    public readonly (Rect At, double Z)[] Mouths = region.Land.Marks.Where(m => m.Kind == "road").Select(m =>
        (m.Area, region.Freeways.SelectMany(f => new[] { 0, f.Line.Length }.Select(s => (At: f.Line.At(s), Z: f.Z(s)))).MinBy(e => Math.Abs(e.At.X - (m.Area.X0 + m.Area.X1) / 2) + Math.Abs(e.At.Y - (m.Area.Y0 + m.Area.Y1) / 2)).Z)).ToArray();
    public IReadOnlyList<Freeway> Roads => _roads;

    static double Smooth(double t) { t = Math.Clamp(t, 0, 1); return t * t * (3 - 2 * t); }

    /// <summary>In a town, which brings its own ground.</summary>
    public bool InTown(double x, double y, double around = 0)
    {
        foreach (var (r, _) in _towns) if (x >= r.X0 - around && x <= r.X1 + around && y >= r.Y0 - around && y <= r.Y1 + around) return true;
        return false;
    }

    /// <summary>The closest road: meters to its edge, or a lot when there is none. s: along it.</summary>
    public (double Beside, Freeway? Road, double S, double Off) Road(double x, double y)
    {
        var best = (Beside: 1e9, Road: (Freeway?)null, S: 0.0, Off: 0.0);
        foreach (var f in _roads)
            if (f.Line.Locate(x, y, out double s, out double off) && Math.Abs(off) - f.HalfAt(s) is var d && d < best.Beside) best = (d, f, s, off);
        return best;
    }

    /// <summary>The height of the ground, with the roads cut into it, and the water there, or far below. Beside: meters to the edge of the closest road on the ground. Cut: a bank above a road.</summary>
    public (double Z, double Water, double Beside, bool Cut) At(double x, double y)
    {
        var (z, water) = _land.Ground(x, y, true);
        if (z >= 0) z += GroundMap.Curb;
        foreach (var (r, rise) in _towns)
        {
            double dx = Math.Max(Math.Max(r.X0 - x, x - r.X1), 0), dy = Math.Max(Math.Max(r.Y0 - y, y - r.Y1), 0);
            if (dx > 60 || dy > 60) continue;
            double s = Smooth((Math.Sqrt(dx * dx + dy * dy) - 15) / 45), level = rise + GroundMap.Curb;
            z = level + (z - level) * s;
            if (s == 0) water = -1e9;
        }
        double near = 1e9;
        bool cut = false;
        foreach (var f in _roads)
        {
            if (!f.Line.Locate(x, y, out double s, out double off)) continue;
            double h = f.Z(s), half = f.HalfAt(s), beside = Math.Abs(off) - half - Landscape.Verge;
            switch (f.Over!.Kind(s))
            {
                case "bridge":
                    z = Math.Min(z, h - Landscape.Beam + Math.Max(beside, 0) * 1.5);
                    break;
                case "tunnel":
                    if (beside < Landscape.Aside + 2) z = Math.Max(z, h + Landscape.Room + 2);
                    break;
                default:
                    near = Math.Min(near, beside + Landscape.Verge);
                    if (beside <= 0) { z = h - .4; water = -1e9; break; }
                    double bed = h - .2;
                    cut |= z > bed + beside * 1.5;
                    z = Math.Clamp(z, bed - beside * (f.Narrow ? 4 : .75), bed + Math.Max(beside - .5, 0) * 1.5);
                    if (beside < 2) water = -1e9;
                    break;
            }
        }
        foreach (var (r, h) in Mouths) if (r.Grow(Landscape.Verge).Contains(x, y)) (z, water, near) = (h - .4, -1e9, 0);
        return (z, water, near, cut);
    }
}
