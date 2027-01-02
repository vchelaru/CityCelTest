using System.Globalization;

namespace CityGen;

/// <summary>One end of a freeway: the end of a hub's road that lies on the given side. Side 1: where its positions are largest.</summary>
public sealed record FreewayEnd(Plan Hub, Road Road, int Side)
{
    /// <summary>As the plan says it.</summary>
    public string Name => Side > 0 ? Road.Ways.Plus : Road.Ways.Minus;

    /// <summary>
    /// Where the freeway begins: its position on the road, and the way out of the hub there. Paved: the position from which on its surface is laid, since between
    /// a street that crosses the very end at an angle and the freeway a corner would stay open.
    /// </summary>
    public (double U, double Paved, (double X, double Y) At, (double X, double Y) Out) Place()
    {
        double last = Side > 0 ? Road.B : Road.A, end = last;
        // a street that crosses at the very end belongs to the hub: the freeway begins behind it
        foreach (var o in Hub.Roads) if (o.Vertical != Road.Vertical && Math.Abs(o.C - end) <= 1 && Road.C >= o.A - 1 && Road.C <= o.B + 1) { end = o.C + Side * o.Half; break; }
        double paved = end;
        if (Hub.Roads.Exists(o => o.Course != null))
            foreach (var c in new Crossings(Hub)[Road])
                if ((Road.Course != null || c.Other.Course != null) && Math.Abs(c.U - last) <= 1) (end, paved) = (Side > 0 ? Math.Max(end, c.U + c.Half) : Math.Min(end, c.U - c.Half), last);
        var (x, y) = Road.At(end, 0);
        // the way of a road that bends is taken behind its end, where it is straight: at the end itself it is the mean of two short pieces
        return (end, paved, (x + Hub.X, y + Hub.Y), Road.Course != null ? Road.Way(last + Side * Road.Lead / 2) is var (wx, wy) ? (wx * Side, wy * Side) : default : Road.Vertical ? (0, Side) : (Side, 0));
    }
}
public sealed record FreewayPlan(string Name, string Title, FreewayEnd From, FreewayEnd To, IReadOnlyList<(double X, double Y)> Via, Written Line);

/// <summary>Layer 1 of the whole file: hubs, each with its own coordinates, and the freeways between them. A file without a hub line is one hub.</summary>
public sealed class RegionPlan
{
    public readonly List<Plan> Hubs = new();
    public readonly List<FreewayPlan> Freeways = new();
    public readonly List<Rect> Seas = new();
    /// <summary>The railways over the land.</summary>
    public readonly List<RailPlan> Rails = new();
    /// <summary>The land that all of it lies on, or null where it is level.</summary>
    public Landscape? Land;
    /// <summary>A town that thins out into the land around it has no railings: a car can drive on over the fields.</summary>
    public bool Open(Plan hub) => hub.Pad != null || Land != null && hub.Centers.Count > 0;
    /// <summary>What drawn.txt says about its hubs.</summary>
    public Drawn? Drawn { set { foreach (var h in Hubs) h.Drawn = value; } }

    readonly HashSet<string> _broken = new();                   // hubs without a usable hub line

    public static RegionPlan Parse(string text, IEnumerable<(string Name, string Text)>? sections = null)
    {
        var mistakes = new List<Mistake>();
        var region = Read(text, mistakes, sections);
        return mistakes.Count == 0 ? region : throw new PlanException(mistakes);
    }

    /// <summary>Where the sections of towns are: towns/Sakura/center.txt is the section center of Sakura.</summary>
    public const string Towns = "towns/";

