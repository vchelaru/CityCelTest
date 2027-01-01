using CityGen;
using static CityCli.Sketch.Geometry;
using Point = (double X, double Y);

namespace CityCli.Sketch;

static class Geometry
{
    public static double Far(Point a, Point b) => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));
    public static double Rad(double degrees) => degrees * Math.PI / 180;
    public static double Angle(Point w) => Math.Atan2(w.Y, w.X);
    public static Point Way(double angle) => (Math.Cos(angle), Math.Sin(angle));
    public static Point Go(Point p, Point way, double m) => (p.X + way.X * m, p.Y + way.Y * m);
    public static Point To(Point a, Point b) => Far(a, b) is var l && l > 0 ? ((b.X - a.X) / l, (b.Y - a.Y) / l) : default;
    public static Point Left(Point w) => (-w.Y, w.X);
    public static double Dot(Point a, Point b) => a.X * b.X + a.Y * b.Y;
    /// <summary>Degrees between two lines, 0 to 90.</summary>
    public static double Between(Point a, Point b) => Math.Atan2(Math.Abs(a.X * b.Y - a.Y * b.X), Math.Abs(Dot(a, b))) * 180 / Math.PI;
}

/// <summary>A street of a sketch. Points are whole meters, as somebody would write them.</summary>
sealed class Street
{
    public required string Name, Class;
    public required List<Point> Points;
    /// <summary>Places on it about every 4 m, with the meters from its start.</summary>
    public required (double X, double Y, double U)[] Line;
    public required double Radius;                              // of its tightest bend
    public required Point Start, End;                           // the way it runs there
    /// <summary>How much it turns in all, in radians.</summary>
    public double Turns => Points.Skip(2).Select((p, i) => Math.Abs(Math.IEEERemainder(Angle(To(Points[i + 1], p)) - Angle(To(Points[i], Points[i + 1])), 2 * Math.PI))).Sum();
    public string Quarter = "";
    public double Length => Line[^1].U;
    /// <summary>Where others meet it, and the way each of them leaves from there. No way: it goes on to both sides.</summary>
    public readonly List<(double U, Street Other, Point Way)> Meets = new();

    /// <summary>Null when two points are too close together.</summary>
    public static Street? Of(string name, string type, IEnumerable<Point> points)
    {
        var p = points.Select(q => (X: Math.Round(q.X) + 0.0, Y: Math.Round(q.Y) + 0.0)).ToList();
        for (int i = 1; i < p.Count; i++) if (Far(p[i], p[i - 1]) < 5) return null;
        var (from, to) = Road.Ends(p);
        var look = Curve.Look(p, from, to, Net.Step);
        var line = new (double X, double Y, double U)[look.Count];
        for (int i = 0; i < line.Length; i++) line[i] = (look[i].X, look[i].Y, i == 0 ? 0 : line[i - 1].U + Far((look[i].X, look[i].Y), (look[i - 1].X, look[i - 1].Y)));
        return new() { Name = name, Class = type, Points = p, Line = line, Radius = 1 / Math.Max(look.Max(l => l.Bend), 1e-9), Start = from, End = to };
    }

    /// <summary>A street of straight pieces between these corners. Each corner becomes two points, so far apart that traffic takes the bend between them without braking.</summary>
    public static Street? Straight(string name, string type, IReadOnlyList<Point> corners)
    {
        var p = new List<Point> { corners[0] };
        for (int i = 1; i + 1 < corners.Count; i++)
        {
            var (before, after) = (To(corners[i - 1], corners[i]), To(corners[i], corners[i + 1]));
            double turn = Math.Abs(Math.IEEERemainder(Angle(after) - Angle(before), 2 * Math.PI));
            if (turn > 1.4) return null;
            double cut = Math.Max(1.25 * Least(type) * Math.Tan(turn / 2), 7);
            // a piece between two corners has room for both, and at its ends it runs straight over the width of the other road
            if (cut > (Far(corners[i - 1], corners[i]) is var b && i == 1 ? b - 22 : b * .46) || cut > (Far(corners[i], corners[i + 1]) is var a && i == corners.Count - 2 ? a - 22 : a * .46)) return null;
            if (turn < Rad(3)) p.Add(corners[i]);
            else p.AddRange([Go(corners[i], before, -cut), Go(corners[i], after, cut)]);
        }
        p.Add(corners[^1]);
        return Of(name, type, p) is { } s && s.Radius >= Least(type) ? s : null;
    }

    /// <summary>The tightest bend that traffic takes without braking.</summary>
    static double Least(string type) => type switch { "avenue" => 45, "main" => 38, "street" => 45, _ => 26 };

    /// <summary>The place on it closest to a point.</summary>
    public (double X, double Y, double U) Near(Point p) => Line.MinBy(l => Far((l.X, l.Y), p));
    public Point At(double u) => Line.MinBy(l => Math.Abs(l.U - u)) is var l ? (l.X, l.Y) : default;
    /// <summary>The way it runs there.</summary>
    public Point WayAt(double u)
    {
        int i = Math.Clamp(Array.FindIndex(Line, l => l.U >= u), 1, Line.Length - 2);
        return u < 2 ? Start : u > Length - 2 ? End : To((Line[i - 1].X, Line[i - 1].Y), (Line[i + 1].X, Line[i + 1].Y));
    }

    /// <summary>m from its middle to the houses.</summary>
    public double Front => Class switch { "avenue" => 16.1, "main" => 9.4, "street" => 5.9, "lane" => 2.9, _ => 3.5 };
    public List<(double X, double Y, double Front)> Seen => Line.Select(p => (p.X, p.Y, Front)).ToList();
    public string Text => $"road {Name,-12} {Class,-6} {string.Join(" -> ", Points.Select(p => FormattableString.Invariant($"{p.X:0},{p.Y:0}")))}";
}
