namespace CityGen;

/// <summary>
/// The way in from a road over the land to the yard of what stands beside it: a farm, a hamlet, a teahouse, a shrine. A part of the ground, see LandGround.Natural.
/// Line: from the middle of the road at S on that side to the yard. From: where it begins on it, at the strip beside the road.
/// Heights: every Step meters from there. It follows the land, and where that is too steep it lies a little higher or lower.
/// </summary>
public sealed record Track(Freeway Road, double S, int Side, Curve Line, double From, double[] Heights)
{
    /// <summary>Half its width; how much wider it is on each side at the road, and over how many meters; and the steepest that it climbs.</summary>
    public const double Half = 1.5, Flare = 4, Mouth = 8, Steep = 1 / 8.0;
    const double Step = 2;
    /// <summary>How the ground beside it goes up or down to the land: a car that leaves it can drive back.</summary>
    const double Beside = 1 / 3.0, Edge = .4;
    /// <summary>How far from the middle of a track it can still change the land.</summary>
    public const double Reach = 10;

    /// <summary>Its height so far along it.</summary>
    public double Z(double s)
    {
        double at = Math.Clamp((s - From) / (Line.Length - From), 0, 1) * (Heights.Length - 1);
        int i = Math.Min((int)at, Heights.Length - 2);
        return Heights[i] + (Heights[i + 1] - Heights[i]) * (at - i);
    }

    /// <summary>
    /// Its height at a place, s along it. The mouth is wide and the road climbs and bends beside it: there it counts from the strip beside the road, or a corner would lie lower than that.
    /// </summary>
    public double Z(double x, double y, double s)
    {
        const double corner = Mouth / 2;
        if (s > From + Mouth || !Road.Line.Locate(x, y, out double at, out double off)) return Z(s);
        double beside = Math.Max(Math.Abs(off) - Road.HalfAt(at) - Landscape.Verge, 0), close = Math.Max(1 - beside / corner, 0);
        return Z(s + (From + beside - s) * close) + (Road.Z(at) - Road.Z(S)) * close;
    }

    public double HalfAt(double s) => Half + Flare * Math.Pow(Math.Clamp(1 - (s - From) / Mouth, 0, 1), 2);

    /// <summary>Meters to its left, and half its width there. Around its end the meters count from there. False when it is farther away than Reach.</summary>
    public bool At(double x, double y, out double s, out double off, out double half)
    {
        half = 0;
        if (!Line.Locate(x, y, out s, out off, Reach))
        {
            var (ex, ey) = Line.At(Line.Length);
            var (wx, wy) = Line.Way(Line.Length);
            if ((x - ex) * wx + (y - ey) * wy < 0) return false;
            s = Line.Length;
            off = Math.Sqrt((x - ex) * (x - ex) + (y - ey) * (y - ey)) * ((y - ey) * wx - (x - ex) * wy < 0 ? -1 : 1);
        }
        half = HalfAt(s);
        return Math.Abs(off) < Reach;
    }

    /// <summary>Whether something so wide would hide the mouth from a driver who comes along the road, still this far away.</summary>
    public bool Hides(double x, double y, double wide)
    {
        const double away = 40, deep = 9;
        return Road.Line.Locate(x, y, out double s, out double off) && off * Side > 0 && Math.Abs(off) - Road.HalfAt(s) - wide < deep * (1 - Math.Abs(s - S) / away);
    }

    /// <summary>The land with the track in it.</summary>
    public double Lay(double x, double y, double land)
    {
        if (!Line.Around.Contains(x, y) || !At(x, y, out double s, out double off, out double half)) return land;
        double beside = Math.Max(Math.Abs(off) - half - Edge, 0) * Beside, z = Z(x, y, s);
        return Math.Clamp(land, z - beside, z + beside);
    }

    /// <summary>What gets a way in, and where it ends: as the pieces of RegionBuilder.Stand lie, whose front is toward -y.</summary>
    static (double X, double Y)? Yard(string what) => what switch { "farm" => (-2.5, -8.5), "hamlet" => (0, -8.5), "teahouse" => (0, -9), "shrine" => (0, -6), _ => null };