    /// <summary>Reads on after a mistake, and leaves out the lines that have one. sections: the files in towns/, with their names.</summary>
    public static RegionPlan Read(string text, List<Mistake> mistakes, IEnumerable<(string Name, string Text)>? sections = null)
    {
        var region = new RegionPlan();
        var freeways = new List<(string[] Words, int Line)>();            // they can begin at the street of a section, and a railway runs along one in a town
        foreach (var (w, n) in Lines(text))
        {
            if (w[0] is "freeway" or "rails") freeways.Add((w, n));
            else if (w[0] is "hub" or "sea") region.Read(w, n, mistakes);
            else
            {
                if (region.Hubs.Count == 0) region.Hubs.Add(new Plan { Line = n });
                region.Hubs[^1].Read(w.Where(x => x != "->").ToArray(), n, mistakes);
            }
        }
        // after all of the hub's own lines, whose streets they join
        foreach (var (file, lines) in (sections ?? []).OrderBy(s => s.Name, StringComparer.Ordinal))
        {
            var where = file.Split('/');
            if (where.Length != 3 || region.Hubs.Find(h => h.Name == where[1]) is not { } hub)
            {
                mistakes.Add(new(new(0, file), $"a section is a file {Towns}<hub>/<section>.txt. Hubs: {string.Join(", ", region.Hubs.Select(h => h.Name))}"));
                continue;
            }
            hub.Sections.Add(new Written(0, file).Section);
            foreach (var (w, n) in Lines(lines)) hub.Read(w.Where(x => x != "->").ToArray(), new(n, file), mistakes);
        }
        foreach (var (w, n) in freeways) region.Read(w, n, mistakes);
        foreach (var same in region.Hubs.SelectMany(h => h.Places).GroupBy(p => p.Name))
            foreach (var p in same.Skip(1)) mistakes.Add(new(p.Line, $"there is another place {p.Name}, in line {same.First().Line}: quests find a place by its name, so each has its own"));
        return region;
    }

