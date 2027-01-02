using System.Globalization;
using System.Numerics;
using System.Text;

namespace CityGen;

/// <summary>One copy of a 3D piece. Z is above the ground there. Turn is in degrees; 0 faces south. Paint recolors the piece's paint slots.</summary>
public sealed record Piece(string Name, double X, double Y, double Z, int Turn, params string[] Paint)
{
    /// <summary>The height it stands at instead of that of the ground there: for the parts of a building on a slope, and for what stands on a deck.</summary>
    public double? Base { get; init; }

    /// <summary>What stops a car, in world space.</summary>
    public IEnumerable<Plot> Solids() => Catalog.Solids(Name).Select(ToPlot);

    /// <summary>A rectangle of the piece where it lies in the world.</summary>
    public Plot ToPlot(Rect r) => Turn % 90 == 0 ? ToWorld(r) : Plot.At(r, X, Y, Turn);

    /// <summary>The box around it: the rectangle itself for quarter turns.</summary>
    public Rect ToWorld(Rect r)
    {
        var ((ax, ay), (bx, by), (cx, cy), (dx, dy)) = (Rotate(r.X0, r.Y0, Turn), Rotate(r.X1, r.Y1, Turn), Rotate(r.X0, r.Y1, Turn), Rotate(r.X1, r.Y0, Turn));
        return new(X + Math.Min(Math.Min(ax, bx), Math.Min(cx, dx)), Y + Math.Min(Math.Min(ay, by), Math.Min(cy, dy)), X + Math.Max(Math.Max(ax, bx), Math.Max(cx, dx)), Y + Math.Max(Math.Max(ay, by), Math.Max(cy, dy)));
    }

    public static (double X, double Y) Rotate(double x, double y, int turn) => (((turn % 360) + 360) % 360) switch
    {
        0 => (x, y), 90 => (-y, x), 180 => (-x, -y), 270 => (y, -x),
        var t => (x * Math.Cos(t * Math.PI / 180) - y * Math.Sin(t * Math.PI / 180), x * Math.Sin(t * Math.PI / 180) + y * Math.Cos(t * Math.PI / 180)),
    };
}

/// <summary>Something flat on the ground: road, walk, pave_*, line, dash, zebra (bars across x or y), field_*, wave.</summary>
public sealed record Mark(string Kind, Rect Area)
{
    /// <summary>Only for a piece of something that a car drives on above the ground: Area is the land around it.</summary>
    public Slab? Top { get; init; }
    /// <summary>Only for one that is turned: Area is the box around it.</summary>
    public Plot? Turned { get; init; }
    public Plot Plot => Turned ?? Area;
    public static Mark On(string kind, Plot land) => land.Straight ? new(kind, land.Box) : new(kind, land.Around) { Turned = land };
}

/// <summary>Four corners, around it, with their heights above the ground there. Closed: it has an edge on all four sides, and otherwise only from A to B and from C to D.</summary>
public sealed record Slab(Vector3 A, Vector3 B, Vector3 C, Vector3 D, bool Closed)
{
    public Slab Moved(Vector3 by) => new(A + by, B + by, C + by, D + by, Closed);
}

/// <summary>
/// The same along a curve: road, walk, line, dash, pave_*, or the bed of a railway (ballast, and deck where a street runs over it). It covers S0 to S1, from Right0 to Left0 where it begins and from Right1 to Left1 where
/// it ends.
/// </summary>
public sealed record Strip(string Kind, Curve Line, double S0, double S1, double Right0, double Left0, double Right1, double Left1)
{
    /// <summary>The same in straight pieces of 2 m and less: right start, right end, left end, left start. All strips along a line are cut at the same places.</summary>
    public IEnumerable<(double X, double Y)[]> Quads()
    {
        const double step = 2;
        (double, double) At(double s, double from, double to) => Line.At(s, from + (to - from) * (s - S0) / (S1 - S0));
        for (double a = S0; a < S1 - 1e-6;)
        {
            double b = Math.Min((Math.Floor(a / step + 1e-6) + 1) * step, S1);
            yield return new[] { At(a, Right0, Right1), At(b, Right0, Right1), At(b, Left0, Left1), At(a, Left0, Left1) };
            a = b;
        }
    }

