namespace CityGen;

/// <summary>
/// A smooth line on the ground through a few points, bending without jolts. Places on it are given as S, the meters driven along it,
/// and Off, the meters to the left of it.
/// </summary>
public sealed class Curve
{
    const double Step = 2, Cell = 16;
    public const double Reach = 30;                                  // Locate finds the line from this far away
    readonly (double X, double Y)[] _p;                              // evenly spaced
    readonly (double X, double Y)[] _d;                              // direction there
    readonly double _step;
    readonly Dictionary<int, int[]> _near;                           // by Square. A pair as the key would be compared by interpreted code in a browser
    public double Length { get; }
    /// <summary>Locate finds nothing outside of it.</summary>
    public Rect Around { get; }

    /// <summary>First and last are where it starts and ends, and the directions are the way it runs there.</summary>
    public Curve(IReadOnlyList<(double X, double Y)> through, (double X, double Y) startWay, (double X, double Y) endWay)
    {
        int n = through.Count - 1;
        var h = Enumerable.Range(0, n).Select(i => Far(through[i], through[i + 1])).ToArray();
        var mx = Bends(through.Select(p => p.X).ToArray(), h, startWay.X, endWay.X);
        var my = Bends(through.Select(p => p.Y).ToArray(), h, startWay.Y, endWay.Y);
        var fine = new List<(double X, double Y)>();
        for (int i = 0; i < n; i++)
        {
            int parts = Math.Max((int)(h[i] * 5), 1);
            for (int k = i == 0 ? 0 : 1; k <= parts; k++)
            {
                double t = (double)k / parts;
                fine.Add((Between(through[i].X, through[i + 1].X, mx[i], mx[i + 1], h[i], t), Between(through[i].Y, through[i + 1].Y, my[i], my[i + 1], h[i], t)));
            }
        }
        var at = new double[fine.Count];
        for (int i = 1; i < fine.Count; i++) at[i] = at[i - 1] + Far(fine[i - 1], fine[i]);
        Length = at[^1];
        int count = (int)Math.Ceiling(Length / Step);
        _step = Length / count;
        _p = new (double, double)[count + 1];
        for (int i = 0, k = 0; i <= count; i++)
        {
            double s = i * _step;
            while (k < fine.Count - 2 && at[k + 1] < s) k++;
            double f = Math.Clamp((s - at[k]) / (at[k + 1] - at[k]), 0, 1);
            _p[i] = (fine[k].X + (fine[k + 1].X - fine[k].X) * f, fine[k].Y + (fine[k + 1].Y - fine[k].Y) * f);
        }
        _d = new (double, double)[count + 1];
        for (int i = 0; i <= count; i++) _d[i] = i == 0 ? startWay : i == count ? endWay : Unit(_p[i + 1].X - _p[i - 1].X, _p[i + 1].Y - _p[i - 1].Y);
        Around = new(_p.Min(p => p.X) - Reach, _p.Min(p => p.Y) - Reach, _p.Max(p => p.X) + Reach, _p.Max(p => p.Y) + Reach);
        var near = new Dictionary<int, List<int>>();
        for (int i = 0; i <= count; i++)
            for (int x = (int)Math.Floor((_p[i].X - Reach) / Cell); x <= (int)Math.Floor((_p[i].X + Reach) / Cell); x++)
                for (int y = (int)Math.Floor((_p[i].Y - Reach) / Cell); y <= (int)Math.Floor((_p[i].Y + Reach) / Cell); y++)
                    (near.TryGetValue(Square(x, y), out var list) ? list : near[Square(x, y)] = new()).Add(i);
        _near = near.ToDictionary(n => n.Key, n => n.Value.ToArray());
    }

    static int Square(int x, int y) => x << 16 ^ (y & 0xffff);

