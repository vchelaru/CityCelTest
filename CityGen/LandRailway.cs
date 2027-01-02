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
    /// <summary>When its trains are where. Null on a line without trains.</summary>
    public RailTimes? Times { get; internal set; }

    /// <summary>A place on the line, also for an S beyond the ends of a loop.</summary>
    public double Within(double s) => Plan.Loop ? s - Math.Floor(s / Length) * Length : Math.Clamp(s, 0, Length);

    /// <summary>How far each of the two tracks is from the middle there. 0: a single track.</summary>
    public double Aside(double s)
    {
        s = Within(s);
        foreach (var (from, to) in Doubles)
            foreach (double at in Plan.Loop ? new[] { s, s + Length } : [s])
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

/// <summary>
/// Finds the way of a railway over the land. First the cheapest way on a grid, as a road does. Then straights that keep close to it, with a bend between each two that runs in and out evenly.
/// Last the heights: as close to the land as the grade lets it, with every change of grade round. Each rule holds by how the line is made, not by trying again.
/// </summary>
public static class LandRailway
{
    const double Step = 5, Lead = 20, Away = 120;                                    // between two points of the line; straight at both ends of a stretch; how far from a crossing that can't be the next one is looked for
    static readonly double[] Radii = [1200, 900, 700, 600, 500, 400, 350, 300, 250, 200, RailRules.Radius];

    /// <summary>The end of something that is there already, and the way that the line runs on from it or comes to it.</summary>
    readonly record struct Anchor(Spot At, Spot Way);

    /// <summary>Where the line can't cross a road that lies in its way, it looks for another way that crosses elsewhere, a few times. What is told is what was wrong at first.</summary>
    public static RailLine? Build(Region region, RailPlan plan, List<Mistake> mistakes)
    {
        const int tries = 6;
        var avoid = new List<Spot>();
        List<Mistake>? first = null;
        for (int i = 0; i < tries; i++)
        {
            var wrong = new List<Mistake>();
            int known = avoid.Count;
            var made = Build(region, plan, wrong, avoid);
            if (made != null) { mistakes.AddRange(wrong); return made; }
            first ??= wrong;
            if (avoid.Count == known) break;
        }
        mistakes.AddRange(first!);
        return null;
    }

    static RailLine? Build(Region region, RailPlan plan, List<Mistake> mistakes, List<Spot> avoid)
    {
        void Bad(FormattableString why) => mistakes.Add(new(plan.Line, FormattableString.Invariant(why)));
        var landscape = region.Plan.Land!;
        var land = landscape.Land;
        bool loop = plan.Loop;
        // a loop names its first place twice, and passes it once
        var stops = loop ? plan.Stops[..^1] : plan.Stops;

        // ---- the tracks of the towns, each in the direction that makes the way shortest
        Spot Middle(RailStop s) => s.Town is { } h && region.Hubs[region.Plan.Hubs.IndexOf(h)].Bounds is var b ? new((b.X0 + b.X1) / 2, (b.Y0 + b.Y1) / 2) : s.At;
        var tracks = new (int Hub, int Way, Spot[] Points, Anchor In, Anchor Out)[stops.Length];
        for (int i = 0; i < stops.Length; i++)
        {
            Spot? before = i > 0 ? Middle(stops[i - 1]) : loop ? Middle(stops[^1]) : null, after = i + 1 < stops.Length ? Middle(stops[i + 1]) : loop ? Middle(stops[0]) : null;
            if (stops[i].Town is not { } town)
            {
                // only the two ends, or the start of a loop, are fixed. Any other point is one that the line passes
                var on = ((after ?? stops[i].At) - (before ?? stops[i].At)).Unit;
                tracks[i] = (-1, 1, [stops[i].At], new(stops[i].At, on), new(stops[i].At, on));
                continue;
            }
            int hub = region.Plan.Hubs.IndexOf(town);
            var rails = region.Hubs[hub].Railways[0].Line;
            Spot On(double v) => rails.At(v, 0) is var (x, y) ? new(x + town.X, y + town.Y) : default;
            Spot Way(double v, int way) => rails.Way(v) is var (x, y) ? new Spot(x, y) * way : default;
            double Long(int way) => (before is { } b ? (b - On(way > 0 ? rails.A : rails.B)).Length : 0) + (after is { } a ? (a - On(way > 0 ? rails.B : rails.A)).Length : 0);
            int to = Long(1) <= Long(-1) ? 1 : -1, parts = (int)Math.Ceiling((rails.B - rails.A) / Step);
            var (first, last) = to > 0 ? (rails.A, rails.B) : (rails.B, rails.A);
            tracks[i] = (hub, to, Enumerable.Range(0, parts + 1).Select(k => On(first + (last - first) * k / parts)).ToArray(), new(On(first), Way(first, to)), new(On(last), Way(last, to)));
        }

        // ---- the stretches between them
        var fixedAt = Enumerable.Range(0, stops.Length).Where(i => stops[i].Town != null || i == 0 || !loop && i == stops.Length - 1).ToList();
        if (loop) fixedAt.Add(stops.Length);
        var points = new List<Spot>(tracks[0].Points);
        var ends = new List<(int Hub, int Way, int From, int To)> { (tracks[0].Hub, tracks[0].Way, 0, points.Count - 1) };
        for (int f = 1; f < fixedAt.Count; f++)
        {
            var (from, to) = (tracks[fixedAt[f - 1]], tracks[fixedAt[f] % stops.Length]);
            var way = plan.Stops[(fixedAt[f - 1] + 1)..(fixedAt[f] + 1)];
            List<Spot>? found;
            try { found = Stretch(region, land, plan, from.Out, to.In, way, avoid); }
            catch (InvalidOperationException) { found = null; }
            if (found == null)
            {
                Bad($"{plan.Name} finds no way from {from.Out.At} to {to.In.At} with bends of {plan.Radius:0} m or more: give it more room, with a point between them, or let it end or leave in another direction");
                return null;
            }
            points.AddRange(found.Skip(1).SkipLast(1));
            bool closes = loop && f == fixedAt.Count - 1;
            if (closes) { points.Add(points[0]); continue; }
            ends.Add((to.Hub, to.Way, points.Count, points.Count + to.Points.Length - 1));
            points.AddRange(to.Points);
        }
        var (start, end) = (tracks[0].In.Way, loop ? tracks[0].In.Way : tracks[^1].Out.Way);
        var line = new Curve(points.Select(p => (p.X, p.Y)).ToArray(), (start.X, start.Y), (end.X, end.Y));
        var s = new double[points.Count];
        for (int i = 1; i < s.Length; i++) s[i] = i == s.Length - 1 ? line.Length : line.Near(points[i].X, points[i].Y, s[i - 1] + (points[i] - points[i - 1]).Length);

        // ---- the heights, at even steps
        int n = (int)Math.Round(line.Length / Step) + 1;
        double each = line.Length / (n - 1);
        var at = Enumerable.Range(0, n).Select(i => line.At(i * each) is var (x, y) ? new Spot(x, y) : default).ToArray();
        // a point of the land that the plan names lies on the line where the line is closest to it
        double Place(Spot p, double after) { double best = after; for (double v = after; v <= line.Length; v += 2) if ((At(v) - p).Length < (At(best) - p).Length) best = v; return best; }
        Spot At(double v) => line.At(v) is var (x, y) ? new(x, y) : default;
        var reached = new (double In, double Out)[plan.Stops.Length];
        for (int i = 0, k = 0; i < plan.Stops.Length; i++)
        {
            if (i == stops.Length) { reached[i] = (line.Length, line.Length); continue; }
            if (fixedAt.Contains(i)) { reached[i] = (s[ends[k].From], s[ends[k].To]); k++; }
            else reached[i] = Place(plan.Stops[i].At, reached[i - 1].Out) is var v ? (v, v) : default;
        }
        var asked = new string[n];
        Array.Fill(asked, "");
        for (int i = 1; i < plan.Stops.Length; i++)
            if (plan.Stops[i].How != "") for (int k = (int)Math.Ceiling(reached[i - 1].Out / each); k * each <= reached[i].In; k++) asked[k] = plan.Stops[i].How;
        var pins = ends.Select(e => (From: s[e.From], To: s[e.To], Z: e.Hub >= 0 ? region.Plan.Hubs[e.Hub].Rise : Math.Max(land.Height(points[e.From].X, points[e.From].Y), 1.5))).ToList();
        if (loop) pins.Add((line.Length, line.Length, pins[0].Z));

        var meets = Meets(region, line, ends.Where(e => e.Hub >= 0).Select(e => (s[e.From], s[e.To])).ToList());
        var heights = new Heights(land, at, each, asked, pins, plan, loop);
        if (heights.Stuck(pins) is { } stuck)
        {
            Bad($"{plan.Name} can't climb from {stuck.Za:0} m to {stuck.Zb:0} m on the {stuck.B - stuck.A:0} m from {At(stuck.A)} to {At(stuck.B)}: at {plan.Grade * 1000:0} per mille it needs {stuck.Needs:0} m. Lead it a longer way round, or let it climb more steeply with grade=");
            return null;
        }
        var chosen = heights.Choose(meets, Bad, avoid);
        if (chosen == null) return null;
        var (z, kinds) = heights.Lay(chosen);

        var made = new RailLine(plan, line, new(Enumerable.Range(0, n).Select(i => i * each).ToArray(), z, kinds));
        foreach (var e in ends) if (e.Hub >= 0) made.Towns.Add((e.Hub, s[e.From], s[e.To], e.Way));
        made.Meets.AddRange(chosen);
        for (int i = 1; i < plan.Stops.Length; i++)
        {
            if (plan.Stops[i].Double <= 0) continue;
            double from = reached[i - 1].Out, to = reached[i].In, spare = Math.Max((to - from - plan.Stops[i].Double) / 2, 0);
            if (plan.Stops[i].Double is var wants && !double.IsInfinity(wants) && wants > to - from || to - from < 3 * RailRules.Parts)
                Bad($"{plan.Name} has {to - from:0} m before {plan.Stops[i].Town?.Name ?? plan.Stops[i].At.ToString()}, too short for two tracks{(double.IsInfinity(wants) ? "" : $" of {wants:0} m")}");
            else if (made.Doubles.Count > 0 && Math.Abs(made.Doubles[^1].To - from - spare) < .01) made.Doubles[^1] = (made.Doubles[^1].From, to - spare);
            else made.Doubles.Add((from + spare, to - spare));
        }
        // over the start of a loop
        if (loop && made.Doubles.Count > 1 && made.Doubles[0].From < .01 && made.Doubles[^1].To > line.Length - .01)
        {
            made.Doubles[^1] = (made.Doubles[^1].From, line.Length + made.Doubles[0].To);
            made.Doubles.RemoveAt(0);
        }
        return made;
    }

    /// <summary>Where the roads over the land cross it, without those inside of a town.</summary>
    static List<RailMeet> Meets(Region region, Curve line, List<(double From, double To)> towns)
    {
        const double step = 4;
        var meets = new List<RailMeet>();
        foreach (var road in region.Freeways)
        {
            (double S, double Off)? before = null;
            for (double u = 0; ; u = Math.Min(u + step, road.Line.Length))
            {
                var (x, y) = road.Line.At(u);
                (double S, double Off)? now = line.Locate(x, y, out double s, out double off) ? (s, off) : null;
                // the closest place jumps where two parts of the line are near
                if (before is { } b && now is { } c && b.Off * c.Off <= 0 && b.Off != c.Off && Math.Abs(b.S - c.S) < 3 * step)
                {
                    double t = b.Off / (b.Off - c.Off), at = b.S + (c.S - b.S) * t;
                    if (!towns.Exists(w => at >= w.From && at <= w.To))
                    {
                        var (p, q) = (line.Way(at), road.Line.Way(u - step * (1 - t)));
                        meets.Add(new(road, at, u - step * (1 - t), Math.Asin(Math.Min(Math.Abs(p.X * q.Y - p.Y * q.X), 1)) * 180 / Math.PI, ""));
                    }
                }
                before = now;
                if (u >= road.Line.Length) break;
            }
        }
        return meets.OrderBy(m => m.S).ToList();
    }

    // ------------------------------------------------------------ the way

    /// <summary>A point about every 5 m from the one end to the other. Null where it can't turn in the room it has.</summary>
    static List<Spot>? Stretch(Region region, Land land, RailPlan plan, Anchor from, Anchor to, RailStop[] way, List<Spot> avoid)
    {
        const double cell = 60, near = 140;
        // other towns, roads and what stands on the land are no place for rails. A road is crossed, and not run along
        double Extra(double x, double y)
        {
            double more = 0;
            var p = new Spot(x, y);
            if ((p - from.At).Length > near && (p - to.At).Length > near)
                foreach (var h in region.Hubs) if (h.Bounds.Grow(20).Contains(x, y)) more += 30;
            foreach (var f in region.Freeways) if (f.Line.Distance(x, y, 40) < 40) { more += 2; break; }
            foreach (var s in land.Stands) if (s.Road == "" && (s.At - p).Length < s.Yard + 12) more += 30;
            foreach (var a in avoid) if ((a - p).Length < Away) more += 10;
            return more;
        }
        var rough = new List<(Spot At, double Most)> { (from.At + from.Way * 60, 60) };
        Spot heading = from.Way, last = rough[0].At;
        for (int i = 0; i < way.Length; i++)
        {
            bool ends = i == way.Length - 1;
            var goal = ends ? to.At - to.Way * 60 : way[i].At;
            if (way[i].How != "")
            {
                int parts = Math.Max((int)((goal - last).Length / 80), 1);
                for (int k = 1; k <= parts; k++) rough.Add((last + (goal - last) * ((double)k / parts), 8));
            }
            else
            {
                var road = new Land.RoadPlan(plan.Name, plan.Title, "railway", plan.Grade, []);
                var found = LandRoads.Way(land, last, goal, road, cell, true, true, heading, ends ? to.Way : null, way[i].Within, Extra);
                for (int k = 1; k < found.Count; k++) if (k == found.Count - 1 || (found[k] - rough[^1].At).Length > 70 && (found[k] - goal).Length > 50) rough.Add((found[k], k == found.Count - 1 && !ends ? 30 : 100));
            }
            if (rough.Count > 1) heading = (rough[^1].At - rough[^2].At).Unit;
            last = goal;
        }
        return Bends(region, plan, from, to, rough, avoid);
    }

    /// <summary>
    /// Straights from corner to corner, and the widest bend that fits at each corner. The corners are points on the rough way or beside it, except for the first and the last one: they lie straight ahead of what is there.
    /// Of all choices it takes the cheapest: short, few corners, wide bends, close to the rough way, little water.
    /// </summary>
    static List<Spot>? Bends(Region region, RailPlan plan, Anchor from, Anchor to, List<(Spot At, double Most)> rough, List<Spot> avoid)
    {
        const double longest = 2500, piece = 20;
        var land = region.Plan.Land!.Land;
        // the roads in short straight pieces, by squares
        const double square = 100;
        var roads = new Dictionary<(int, int), List<(Spot A, Spot B)>>();
        foreach (var f in region.Freeways)
            for (double d = 0; d < f.Line.Length; d += piece)
            {
                var ((ax, ay), (bx, by)) = (f.Line.At(d), f.Line.At(Math.Min(d + piece, f.Line.Length)));
                (int, int) at = ((int)Math.Floor((ax + bx) / 2 / square), (int)Math.Floor((ay + by) / 2 / square));
                (roads.TryGetValue(at, out var list) ? list : roads[at] = []).Add((new(ax, ay), new(bx, by)));
            }
        // what it costs to cross them: little from the side, and much at a flat angle, where neither a level crossing nor a short bridge can be
        double Across(Spot p, Spot q)
        {
            double cost = 0;
            static double Side(Spot a, Spot b, Spot c) => (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X);
            var w = (q - p).Unit;
            for (int x = (int)Math.Floor(Math.Min(p.X, q.X) / square) - 1; x <= (int)Math.Floor(Math.Max(p.X, q.X) / square) + 1; x++)
                for (int y = (int)Math.Floor(Math.Min(p.Y, q.Y) / square) - 1; y <= (int)Math.Floor(Math.Max(p.Y, q.Y) / square) + 1; y++)
                    if (roads.TryGetValue((x, y), out var list))
                        foreach (var (a, b) in list)
                            if (Side(a, b, p) * Side(a, b, q) < 0 && Side(p, q, a) * Side(p, q, b) <= 0 && (b - a).Unit is var r)
                                cost += 100 + (Math.Abs(w.X * r.Y - w.Y * r.X) is var sine && sine < .77 ? 1000 : 0) + 1500 * Math.Max(1 - sine / .87, 0) + (avoid.Exists(o => (o - a).Length < Away) ? 8000 : 0);
            return cost;
        }
        var corners = new List<(Spot At, int Rough)>();
        for (double d = 60; d <= 500; d += 40) corners.Add((from.At + from.Way * d, 0));
        int first = corners.Count;
        // the corner of a bend lies outside of it, so beside the rough way too
        for (int i = 1; i < rough.Count - 1; i++)
        {
            var on = (rough[i + 1].At - rough[i - 1].At).Unit;
            foreach (double off in rough[i].Most < 50 ? new[] { 0.0 } : [0, -45, 45, -90, 90]) corners.Add((rough[i].At + new Spot(-on.Y, on.X) * off, i));
        }
        int inner = corners.Count;
        for (double d = 500; d >= 60; d -= 40) corners.Add((to.At - to.Way * d, rough.Count - 1));
        int n = corners.Count;

        // straight all the way
        if ((to.At - from.At).Unit is var u && u.X * from.Way.X + u.Y * from.Way.Y > 1 - 1e-9 && u.X * to.Way.X + u.Y * to.Way.Y > 1 - 1e-9) return Draw(plan, from, to, []);

        // what a straight costs, by its length, its water and how far it leaves the rough way
        double Leg(int a, int b)
        {
            var (p, q) = (corners[a].At, corners[b].At);
            var w = q - p;
            double length = w.Length, cost = length;
            if (length > longest || length < 2 * Lead) return double.PositiveInfinity;
            for (int i = corners[a].Rough; i <= corners[b].Rough; i++)
            {
                var off = rough[i].At - p;
                double along = Math.Clamp((off.X * w.X + off.Y * w.Y) / (length * length), 0, 1), far = (off - w * along).Length;
                if (i > 0 && i < rough.Count - 1 && far > rough[i].Most) return double.PositiveInfinity;
                cost += far;
            }
            for (double d = 10; d < length; d += 20) if (p + w * (d / length) is var g && land.Ground(g.X, g.Y, false) is var (z, water) && water > z) cost += 60;
            return cost + Across(p, q);
        }
        var legs = new double[n, n];
        Parallel.For(0, n, a => { for (int b = 0; b < n; b++) legs[a, b] = b > a && (corners[b].Rough > corners[a].Rough || a < first && b >= inner) ? Leg(a, b) : double.PositiveInfinity; });

        // the widest bend at a corner with this much straight on both sides, and what it costs
        (double Radius, double Cost) Bend(Spot into, Spot on, double room)
        {
            double turn = Math.Abs(Math.Atan2(into.X * on.Y - into.Y * on.X, into.X * on.X + into.Y * on.Y));
            if (turn < 1e-6) return (double.PositiveInfinity, 0);
            if (turn > 2.1) return (0, double.PositiveInfinity);
            foreach (double r in Radii)
            {
                if (r < plan.Radius) break;
                var shape = new Shape(turn, r, plan.Speed);
                if (shape.Arc < 0 || shape.Tangent > room || r * (1 / Math.Cos(turn / 2) - 1) > 60) continue;
                return (r, 60 + 200 * turn * turn + 500 * Math.Max(400 / r - 1, 0));
            }
            return (0, double.PositiveInfinity);
        }

        // the cheapest way to corner b that comes from corner a. Each straight gives half its length to the bend at each of its ends
        var best = new double[n, n];
        var back = new int[n, n];
        for (int a = 0; a < n; a++) for (int b = 0; b < n; b++) (best[a, b], back[a, b]) = (double.PositiveInfinity, -1);
        double Share(int a, int b) => (corners[b].At - corners[a].At).Length / 2 - Lead / 2;
        (double Cost, int A, int B) done = (double.PositiveInfinity, -1, -1);
        for (int b = 0; b < n; b++)
        {
            for (int a = 0; a < b; a++)
            {
                if (double.IsInfinity(legs[a, b])) continue;
                var way = (corners[b].At - corners[a].At).Unit;
                if (a < first && Bend(from.Way, way, Math.Min((corners[a].At - from.At).Length - Lead, Share(a, b))) is var (_, begins))
                    best[a, b] = (corners[a].At - from.At).Length + begins + legs[a, b];
                for (int o = 0; o < a; o++)
                {
                    if (double.IsInfinity(best[o, a])) continue;
                    double cost = best[o, a] + legs[a, b] + Bend((corners[a].At - corners[o].At).Unit, way, Math.Min(Share(o, a), Share(a, b))).Cost;
                    if (cost < best[a, b]) (best[a, b], back[a, b]) = (cost, o);
                }
                if (b < inner || double.IsInfinity(best[a, b])) continue;
                double all = best[a, b] + (to.At - corners[b].At).Length + Bend(way, to.Way, Math.Min(Share(a, b), (to.At - corners[b].At).Length - Lead)).Cost;
                if (all < done.Cost) done = (all, a, b);
            }
        }
        if (done.A < 0) return null;
        var chain = new List<int> { done.B };
        for (int a = done.A, b = done.B; a >= 0; (a, b) = (back[a, b], a)) chain.Add(a);
        chain.Reverse();
        var turns = new List<(Spot At, double Radius)>();
        for (int i = 0; i < chain.Count; i++)
        {
            var p = corners[chain[i]].At;
            double before = i == 0 ? (p - from.At).Length - Lead : Share(chain[i - 1], chain[i]), after = i == chain.Count - 1 ? (to.At - p).Length - Lead : Share(chain[i], chain[i + 1]);
            turns.Add((p, Bend(i == 0 ? from.Way : (p - corners[chain[i - 1]].At).Unit, i == chain.Count - 1 ? to.Way : (corners[chain[i + 1]].At - p).Unit, Math.Min(before, after)).Radius));
        }
        return Draw(plan, from, to, turns);
    }

    /// <summary>A bend by its turn: a run-in whose curve tightens evenly, an arc, and the same run-in the other way round. Tangent: from its start to the corner.</summary>
    readonly record struct Shape(double Turn, double Radius, double Speed)
    {
        public double Run => Math.Max(RailRules.Run * RailRules.CantOf(Radius, Speed) / 1000, 15);
        public double Arc => Turn * Radius - Run;
        public double Tangent => (Radius + Run * Run / (24 * Radius)) * Math.Tan(Turn / 2) + Run / 2 - Run * Run * Run / (240 * Radius * Radius);
    }

    static List<Spot> Draw(RailPlan plan, Anchor from, Anchor to, List<(Spot At, double Radius)> turns)
    {
        var line = new List<Spot> { from.At };
        void Straight(Spot end)
        {
            var w = end - line[^1];
            int parts = Math.Max((int)Math.Ceiling(w.Length / Step), 1);
            var start = line[^1];
            if (w.Length > .01) for (int i = 1; i <= parts; i++) line.Add(start + w * ((double)i / parts));
        }
        for (int i = 0; i < turns.Count; i++)
        {
            var (corner, radius) = turns[i];
            if (double.IsInfinity(radius)) continue;
            Spot into = i == 0 ? from.Way : (corner - turns[i - 1].At).Unit, on = i == turns.Count - 1 ? to.Way : (turns[i + 1].At - corner).Unit;
            double turn = Math.Atan2(into.X * on.Y - into.Y * on.X, into.X * on.X + into.Y * on.Y);
            var bend = new Shape(Math.Abs(turn), radius, plan.Speed);
            Straight(corner - into * bend.Tangent);
            // in steps of .5 m along the way that turns, and what rounding leaves at the end is shared out
            double all = 2 * bend.Run + bend.Arc, a0 = Math.Atan2(into.Y, into.X);
            int fine = (int)Math.Ceiling(all * 2), every = 10;
            double h = all / fine;
            double Turned(double d) => d < bend.Run ? d * d / (2 * bend.Run * radius) : d > all - bend.Run ? Math.Abs(turn) - (all - d) * (all - d) / (2 * bend.Run * radius) : (d - bend.Run / 2) / radius;
            Spot p = corner - into * bend.Tangent, start = p;
            var arc = new List<(Spot At, double Part)>();
            for (int k = 1; k <= fine; k++)
            {
                double a = a0 + Math.Sign(turn) * Turned((k - .5) * h);
                p += new Spot(Math.Cos(a), Math.Sin(a)) * h;
                if (k % every == 0 && fine - k > every / 2 || k == fine) arc.Add((p, (double)k / fine));
            }
            var rest = corner + on * bend.Tangent - p;
            foreach (var (q, part) in arc) line.Add(q + rest * part);
        }
        Straight(to.At);
        return line;
    }

    // ------------------------------------------------------------ the heights

    /// <summary>
    /// The heights of the line at even steps. Every bound is a line that climbs as steeply as the railway may, so what lies between the lowest and the highest one does too.
    /// Then the mean over a stretch makes each change of grade round, and keeps the grade. What has to be exact is held level for that stretch before and after.
    /// </summary>
    sealed class Heights(Land land, Spot[] at, double each, string[] asked, List<(double From, double To, double Z)> pins, RailPlan plan, bool loop)
    {
        readonly int _n = at.Length, _half = (int)Math.Ceiling(plan.Grade * RailRules.Round / each);
        double Reach => _half * each;
        // a little less than it may, since a curve through the points is steeper in places
        readonly double _grade = plan.Grade * .98;
        readonly (double Z, double Water, double Bank)[] _ground = at.Select(p => land.Shaped(p.X, p.Y) is var g ? (g.Z, g.Water, g.Bank) : default).ToArray();

        /// <summary>Two fixed heights that are too close for their difference.</summary>
        public (double A, double B, double Za, double Zb, double Needs)? Stuck(List<(double From, double To, double Z)> all)
        {
            for (int i = 1; i < all.Count; i++)
            {
                double needs = Math.Abs(all[i].Z - all[i - 1].Z) / _grade + 2 * Reach + 2 * each;
                if (all[i].Z != all[i - 1].Z && all[i].From - all[i - 1].To < needs) return (all[i - 1].To, all[i].From, all[i - 1].Z, all[i].Z, needs);
            }
            return null;
        }

        /// <summary>How the line meets each road: the cheapest that its heights allow, one after the other.</summary>
        public List<RailMeet>? Choose(List<RailMeet> meets, Action<FormattableString> bad, List<Spot> avoid)
        {
            var chosen = new List<RailMeet>();
            foreach (var m in meets)
            {
                string on = m.Road.Over!.Kind(m.At);
                // one lane each way, on the ground, and crossed from the side
                bool level = m.Road.Narrow && m.Road.Lanes == 1 && on == "" && m.Angle >= RailRules.Angle;
                var best = (Cost: double.PositiveInfinity, Meet: m);
                foreach (string how in level ? new[] { "level", "over", "under" } : ["over", "under"])
                {
                    var with = m with { How = how };
                    if (Raw([.. chosen, with]) is not var (_, cost)) continue;
                    if (how != "level") cost += 20000;
                    if (cost < best.Cost) best = (cost, with);
                }
                if (double.IsInfinity(best.Cost))
                {
                    bad($"{plan.Name} can't cross {m.Road.Plan.Name} at {at[(int)Math.Round(m.S / each)]}: it can't climb over the road or dive under it in the room it has{(level ? "" : $", and {(m.Angle < RailRules.Angle ? $"an angle of {m.Angle:0} degrees is too flat for a level crossing, which needs {RailRules.Angle:0}" : "this road is too large for a level crossing")}")}. Cross it elsewhere");
                    avoid.Add(at[(int)Math.Round(m.S / each)]);
                    return null;
                }
                chosen.Add(best.Meet);
            }
            return chosen;
        }

        double Half(RailMeet m) => (m.Road.Half + Landscape.Verge + 3) / Math.Sin(Math.Max(m.Angle, 15) * Math.PI / 180);

        (double[] Low, double[] High, double[] Level) Bounds(List<RailMeet> meets)
        {
            double[] low = new double[_n], high = new double[_n];
            Array.Fill(low, -1e6);
            Array.Fill(high, 1e6);
            void Over(double from, double to, double least, double most)
            {
                int a = (int)Math.Floor(from / each) - _half, b = (int)Math.Ceiling(to / each) + _half;
                for (int i = a; i <= b; i++)
                {
                    int k = loop ? ((i % (_n - 1)) + _n - 1) % (_n - 1) : i;
                    if (k < 0 || k >= _n) continue;
                    (low[k], high[k]) = (Math.Max(low[k], least), Math.Min(high[k], most));
                    if (loop && k == 0) (low[^1], high[^1]) = (Math.Max(low[^1], least), Math.Min(high[^1], most));
                }
            }
            foreach (var (from, to, z) in pins) Over(from, to, z, z);
            foreach (var m in meets)
            {
                double z = m.Road.Z(m.At), half = Half(m);
                if (m.How == "level") Over(m.S, m.S, z, z);
                else if (m.How == "over") Over(m.S - half, m.S + half, z + RailRules.Over, 1e6);
                else Over(m.S - half, m.S + half, -1e6, z - RailRules.Under);
            }
            Spread(low, 1);
            Spread(high, -1);
            // the water comes last and gives way: where there is no room to climb, the river goes lower under the bridge
            var wet = new double[_n];
            Array.Fill(wet, -1e6);
            for (int i = 0; i < _n; i++)
            {
                if (asked[i] == "tunnel") continue;
                double least = _ground[i].Bank < 0 ? _ground[i].Water + Landscape.Clear : -1e6;
                var way = (at[Math.Min(i + 1, _n - 1)] - at[Math.Max(i - 1, 0)]).Unit;
                if (i > 0 && i < _n - 1) least = Math.Max(least, land.Beside(at[i], way, RailRules.Apart) + Landscape.Above);
                if (least < -1e5) continue;
                for (int k = Math.Max(i - _half, 0); k <= Math.Min(i + _half, _n - 1); k++) wet[k] = Math.Max(wet[k], least);
            }
            Spread(wet, 1);
            return (low.Zip(wet, high).Select(l => Math.Max(l.First, Math.Min(l.Second, l.Third))).ToArray(), high, wet);
        }

        /// <summary>The lowest line over all these heights that climbs no steeper than it may (sign 1), or the highest one under them (-1).</summary>
        void Spread(double[] v, int sign)
        {
            double fall = _grade * each;
            for (int round = 0; round < (loop ? 2 : 1); round++)
            {
                if (loop) v[0] = v[^1] = sign * Math.Max(sign * v[0], sign * v[^1]);
                for (int i = 1; i < _n; i++) v[i] = sign * Math.Max(sign * v[i], sign * v[i - 1] - fall);
                if (loop) v[0] = v[^1];
                for (int i = _n - 2; i >= 0; i--) v[i] = sign * Math.Max(sign * v[i], sign * v[i + 1] - fall);
                if (loop) v[^1] = v[0];
            }
        }

        /// <summary>
        /// Before the changes of grade are round: of all lines between the bounds that climb no steeper than they may, the one that costs least. A bank or a cutting costs more the higher it is,
        /// up to what a bridge or a tunnel costs. Searched on levels at every fourth step. Null where the bounds leave no way.
        /// </summary>
        (double[] Z, double Cost)? Raw(List<RailMeet> meets)
        {
            const int stride = 4;
            const double bridge = 90, tunnel = 150;
            var (low, high, _) = Bounds(meets);
            for (int i = 0; i < _n; i++) if (low[i] > high[i] + 1e-6) return null;
            // over water and through what the plan asks for, the land doesn't matter: straight from the one side to the other
            var wants = _ground.Select(g => g.Z).ToArray();
            bool Free(int i) => asked[i] != "" || _ground[i].Bank < 0;
            for (int i = 1; i < _n; i++)
            {
                if (!Free(i)) continue;
                int k = i;
                while (k < _n - 1 && Free(k)) k++;
                double a = wants[i - 1], b = _ground[k].Z;
                for (int j = i; j < k; j++) wants[j] = a + (b - a) * (j - i + 1) / (k - i + 1);
                i = k;
            }
            var places = Enumerable.Range(0, (_n - 2) / stride + 1).Select(i => i * stride).Append(_n - 1).ToArray();
            double level = _grade * each * stride / 2, bottom = double.MaxValue, top = double.MinValue;
            var cut = (double[])wants.Clone();
            Spread(cut, -1);
            foreach (int i in places) (bottom, top) = (Math.Min(bottom, Math.Min(cut[i] - 20, high[i])), Math.Max(top, Math.Max(cut[i] + 20, low[i])));
            int levels = (int)Math.Ceiling((top - bottom) / level) + 1;
            double Cost(int i, double z)
            {
                if (z < low[i] - level * .51 || z > high[i] + level * .51) return double.PositiveInfinity;
                double off = z - wants[i];
                return Free(i) ? .2 * off * off : off > 0 ? Math.Min(off * off, bridge) : Math.Min(.5 * off * off, tunnel);
            }
            var best = new double[levels];
            var back = new sbyte[places.Length, levels];
            for (int l = 0; l < levels; l++) best[l] = Cost(0, bottom + l * level);
            for (int p = 1; p < places.Length; p++)
            {
                var next = new double[levels];
                int steps = places[p] - places[p - 1] == stride ? 2 : (places[p] - places[p - 1]) * 2 / stride;       // the last one can be shorter
                for (int l = 0; l < levels; l++)
                {
                    double here = Cost(places[p], bottom + l * level), least = double.PositiveInfinity;
                    if (!double.IsInfinity(here))
                        for (int d = -steps; d <= steps; d++)
                            if (l + d >= 0 && l + d < levels && best[l + d] + Math.Abs(d) * .5 is var c && c < least) (least, back[p, l]) = (c, (sbyte)d);
                    next[l] = least + here;
                }
                best = next;
            }
            int at = Array.IndexOf(best, best.Min());
            if (double.IsInfinity(best[at])) return null;
            double cost = best[at] * each * stride;
            var z = new double[_n];
            for (int p = places.Length - 1; p >= 0; p--)
            {
                z[places[p]] = bottom + at * level;
                if (p < places.Length - 1) for (int i = places[p] + 1; i < places[p + 1]; i++) z[i] = z[places[p]] + (z[places[p + 1]] - z[places[p]]) * (i - places[p]) / (places[p + 1] - places[p]);
                if (p > 0) at += back[p, at];
            }
            return (z.Select((v, i) => Math.Min(Math.Max(v, low[i]), high[i])).ToArray(), cost);
        }

        public (double[] Z, string[] Kinds) Lay(List<RailMeet> meets)
        {
            var raw = Raw(meets)!.Value.Z;
            double Of(int i) => loop ? raw[((i % (_n - 1)) + _n - 1) % (_n - 1)] : raw[Math.Clamp(i, 0, _n - 1)];
            var z = Enumerable.Range(0, _n).Select(i => Enumerable.Range(i - _half, 2 * _half + 1).Average(Of)).ToArray();
            if (loop) z[^1] = z[0];
            var kinds = new string[_n];
            for (int i = 0; i < _n; i++)
            {
                double s = i * each, off = z[i] - _ground[i].Z;
                bool fixed_ = pins.Exists(p => s >= p.From - 1 && s <= p.To + 1);
                bool road = meets.Exists(m => m.How == "over" && Math.Abs(m.S - s) < Half(m) + each);
                bool wet = Enumerable.Range(Math.Max(i - 1, 0), Math.Min(i + 1, _n - 1) - Math.Max(i - 1, 0) + 1).Any(k => _ground[k].Bank < 0) && off > -6;
                kinds[i] = fixed_ ? "" : asked[i] != "" ? asked[i] : road || wet || off > 9 ? "bridge" : off < -16 ? "tunnel" : "";
            }
            // two bridges or tunnels with a few meters of ground between them are one
            const int apart = 5;
            for (int i = 1; i < _n; i++)
                if (kinds[i] == "" && kinds[i - 1] != "" && Array.IndexOf(kinds, kinds[i - 1], i, Math.Min(apart, _n - i)) is var next and > 0 && !pins.Exists(p => p.To >= i * each && p.From <= next * each)) Array.Fill(kinds, kinds[i - 1], i, next - i);
            return (z, kinds);
        }
    }
}