    /// <summary>Rectangles that cover it.</summary>
    public IEnumerable<Plot> Plots()
    {
        foreach (var q in Quads())
        {
            var turned = new Plot(default, q[0].X, q[0].Y, 1, 0);
            double dx = q[1].X + q[2].X - q[0].X - q[3].X, dy = q[1].Y + q[2].Y - q[0].Y - q[3].Y, l = Math.Sqrt(dx * dx + dy * dy);
            turned = turned with { Cos = dx / l, Sin = dy / l };
            var p = q.Select(c => turned.FromLand(c.X, c.Y)).ToArray();
            yield return turned with { Box = new(p.Min(c => c.X), p.Min(c => c.Y), p.Max(c => c.X), p.Max(c => c.Y)) };
        }
    }
}

/// <summary>Something long that stands along a curve and stops a car: barrier (concrete) or rail (steel on posts).</summary>
public sealed record Rail(string Kind, Curve Line, double S0, double S1, double Off0, double Off1)
{
    public const double Thick = .28;                             // half a barrier, at its foot
    public double Half => Kind == "barrier" ? Thick : .08;
}

/// <summary>A dirt road, for the maps: points close together.</summary>
public sealed record DirtTrack((double X, double Y)[] Points, double Width);

/// <summary>A span of cables between two utility poles.</summary>
public sealed record Wire(double X0, double Y0, double X1, double Y1);

/// <summary>A length of one side of a road where buildings can stand, inside one area: positions as the plan counts them. Bare: no area line covers it, so it is of houses.</summary>
public sealed record Stretch(Road Road, int Side, double A, double B, string Area, bool Bare = false);

/// <summary>Layer 2: every piece of the city and where it goes. Derived from the plan, never edited.</summary>
public sealed class Layout
{
    public sealed class Section(string title)
    {
        public readonly string Title = title;
        public LotPlan? Order;                                  // the line of the plan that asks for this lot
        public LandmarkPlan? Landmark;                          // the line that asks for this landmark
        public (Written Line, string Name)? Over;               // the line that asks for this footbridge or gate, and what it is
        public Plot? Land;                                      // what a landmark or an ordered lot needs for itself
        public (Road Road, int Side)? On;                       // where a lot or a landmark stands
        public (double From, double To) Along;                  // where a lot begins and ends along its road, as the plan counts
        public readonly List<Piece> Pieces = new();
        public readonly List<Mark> Marks = new();
        public readonly List<Wire> Wires = new();
        public readonly List<Strip> Strips = new();
        public readonly List<Rail> Rails = new();
    }

    public readonly List<Section> Sections = new();
    public readonly List<Stretch> Stretches = new();
    public required Rect Bounds { get; set; }                // the roads and the lots along them
    /// <summary>Only for a place that is no town. It lies open on the land, without an end that stops a car, and this is where the map puts one.</summary>
    public (double X, double Y, double Heading)? Start { get; init; }
    /// <summary>Over the sea. All heights in it count from there.</summary>
    public double Rise { get; set; }
    /// <summary>How many levels of road lie over each other here above the ground, at the most.</summary>
    public int Levels { get; init; } = 1;
    public List<DirtTrack> Tracks { get; init; } = new();
    // ---- only for a hub that isn't level
    public Relief? Relief { get; init; }
    public List<Deck> Decks { get; init; } = new();
    /// <summary>The ramps among the decks.</summary>
    public List<Ramp> Ramps { get; init; } = new();
    public List<Pier> Piers { get; init; } = new();
    public List<Canal> Canals { get; init; } = new();
    public List<Fence> Fences { get; init; } = new();
    /// <summary>Where streets run over rails. Positions are those of the plan.</summary>
    public List<LevelCrossing> LevelCrossings { get; init; } = new();
    /// <summary>The same for the rails.</summary>
    public List<Railway> Railways { get; init; } = new();
    public List<Platform> Platforms { get; init; } = new();
    public IEnumerable<Piece> Pieces => Sections.SelectMany(s => s.Pieces);
    public IEnumerable<Mark> Marks => Sections.SelectMany(s => s.Marks);
    public IEnumerable<Wire> Wires => Sections.SelectMany(s => s.Wires);

    public IEnumerable<Strip> Strips => Sections.SelectMany(s => s.Strips);
    public IEnumerable<Rail> Rails => Sections.SelectMany(s => s.Rails);
    /// <summary>All ground of these kinds, whatever it is made of.</summary>
    public IEnumerable<Plot> Lands(params string[] kinds) => Marks.Where(m => kinds.Contains(m.Kind)).Select(m => m.Plot).Concat(Strips.Where(t => kinds.Contains(t.Kind)).SelectMany(t => t.Plots()));

