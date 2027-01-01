namespace CityGen;

/// <summary>
/// The height of a hub's ground, from the table of its heights lines: heights at the crossings of some lines, and smooth slopes between them.
/// Beside every road the ground is level across, so a road never tilts to the side and every crossing is level. A slope begins and ends in
/// a gentle bend. It is a formula and not made of flat pieces: a car on it feels no joints. Where two lines of the table are less than 1 m
/// apart the ground rises as a wall.
/// </summary>
public sealed class Relief
{
    const double Bend = 12, Coarse = 9;                          // meters over which a slope begins; length of the pieces in which the middle of a slope is drawn
    const int Parts = 6;                                         // in which a bend is drawn
    readonly double[] _x, _y;
    readonly double[,] _z;
    readonly double[] _levelX, _levelY;                          // how far the ground stays level beside each line
    readonly double _dx, _dy;                                    // where 0,0 of the table lies
    /// <summary>Places where the ground bends, for drawing it: between two of them it is straight along x and along y.</summary>
    public readonly double[] CutsX, CutsY;
    readonly float[,] _drawn;

    /// <summary>z: by line of x, then of y. level: half the width of the road on each line, or 0.</summary>
    public Relief(double[] x, double[] y, double[,] z, double[] levelX, double[] levelY, double dx = 0, double dy = 0)
    {
        (_x, _y, _z, _levelX, _levelY, _dx, _dy) = (x, y, z, levelX, levelY, dx, dy);
        (CutsX, CutsY) = (Cuts(x, levelX, dx), Cuts(y, levelY, dy));
        _drawn = new float[CutsX.Length, CutsY.Length];
        for (int i = 0; i < CutsX.Length; i++)
            for (int j = 0; j < CutsY.Length; j++) _drawn[i, j] = (float)At(CutsX[i], CutsY[j]);
    }

    public Relief Moved(double dx, double dy) => new(_x, _y, _z, _levelX, _levelY, _dx + dx, _dy + dy);

    static bool Wall(double from, double to) => to - from < 1;
    public Rect Land => new(_x[0] + _dx, _y[0] + _dy, _x[^1] + _dx, _y[^1] + _dy);

    /// <summary>The table's pairs of lines that stand as walls: along which axis they run, and where they begin and end.</summary>
    public IEnumerable<(bool Vertical, double From, double To)> Walls()
    {
        for (int i = 0; i + 1 < _x.Length; i++) if (Wall(_x[i], _x[i + 1])) yield return (true, _x[i] + _dx, _x[i + 1] + _dx);
        for (int i = 0; i + 1 < _y.Length; i++) if (Wall(_y[i], _y[i + 1])) yield return (false, _y[i] + _dy, _y[i + 1] + _dy);
    }

    // ---- one direction: which two lines a place is between, how much of the way from one to the other the ground has risen, and how fast it rises there
    static (int I, double Share, double Rate) Along(double[] lines, double[] level, double v)
    {
        if (v <= lines[0]) return (0, 0, 0);
        if (v >= lines[^1]) return (lines.Length - 2, 1, 0);
        int i = Array.BinarySearch(lines, v);
        i = Math.Min(i < 0 ? ~i - 1 : i, lines.Length - 2);
        var (a, b, bend) = Slope(lines, level, i);
        double t = v - a, length = b - a;
        if (t <= 0) return (i, 0, 0);
        if (t >= length) return (i, 1, 0);
        double rate = 1 / (length - bend);
        return t < bend ? (i, rate * t * t / bend / 2, rate * t / bend) : t > length - bend ? (i, 1 - rate * (length - t) * (length - t) / bend / 2, rate * (length - t) / bend) : (i, rate * (t - bend / 2), rate);
    }

    /// <summary>Where the slope between a line and the next begins and ends, and how long its bends are.</summary>
    static (double A, double B, double Bend) Slope(double[] lines, double[] level, int i)
    {
        double room = lines[i + 1] - lines[i];
        if (Wall(lines[i], lines[i + 1])) return (lines[i], lines[i + 1], 1e-6);
        double a = lines[i] + level[i], b = lines[i + 1] - level[i + 1];
        if (b - a < room * .3) (a, b) = (lines[i] + room * .35, lines[i + 1] - room * .35);
        return (a, b, Math.Min(Bend, (b - a) * .4));
    }

