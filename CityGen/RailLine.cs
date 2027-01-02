namespace CityGen;

/// <summary>
/// A place that a railway over the land leads to: a town, along the track of its own railway line, or a point of the land. What is said before it is about the way to it.
/// How: "", bridge or tunnel. Double: two tracks on the way to it, on all of it (infinite) or on so many meters in its middle. Within: no farther from the straight way than that.
/// </summary>
public sealed record RailStop(Plan? Town, Spot At, string How, double Double, double Within);

/// <summary>A railway over the land as the plan writes it. It is a loop when it ends where it begins. Radius in meters, Grade as a share, Speed in km/h: the most, or the least, that the line may use. Trains: one for each train, in turns for the two directions.</summary>
public sealed record RailPlan(string Name, string Title, string Use, RailStop[] Stops, double Radius, double Grade, double Speed, TrainKind[] Trains, Written Line)
{
    public bool Loop => Stops.Length > 2 && Stops[0].Town == Stops[^1].Town && Stops[0].At == Stops[^1].At;
}

/// <summary>What the line is built to, and what it is measured against. Numbers with an article are from the Japanese standard of 2018 for ordinary railways.</summary>
public static class RailRules
{
    /// <summary>The tightest bend of a main track (article 14), and in a turnout.</summary>
    public const double Radius = 160, Turnout = 100;
    /// <summary>The steepest grade where locomotives pull freight, and elsewhere (18). Where trains stop.</summary>
    public const double Freight = .025, Passenger = .035, Stop = .005;
    /// <summary>How round a change of grade is (19). The larger number is for bends of 600 m and less, and is used everywhere.</summary>
    public const double Round = 3000;
    /// <summary>mm: the most that the outer rail lies higher, and the most that may be missing at full speed. Gauge: between the rails. Run: how many times the cant its run-in is long (15).</summary>
    public const double Cant = 105, Missing = 50, Gauge = 1067, Run = 400;
    /// <summary>Between the middles of two tracks: the widest train, 2.8 m, and 0.6 m (22), and a little more for bends.</summary>
    public const double Apart = 3.8;
    /// <summary>How far one track needs to become two.</summary>
    public const double Parts = 50;
    /// <summary>km/h through a turnout onto the track beside.</summary>
    public const double Turning = 45;
    /// <summary>From the rails up to what runs over them, and from a road up to rails that run over it.</summary>
    public const double Under = Landscape.Room, Over = 6.2;
    /// <summary>At grade only from this angle on (40).</summary>
    public const double Angle = 45;
    /// <summary>And only where the road is no steeper than this, from so many meters before the rails to as many behind them. As the standard for roads has it.</summary>
    public const double Level = .025, Before = 30;
    /// <summary>s before a train comes: the lamps of a crossing at least, and its barriers down at least (62). Those of the game have the usual times, which are longer, see Warning.</summary>
    public const double Lamps = 20, Barriers = 15;

    /// <summary>km/h that a bend allows with the most cant.</summary>
    public static double SpeedIn(double radius) => Math.Sqrt(127 * radius * (Cant + Missing) / Gauge);
    /// <summary>mm, at this speed in km/h.</summary>
    public static double CantOf(double radius, double speed) => Math.Min(Gauge * Math.Pow(Math.Min(speed, SpeedIn(radius)), 2) / (127 * radius), Cant);
}

/// <summary>Where a road over the land meets the line. How: level, over (the rails on a bridge over the road), under, or "" where the one is in a tunnel far below the other. Angle in degrees.</summary>
public sealed record RailMeet(Freeway Road, double S, double At, double Angle, string How);

/// <summary>A railway over the land as built: one line with one or two tracks beside it, over its whole length through towns and open land. S of a loop goes around.</summary>
public sealed class RailLine(RailPlan plan, Curve line, Profile over)
{
    public readonly RailPlan Plan = plan;
    public readonly Curve Line = line;
    public readonly Profile Over = over;
    public double Length => Line.Length;
    /// <summary>The parts that are the track of a town, in their order. Way: 1 where the line runs as the town's own does.</summary>
    public readonly List<(int Hub, double From, double To, int Way)> Towns = new();
    /// <summary>Where there are two tracks, with the turnouts at both ends. To is over the length where it runs past the end of a loop.</summary>
    public readonly List<(double From, double To)> Doubles = new();
    public readonly List<RailMeet> Meets = new();
    /// <summary>Those roads that run over the rails, and when each of them is shut.</summary>
    public readonly List<RoadCrossing> Crossings = new();
    public IWarns Warns => _warns ??= RailCrossings.Of(this);
    RailCrossings? _warns;
    /// <summary>When its trains are where. Null on a line without trains.</summary>
    public RailTimes? Times { get; internal set; }

    /// <summary>What it lies on, as the ground and the meshes of the land take a road.</summary>
    public Freeway Bed => _bed ??= new(new(Plan.Name, Plan.Title, null!, null!, [], Plan.Line), Line) { Over = Over, Narrow = true, Speed = Plan.Speed, Rail = this };
    Freeway? _bed;

    /// <summary>A place on the line, also for an S beyond the ends of a loop.</summary>
    public double Within(double s) => Plan.Loop ? s - Math.Floor(s / Length) * Length : Math.Clamp(s, 0, Length);

    /// <summary>How far each of the two tracks is from the middle there. 0: a single track.</summary>
    public double Aside(double s)
    {
        s = Within(s);
        foreach (var (from, to) in Doubles)
            for (double at = s; at <= s + (Plan.Loop ? Length : 0); at += Length)          // no list: each axle of each train asks in every frame
                if (at > from && at < to) { double t = Math.Clamp(Math.Min(at - from, to - at) / RailRules.Parts, 0, 1); return RailRules.Apart / 2 * t * t * (3 - 2 * t); }
        return 0;
    }

    /// <summary>The middle between the rails of a track: 1 the left one of a double part, -1 the right one. On a single part they are the same.</summary>
    public (double X, double Y, double Z) At(double s, int track)
    {
        s = Within(s);
        var (x, y) = Line.At(s, track * Aside(s));
        return (x, y, Over.At(s).Z);
    }

    /// <summary>Whether it crosses a road of the land there, on it or above it, and not below. more: how far beside the road that still counts.</summary>
    public bool OverRoad(double s, double more) => Meets.Exists(m => m.How != "under" && Math.Abs(m.S - s) < (m.Road.Half + more) / Math.Sin(Math.Max(m.Angle, 15) * Math.PI / 180));

    /// <summary>How much the line bends there, in 1/m. To the left it is over 0.</summary>
    public double Bend(double s)
    {
        const double step = 4;
        var (a, b) = (Line.Way(Within(s - step)), Line.Way(Within(s + step)));
        return Math.Asin(Math.Clamp(a.X * b.Y - a.Y * b.X, -1, 1)) / (Plan.Loop ? 2 * step : Math.Max(Within(s + step) - Within(s - step), step));
    }

    /// <summary>How much higher the outer rail lies, in mm.</summary>
    public double Cant(double s) => Math.Abs(Bend(s)) is var k && k < 1e-4 ? 0 : RailRules.CantOf(1 / k, Plan.Speed);
}
