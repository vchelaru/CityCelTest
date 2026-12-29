using CityGen;

namespace CityCelTest;

/// <summary>What the ground of the land is at a place: woods, fields, rock, water. It follows from the shape of the land. No graphics.</summary>
public sealed class LandLook(Region region)
{
    readonly Land _land = region.Plan.Land!.Land;
    readonly LandGround _ground = new(region);
    public LandGround Ground => _ground;

    static double Smooth(double t) { t = Math.Clamp(t, 0, 1); return t * t * (3 - 2 * t); }

    public static double Hash(double a, double b)
    {
        uint h = (uint)((int)a * 374761393 + (int)b * 668265263 + 12345);
        h = (h ^ h >> 13) * 1274126177;
        return ((h ^ h >> 16) & 0xffff) / 65536.0;
    }

    public static double Noise(double x, double y)
    {
        double fx = Math.Floor(x), fy = Math.Floor(y), u = Smooth(x - fx), v = Smooth(y - fy);
        double l = Hash(fx, fy) + (Hash(fx + 1, fy) - Hash(fx, fy)) * u, r = Hash(fx, fy + 1) + (Hash(fx + 1, fy + 1) - Hash(fx, fy + 1)) * u;
        return l + (r - l) * v;
    }


    /// <summary>Do trees stand there? slope: of the land.</summary>
    bool Wood(double x, double y, double z, double slope, double road) => Dense(x, y, z, slope, road) > .5;

    /// <summary>0 in the open to 1 deep in a wood.</summary>
    public double Dense(double x, double y, double z, double slope, double road)
    {
        if (z < 4 || road < 6 || z > 1180 + 160 * Noise(x / 120, y / 120)) return 0;
        double wild = Noise(x / 260, y / 260) * .6 + Noise(x / 70 + 3, y / 70) * .4;
        double some = Smooth((slope - .03) / .07) * Smooth((wild - .3) / .24);
        double dense = Math.Max(Smooth((slope - .1) / .16), some) + (Noise(x / 19 + 2, y / 19) - .5) * .5;
        return Math.Clamp(dense, 0, 1) * Smooth((road - 4) / 9);
    }

    static double Beside(double x, double y, Spot a, Spot b)
    {
        var way = b - a;
        double t = Math.Clamp(((x - a.X) * way.X + (y - a.Y) * way.Y) / (way.X * way.X + way.Y * way.Y), 0, 1);
        return (new Spot(x, y) - a - way * t).Length;
    }

    /// <summary>The crowns of a wood from far away: rounded heaps, larger ones for places farther off.</summary>
    public static double Crown(double x, double y, double size)
    {
        double best = 0;
        double cx = Math.Floor(x / size), cy = Math.Floor(y / size);
        for (int a = -1; a <= 1; a++) for (int b = -1; b <= 1; b++)
            {
                double px = (cx + a + .5 + (Hash(cx + a, cy + b) - .5) * .7) * size, py = (cy + b + .5 + (Hash(cy + b, cx + a + 7) - .5) * .7) * size;
                double d = ((x - px) * (x - px) + (y - py) * (y - py)) / (size * size * .62);
                if (d < 1) best = Math.Max(best, Math.Sqrt(1 - d) * (.75 + .5 * Hash(cx + a + 3, cy + b)));
            }
        return best;
    }

