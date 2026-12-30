using static CityGen.FreewayShape;

namespace CityGen;

/// <summary>Where the barrier of a freeway is left out: every few hundred meters, on level and fairly straight road with a free view.</summary>
public static class Openings
{
    /// <summary>How long one is. Lamps stand 40 m apart, and one fits between two of them.</summary>
    public const double Length = 28;
    /// <summary>How far apart they are from middle to middle, where the road allows it.</summary>
    public const double Least = 500, Most = 800;
    /// <summary>How far they are at least from the ends of the freeway, and from the mouth of a tunnel.</summary>
    public const double FromEnd = 300, FromTunnel = 150;
    public const double Steepest = .025, Tightest = 400;
    const double Sight = 60;                                          // the road is like that for so far to both sides

    /// <summary>Where lamps stand on the barrier.</summary>
    public static IEnumerable<double> Lamps(double length)
    {
        int n = (int)((length - 2 * BarrierFrom) / 40);
        for (int i = 0; i <= n; i++) yield return BarrierFrom + (length - 2 * BarrierFrom) * i / n;
    }

    /// <summary>How far before its end the signs of each direction stand, with a post on the barrier.</summary>
    public static double[] Signs(double length) => [Math.Round((length - 180) / 100) * 100, 400];

    /// <summary>Whether an opening may have its middle there.</summary>
    public static bool Fits(Freeway f, double s)
    {
        double length = f.Line.Length;
        if (s < FromEnd || s > length - FromEnd) return false;
        foreach (double left in Signs(length)) if (Math.Abs(s - left) < Length / 2 + 2 || Math.Abs(length - s - left) < Length / 2 + 2) return false;
        if (f.Over is { } over)
        {
            for (double d = -FromTunnel; d <= FromTunnel; d += 5) if (over.Kind(s + d) == "tunnel") return false;
            for (double d = -Sight; d <= Sight; d += 10) if (Math.Abs(over.At(s + d).Slope) > Steepest) return false;
        }
        for (double d = -Sight; d <= Sight; d += 10) if (Bend(f.Line, s + d) > 1 / Tightest) return false;
        return true;
    }

    /// <summary>1 / radius.</summary>
    static double Bend(Curve line, double s)
    {
        var (a, b) = (line.Way(s - 10), line.Way(s + 10));
        return Math.Abs(a.X * b.Y - a.Y * b.X) / 20;
    }

    /// <summary>The best places together: each as level and straight as can be, and none too far from the next.</summary>
    internal static List<(double From, double To)> Find(Freeway f)
    {
        var lamps = Lamps(f.Line.Length).ToArray();
        var at = Enumerable.Range(0, lamps.Length - 1).Select(i => (lamps[i] + lamps[i + 1]) / 2).Where(s => Fits(f, s)).ToArray();
        static double Late(double d) => Math.Max(d - Most, 0) / 20;
        var cost = new double[at.Length];
        var before = new int[at.Length];
        int last = -1;
        double least = double.MaxValue;
        for (int i = 0; i < at.Length; i++)
        {
            (cost[i], before[i]) = (Late(at[i]), -1);
            for (int k = 0; k < i; k++)
            {
                double d = at[i] - at[k], off = (d - (Least + Most) / 2) / ((Most - Least) / 2);
                if (d >= Least && cost[k] + (d > Most ? 1 + Late(d) : off * off) is var c && c < cost[i]) (cost[i], before[i]) = (c, k);
            }
            cost[i] += Math.Abs(f.Over?.At(at[i]).Slope ?? 0) / Steepest + Bend(f.Line, at[i]) * Tightest;
            if (cost[i] + Late(f.Line.Length - at[i]) is var all && all < least) (least, last) = (all, i);
        }
        var found = new List<(double, double)>();
        for (int i = last; i >= 0; i = before[i]) found.Insert(0, (at[i] - Length / 2, at[i] + Length / 2));
        return found;
    }
}