    static double[] Cuts(double[] lines, double[] level, double d)
    {
        var all = new SortedSet<double>(lines);
        for (int i = 0; i + 1 < lines.Length; i++)
        {
            if (Wall(lines[i], lines[i + 1])) continue;
            var (a, b, bend) = Slope(lines, level, i);
            for (int k = 0; k <= Parts; k++) { all.Add(a + bend * k / Parts); all.Add(b - bend * k / Parts); }
            int n = Math.Max((int)Math.Ceiling((b - a - 2 * bend) / Coarse), 1);
            for (int k = 1; k < n; k++) all.Add(a + bend + (b - a - 2 * bend) * k / n);
        }
        var cuts = new List<double>();
        foreach (double v in all) if (cuts.Count == 0 || v - cuts[^1] > .01) cuts.Add(v);
        return cuts.Select(v => v + d).ToArray();
    }

    /// <summary>Height and slope at a place.</summary>
    public (double Z, double SlopeX, double SlopeY) Ground(double x, double y)
    {
        var (i, u, du) = Along(_x, _levelX, x - _dx);
        var (j, v, dv) = Along(_y, _levelY, y - _dy);
        double a = _z[i, j], b = _z[i + 1, j], c = _z[i, j + 1], d = _z[i + 1, j + 1];
        return (a + (b - a) * u + (c - a) * v + (a - b - c + d) * u * v, du * (b - a + (a - b - c + d) * v), dv * (c - a + (a - b - c + d) * u));
    }

    public double At(double x, double y) => Ground(x, y).Z;

    /// <summary>The ground that carries a car: as Ground, but a wall is as high as its upper side all the way to its lower one.</summary>
    public (double Z, double SlopeX, double SlopeY) Solid(double x, double y)
    {
        int i = Before(_x, x - _dx), j = Before(_y, y - _dy);
        bool inX = i >= 0 && Wall(_x[i], _x[i + 1]), inY = j >= 0 && Wall(_y[j], _y[j + 1]);
        if (!inX && !inY) return Ground(x, y);
        var best = (Z: double.MinValue, SlopeX: 0.0, SlopeY: 0.0);
        for (int a = 0; a < (inX ? 2 : 1); a++)
            for (int b = 0; b < (inY ? 2 : 1); b++)
                if (Ground(inX ? _x[i + a] + _dx : x, inY ? _y[j + b] + _dy : y) is var g && g.Z > best.Z) best = g;
        return best;
    }

    /// <summary>The last line at or before v, -1 before the first and after the last.</summary>
    static int Before(double[] lines, double v)
    {
        for (int i = 0; i < lines.Length; i++) if (lines[i] > v) return i - 1;
        return -1;
    }

    /// <summary>The height of the ground as it is drawn: less than a centimeter from At on every road.</summary>
    public float Drawn(double x, double y)
    {
        var (i, u) = Between(CutsX, x);
        var (j, v) = Between(CutsY, y);
        float a = _drawn[i, j] + (_drawn[i + 1, j] - _drawn[i, j]) * u, b = _drawn[i, j + 1] + (_drawn[i + 1, j + 1] - _drawn[i, j + 1]) * u;
        return a + (b - a) * v;
    }

    static (int, float) Between(double[] cuts, double v)
    {
        if (v <= cuts[0]) return (0, 0);
        if (v >= cuts[^1]) return (cuts.Length - 2, 1);
        int i = Array.BinarySearch(cuts, v);
        i = Math.Min(i < 0 ? ~i - 1 : i, cuts.Length - 2);
        return (i, (float)((v - cuts[i]) / (cuts[i + 1] - cuts[i])));
    }