    /// <summary>Is there high ground a short way inland?</summary>
    bool Cliffs(double x, double y)
    {
        foreach (var (a, b) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1), (.7, .7), (-.7, .7), (.7, -.7), (-.7, -.7) }) if (_land.Height(x + a * 105, y + b * 105) > 30) return true;
        return false;
    }

    readonly System.Collections.Concurrent.ConcurrentDictionary<(double, double), double> _turns = new();

    /// <summary>The fields of a village lie along the nearest river or road.</summary>
    double Turn(double x, double y) => _turns.GetOrAdd((x, y), _ =>
    {
        double best = 1500, turn = Hash(x, y) * 1.5;
        void Try(Spot a, Spot b)
        {
            double d = Beside(x, y, a, b);
            if (d < best && (b - a).Length > 1) (best, turn) = (d, Math.Atan2(b.Y - a.Y, b.X - a.X));
        }
        foreach (var r in _land.Rivers.Where(r => r.Level < 3)) for (int i = 0; i + 1 < r.Nodes.Length; i++) Try(r.Nodes[i].At, r.Nodes[i + 1].At);
        foreach (var f in _ground.Roads) for (double s = 0; s + 60 < f.Line.Length; s += 60) Try(On(f, s), On(f, s + 60));
        static Spot On(Freeway f, double s) => f.Line.At(s) is var (x, y) ? new(x, y) : default;
        return turn;
    });

    /// <summary>The land of each village was laid out by itself: which way its fields lie, meters to the lane between it and the next, and how wide its fields are.</summary>
    (double Turn, double Edge, double Size) Farmland(double x, double y)
    {
        const double size = 720;
        double cx = Math.Floor(x / size), cy = Math.Floor(y / size), best = 1e9, next = 1e9, bx = 0, by = 0;
        for (int a = -1; a <= 1; a++) for (int b = -1; b <= 1; b++)
            {
                double px = (cx + a + .15 + .7 * Hash(cx + a + 50, cy + b)) * size, py = (cy + b + .15 + .7 * Hash(cy + b, cx + a + 60)) * size, d = Math.Sqrt((x - px) * (x - px) + (y - py) * (y - py));
                if (d < best) (next, best, bx, by) = (best, d, px, py);
                else if (d < next) next = d;
            }
        return (Turn(bx, by), (next - best) / 2, 26 + 34 * Hash(bx, by + 9));
    }

    /// <summary>The color of the ground. slope: of the land. road: meters to the edge of the closest one. near: with the lines between fields, and without the crowns of the trees.</summary>
    public string Kind(double x, double y, double z, double water, double slope, double road, bool near)
    {
        if (z < 0 || water > z && water > -100) return "water";
        double shore = z < 40 ? _land.Shore(x, y) : 1e9;
        if (road < 1.8) return "verge";
        if (shore < 200 && slope > .72) return "stone";
        if (shore < 45 && slope < .3 && z < 5) return Cliffs(x, y) ? shore < 16 + 14 * Noise(x / 14, y / 14) ? "stone" : "verge" : "sand";
        if (Wood(x, y, z, slope, road)) return Noise(x / 190 + 40, y / 190) > .56 ? "cedar" : near ? "bank" : "leaf_dark";
        if (z > 1330 + 230 * Noise(x / 90 + 6, y / 90) && slope < 1.2) return "snow";
        if (z > 1150) return "ballast";
        if (slope > 1.05) return "stone";
        if (slope > .5) return "bank";
        if (slope < .065 && z < 330 && !_ground.InTown(x, y, 60))
        {
            // paddies, along the way the land falls, in blocks between farm tracks
            var (turn, edge, size) = Farmland(x, y);
            if (edge < 3.5) return "dirt";
            double u = x * Math.Cos(turn) + y * Math.Sin(turn), v = y * Math.Cos(turn) - x * Math.Sin(turn);
            double across = u - Math.Floor(u / size) * size, along = v - Math.Floor(v / 104) * 104;
            if (near && (across < 2.4 || along < 3.6)) return along < 3.6 ? "dirt" : "verge";
            double h = Hash(Math.Floor(u / size), Math.Floor(v / 104)), wet = Noise(x / 420 + 11, y / 420);
            return h < (wet > .74 ? .3 : 0) ? "water" : h < .62 ? "rice" : h < .86 ? "field" : wet < .4 ? h < .95 ? "wheat" : "stubble" : "rice";
        }
        return Noise(x / 60, y / 60) > .5 ? "field" : "grass";
    }

}