    static IEnumerable<(string[] Words, int Line)> Lines(string text) => text.Split('\n')
        .Select((raw, i) => (raw.Split('#')[0].Replace("->", " -> ").Replace(" = ", " ").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries), i + 1)).Where(l => l.Item1.Length > 0);

    /// <summary>All of it somewhere else.</summary>
    public void Move(double x, double y)
    {
        foreach (var h in Hubs) (h.X, h.Y) = (h.X + x, h.Y + y);
        for (int i = 0; i < Freeways.Count; i++) Freeways[i] = Freeways[i] with { Via = Freeways[i].Via.Select(p => (p.X + x, p.Y + y)).ToList() };
        for (int i = 0; i < Rails.Count; i++) Rails[i] = Rails[i] with { Stops = Rails[i].Stops.Select(s => s.Town != null ? s : s with { At = s.At + new Spot(x, y) }).ToArray() };
        for (int i = 0; i < Seas.Count; i++) Seas[i] = new(Seas[i].X0 + x, Seas[i].Y0 + y, Seas[i].X1 + x, Seas[i].Y1 + y);
    }

    internal bool Placed(Plan hub) => !_broken.Contains(hub.Name);

    void Read(string[] w, int line, List<Mistake> mistakes)
    {
        bool ok = true;
        void Bad(string m) { ok = false; mistakes.Add(new(line, m)); }
        (double X, double Y) Point(string s)
        {
            var p = s.Split(',');
            if (p.Length == 2 && double.TryParse(p[0], CultureInfo.InvariantCulture, out double x) && double.TryParse(p[1], CultureInfo.InvariantCulture, out double y)) return (x, y);
            Bad($"'{s}' is not a point like 62,0");
            return (0, 0);
        }
        FreewayEnd? End(string where, string side)
        {
            var p = where.Split('.');
            var hub = Hubs.Find(h => h.Name == p[0]);
            if (hub == null) { Bad($"there is no hub '{p[0]}' above this line. Hubs: {string.Join(", ", Hubs.Select(h => h.Name))}"); return null; }
            var road = hub.Roads.Find(r => p.Length == 2 && r.Name == p[1]);
            if (road == null)
            {
                if (p.Length == 2 && hub.Broken.Contains(p[1])) ok = false;       // its own line says why
                else Bad($"write the end as {p[0]}.<main road or street>. Those of {p[0]}: {string.Join(", ", hub.Roads.Where(r => r.Class is "main" or "street").Select(r => r.Name))}");
                return null;
            }
            if (road.Class is not ("main" or "street")) Bad($"a freeway begins at a main road, and a road with one lane each way also at a street, but {road.Name} is a {road.Class}");
            var (plus, minus) = road.Ways;
            if (side != plus && side != minus) Bad($"{road.Name} has no {side} end, only {plus} and {minus}{(road.Course == null ? "" : $", since it bends or runs at an angle: {plus} is the end at its last point, {minus} the one at its first")}");
            return new(hub, road, side == plus ? 1 : -1);
        }
        switch (w[0])
        {
            case "hub":
                var plan = new Plan { Line = line, Name = w.Length > 1 ? w[1] : "" };
                if (w.Length < 5 || w[3] != "at") Bad("write it as: hub <name> <name on signs> at <x,y> [seed=n] [skyline=towers|hills] [varied] [walls=color,...] [roofs=color,...] [pad=<x0,y0,x1,y1>]");
                else
                {
                    if (Hubs.Exists(h => h.Name == w[1])) Bad($"there are two hubs named '{w[1]}'");
                    plan.Title = w[2];
                    (plan.X, plan.Y) = Point(w[4]);
                    foreach (var o in w.Skip(5))
                    {
                        if (o.StartsWith("seed=")) plan.Salt = o + "/";
                        else if (o is "skyline=towers" or "skyline=hills") plan.Towers = o.EndsWith("towers");
                        else if (o == "varied") plan.Varied = true;
                        else if (Plan.PaintOf(o) is { } paint) { if (o[0] == 'w') plan.Walls = paint; else plan.Roofs = paint; }
                        else if (o.StartsWith("pad=") && o[4..].Split(',') is { Length: 4 } p) (plan.Pad, _) = (Point($"{p[0]},{p[1]}"), Point($"{p[2]},{p[3]}")) is var (a0, b0) ? (Rect.Of(a0.X, a0.Y, b0.X, b0.Y), 0) : default;
                        else Bad($"'{o}' is not one of: seed=n, skyline=towers, skyline=hills, varied, walls=<color,color>, roofs=<color,color>, pad=<x0,y0,x1,y1>");
                    }
                }
                if (!ok) _broken.Add(plan.Name);
                Hubs.Add(plan);                                                    // the lines below it belong to it either way
                break;
            case "freeway":
                int arrow = Array.IndexOf(w, "->");
                if (w.Length < 8 || arrow < 5 || w.Length != arrow + 3 || arrow > 5 && w[5] != "via") { Bad("write it as: freeway <name> <name on signs> <hub>.<main road> <side> [via <x,y> <x,y> ...] -> <hub>.<main road> <side>"); break; }
                if (Freeways.Exists(f => f.Name == w[1])) Bad($"there are two freeways named '{w[1]}'");
                var (from, to) = (End(w[3], w[4]), End(w[arrow + 1], w[arrow + 2]));
                foreach (var end in new[] { from, to })
                    if (end != null && Freeways.Find(f => f.From == end || f.To == end) is { } other) Bad($"freeway {other.Name} already begins at the {end.Name} end of {end.Hub.Name}.{end.Road.Name}: use another end");
                var via = w[Math.Min(6, arrow)..arrow].Select(Point).ToList();
                if (ok) Freeways.Add(new(w[1], w[2], from!, to!, via, line));
                break;
            case "rails":
                if (w.Length < 6 || w[3] is not ("passenger" or "freight" or "both") || w[^1] == "->") { Bad("write it as: rails <name> <name on signs> <passenger|freight|both> [radius=<m>] [grade=<per mille>] [speed=<km/h>] [trains=<kind>,<kind>...] <hub or x,y> -> [double|double=<m>] [bridge|tunnel] [within=<m>] <hub or x,y> ... With the first place again at the end, it is a loop"); break; }
                if (Rails.Exists(r => r.Name == w[1])) Bad($"there are two railways named '{w[1]}'");
                double Size(string s, double least, double most)
                {
                    if (double.TryParse(s[(s.IndexOf('=') + 1)..], CultureInfo.InvariantCulture, out double v) && v >= least && v <= most) return v;
                    Bad(FormattableString.Invariant($"'{s}' needs a number from {least} to {most}"));
                    return least;
                }
                var (radius, grade, speed) = (RailRules.Radius, w[3] == "passenger" ? RailRules.Passenger : RailRules.Freight, 80.0);
                var trains = Array.Empty<TrainKind>();
                var stops = new List<RailStop>();
                var (how, tracks, within) = ("", 0.0, 900.0);
                foreach (var o in w.Skip(4))
                {
                    if (o == "->") continue;
                    if (o.StartsWith("radius=")) radius = Size(o, RailRules.Turnout, 1200);
                    else if (o.StartsWith("grade=")) grade = Size(o, 5, 60) / 1000;
                    else if (o.StartsWith("speed=")) speed = Size(o, 20, 130);
                    else if (o.StartsWith("trains="))
                    {
                        var kinds = o[7..].Split(',').Select(k => (Name: k, Kind: Array.Find(TrainKind.All, t => t.Name == k))).ToList();
                        if (kinds.Find(k => k.Kind == null).Name is { } none) Bad($"there is no train '{none}'. Trains: {string.Join(", ", TrainKind.All.Select(t => t.Name))}");
                        else trains = kinds.Select(k => k.Kind!).ToArray();
                    }
                    else if (o.StartsWith("within=")) within = Size(o, 50, 5000);
                    else if (o == "double") tracks = double.PositiveInfinity;
                    else if (o.StartsWith("double=")) tracks = Size(o, 150, 20000);
                    else if (o is "bridge" or "tunnel") how = o;
                    else
                    {
                        var town = o.Contains(',') ? null : Hubs.Find(h => h.Name == o);
                        if (town == null && !o.Contains(',')) Bad($"there is no hub '{o}'. Hubs: {string.Join(", ", Hubs.Select(h => h.Name))}");
                        else if (town is { Railways.Count: 0 }) Bad($"{o} has no railway for the line to run along: give it a line 'railway <x,y> -> station -> <x,y>'");
                        else if (stops.Count == 0 && (how != "" || tracks > 0)) Bad("what is said about the way to a place stands before that place, and the first one has no way to it");
                        var (px, py) = town == null ? Point(o) : default;
                        stops.Add(new(town, new(px, py), how, tracks, within));
                        (how, tracks, within) = ("", 0, 900);
                    }
                }
                if (how != "" || tracks > 0) Bad("the last words are about the way to a place, and no place follows");
                if (stops.Count < 2) Bad("a railway needs two places or more");
                for (int i = 0; i < stops.Count; i++)
                    for (int j = 0; j < i; j++)
                        if (stops[i].Town == stops[j].Town && stops[i].At == stops[j].At && !(j == 0 && i == stops.Count - 1 && i > 1)) Bad($"it passes {stops[i].Town?.Name ?? stops[i].At.ToString()} twice");
                if (ok) Rails.Add(new(w[1], w[2], w[3], stops.ToArray(), radius, grade, speed, trains, line));
                break;
            case "sea":
                if (w.Length != 4 || w[2] != "->") { Bad("write it as: sea <x,y> -> <x,y>"); break; }
                var (a, b) = (Point(w[1]), Point(w[3]));
                if (ok) Seas.Add(Rect.Of(a.X, a.Y, b.X, b.Y));
                break;
        }
    }
}