    /// <summary>The steepest a strip along a road tilts to its side.</summary>
    public double Tilt(Road r)
    {
        double most = 0;
        for (double u = r.A; u <= r.B; u += 2)
            foreach (double off in new[] { -r.Half, 0, r.Half })
            {
                var (x, y) = r.At(u, off);
                // on a crossing the other road's slope is this one's tilt, and there both are level
                var (_, sx, sy) = Ground(x + _dx, y + _dy);
                most = Math.Max(most, Math.Abs(r.Vertical ? sx : sy));
            }
        return most;
    }

    /// <summary>The steepest a road climbs.</summary>
    public double Climb(Road r)
    {
        double most = 0;
        for (double u = r.A; u <= r.B; u++) { var (x, y) = r.At(u, 0); var (_, sx, sy) = Ground(x + _dx, y + _dy); most = Math.Max(most, Math.Abs(r.Vertical ? sy : sx)); }
        return most;
    }
}

/// <summary>A canal: water between two walls, below the ground around it. Roads that run over it are bridges.</summary>
public sealed record Canal(Rect Area, double Water);

/// <summary>A railing on the ground. Shut: nothing gets over it, however fast or high.</summary>
public sealed record Fence(double X0, double Y0, double X1, double Y1, bool Shut = false);

/// <summary>What carries a deck: a column with a beam on top. Way: of the deck there, in degrees. Right and Left: of a frame over a road, from the middle of the deck to its two columns.</summary>
public sealed record Pier(double X, double Y, double Ground, double Top, double Half, double Degrees, double Right = 0, double Left = 0)
{
    public const double Column = .9;                             // half its width
    public const double Beam = 1.6, Clear = 4.5;                 // of a frame: how thick its beam is, and the room below it for trucks
    public Rect Area => new(X - Column, Y - Column, X + Column, Y + Column);
    public bool Frame => Left > 0;
    /// <summary>A column of a frame, this far to the left of the middle of the deck.</summary>
    public Plot Leg(double across) => Plot.At(new(-Column, across - Column, Column, across + Column), X, Y, Degrees);
    public Plot[] Legs => Frame ? [Leg(-Right), Leg(Left)] : [Area];
    /// <summary>The land below the beam of a frame.</summary>
    public Plot Across => Plot.At(new(-Column, -Right - Column, Column, Left + Column), X, Y, Degrees);
}

/// <summary>
/// A ramp as it is built. Its deck is one of the layout's. From, To: the road or deck that it leaves and joins, the place there where its lane begins or has ended,
/// as that one counts, and the way cars drive there: 1 toward larger places. Along the first and the last Lane meters the two run side by side.
/// </summary>
public sealed record Ramp(Deck Deck, (string Name, double At, int Way) From, (string Name, double At, int Way) To)
{
    public const double Half = 2, Lane = 60;                     // half its road, and the meters to leave or to merge in: at 60 km/h a car gets across in that without a jerk
    public const double Taper = 30;                              // of those, the meters over which its lane grows out of the edge of the road, or narrows into it
    public const double Steepest = .125, Tightest = 25;          // the slope and the radius of a bend that a car takes at speed
}

/// <summary>A road on pillars, or on solid ground where it is low. It bends through points that each have a height.</summary>
public sealed class Deck
{
    public const double Thick = 1.1, Open = 3.4;                 // of the beam below the road; higher than this it stands on pillars
    public readonly string Name;
    public readonly Curve Line;
    public readonly double Half, Walk;                           // half the road, and the sidewalk on each side of it
    public double Edge => Half + Walk + Parapet;
    public const double Parapet = .3;                            // its thickness
    readonly (double X, double Y)[] _through;
    readonly (double X, double Y) _start, _end;
    readonly double[] _z, _s, _m;                                // height, place and slope at every point
    readonly bool _level;
    /// <summary>One lane, one way: a ramp. It has no line along its middle.</summary>
    public bool OneWay => !_level;
    /// <summary>Where it has no wall on one side, because a ramp and a road run side by side there. Side: 1 is the left. Fill: its road goes on to its edge there.</summary>
    public readonly List<(double S0, double S1, int Side, bool Fill)> Gaps = new();
    /// <summary>Where the lane of a ramp narrows into the road on its right: from Full, where it has its whole width, to None, where its left wall stands on the edge of that road.</summary>
    public readonly List<(double Full, double None)> Tapers = new();
    /// <summary>The left edge of its road, counted from its middle: Half, and less in a taper, down to -Edge.</summary>
    public double Left(double s)
    {
        foreach (var (full, none) in Tapers)
            if ((s - full) / (none - full) is > 0 and <= 1 and var t) return Half - (Half + Edge) * t;
        return Half;
    }

