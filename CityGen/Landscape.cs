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
        Portals = Enumerable.Range(1, Math.Max(s.Length - 2, 0)).Where(i => kinds[i] == "tunnel" != (kinds[i - 1] == "tunnel")).Select(i => (s[i], kinds[i] == "tunnel")).ToArray();
    }

    int Spot(double s)
    {
        // the last point that isn't after it. Not Array.BinarySearch, which a browser interprets
        int from = 0, to = _s.Length - 1;
        while (to - from > 1)
        {
            int half = (from + to) / 2;
            if (_s[half] <= s) from = half; else to = half;
        }
        return from;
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

    /// <summary>How far it is from a place on a bridge or in a tunnel to the ground, along the road, up to most, and how high the road is there.</summary>
    public (double Far, double Z) Ground(double s, double most)
    {
        int here = Spot(s);
        var best = (Far: most, Z: 0.0);
        for (int i = here; i >= 0 && s - _s[i] < best.Far; i--) if (i > 0 && _kinds[i] != "" && _kinds[i - 1] == "") { best = (s - _s[i], _z[i]); break; }
        for (int i = here + 1; i < _s.Length && _s[i] - s < best.Far; i++) if (_kinds[i] == "") { best = (_s[i] - s, _z[i]); break; }
        return best;
    }

    /// <summary>The same heights, with a bridge from the one place to the other where the road was on the ground, and as long as that before and after it.</summary>
    public Profile Bridged(double from, double to)
    {
        var s = _s.Concat([from, to]).Where(v => v > 0 && v < _s[^1]).Append(0).Append(_s[^1]).Distinct().Order().ToArray();
        return new(s, Array.ConvertAll(s, v => At(v).Z), Array.ConvertAll(s, v => Kind(v) is "" && v >= from && v < to ? "bridge" : Kind(v)));
    }

    /// <summary>The places where a tunnel begins or ends, and whether it lies ahead of there.</summary>
    public (double S, bool Ahead)[] Portals { get; }
}

/// <summary>The land of land.txt with the towns and roads of a plan on it: the ground as it is with the roads cut into it. From any thread. No graphics.</summary>
public sealed class Landscape(Land land)
{
    public readonly Land Land = land;
    /// <summary>What the ground keeps free below a bridge; how much room there is in a tunnel; half its width beside the road.</summary>
    public const double Beam = 2.2, Room = 6.5, Aside = 1.2;
    /// <summary>How high a road is at least over the water of a river that it crosses.</summary>
    public const double Clear = Beam + .6;
    /// <summary>How high a road is at least over the water beside it.</summary>
    public const double Above = 1.5;
    /// <summary>How high the wall around the mouth of a tunnel is.</summary>
    public const double Mouth = Room + 3.4;
    /// <summary>The strip beside a road that still belongs to it.</summary>
    public const double Verge = 1.6;

    public Land.Town? Town(string hub) => Land.Towns.Find(t => t.Name == hub);