/// <summary>A freeway as built, or a road over the land. S runs from its From end to its To end.</summary>
public sealed record Freeway(FreewayPlan Plan, Curve Line)
{
    /// <summary>Its height over the sea, or null on level land.</summary>
    public Profile? Over { get; init; }
    /// <summary>No barrier, and rails only where the ground falls away, as most roads over the land.</summary>
    public bool Narrow { get; init; }
    /// <summary>Each way.</summary>
    public int Lanes { get; init; } = 2;
    /// <summary>Half its surface, away from its ends.</summary>
    public double Half { get; init; } = FreewayShape.Half;
    /// <summary>Where the barrier in the middle is left out, so that a car can turn around or cross. Nothing stands from the one to the other.</summary>
    public IReadOnlyList<(double From, double To)> Openings { get; init; } = [];
    /// <summary>What traffic drives on it, in km/h. Null: as fast as on any other.</summary>
    public double? Speed { get; init; }
    /// <summary>The railway whose bed this is. Such a bed is no road: it isn't in Region.Freeways, its plan has no ends, and only the ground and what is built on it know it (Region.Ways).</summary>
    public RailLine? Rail { get; init; }
    double End(double s) => Math.Min(s, Line.Length - s);
    Road Joins(double s) => (s * 2 < Line.Length ? Plan.From : Plan.To).Road;

    public double Z(double s) => Over?.At(s).Z ?? 0;
    /// <summary>Half the road surface there.</summary>
    public double HalfAt(double s) => Rail != null ? Railway.Half + Rail.Aside(s) : FreewayShape.Mix(Joins(s).Half, Half, End(s));
    public double RailAt(double s) => HalfAt(s) + FreewayShape.RailOff - FreewayShape.Half;
    /// <summary>The middle of a lane. Of a road with one lane, both are the same.</summary>
    public double Lane(int lane, double s) => Narrow ? FreewayShape.Mix(FreewayShape.Lane(Joins(s).Class == "main" ? lane : 0, 0), Lanes == 1 ? Half / 2 : (lane + .5) * (Half - FreewayShape.Edge) / Lanes, End(s)) : FreewayShape.Lane(lane, End(s));
}

/// <summary>
/// The short straight piece between the end of a town's main road and the line of a freeway, whose place S it leads to. Line: only at a road that bends or runs at an angle,
/// the way out of the town, along which its surface and its paint are laid as strips. At any other one they are marks.
/// </summary>
public sealed record TownMouth(Plot Area, Freeway On, double S, Curve? Line)
{
    /// <summary>The section of the road that it goes on from.</summary>
    public string Of => $"road {(S == 0 ? On.Plan.From : On.Plan.To).Road.Name}";
    public double Z => On.Z(S);
}