    /// <param name="level">It is level where it begins and ends, as on a crossing. Otherwise it goes on there as it runs between its first two points and its last two.</param>
    public Deck(string name, double half, double walk, (double X, double Y, double Z)[] through, (double X, double Y) startWay, (double X, double Y) endWay, bool level = true)
    {
        (Name, Half, Walk, _start, _end, _level) = (name, half, walk, startWay, endWay, level);
        _through = through.Select(p => (p.X, p.Y)).ToArray();
        _z = through.Select(p => p.Z).ToArray();
        Line = new Curve(_through, startWay, endWay);
        _s = new double[_z.Length];
        for (int i = 1; i + 1 < _s.Length; i++) _s[i] = Line.Locate(_through[i].X, _through[i].Y, out double s, out _) ? s : throw new InvalidOperationException($"{name} doesn't meet its own point {i}");
        _s[^1] = Line.Length;
        // slopes that never make a hump between two points, and level where it begins and ends
        _m = new double[_z.Length];
        for (int i = 1; i + 1 < _m.Length; i++)
        {
            double before = (_z[i] - _z[i - 1]) / (_s[i] - _s[i - 1]), after = (_z[i + 1] - _z[i]) / (_s[i + 1] - _s[i]);
            _m[i] = before * after <= 0 ? 0 : 2 * before * after / (before + after);
        }
        if (!level) (_m[0], _m[^1]) = ((_z[1] - _z[0]) / (_s[1] - _s[0]), (_z[^1] - _z[^2]) / (_s[^1] - _s[^2]));
    }

    public Deck Moved(double dx, double dy)
    {
        var moved = new Deck(Name, Half, Walk, _through.Select((p, i) => (p.X + dx, p.Y + dy, _z[i])).ToArray(), _start, _end, _level);
        moved.Gaps.AddRange(Gaps);
        moved.Tapers.AddRange(Tapers);
        return moved;
    }

    public (double Z, double Slope) At(double s)
    {
        s = Math.Clamp(s, 0, Line.Length);
        int i = 0;
        while (i + 2 < _s.Length && s > _s[i + 1]) i++;
        double h = _s[i + 1] - _s[i], t = (s - _s[i]) / h, u = 1 - t;
        double z = _z[i] * (1 + 2 * t) * u * u + _z[i + 1] * (3 - 2 * t) * t * t + _m[i] * h * t * u * u - _m[i + 1] * h * t * t * u;
        double slope = 6 * t * u * (_z[i + 1] - _z[i]) / h + _m[i] * u * (1 - 3 * t) + _m[i + 1] * t * (3 * t - 2);
        return (z, slope);
    }

    /// <summary>The height of its road over a place, or null where it isn't above.</summary>
    public double? Over(double x, double y) => Line.Locate(x, y, out double s, out double off) && Math.Abs(off) <= Edge ? At(s).Z : null;

    /// <summary>Is any of a rectangle below it, or closer than this to its edge?</summary>
    public bool Over(Rect r, double margin)
    {
        int nx = (int)Math.Ceiling((r.X1 - r.X0) / 2) + 1, ny = (int)Math.Ceiling((r.Y1 - r.Y0) / 2) + 1;
        for (int i = 0; i <= nx; i++)
            for (int j = 0; j <= ny; j++)
                if (Line.Locate(r.X0 + (r.X1 - r.X0) * i / nx, r.Y0 + (r.Y1 - r.Y0) * j / ny, out _, out double off) && Math.Abs(off) < Edge + margin) return true;
        return false;
    }
}
