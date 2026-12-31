using CityGen;

namespace CityCelTest;

/// <summary>What the ground of the land is at a place: woods, fields, rock. It follows from the shape of the land. No graphics.</summary>
public sealed class LandLook(Region region)
{
    readonly Land _land = region.Plan.Land!.Land;
    readonly LandGround _ground = new(region);
    public LandGround Ground => _ground;
    /// <summary>The sort of the trees along a road, by its name.</summary>
    public IReadOnlyDictionary<string, (string Sort, double From, double To)> Rows => _land.Rows;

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


    static double Beside(double x, double y, Spot a, Spot b)
    {
        var way = b - a;
        double t = Math.Clamp(((x - a.X) * way.X + (y - a.Y) * way.Y) / (way.X * way.X + way.Y * way.Y), 0, 1);
        return (new Spot(x, y) - a - way * t).Length;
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

    /// <summary>The land of each village was laid out by itself: where the villages around a place are.</summary>
    public void Villages(double x, double y, List<Spot> into)
    {
        const double size = 720;
        double cx = Math.Floor(x / size), cy = Math.Floor(y / size);
        into.Clear();
        for (int a = -2; a <= 2; a++) for (int b = -2; b <= 2; b++) into.Add(new((cx + a + .15 + .7 * Hash(cx + a + 50, cy + b)) * size, (cy + b + .15 + .7 * Hash(cy + b, cx + a + 60)) * size));
    }

    /// <summary>Which way the fields of a village lie, how wide and how long they are.</summary>
    public (double Turn, double Wide, double Long) Fields(Spot village) => (Turn(village.X, village.Y), 62 + 56 * Hash(village.X, village.Y + 9), 170);

    /// <summary>The fields are laid out in straight lines on a land that is bent a little: where a place is on that one.</summary>
    public static (double X, double Y) Bent(double x, double y) => (x + 4 * Math.Sin(y / 23) + 2 * Math.Sin(y / 9.7 + 1), y + 4 * Math.Sin(x / 21 + 2) + 2 * Math.Sin(x / 9.1));
    /// <summary>The place that Bent gives this for.</summary>
    public static (double X, double Y) Straight(double x, double y)
    {
        double a = x, b = y;
        for (int i = 0; i < 8; i++) { var (p, q) = Bent(a, b); (a, b) = (a + x - p, b + y - q); }
        return (a, b);
    }

    /// <summary>The field at a place: its village, its number across and along, and what grows there. villages: only to work with.</summary>
    public (Spot Village, int Across, int Along, string Crop) Field(double x, double y, List<Spot> villages)
    {
        (x, y) = Bent(x, y);
        var (v, a, b) = Number(x, y, villages);
        return (v, a, b, Crop(v, a, b));
    }

    /// <summary>The same of a place as Bent gives it, without what grows there.</summary>
    (Spot Village, int Across, int Along) Number(double x, double y, List<Spot> villages)
    {
        Villages(x, y, villages);
        var v = villages[0];
        for (int k = 1; k < villages.Count; k++) if ((villages[k].X - x) * (villages[k].X - x) + (villages[k].Y - y) * (villages[k].Y - y) < (v.X - x) * (v.X - x) + (v.Y - y) * (v.Y - y)) v = villages[k];
        var (turn, wide, high) = Fields(v);
        var (s, c) = Math.SinCos(turn);
        return (v, (int)Math.Floor((x * c + y * s) / wide), (int)Math.Floor((y * c - x * s) / high));
    }

    /// <summary>From a road only these look like fields. Rice and "field" are as green as the grass around them.</summary>
    public static bool Golden(string crop) => crop is "wheat" or "stubble";

    readonly System.Collections.Concurrent.ConcurrentDictionary<(double, double, int, int), string> _crops = new();

    /// <summary>What grows on a field, by its number across and along. What the border of the village leaves of it can be too little for a field: that belongs to the one across the border.</summary>
    public string Crop(Spot village, int across, int along) => _crops.GetOrAdd((village.X, village.Y, across, along), _ =>
    {
        if (Sliver(village, across, along) is not { } beside) return Sown(village, across, along);
        var (v, a, b) = Number(beside.X, beside.Y, []);
        return Sliver(v, a, b) == null ? Sown(v, a, b) : "rice";
    });

    string Sown(Spot village, int across, int along)
    {
        var (turn, wide, high) = Fields(village);
        var (s, c) = Math.SinCos(turn);
        double u = (across + .5) * wide, w = (along + .5) * high, x = u * c - w * s, y = u * s + w * c;
        double h = Hash(across + village.X, along + village.Y), dry = Noise(x / 420 + 11, y / 420);
        return h < .62 ? "rice" : h < .86 ? "field" : dry < .4 ? h < .95 ? "wheat" : "stubble" : "rice";
    }

    /// <summary>Null for a field of a good size. Otherwise a place just across the longest border that cuts it, as Bent gives it.</summary>
    Spot? Sliver(Spot village, int across, int along)
    {
        const double least = 5000, narrow = 35;                     // m2 and m
        var (turn, wide, high) = Fields(village);
        var (s, c) = Math.SinCos(turn);
        var shape = new List<Spot>();
        foreach (var (a, b) in new[] { (0, 0), (1, 0), (1, 1), (0, 1) }) { double u = (across + a) * wide, w = (along + b) * high; shape.Add(new(u * c - w * s, u * s + w * c)); }
        var near = new List<Spot>();
        var middle = (shape[0] + shape[2]) * .5;
        Villages(middle.X, middle.Y, near);
        foreach (var other in near)
        {
            if (other == village) continue;
            var cut = new List<Spot>();
            for (int i = 0; i < shape.Count; i++)
            {
                Spot p = shape[i], q = shape[(i + 1) % shape.Count];
                double d = Inside(village, other, p), e = Inside(village, other, q);
                if (d > 0) cut.Add(p);
                if (d > 0 != e > 0) cut.Add(p + (q - p) * (d / (d - e)));
            }
            shape = cut;
        }
        if (shape.Count < 3) return null;
        double area = 0, width = 1e9, longest = 0;
        Spot? beside = null;
        for (int i = 0; i < shape.Count; i++)
        {
            Spot p = shape[i], q = shape[(i + 1) % shape.Count], way = (q - p).Unit;
            area += (p.X * q.Y - p.Y * q.X) / 2;
            if ((q - p).Length < .01) continue;
            double far = 0;
            foreach (var o in shape) far = Math.Max(far, Math.Abs((o.X - p.X) * way.Y - (o.Y - p.Y) * way.X));
            width = Math.Min(width, far);
            var half = (p + q) * .5;
            foreach (var other in near)
                if (other != village && Math.Abs(Inside(village, other, half)) < .01 && (q - p).Length > longest) (longest, beside) = ((q - p).Length, half + (other - village).Unit);
        }
        return area < least || width < narrow ? beside : null;
        static double Inside(Spot v, Spot other, Spot p) => ((v + other) * .5 - p) is var d && (other - v).Unit is var way ? d.X * way.X + d.Y * way.Y : 0;
    }

    /// <summary>The kinds of ground, first those that lie over the others. Each is a smooth value that is above 0 where it is; elsewhere there is grass.</summary>
    public static readonly string[] Kinds = ["stone", "sand", "cedar", "leaf_dark", "snow", "ballast", "stone", "farm", "field"];
    public const int Farm = 7, Dark = 8, Woods = 3, Cedar = 2, Rock = 6;
    /// <summary>The values that Lie gives: the kinds, and how the land climbs in x and y, for its light. Small bumps are not in it, so light and shade are large shapes too.</summary>
    public static readonly int Values = Kinds.Length + 2;
    /// <summary>Meters between the places where the kinds are worked out. Between them they follow a smooth curve, so that no border has corners.</summary>
    public const double Rough = 16;

    const float Most = 1.5f;
    /// <summary>The ground of a wood is dark from here on. Its trees begin sooner, see LandTrees.Grows.</summary>
    public const float Loose = .35f;

    /// <summary>slope: of the land. bend: how much steeper it gets with each meter: above 0 in a gully, below on a ridge.</summary>
    void Sample(double x, double y, double z, double slope, double bend, Span<float> f)
    {
        double shore = z < 60 ? _land.Shore(x, y) : 1e3, cliffs = shore < 60 ? Cliffs(x, y) ? 1 : -1 : -1;
        double beach = Min((45 - shore) / 16, (.3 - slope) * 10, (5 - z) / 2);
        f[0] = (float)Math.Max(Min((200 - shore) / 16, (slope - .72) * 6, (32 - z) / 8), Min(beach, cliffs, (23 - shore) / 16));
        f[1] = (float)Min(beach, -cliffs);
        // Higher up a wood breaks into groups and single trees, and the tops are open: meadows and rock. Up the gullies trees go higher, and ridges are open sooner
        double wide = Noise(x / 420 + 17, y / 420), patch = Noise(x / 170 + 5, y / 170 + 60), up = z + 340 * (wide - .5) + 190 * (patch - .5) - Math.Clamp(bend * 13000, -170, 210);
        // clearings, more of them the higher it is and on ridges
        double open = wide * .3 + patch * .7 - .17 * Math.Clamp((up - 120) / 700, 0, 1) - Math.Clamp(bend * 9, -.05, .07);
        double wood = Min(Math.Max((slope - .19) / .1, Min((slope - .07) / .05, (Noise(x / 300, y / 300) * .8 + Noise(x / 130 + 3, y / 130) * .2 - .47) * 6)), (z - 6) / 4, (820 - up) / 260, (open - .205) * 9);
        // rock where it is too steep, and higher up, where a slope is broken, in single outcrops
        f[6] = (float)Math.Max((slope - .66 - .75 * Noise(x / 60 + 2, y / 60) - .45 * Noise(x / 26, y / 26 + 9)) * 4, Min((slope - .5) * 5, (up - 640) / 120, (Noise(x / 58 + 8, y / 58) * .7 + Noise(x / 200, y / 200 + 31) * .3 - .68) * 9));
        // no tree holds on there, so it must not look like the ground of a wood
        wood = Min(wood, Loose - 2 * f[6]);
        f[2] = (float)Min(wood, (Noise(x / 340 + 40, y / 340) - .6) * 8);
        f[3] = (float)(wood - Loose);                                              // where its trees stand apart there is grass between them
        f[4] = (float)Min((z - 1330 - 200 * Noise(x / 210 + 6, y / 210)) / 40, (1.2 - slope) * 5);
        // bare stones between the last meadows and the snow, in tongues down the slope
        f[5] = (float)((z - 1220 + 260 * (patch - .5) + 150 * (Noise(x / 60, y / 60) - .5) + Math.Clamp(bend * 9000, -90, 90)) / 60);
        double town = 1;
        foreach (var r in _towns) town = Math.Min(town, (Math.Max(Math.Max(r.X0 - x, x - r.X1), Math.Max(r.Y0 - y, y - r.Y1)) - 60) / 20);
        f[7] = (float)Min((.065 - slope) * 25, (330 - z) / 20, town);
        f[8] = (float)((Noise(x / 170, y / 170) - .55) * 6);
        // none far above or below 0: a border lies where the value crosses it, and beside a leap that is always at the corner of a square, so the border would follow the squares
        foreach (ref float value in f[..Kinds.Length]) value = Math.Clamp(value, -Most, Most);
        static double Min(params ReadOnlySpan<double> v) { double m = v[0]; foreach (double a in v) m = Math.Min(m, a); return m; }
    }
    readonly Rect[] _towns = region.Hubs.Select(h => h.Bounds).ToArray();

    /// <summary>The kinds at the points of a grid: all those of the first point, then of the next one in x. each: points of the grid for each Rough. In short steps, see Beside.</summary>
    public IEnumerable<object?> Lie(double x0, double y0, int nx, int ny, int each, float[] into)
    {
        int F = Values, w = (nx - 1) / each + 5, h = (ny - 1) / each + 5;
        var z = new float[w * h];
        double X(int i) => x0 + (i - 2) * Rough;
        double Y(int j) => y0 + (j - 2) * Rough;
        for (int j = 0; j < h; j++)
        {
            for (int i = 0; i < w; i++) z[j * w + i] = (float)_ground.Natural(X(i), Y(j), false).Z;
            if (j % 16 == 15) yield return null;
        }
        var f = new float[w * h * F];
        for (int j = 1; j < h - 1; j++)
        {
            for (int i = 1; i < w - 1; i++)
            {
                double sx = (z[j * w + i + 1] - z[j * w + i - 1]) / (2 * Rough), sy = (z[(j + 1) * w + i] - z[(j - 1) * w + i]) / (2 * Rough);
                var at = f.AsSpan((j * w + i) * F, F);
                double bend = (z[j * w + i + 1] + z[j * w + i - 1] + z[(j + 1) * w + i] + z[(j - 1) * w + i] - 4 * z[j * w + i]) / (Rough * Rough);
                Sample(X(i), Y(j), z[j * w + i], Math.Sqrt(sx * sx + sy * sy), bend, at);
                (at[^2], at[^1]) = ((float)sx, (float)sy);
            }
            if (j % 8 == 7) yield return null;
        }
        Smooth(f, w, F, nx, ny, each, into);
    }

    static void Smooth(float[] f, int w, int F, int nx, int ny, int each, float[] into)
    {
        var part = new float[each, 4];
        for (int k = 0; k < each; k++)
        {
            float t = (float)k / each, u = 1 - t;
            (part[k, 0], part[k, 1], part[k, 2], part[k, 3]) = (u * u * u / 6, (3 * t * t * t - 6 * t * t + 4) / 6, (3 * u * u * u - 6 * u * u + 4) / 6, t * t * t / 6);
        }
        var row = new float[w * F];
        for (int j = 0; j < ny; j++)
        {
            int q = j / each + 1, l = j % each;
            for (int i = 0; i < row.Length; i++) row[i] = part[l, 0] * f[q * w * F + i] + part[l, 1] * f[(q + 1) * w * F + i] + part[l, 2] * f[(q + 2) * w * F + i] + (part[l, 3] == 0 ? 0 : part[l, 3] * f[(q + 3) * w * F + i]);
            for (int i = 0; i < nx; i++)
            {
                int p = i / each + 1, k = i % each;
                for (int a = 0; a < F; a++)
                    into[(j * nx + i) * F + a] = part[k, 0] * row[p * F + a] + part[k, 1] * row[(p + 1) * F + a] + part[k, 2] * row[(p + 2) * F + a] + (part[k, 3] == 0 ? 0 : part[k, 3] * row[(p + 3) * F + a]);
            }
        }
    }
}
