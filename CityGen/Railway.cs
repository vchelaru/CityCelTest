namespace CityGen;

/// <summary>A railway as the plan writes it. A point that is null stands for the straight track behind a landmark, whose type is in Past at the same place: the station, or one with loading tracks.</summary>
public sealed record RailwayPlan((double X, double Y)?[] Through, string[] Past, Written Line)
{
    public bool Station => Past.Contains("station");
}

/// <summary>A loading track beside a railway: it comes off it, runs along it, and ends in a buffer stop. Wagons stand on it between From and To.</summary>
public sealed record Siding(Curve Line, double From, double To);

/// <summary>Where a street runs over the rails: at U along the street and V along the rails. Reach: from U to where both curbs are past the bed, and Along: from V to where the bed is past both sidewalks.</summary>
public sealed record LevelCrossing(Road Road, double U, double Reach, double V, double Along);

/// <summary>
/// One track on level ground, in a smooth line. Its bed lies as low as the roads, so every street that it meets runs over it without a step: a level crossing.
/// </summary>
public sealed class Railway
{
    /// <summary>Half the bed, and half the land that nothing else can have.</summary>
    public const double Half = 1.9, Land = 2.1;
    const double Tightest = 100;
    /// <summary>From the front of the station's land to the middle of the rails: right behind it, or behind its platform.</summary>
    internal static double Behind(Plan plan, string type = "station") => Catalog.OwnType(type) is { } own ? own.LandDepth + Half + own.Tracks * RailRules.Apart : plan.Platform is { } p ? CityBuilder.StationDepth + p.Width + Platform.Edge : 13.6;
    /// <summary>Its middle, as a road that isn't one of the town's.</summary>
    public readonly Road Line;
    public readonly List<LevelCrossing> Crossings = new();
    /// <summary>The models of what moves: the first car of a train and the others, a barrier, and a lamp that is lit.</summary>
    public static readonly string[] Moving = ["traincar_front", "traincar", "railboom", "raillamp"];
    /// <summary>Where the first car of the train stands at the station, and the way it drives along the line: 1 or -1. Null without a station.</summary>
    public (double V, int Way)? Stop { get; internal set; }
    /// <summary>The posts of the crossings, each with the number of its crossing. All have a barrier, and those with the sign have lamps. In the plan's coordinates.</summary>
    public readonly List<(int Crossing, Piece Piece)> Posts = new();
    public Timetable Times => _times ??= new(this);
    /// <summary>Set where a railway over the land with trains of its own runs along these rails: the train of the town doesn't run then, and its crossings wait for those.</summary>
    public RailCrossings? Through { get; internal set; }
    /// <summary>When its crossings are shut.</summary>
    public IWarns Warns => Through != null ? Through : Times;
    Timetable? _times;

    /// <summary>How high the rails stand over their bed, and on a level crossing, where they go down to: hardly over the road.</summary>
    public const double Top = .12, Flush = .02;

    /// <summary>How high its cars stand: their wheels are that high in the model.</summary>
    public const double Stands = Top - .24;
    /// <summary>The plan leads it past the station.</summary>
    internal bool Passes { get; private init; }
    /// <summary>The landmarks that it leads it past.</summary>
    internal string[] Past { get; private init; } = [];
    public readonly List<Siding> Sidings = new();

    Railway(Road line) => Line = line;