    /// <summary>
    /// The shortest way from any road to the yard, with little change of the land, that keeps clear of what stands there and of water, and bends no tighter than a car turns. Null when nothing
    /// needs one, or there is none: then "citycli check" tells.
    /// </summary>
    public static Track? To(Land.Stand stand, Region region, LandGround ground, IReadOnlyList<Plot> solid)
    {
        if (Yard(stand.What) is not { } yard) return null;
        const double far = 260, step = 2, clear = Half + .25, tight = 7, bridge = 10;
        var (dx, dy) = Piece.Rotate(yard.X, yard.Y, stand.Turn);
        Spot to = new(stand.At.X + dx, stand.At.Y + dy);
        var near = solid.Where(p => p.Around.Grow(far).Contains(to.X, to.Y)).ToArray();
        (double Cost, Track? Track) best = (double.MaxValue, null);
        foreach (var f in region.Freeways)
        {
            if (!f.Narrow || !f.Line.Around.Grow(far).Contains(to.X, to.Y)) continue;
            for (double s = step; s < f.Line.Length; s += step)
            {
                var (x, y) = f.Line.At(s);
                double straight = (new Spot(x, y) - to).Length;
                if (straight > far || straight > best.Cost || f.Over!.Kind(s) != "" || f.Over.Kind(s - bridge) != "" || f.Over.Kind(s + bridge) != "") continue;
                var road = f.Line.Way(s);
                int side = (to.X - x) * -road.Y + (to.Y - y) * road.X > 0 ? 1 : -1;
                (double X, double Y) off = (-road.Y * side, road.X * side);
                double from = f.HalfAt(s) + Landscape.Verge;
                foreach (int turn in new[] { 0, -30, 30, -60, 60, -90, 90 })
                {
                    if (turn != 0 && stand.What == "shrine") break;                                     // through its gate
                    var line = new Curve([(x, y), (x + off.X * from, y + off.Y * from), (to.X, to.Y)], off, Piece.Rotate(0, 1, stand.Turn + turn));
                    double cost = line.Length + Math.Abs(turn) / 10.0;
                    if (cost < best.Cost && new Track(f, s, side, line, from, []) is var bare && bare.Free(ground, near, clear, tight) && bare.Along(ground, out double change) is { } track && cost + change * 8 is var all && all < best.Cost) best = (all, track);
                }
            }
        }
        return best.Track;
    }

    bool Free(LandGround ground, Plot[] solid, double clear, double tight)
    {
        const double step = 1, bank = 15;
        if (Line.Length < From + .5) return false;
        for (double s = From; ; s = Math.Min(s + step, Line.Length))
        {
            var (x, y) = Line.At(s);
            var (a, b) = (Line.Way(Math.Max(s - 1, 0)), Line.Way(Math.Min(s + 1, Line.Length)));
            if (Math.Abs(a.X * b.Y - a.Y * b.X) > 2 / tight || ground.InTown(x, y, 5) || ground.Natural(x, y).Bank < Reach) return false;
            if (ground.Road(x, y).Beside < Math.Min((s - From) / 2, bank)) return false;                   // straight away from the road: not along its bank, nor over another one
            foreach (var p in solid) if (p.Beside(x, y) < clear) return false;
            if (s == Line.Length) return true;
        }
    }

    /// <summary>The same with its heights, or null where it would lie too deep in the land or too high over it. change: the most of that, in meters.</summary>
    Track? Along(LandGround ground, out double change)
    {
        const double deep = 2.5, smooth = 3, under = .05;                                                // the strip lies over its edge
        int n = Math.Max((int)Math.Ceiling((Line.Length - From) / Step), 1);
        double step = (Line.Length - From) / n;
        var land = Enumerable.Range(0, n + 1).Select(i => Line.At(From + i * step) is var (x, y) ? ground.Natural(x, y).Z : 0).ToArray();
        var z = new double[n + 1];
        change = 0;
        z[0] = Road.Z(S) - Landscape.Verge * .1 - under;
        for (int i = 1; i <= n; i++)
        {
            int around = (int)Math.Min(smooth, n - i);
            double most = i == 1 ? 0 : Steep * .95 * step;                                                     // level first: a climb would come up through the strip
            z[i] = Math.Clamp(land[(i - Math.Min(around, i))..(i + around + 1)].Average(), z[i - 1] - most, z[i - 1] + most);
            change = Math.Max(change, Math.Abs(z[i] - land[i]));
        }
        if (change > deep) return null;
        return this with { Heights = z };
    }
}