    /// <summary>The square of the ground that a point is in, and all those in which Locate can find this line.</summary>
    public static int Square(double x, double y) => Square((int)Math.Floor(x / Cell), (int)Math.Floor(y / Cell));
    public IEnumerable<int> Squares => _near.Keys;
    /// <summary>Those that a rectangle reaches into.</summary>
    public static IEnumerable<int> SquaresOf(Rect r)
    {
        for (int x = (int)Math.Floor(r.X0 / Cell); x <= (int)Math.Floor(r.X1 / Cell); x++)
            for (int y = (int)Math.Floor(r.Y0 / Cell); y <= (int)Math.Floor(r.Y1 / Cell); y++) yield return Square(x, y);
    }

    static double Far((double X, double Y) a, (double X, double Y) b) => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));
    static (double X, double Y) Unit(double x, double y) { double l = Math.Sqrt(x * x + y * y); return (x / l, y / l); }

    /// <summary>Second derivatives of the cubic spline through v with given slopes at both ends.</summary>
    static double[] Bends(double[] v, double[] h, double first, double last)
    {
        int n = v.Length;
        double[] a = new double[n], b = new double[n], c = new double[n], r = new double[n];
        (b[0], c[0], r[0]) = (h[0] / 3, h[0] / 6, (v[1] - v[0]) / h[0] - first);
        for (int i = 1; i < n - 1; i++) (a[i], b[i], c[i], r[i]) = (h[i - 1] / 6, (h[i - 1] + h[i]) / 3, h[i] / 6, (v[i + 1] - v[i]) / h[i] - (v[i] - v[i - 1]) / h[i - 1]);
        (a[^1], b[^1], r[^1]) = (h[^1] / 6, h[^1] / 3, last - (v[^1] - v[^2]) / h[^1]);
        for (int i = 1; i < n; i++)
        {
            double m = a[i] / b[i - 1];
            b[i] -= m * c[i - 1];
            r[i] -= m * r[i - 1];
        }
        var bend = new double[n];
        bend[^1] = r[^1] / b[^1];
        for (int i = n - 2; i >= 0; i--) bend[i] = (r[i] - c[i] * bend[i + 1]) / b[i];
        return bend;
    }

    /// <summary>A quick look at the line through these points, without making it: places about every step meters, and how much it bends there, in 1/m.</summary>
    public static List<(double X, double Y, double Bend)> Look(IReadOnlyList<(double X, double Y)> through, (double X, double Y) startWay, (double X, double Y) endWay, double step)
    {
        int n = through.Count - 1;
        var h = Enumerable.Range(0, n).Select(i => Math.Max(Far(through[i], through[i + 1]), 1)).ToArray();
        double[] x = through.Select(p => p.X).ToArray(), y = through.Select(p => p.Y).ToArray(), mx = Bends(x, h, startWay.X, endWay.X), my = Bends(y, h, startWay.Y, endWay.Y);
        double Slope(double[] v, double[] m, int i, double t) => (v[i + 1] - v[i]) / h[i] + h[i] / 6 * ((1 - 3 * (1 - t) * (1 - t)) * m[i] + (3 * t * t - 1) * m[i + 1]);
        var seen = new List<(double, double, double)>();
        for (int i = 0; i < n; i++)
        {
            int parts = (int)Math.Ceiling(h[i] / step);
            for (int k = i == 0 ? 0 : 1; k <= parts; k++)
            {
                double t = (double)k / parts, dx = Slope(x, mx, i, t), dy = Slope(y, my, i, t), ax = mx[i] + (mx[i + 1] - mx[i]) * t, ay = my[i] + (my[i + 1] - my[i]) * t;
                seen.Add((Between(x[i], x[i + 1], mx[i], mx[i + 1], h[i], t), Between(y[i], y[i + 1], my[i], my[i + 1], h[i], t), Math.Abs(dx * ay - dy * ax) / Math.Pow(Math.Max(dx * dx + dy * dy, 1e-6), 1.5)));
            }
        }
        return seen;
    }

    static double Between(double p, double q, double m0, double m1, double h, double t)
    {
        double u = 1 - t;
        return u * p + t * q + h * h / 6 * ((u * u * u - u) * m0 + (t * t * t - t) * m1);
    }

    (int I, double F) Spot(double s)
    {
        double k = Math.Clamp(s / _step, 0, _p.Length - 1);
        int i = Math.Min((int)k, _p.Length - 2);
        return (i, k - i);
    }

    /// <summary>The way the line runs there, as a unit vector.</summary>
    public (double X, double Y) Way(double s)
    {
        var (i, f) = Spot(s);
        return Unit(_d[i].X + (_d[i + 1].X - _d[i].X) * f, _d[i].Y + (_d[i + 1].Y - _d[i].Y) * f);
    }

    public (double X, double Y) At(double s, double off = 0)
    {
        var (i, f) = Spot(s);
        var d = Way(s);
        return (_p[i].X + (_p[i + 1].X - _p[i].X) * f - d.Y * off, _p[i].Y + (_p[i + 1].Y - _p[i].Y) * f + d.X * off);
    }

    /// <summary>The way it runs, in degrees counterclockwise from east.</summary>
    public double Degrees(double s) { var d = Way(s); return Math.Atan2(d.Y, d.X) * 180 / Math.PI; }

    /// <summary>Where a point lies along the line, or false when it is further than Reach from it or past one of its ends.</summary>
    /// <param name="within">For whoever needs only points this close to the line. One a little farther away may be found, too.</param>
    public bool Locate(double x, double y, out double s, out double off, double within = Reach)
    {
        (s, off) = (0, 0);
        if (x < Around.X0 || x > Around.X1 || y < Around.Y0 || y > Around.Y1) return false;
        if (!_near.TryGetValue(Square(x, y), out var list)) return false;
        int best = -1;
        double least = Math.Min(within + Step, Reach);                 // the closest of the points on the line is this much farther away than the line, at most
        least *= least;
        foreach (int i in list)
        {
            double dx = x - _p[i].X, dy = y - _p[i].Y, d = dx * dx + dy * dy;
            if (d < least) (least, best) = (d, i);
        }
        if (best < 0) return false;
        // the crossing line through the point turns with the curve, so solve for it in two short steps
        s = best * _step;
        for (int k = 0; k < 3; k++)
        {
            var (px, py) = At(s);
            var d = Way(s);
            double along = (x - px) * d.X + (y - py) * d.Y;
            off = (y - py) * d.X - (x - px) * d.Y;
            if (s + along < -.01 || s + along > Length + .01) return false;
            s = Math.Clamp(s + along, 0, Length);
        }
        return true;
    }

    /// <summary>The place on the line closest to a point, looked for close to a place on it.</summary>
    public double Near(double x, double y, double s)
    {
        for (int k = 0; k < 4; k++)
        {
            var (px, py) = At(s);
            var d = Way(s);
            s = Math.Clamp(s + (x - px) * d.X + (y - py) * d.Y, 0, Length);
        }
        return s;
    }

    /// <summary>The tightest bend: its radius and where it is.</summary>
    public (double Radius, double S) Tightest()
    {
        (double Radius, double S) worst = (double.MaxValue, 0);
        for (int i = 4; i + 4 < _p.Length; i++)
        {
            double turn = Math.Abs(Math.IEEERemainder(Math.Atan2(_d[i + 4].Y, _d[i + 4].X) - Math.Atan2(_d[i - 4].Y, _d[i - 4].X), 2 * Math.PI)), r = 8 * _step / Math.Max(turn, 1e-9);
            if (r < worst.Radius) worst = (r, i * _step);
        }
        return worst;
    }

    /// <summary>Distance of a point from the line, or more than most if it is further than that.</summary>
    public double Distance(double x, double y, double most)
    {
        double least = double.MaxValue;
        for (int i = 0; i < _p.Length; i += 8)
        {
            double dx = x - _p[i].X, dy = y - _p[i].Y;
            least = Math.Min(least, dx * dx + dy * dy);
        }
        double d = Math.Sqrt(least);
        return d > most + 8 * _step ? d : Locate(x, y, out _, out double off) ? Math.Abs(off) : d;
    }
}