    /// <summary>station: a place behind the station or another landmark, by its meters along the front and away from it.</summary>
    internal static Railway? Build(RailwayPlan p, Plan plan, Crossings meetings, Func<LandmarkPlan, double, double, (double X, double Y)> station, List<Mistake> mistakes)
    {
        void Bad(FormattableString why) => mistakes.Add(new(p.Line, FormattableString.Invariant(why)));
        var through = new List<(double X, double Y)>();
        for (int i = 0; i < p.Through.Length; i++)
        {
            if (p.Through[i] is { } point) { through.Add(point); continue; }
            string type = p.Past[i];
            if (plan.Landmarks.Find(l => l.Type == type) is not { } stop) { Bad($"the railway runs past the {type}, and this hub has none: add a line 'landmark {type} on ...'"); return null; }
            // straight as far as the train stands there, or as the land of the landmark reaches, from the end that is closer to where it comes from
            int reach = Catalog.OwnType(type) is { } its ? (int)Math.Ceiling(its.LandWidth / 20) : 0;
            var track = (reach > 0 ? Enumerable.Range(-reach, 2 * reach + 1) : Enumerable.Range(-2, 6)).Select(k => station(stop, k * 10, Behind(plan, type))).ToList();
            var (from, to) = (i > 0 ? p.Through[i - 1] : null, i + 1 < p.Through.Length ? p.Through[i + 1] : null);
            if (from is { } f ? Far(f, track[0]) > Far(f, track[^1]) : to is { } t && Far(t, track[0]) < Far(t, track[^1])) track.Reverse();
            through.AddRange(track);
        }
        if (Enumerable.Range(1, through.Count - 1).Any(i => Far(through[i - 1], through[i]) < 5)) { Bad($"two points of the railway are the same place"); return null; }
        var course = Road.Through(through);
        var line = new Road { Name = "railway", Class = "railway", Vertical = false, C = double.NaN, A = 0, B = course.Length - 2 * Road.Lead, Course = course, Points = through, Line = p.Line };
        if (line.Tightest() is var (radius, at) && radius < Tightest && line.At(at, 0) is var (bx, by))
        {
            Bad($"the railway bends too tightly near {bx:0},{by:0}: a radius of {radius:0} m, and it needs {Tightest:0}. Move its points there further apart");
            return null;
        }

        var made = new Railway(line) { Passes = p.Station, Past = p.Past };
        foreach (var r in plan.Roads)
        {
            foreach (var (u, v) in CityGen.Crossings.Places(r, line))
            {
                var (x, y) = r.At(u, 0);
                var (a, b) = (r.Way(u), line.Way(v));
                double angle = Math.Asin(Math.Min(Math.Abs(a.X * b.Y - a.Y * b.X), 1)) * 180 / Math.PI;
                if (angle < CityGen.Crossings.Sharpest) { Bad($"the railway meets {r.Name} at {x:0},{y:0} at an angle of {angle:0} degrees, and it needs {CityGen.Crossings.Sharpest:0} or more: let it cross more from the side"); continue; }
                double reach = 0, along = 0;
                foreach (int k in new[] { -1, 1 })
                    foreach (int e in new[] { -1, 1 })
                    {
                        reach = Math.Max(reach, Math.Abs(CityGen.Crossings.Where(r, k * r.Half, line, e * Half, u, v).U - u));
                        along = Math.Max(along, Math.Abs(CityGen.Crossings.Where(r, k * (r.Half + r.Walk), line, e * Half, u, v).V - v));
                    }
                const double sign = 3;                              // with the signs and the line where cars stop
                if (v - along < line.A + 10 || v + along > line.B - 10) Bad($"the railway ends on {r.Name} at {x:0},{y:0}: let it go on for 20 m or more behind the street, or end it before");
                else if (u - reach - sign < r.A || u + reach + sign > r.B) Bad($"{r.Name} ends on the railway at {x:0},{y:0}: let one of them go on, or end before the other");
                else if (meetings[r].Find(c => Math.Abs(u - c.U) < c.Half + 4.6 + reach + sign) is { } near)
                    Bad($"the railway crosses {r.Name} at {x:0},{y:0}, {Math.Abs(u - near.U):0} m from where {near.Other.Name} meets it, and it needs {Math.Ceiling(near.Half + 4.6 + reach + sign):0} m: move its points away from there");
                made.Crossings.Add(new(r, u, reach, v, along));
            }
            // a street that it runs beside
            var land = r.Plots(r.A, r.B, -r.Half - r.Walk, r.Half + r.Walk).Select(q => q.Grow(Land)).ToArray();
            for (double v = line.A; v <= line.B; v += 2)
                if (line.At(v, 0) is var (x, y) && Array.Exists(land, q => q.Contains(x, y)) && !made.Crossings.Exists(c => c.Road == r && Math.Abs(c.V - v) < c.Along + 4))
                {
                    Bad($"the railway runs too close beside {r.Name} near {x:0},{y:0}: move it away from there");
                    break;
                }
        }
        made.Crossings.Sort((a, b) => a.V.CompareTo(b.V));
        return made;
    }

    static double Far((double X, double Y) a, (double X, double Y) b) => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));

    /// <summary>Its bed from one end to the other: ballast, and deck where a street runs over it.</summary>
    internal IEnumerable<(string Kind, double A, double B)> Bed()
    {
        double at = Line.A;
        foreach (var c in Crossings)
        {
            if (c.V - c.Along > at) yield return ("ballast", at, c.V - c.Along);
            yield return ("deck", Math.Max(at, c.V - c.Along), c.V + c.Along);
            at = c.V + c.Along;
        }
        if (Line.B > at) yield return ("ballast", at, Line.B);
    }
}
