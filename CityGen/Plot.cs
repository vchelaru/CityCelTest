namespace CityGen;

/// <summary>
/// A rectangle on the ground that may be turned. Box counts from X, Y, and its own x axis runs along Cos, Sin. One that isn't turned is a
/// Rect in the coordinates of everything else, and gives the same answers.
/// </summary>
public readonly record struct Plot(Rect Box, double X, double Y, double Cos, double Sin)
{
    public static implicit operator Plot(Rect r) => new(r, 0, 0, 1, 0);
    public static Plot At(Rect box, double x, double y, double degrees) => new(box, x, y, Math.Cos(degrees * Math.PI / 180), Math.Sin(degrees * Math.PI / 180));

    /// <summary>It is a Rect: Box itself.</summary>
    public bool Straight => Sin == 0 && Cos == 1 && X == 0 && Y == 0;

    public (double X, double Y) ToLand(double x, double y) => (X + x * Cos - y * Sin, Y + x * Sin + y * Cos);
    public (double X, double Y) FromLand(double x, double y) => ((x - X) * Cos + (y - Y) * Sin, (y - Y) * Cos - (x - X) * Sin);

    /// <summary>Counterclockwise.</summary>
    public (double X, double Y)[] Corners => new[] { ToLand(Box.X0, Box.Y0), ToLand(Box.X1, Box.Y0), ToLand(Box.X1, Box.Y1), ToLand(Box.X0, Box.Y1) };

    /// <summary>The box around it.</summary>
    public Rect Around
    {
        get
        {
            if (Straight) return Box;
            var (x, y) = ToLand((Box.X0 + Box.X1) / 2, (Box.Y0 + Box.Y1) / 2);
            double w = (Box.X1 - Box.X0) / 2, h = (Box.Y1 - Box.Y0) / 2, dx = w * Math.Abs(Cos) + h * Math.Abs(Sin), dy = w * Math.Abs(Sin) + h * Math.Abs(Cos);
            return new(x - dx, y - dy, x + dx, y + dy);
        }
    }

    public Plot Grow(double d) => this with { Box = Box.Grow(d) };
    public Plot Moved(double dx, double dy) => Straight ? new Rect(Box.X0 + dx, Box.Y0 + dy, Box.X1 + dx, Box.Y1 + dy) : this with { X = X + dx, Y = Y + dy };

    public bool Contains(double x, double y)
    {
        if (Straight) return Box.Contains(x, y);
        var (u, v) = FromLand(x, y);
        return Box.Contains(u, v);
    }

    /// <summary>Meters outside of its edges, as they run on straight: below 0 inside.</summary>
    public double Beside(double x, double y)
    {
        var (u, v) = Straight ? (x, y) : FromLand(x, y);
        return Math.Max(Math.Max(Box.X0 - u, u - Box.X1), Math.Max(Box.Y0 - v, v - Box.Y1));
    }

    /// <summary>The closest place in it.</summary>
    public (double X, double Y) Closest(double x, double y)
    {
        if (Straight) return (Math.Clamp(x, Box.X0, Box.X1), Math.Clamp(y, Box.Y0, Box.Y1));
        var (u, v) = FromLand(x, y);
        return ToLand(Math.Clamp(u, Box.X0, Box.X1), Math.Clamp(v, Box.Y0, Box.Y1));
    }

    /// <summary>slack: they may lie over each other by this much.</summary>
    public bool Overlaps(in Plot o, double slack = 0)
    {
        if (Straight && o.Straight) return Box.Overlaps(o.Box, slack);
        return Around.Overlaps(o.Around, slack) && Along(this, o, slack) && Along(o, this, slack);

        // seen along both axes of the first one
        static bool Along(in Plot a, in Plot b, double slack)
        {
            var (x, y) = a.FromLand(b.X, b.Y);
            double cos = b.Cos * a.Cos + b.Sin * a.Sin, sin = b.Sin * a.Cos - b.Cos * a.Sin;
            var seen = new Plot(b.Box, x, y, cos, sin);
            double mx = (b.Box.X0 + b.Box.X1) / 2, my = (b.Box.Y0 + b.Box.Y1) / 2, w = (b.Box.X1 - b.Box.X0) / 2, h = (b.Box.Y1 - b.Box.Y0) / 2;
            var (cx, cy) = seen.ToLand(mx, my);
            double dx = w * Math.Abs(cos) + h * Math.Abs(sin), dy = w * Math.Abs(sin) + h * Math.Abs(cos);
            return a.Box.Overlaps(new(cx - dx, cy - dy, cx + dx, cy + dy), slack);
        }
    }

    /// <summary>Whether a line from one place to another touches it.</summary>
    public bool Meets((double X, double Y) a, (double X, double Y) b)
    {
        var ((ax, ay), (bx, by)) = (FromLand(a.X, a.Y), FromLand(b.X, b.Y));
        double t0 = 0, t1 = 1;
        return Slab(ax, bx - ax, Box.X0, Box.X1, ref t0, ref t1) && Slab(ay, by - ay, Box.Y0, Box.Y1, ref t0, ref t1);

        static bool Slab(double p, double v, double low, double high, ref double t0, ref double t1)
        {
            if (Math.Abs(v) < 1e-9) return p > low && p < high;
            double a = (low - p) / v, b = (high - p) / v;
            if (a > b) (a, b) = (b, a);
            (t0, t1) = (Math.Max(t0, a), Math.Min(t1, b));
            return t0 < t1;
        }
    }
}