/// <summary>Layer 2 of everything: one layout for each hub, in world coordinates, and one for the freeways and the land around them.</summary>
public sealed class Region
{
    public required RegionPlan Plan { get; init; }

    /// <summary>
    /// How high the strip beside a road lies at its outer edge, over the road. It falls a little, and at a town, whose ground is a curb higher than its roads, it climbs to that ground.
    /// off: from the middle of the road, for the side.
    /// </summary>
    public double Edge(Freeway f, double s, double off)
    {
        const double falls = Landscape.Verge * -.1;
        return f.Narrow && f.Line.At(s, Math.Sign(off) * (f.HalfAt(s) + Landscape.Verge)) is var (x, y) ? AtTown(x, y, f.Z(s), falls) : falls;
    }

    /// <summary>In a town, its ground over a road at z, and from there over 20 m to what it is away from it. A road that passes a meter higher or lower has nothing to do with it.</summary>
    public double AtTown(double x, double y, double z, double away)
    {
        const double far = 20;
        foreach (var h in Hubs)
        {
            double dx = Math.Max(Math.Max(h.Bounds.X0 - x, x - h.Bounds.X1), 0), dy = Math.Max(Math.Max(h.Bounds.Y0 - y, y - h.Bounds.Y1), 0);
            if (dx >= far || dy >= far) continue;
            double t = Math.Min(Math.Max(Math.Sqrt(dx * dx + dy * dy) / far, Math.Abs(h.Rise - z)), 1), town = h.Rise + GroundMap.Curb - z;
            return town + (away - town) * t * t * (3 - 2 * t);
        }
        return away;
    }
    public readonly List<Layout> Hubs = new();
    public readonly List<Freeway> Freeways = new();
    public readonly List<TownMouth> Mouths = new();
    /// <summary>The railways over the land, each with its way through the towns.</summary>
    public readonly List<RailLine> Rails = new();
    /// <summary>All that is built over the land as a road is, on banks, in cuts, on bridges and in tunnels: the roads, and the beds of the railways.</summary>
    public IEnumerable<Freeway> Ways => Freeways.Concat(Rails.Select(r => r.Bed));
    /// <summary>Where a railway over the land runs outside of the towns, which have their own ground for it, along its line.</summary>
    public List<(double From, double To)> Open(RailLine rail)
    {
        const double step = 2;
        bool Out(double s) => rail.Line.At(s) is var (x, y) && !Hubs.Exists(h => h.Bounds.Contains(x, y));
        // where it changes between two places
        double Edge(double a, double b) { bool first = Out(a); for (int i = 0; i < 20; i++) if (Out((a + b) / 2) == first) a = (a + b) / 2; else b = (a + b) / 2; return (a + b) / 2; }
        var open = new List<(double From, double To)>();
        double? from = Out(0) ? 0 : null;
        for (double s = 0; s < rail.Length; s += step)
        {
            double next = Math.Min(s + step, rail.Length);
            if (Out(s) == Out(next)) continue;
            if (from is { } f) { open.Add((f, Edge(s, next))); from = null; } else from = Edge(s, next);
        }
        if (from is { } last) open.Add((last, rail.Length));
        return open;
    }

    /// <summary>Landmarks and the like that a freeway took away, whole or in part. No reason not to load the city: only "citycli check" tells.</summary>
    public readonly List<Mistake> Dropped = new();
    /// <summary>What stands by itself on the land, those beside a road with their place and turn.</summary>
    public readonly List<Land.Stand> Stands = new();
    public required Layout Land { get; init; }
    public IEnumerable<Layout> All => Hubs.Append(Land);
    public GroundMap Ground => _ground ??= new GroundMap(All.ToArray());
    GroundMap? _ground;

    /// <summary>Puts a hub as high as the land is there. The ground around it follows, and with that the rails of the roads which pass it.</summary>
    public void Raise(int hub)
    {
        if (Plan.Land?.Town(Plan.Hubs[hub].Name) is { } t) Hubs[hub].Rise = Plan.Hubs[hub].Rise = t.Z;
        foreach (var _ in LandRails.Lay(this, Hubs[hub].Bounds)) { }
    }

    public string ToText() => string.Join("\n", Hubs.Select((h, i) => $"######## hub {Plan.Hubs[i].Name}\n{h.ToText()}").Append($"######## freeways and land\n{Land.ToText()}"));
}