    /// <summary>The same layout somewhere else.</summary>
    public Layout Moved(double dx, double dy)
    {
        Rect Shift(Rect r) => new(r.X0 + dx, r.Y0 + dy, r.X1 + dx, r.Y1 + dy);
        var moved = new Layout
        {
            Bounds = Shift(Bounds), Rise = Rise, Start = Start is { } p ? (p.X + dx, p.Y + dy, p.Heading) : null, Relief = Relief?.Moved(dx, dy), Decks = Decks.Select(d => d.Moved(dx, dy)).ToList(),
            LevelCrossings = LevelCrossings, Railways = Railways, Levels = Levels, Tracks = Tracks.Select(t => t with { Points = t.Points.Select(p => (p.X + dx, p.Y + dy)).ToArray() }).ToList(),
            Piers = Piers.Select(p => p with { X = p.X + dx, Y = p.Y + dy }).ToList(), Canals = Canals.Select(c => c with { Area = Shift(c.Area) }).ToList(),
            Fences = Fences.Select(f => f with { X0 = f.X0 + dx, Y0 = f.Y0 + dy, X1 = f.X1 + dx, Y1 = f.Y1 + dy }).ToList(),
        };
        moved.Ramps.AddRange(Ramps.Select(r => r with { Deck = moved.Decks[Decks.IndexOf(r.Deck)] }));
        var lines = new Dictionary<Curve, Curve>();
        Curve Line(Curve c) => lines.TryGetValue(c, out var line) ? line : lines[c] = Road.Moved(c, dx, dy);
        moved.Platforms.AddRange(Platforms.Select(p => p with { Line = Line(p.Line) }));
        foreach (var s in Sections)
        {
            var to = moved.Add(s.Title);
            (to.Order, to.Landmark, to.Over, to.Land, to.On, to.Along) = (s.Order, s.Landmark, s.Over, s.Land?.Moved(dx, dy), s.On, s.Along);
            to.Pieces.AddRange(s.Pieces.Select(p => p with { X = p.X + dx, Y = p.Y + dy }));
            to.Marks.AddRange(s.Marks.Select(m => m with { Area = Shift(m.Area), Top = m.Top?.Moved(new((float)dx, (float)dy, 0)), Turned = m.Turned?.Moved(dx, dy) }));
            to.Strips.AddRange(s.Strips.Select(t => t with { Line = Line(t.Line) }));
            to.Wires.AddRange(s.Wires.Select(w => new Wire(w.X0 + dx, w.Y0 + dy, w.X1 + dx, w.Y1 + dy)));
        }
        moved.Stretches.AddRange(Stretches);
        return moved;
    }

    public Section Add(string title)
    {
        var s = new Section(title);
        Sections.Add(s);
        return s;
    }

    public string ToText()
    {
        var b = new StringBuilder("# City layout (layer 2). Generated from city.txt: edit the plan, not this file.\n"
            + "# piece  x  y  turn (0 faces south)  [z above ground]  [paint]      marks: kind  x0  y0  x1  y1\n");
        string N(double v) => (Math.Round(v, 2) + 0.0).ToString("0.00", CultureInfo.InvariantCulture).Replace("-0.00", "0.00");
        foreach (var s in Sections)
        {
            b.Append("\n[").Append(s.Title).Append("]\n");
            foreach (var m in s.Marks) b.Append($"{m.Kind,-14} {N(m.Area.X0),8} {N(m.Area.Y0),8} {N(m.Area.X1),8} {N(m.Area.Y1),8}{(m.Turned is { } t ? $"  turned {N(Math.Atan2(t.Sin, t.Cos) * 180 / Math.PI)}" : "")}\n");
            foreach (var p in s.Pieces)
            {
                b.Append($"{p.Name,-14} {N(p.X),8} {N(p.Y),8} {p.Turn,5}");
                if (p.Z != 0) b.Append($"  z={N(p.Z)}");
                if (p.Base is { } on) b.Append($"  on={N(on)}");
                if (p.Paint.Length > 0) b.Append("  paint=").Append(string.Join(',', p.Paint));
                b.Append('\n');
            }
            foreach (var t in s.Strips) b.Append($"{t.Kind,-14} along {N(t.S0),8} to {N(t.S1),8}, {N(t.Right0)}..{N(t.Left0)} to {N(t.Right1)}..{N(t.Left1)}\n");
            foreach (var t in s.Rails) b.Append($"{t.Kind,-14} along {N(t.S0),8} to {N(t.S1),8}, {N(t.Off0)} to {N(t.Off1)}\n");
            foreach (var w in s.Wires) b.Append($"{"wire",-14} {N(w.X0),8} {N(w.Y0),8} {N(w.X1),8} {N(w.Y1),8}\n");
        }
        return b.ToString();
    }
}