    /// <summary>The road as it is kept, the same on every computer.</summary>
    public LandRoad Road(Land.RoadPlan plan)
    {
        plan = plan with { Through = [.. plan.Through.Select(t => t with { At = new(Kept.Even(t.At.X), Kept.Even(t.At.Y)) })] };
        var kept = Kept.Get("road_" + plan.Name, [Land.Made, FormattableString.Invariant($"{plan.Name} {plan.Kind} {plan.Grade} "), .. plan.Through.Select(t => FormattableString.Invariant($"{t.At.X} {t.At.Y} {t.How} {t.Within}"))], () => Kept.Bytes(w =>
        {
            foreach (var (at, z, kind) in LandRoads.Find(Land, plan).Points) { w.Write(Kept.Even(at.X)); w.Write(Kept.Even(at.Y)); w.Write(Kept.Even(z)); w.Write(kind); }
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
        (road.Points[0].At, road.Points[^1].At) = (from, to);             // exactly where the streets of the towns end, as no step of .1 mm is
        var line = new Curve(road.Points.Select(p => (p.At.X, p.At.Y)).ToArray(), aOut, (-bOut.X, -bOut.Y));
        var s = new double[road.Points.Length];
        for (int i = 1; i + 1 < s.Length; i++)
        {
            var step = road.Points[i].At - road.Points[i - 1].At;
            s[i] = line.Near(road.Points[i].At.X, road.Points[i].At.Y, s[i - 1] + step.Length);
        }
        s[^1] = line.Length;
        // level for as long as it is on the ground of the town, which is level to 15 m around its box and runs out over 45 m more (LandGround.Natural). The road comes down with it,
        // over a longer way where it would be too steep. Held level for longer, it stood on a bank over the land that falls away
        const double flat = 15, least = 45, most = 100, round = 400;
        var ends = new[] { (At: from, Z: road.Points[0].Z), (At: to, Z: road.Points[^1].Z) }.Select(e =>
        {
            // the end of a town's main road can lie some meters outside its box
            var town = Land.Towns.Find(t => t.Level.Grow(30).Contains(e.At.X, e.At.Y))?.Level;
            double Outside(Spot p) => town is { } r ? new Spot(Math.Max(Math.Max(r.X0 - p.X, p.X - r.X1), 0), Math.Max(Math.Max(r.Y0 - p.Y, p.Y - r.Y1), 0)).Length : (p - e.At).Length - 45;
            // no steeper than a quarter more than the road may be elsewhere, as beside water: the land beside it is as steep here. And so round at both ends that the fastest car keeps its wheels on it
            double slope = least;
            for (int turn = 0; turn < 3; turn++)
            {
                double rise = Math.Abs(road.Points.Where(p => (p.At - e.At).Length < 400).MinBy(p => Math.Abs(Outside(p.At) - flat - slope)).Z - e.Z);
                slope = Math.Clamp(Math.Max(1.5 * rise / (plan.Grade * 1.25), Math.Sqrt(6 * rise * round)), least, most);
            }
            // only on its way out: a road that comes back near the town later lies as the land does there
            int n = road.Points.Length, first = e.At == from ? 0 : n - 1, way = e.At == from ? 1 : -1, reach = 0;
            while (reach < n - 1 && Outside(road.Points[first + way * reach].At) < flat + slope) reach++;
            return (e.At, e.Z, Outside: (Func<Spot, double>)Outside, Slope: slope, From: Math.Min(first, first + way * reach), To: Math.Max(first, first + way * reach));
        }).ToArray();
        double Level(int i)
        {
            var (at, z, _) = road.Points[i];
            foreach (var (end, level, outside, slope, a0, a1) in ends)
            {
                // or 60 m along the road and 100 m more, whichever lets it go sooner: a road can run on inside the box of its town, where the ground is no longer level.
                // A freeway keeps to that alone: its end is built for it
                double along = end == from ? s[i] : line.Length - s[i], t = Math.Clamp((along - 60) / 100, 0, 1);
                if (plan.Kind != "freeway") t = i >= a0 && i <= a1 ? Math.Max(t, Math.Clamp((outside(at) - flat) / slope, 0, 1)) : 1;
                z = level + (z - level) * t * t * (3 - 2 * t);
            }
            return z;
        }
        return new(f, line) { Over = new(s, road.Points.Select((_, i) => Level(i)).ToArray(), road.Points.Select(p => p.Kind).ToArray()), Narrow = plan.Kind != "freeway", Lanes = plan.Lanes, Half = plan.Half, Speed = plan is { Kind: "country", Lanes: 1 } ? 40 : null };
    }

    /// <summary>Leads the rivers under the bridges of these roads that stay too low for them.</summary>
    public void Pass(IReadOnlyList<Freeway> roads) => Land.Lower(p =>
    {
        double least = 1e9;
        foreach (var f in roads)
            if (f.Line.Locate(p.X, p.Y, out double s, out double off) && Math.Abs(off) < f.HalfAt(s) + Verge + 6 && f.Over!.Kind(s) == "bridge") least = Math.Min(least, f.Z(s) - Clear);
        return least;
    });
}

/// <summary>The ground between the towns of a region that lies on a land.</summary>
public sealed class LandGround(Region region)
{
    readonly Land _land = region.Plan.Land!.Land;
    readonly Freeway[] _roads = region.Ways.ToArray();
    readonly List<Land.Stand> _stands = region.Stands;
    readonly (Rect At, double Rise)[] _towns = region.Hubs.Select(h => (h.Bounds, h.Rise)).ToArray();
    public Rect Bounds => _land.Bounds;
    /// <summary>The short pieces of road between the end of a town's main road and the road over the land.</summary>
    public readonly (Rect At, double Z)[] Mouths = region.Land.Marks.Where(m => m.Kind == "road").Select(m =>
        (m.Area, region.Freeways.SelectMany(f => new[] { 0, f.Line.Length }.Select(s => (At: f.Line.At(s), Z: f.Z(s)))).MinBy(e => Math.Abs(e.At.X - (m.Area.X0 + m.Area.X1) / 2) + Math.Abs(e.At.Y - (m.Area.Y0 + m.Area.Y1) / 2)).Z)).ToArray();
    public IReadOnlyList<Freeway> Roads => _roads;

    /// <summary>Where no rail stands beside a narrow road, its bank comes down 1 in 3 for so many meters, and a car that leaves it can drive back.</summary>
    const double Eased = 4.5;
    /// <summary>From there on such a bank comes down 1 in 4, until it meets the land: a road that lies a little higher than the land stands on a rise of grass, not on a wall.</summary>
    const double Gentle = .25;
    /// <summary>How far from the edge of a road's strip its bank can reach before it runs out into the land (Roadside).</summary>
    static double Far(double strip) => Curve.Reach - 12 - strip;
    /// <summary>Of each narrow road, by meter, right and left: 0 where a car can leave it, up to 1 at 8 m from there behind a rail.</summary>
    readonly float[][,] _held = region.Ways.Select(f =>
    {
        int n = f.Narrow && f.Rail == null ? (int)Math.Ceiling(f.Line.Length) + 1 : 0;
        var held = new float[n, 2];
        foreach (var r in region.Land.Rails.Where(r => f.Narrow && r.Line == f.Line && r.Kind != "barrier"))
            for (int i = (int)Math.Ceiling(r.S0); i <= r.S1 && i < n; i++) held[i, r.Off0 > 0 ? 1 : 0] = 1;
        for (int side = 0; side < 2; side++)
        {
            for (int i = 1; i < n; i++) held[i, side] = Math.Min(held[i, side], held[i - 1, side] + 1 / 8f);
            for (int i = n - 2; i >= 0; i--) held[i, side] = Math.Min(held[i, side], held[i + 1, side] + 1 / 8f);
        }
        return held;
    }).ToArray();

    /// <summary>How far the bank of a road has come down there. off: from the middle of the road, beside: from the edge of its strip.</summary>
    double Down(int road, double s, double off, double beside)
    {
        var (slope, beyond) = Slopes(road, s, off);
        return Math.Min(beside, Eased) * slope + Math.Max(beside - Eased, 0) * beyond;
    }

    /// <summary>1 behind a rail, and 0 from 8 m before and after it on, where a car can leave the road. A freeway has rails all along, and the bed of a railway none.</summary>
    double Railed(int road, double s, double off)
    {
        var held = _held[road];
        if (held.Length == 0) return _roads[road].Rail != null ? 0 : 1;
        int i = Math.Min((int)s, held.GetLength(0) - 2), side = off > 0 ? 1 : 0;
        return Math.Min(held[i, side], held[i + 1, side]);
    }

    /// <summary>How far from the strip of a road that lies on the land the ground is as high as the land again.</summary>
    public const double Meets = 10;

    /// <summary>
    /// The land beside a road that lies on it: from the edge of its strip it comes up or goes down to its own height so gently that a car crosses the road without a bump.
    /// Land that is over 2 m higher, as in a cutting, or over 1.75 m lower, as beside a bank, stays as it is. edge: how high the strip is at its edge, beside: from there.
    /// </summary>
    static double Flush(double land, double edge, double beside)
    {
        if (beside >= Meets) return land;
        double off = land - edge, own = Smooth(off > 0 ? off - 1 : (-off - .25) / 1.5), run = Smooth(beside / Meets);
        return edge + off * (run + (1 - run) * own);
    }

    /// <summary>How steeply the bank of a road falls: right beside the strip, and from Eased on.</summary>
    (double Near, double Beyond) Slopes(int road, double s, double off)
    {
        const double steep = 4, eased = 1 / 3.0;
        if (_held[road].Length == 0) return (.75, .75);
        double rail = Railed(road, s, off);
        return (eased + (steep - eased) * rail, Gentle + (steep - Gentle) * rail);
    }

    /// <summary>How steeply the bank of the closest road falls there.</summary>
    public double Falls(double x, double y)
    {
        var (beside, f, s, off) = Road(x, y);
        if (f == null) return 0;
        var (near, beyond) = Slopes(Array.IndexOf(_roads, f), s, off);
        return beside - Landscape.Verge < Eased ? near : beyond;
    }

    /// <summary>
    /// Whether a rail has to stand beside a narrow road: the land lies so low that the gentle bank doesn't reach it before it runs out, or the bank would end in water.
    /// Where the bank meets the land and stays under it, there is nothing to fall from, and no rail. Inside a tight bend the way out from the road ends where another part of the road is closer.
    /// </summary>
    public bool Drops(Freeway f, double s, int side)
    {
        double z = f.Z(s), from = f.HalfAt(s) + Landscape.Verge, far = Far(from);
        bool met = false;
        for (double beside = 0; ; beside = Math.Min(beside + (beside < Eased ? .75 : 1.5), far))
        {
            var (x, y) = f.Line.At(s, side * (from + beside));
            var (land, water, bank) = Natural(x, y);
            double foot = z - Under - Math.Min(beside, Eased) / 3 - Math.Max(beside - Eased, 0) * Gentle;
            if (bank < 0 && water < z - .6 && (beside <= Eased || water < foot)) return true;
            if (beside <= Eased && land < z - 1.6 - Gentle * Eased) return true;
            if (met && land < foot - .3) return true;                       // it comes out of the land again further down
            if (beside >= Eased && land >= foot - .3) met = true;
            if (!met && beside > Eased && !(f.Line.Locate(x, y, out double back, out _) && Math.Abs(back - s) < 3)) return true;
            if (beside >= far) return !met;
        }
    }

    static double Smooth(double t) { t = Math.Clamp(t, 0, 1); return t * t * (3 - 2 * t); }

    /// <summary>In a town, which brings its own ground.</summary>
    public bool InTown(double x, double y, double around = 0)
    {
        foreach (var (r, _) in _towns) if (x >= r.X0 - around && x <= r.X1 + around && y >= r.Y0 - around && y <= r.Y1 + around) return true;
        return false;
    }

    /// <summary>Where something of land.txt stands by itself.</summary>
    public bool InYard(double x, double y)
    {
        foreach (var s in _stands) if ((s.At - new Spot(x, y)).Length < s.Yard) return true;
        return false;
    }

    public bool InRiver(double x, double y) => _land.StreamAt(x, y) >= 0;

    /// <summary>The closest road: meters to its edge, or a lot when there is none. s: along it.</summary>
    public (double Beside, Freeway? Road, double S, double Off) Road(double x, double y)
    {
        var best = (Beside: 1e9, Road: (Freeway?)null, S: 0.0, Off: 0.0);
        foreach (var f in _roads)
            if (f.Line.Locate(x, y, out double s, out double off) && Math.Abs(off) - f.HalfAt(s) is var d && d < best.Beside) best = (d, f, s, off);
        return best;
    }

    /// <summary>
    /// The ground at a place as three smooth sheets, so that the line where a road cuts into a slope is exact also between two corners of a triangle:
    /// the land, the lowest that a road lets it be (a fill), and the highest (a cut). Water and Bank: as in Land.Shape. Beside: meters to the edge of the closest road on the ground.
    /// </summary>
    public readonly record struct Sheets(double Land, double Low, double High, double Water, double Bank, double Beside)
    {
        public double Z => Math.Min(Math.Max(Land, Low), High);
    }
    public const double Nothing = 1e4;

    public Sheets At(double x, double y)
    {
        var (land, water, bank) = Natural(x, y);
        return At(x, y, land, water, bank);
    }

    /// <summary>The same, where the land without roads is known.</summary>
    public Sheets At(double x, double y, double land, double water, double bank)
    {
        var (low, high, beside) = Roadside(x, y, ref land);
        return new(land, low, high, water, Dry(bank, water, high), beside);
    }

    /// <summary>A road that is cut lower than a river leads over it: there the water runs through a pipe. Below a bridge with a little room it is as deep as beside it, no shallows.</summary>
    public static double Dry(double bank, double water, double high) => Math.Max(bank, water - high + .3 is var over && over < 0 ? over * 20 : over);

    /// <summary>How far around a town its level still changes the land.</summary>
    public const double Around = 60;

    /// <summary>The land with the towns on it, without roads.</summary>
    public Land.Shape Natural(double x, double y, bool streams = true)
    {
        var (z, water, bank) = _land.Shaped(x, y, streams);
        z += GroundMap.Curb * Math.Clamp(bank / 4, 0, 1);
        foreach (var (r, rise) in _towns)
        {
            double dx = Math.Max(Math.Max(r.X0 - x, x - r.X1), 0), dy = Math.Max(Math.Max(r.Y0 - y, y - r.Y1), 0);
            if (dx > Around || dy > Around) continue;
            double s = Smooth((Math.Sqrt(dx * dx + dy * dy) - 15) / 45), level = rise + GroundMap.Curb;
            z = level + (z - level) * s;
        }
        return new(z, water, bank);
    }

    /// <summary>The way straight off from the closest road, and how it climbs along itself, as slopes in x and y.</summary>
    public (double X, double Y, double AlongX, double AlongY) Away(double x, double y)
    {
        var (_, f, s, off) = Road(x, y);
        if (f == null) return default;
        var way = f.Line.Way(s);
        double side = off < 0 ? -1 : 1, up = f.Over!.At(s).Slope;
        return (-way.Y * side, way.X * side, way.X * up, way.Y * up);
    }

    /// <summary>What the roads make of the ground: the lowest and the highest that it can be there. land: as Natural has it. It is raised over a tunnel, and comes to the edge of a road that lies on it.</summary>
    public (double Low, double High, double Beside) Roadside(double x, double y, ref double land)
    {
        double low = -Nothing, high = Nothing, near = 1e3;
        for (int road = 0; road < _roads.Length; road++)
        {
            var f = _roads[road];
            if (!f.Line.Locate(x, y, out double s, out double off)) continue;
            double h = f.Z(s), beside = Math.Abs(off) - f.HalfAt(s) - Landscape.Verge;
            // at the end of what the road reaches, the slope beside it has run out to the land, however high that is
            double natural = land, ends = Smooth((Math.Abs(off) - Curve.Reach + 12) / 11.5);
            void Dig(double to) => high = Math.Min(high, natural > to ? to + (natural - to) * ends : to);
            void Fill(double to) => low = Math.Max(low, natural < to ? to + (natural - to) * ends : to);
            switch (f.Over!.Kind(s))
            {
                case "bridge":
                    Dig(h - Landscape.Beam + Math.Max(beside, 0) * 1.5);
                    // the fill at its end goes down on this side too
                    if (f.Over.Ground(s, 30) is { Far: < 30 } fill)
                    {
                        Fill(fill.Z - Under - Down(road, s, off, Math.Max(beside, 0)) - fill.Far * 4);
                        near = Math.Min(near, Math.Max(beside, 0) + fill.Far + Landscape.Verge);
                    }
                    break;
                case "tunnel":
                    if (beside < Landscape.Aside + 2) land = Math.Max(land, h + Landscape.Room + 2);
                    // the cut before its mouth goes on around the wall there, from the top of it
                    if (f.Over.Ground(s, 60) is { Far: < 60 } cut)
                    {
                        double around = Math.Max(beside, Landscape.Mouth / 1.5 + Math.Max(cut.Far - 2, 0));
                        Dig(cut.Z - Under + around * 1.5);
                        near = Math.Min(near, around + Landscape.Verge);
                    }
                    break;
                default:
                    near = Math.Min(near, beside + Landscape.Verge);
                    // both begin below the edge of the strip beside the road, or right at it where a car can leave the road, and the ground under the road lies well below it
                    double free = 1 - Railed(road, s, off), strip = h + (beside < Meets ? region.Edge(f, s, off) : 0) - .01, bed = h - Under + (strip - h + Under) * free;
                    land += (Flush(land, strip, beside) - land) * free;
                    Dig(Math.Max(bed + beside * 1.5, h - 1.8));
                    Fill(bed - Down(road, s, off, beside));
                    break;
            }
        }
        foreach (var (r, h) in Mouths)
        {
            double beside = Math.Max(Math.Max(r.X0 - x, x - r.X1), Math.Max(r.Y0 - y, y - r.Y1)) - Landscape.Verge;
            if (beside < 4) (high, near) = (Math.Min(high, h + beside * 1.5), Math.Min(near, beside + Landscape.Verge));
            if (beside < Meets) land = Flush(land, h + region.AtTown(x, y, h, 0), beside);
        }
        return (low, high, near);
    }
    const double Under = .25;

    readonly Freeway[] _tunnels = region.Ways.Where(f => f.Over?.Portals.Length > 0).ToArray();

    /// <summary>
    /// How far down a wall below the ground may go between two places: to just over the ceiling of a tunnel below it, and anywhere else as far as it likes.
    /// The land's squares have such walls at their edges, up to 56 m deep, and what is over a tunnel is often less.
    /// </summary>
    public double Floor(double x0, double y0, double x1, double y1)
    {
        const double step = 4;
        double floor = -Nothing;
        int n = (int)Math.Ceiling(Math.Max(Math.Abs(x1 - x0), Math.Abs(y1 - y0)) / step);
        foreach (var f in _tunnels)
            for (int i = 0; i <= n; i++)
                if (f.Line.Locate(x0 + (x1 - x0) * i / n, y0 + (y1 - y0) * i / n, out double s, out double off) && Math.Abs(off) < f.HalfAt(s) + Landscape.Verge + step && f.Over!.Kind(s) == "tunnel")
                    floor = Math.Max(floor, f.Z(s) + Landscape.Room + 1);
        return floor;
    }
}
