using System.Globalization;

namespace CityGen;

/// <summary>One end of a freeway: the end of a hub's road that lies on the given side.</summary>
public sealed record FreewayEnd(Plan Hub, Road Road, int Side);
public sealed record FreewayPlan(string Name, string Title, FreewayEnd From, FreewayEnd To, IReadOnlyList<(double X, double Y)> Via, Written Line);

/// <summary>Layer 1 of the whole file: hubs, each with its own coordinates, and the freeways between them. A file without a hub line is one hub.</summary>
public sealed class RegionPlan
{
    public readonly List<Plan> Hubs = new();
    public readonly List<FreewayPlan> Freeways = new();
    public readonly List<Rect> Seas = new();
    /// <summary>The land that all of it lies on, or null where it is level.</summary>
    public Landscape? Land;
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
        foreach (var (w, n) in Lines(text))
        {
            if (w[0] is "hub" or "freeway" or "sea") region.Read(w, n, mistakes);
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
        return region;
    }

    static IEnumerable<(string[] Words, int Line)> Lines(string text) => text.Split('\n')
        .Select((raw, i) => (raw.Split('#')[0].Replace("->", " -> ").Replace(" = ", " ").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries), i + 1)).Where(l => l.Item1.Length > 0);

    /// <summary>All of it somewhere else.</summary>
    public void Move(double x, double y)
    {
        foreach (var h in Hubs) (h.X, h.Y) = (h.X + x, h.Y + y);
        for (int i = 0; i < Freeways.Count; i++) Freeways[i] = Freeways[i] with { Via = Freeways[i].Via.Select(p => (p.X + x, p.Y + y)).ToList() };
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
                else Bad($"write the end as {p[0]}.<main road>. Main roads of {p[0]}: {string.Join(", ", hub.Roads.Where(r => r.Class == "main").Select(r => r.Name))}");
                return null;
            }
            if (road.Class != "main") Bad($"a freeway begins at a main road, and {road.Name} is a {road.Class}");
            if (road.Course != null) Bad($"{road.Name} bends or runs at an angle, and a freeway can only join a road straight along x or y: let the last piece be a main road of its own that is straight, from where {road.Name} ends");
            else if (!(road.Vertical ? side is "north" or "south" : side is "east" or "west")) Bad($"{road.Name} has no {side} end, only {(road.Vertical ? "north and south" : "east and west")}");
            return new(hub, road, side is "north" or "east" ? 1 : -1);
        }
        switch (w[0])
        {
            case "hub":
                var plan = new Plan { Line = line, Name = w.Length > 1 ? w[1] : "" };
                if (w.Length < 5 || w[3] != "at") Bad("write it as: hub <name> <name on signs> at <x,y> [seed=n] [skyline=towers|hills]");
                else
                {
                    if (Hubs.Exists(h => h.Name == w[1])) Bad($"there are two hubs named '{w[1]}'");
                    plan.Title = w[2];
                    (plan.X, plan.Y) = Point(w[4]);
                    foreach (var o in w.Skip(5))
                    {
                        if (o.StartsWith("seed=")) plan.Salt = o + "/";
                        else if (o is "skyline=towers" or "skyline=hills") plan.Towers = o.EndsWith("towers");
                        else Bad($"'{o}' is not one of: seed=n, skyline=towers, skyline=hills");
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
                    if (end != null && Freeways.Find(f => f.From == end || f.To == end) is { } other) Bad($"freeway {other.Name} already begins at the {(end.Road.Vertical ? end.Side > 0 ? "north" : "south" : end.Side > 0 ? "east" : "west")} end of {end.Hub.Name}.{end.Road.Name}: use another end");
                var via = w[Math.Min(6, arrow)..arrow].Select(Point).ToList();
                if (ok) Freeways.Add(new(w[1], w[2], from!, to!, via, line));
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
    double End(double s) => Math.Min(s, Line.Length - s);

    public double Z(double s) => Over?.At(s).Z ?? 0;
    /// <summary>Half the road surface there.</summary>
    public double HalfAt(double s) => FreewayShape.Mix(FreewayShape.HalfAt(0), Half, End(s));
    public double RailAt(double s) => HalfAt(s) + FreewayShape.RailOff - FreewayShape.Half;
    /// <summary>The middle of a lane. Of a road with one lane, both are the same.</summary>
    public double Lane(int lane, double s) => Narrow ? FreewayShape.Mix(FreewayShape.Lane(lane, 0), Lanes == 1 ? Half / 2 : (lane + .5) * (Half - FreewayShape.Edge) / Lanes, End(s)) : FreewayShape.Lane(lane, End(s));
}

/// <summary>Layer 2 of everything: one layout for each hub, in world coordinates, and one for the freeways and the land around them.</summary>
public sealed class Region
{
    public required RegionPlan Plan { get; init; }
    public readonly List<Layout> Hubs = new();
    public readonly List<Freeway> Freeways = new();
    public required Layout Land { get; init; }
    public IEnumerable<Layout> All => Hubs.Append(Land);
    public GroundMap Ground => _ground ??= new GroundMap(All.ToArray());
    GroundMap? _ground;

    /// <summary>Puts a hub as high as the land is there.</summary>
    public void Raise(int hub)
    {
        if (Plan.Land?.Town(Plan.Hubs[hub].Name) is { } t) Hubs[hub].Rise = Plan.Hubs[hub].Rise = t.Z;
    }

    public string ToText() => string.Join("\n", Hubs.Select((h, i) => $"######## hub {Plan.Hubs[i].Name}\n{h.ToText()}").Append($"######## freeways and land\n{Land.ToText()}"));
}
