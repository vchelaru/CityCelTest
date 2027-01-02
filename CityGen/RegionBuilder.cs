using static CityGen.FreewayShape;

namespace CityGen;

/// <summary>The cross-section of a freeway, in meters from its middle. Near a hub it narrows to the main road it joins.</summary>
public static class FreewayShape
{
    public const double Mouth = 10;                 // straight, as wide as the main road
    public const double Merge = 100;                // from there to the full width
    public const double BarrierFrom = 44;               // where the barrier in the middle begins
    public const double Half = 9.4, RailOff = 9.9;     // half the road surface; the rails stand just outside
    const double MainHalf = 6;

    /// <summary>0 at the end of a main road, 1 at full width.</summary>
    static double Open(double fromEnd) { double t = Math.Clamp(fromEnd / Merge, 0, 1); return t * t * (3 - 2 * t); }
    public const double Edge = .3;                     // from the line at the side of a road over the land to where its surface ends
    public static double Mix(double narrow, double wide, double fromEnd) => narrow + (wide - narrow) * Open(fromEnd);

    public static double HalfAt(double fromEnd) => Mix(MainHalf, Half, fromEnd);
    public static double RailAt(double fromEnd) => HalfAt(fromEnd) + RailOff - Half;
    public static double InnerLine(double fromEnd) => Mix(0, .8, fromEnd);
    public static double LaneLine(double fromEnd) => Mix(3, 4.4, fromEnd);
    public static double OuterLine(double fromEnd) => Mix(5.72, 8, fromEnd);
    /// <summary>The middle of a lane. 0: next to the barrier, 1: outside.</summary>
    public static double Lane(int lane, double fromEnd) => lane == 0 ? Mix(1.6, 2.6, fromEnd) : Mix(4.4, 6.2, fromEnd);
}

/// <summary>
/// Builds every hub as if it stood alone, moves it to its place, lays the freeways, clears what stood in their way,
/// and fills the land beside them.
/// </summary>
public sealed class RegionBuilder
{
    readonly RegionPlan _plan;
    readonly Region _region;

    readonly List<Mistake> _mistakes;

    public static Region Build(RegionPlan plan)
    {
        var mistakes = new List<Mistake>();
        var region = Build(plan, mistakes);
        return mistakes.Count == 0 ? region! : throw new PlanException(mistakes);
    }

    /// <summary>
    /// Builds what can be built, and adds what is wrong. Null when a road, an area or a hub line has a mistake already: then only the
    /// hubs without one are looked at, since the others would give false alarms.
    /// </summary>
    internal static Region? Build(RegionPlan plan, List<Mistake> mistakes) => Steps(plan, mistakes).LastOrDefault();

    /// <summary>The same in short steps, see Beside.</summary>
    internal static IEnumerable<Region?> Steps(RegionPlan plan, List<Mistake> mistakes)
    {
        if (plan.Hubs.Count == 0) { mistakes.Add(new(0, "there are no hubs and no roads")); yield break; }
        foreach (var h in plan.Hubs) if (h.Roads.Count == 0 && !h.Incomplete) { mistakes.Add(new(h.Line, $"{(h.Name == "" ? "the plan" : "the hub " + h.Name)} has no roads")); h.Incomplete = true; }
        if (plan.Hubs.TrueForAll(h => !h.Incomplete && plan.Placed(h)))
        {
            var hubs = new List<Layout>();
            if (!Beside.Alone)
                foreach (var (hub, wrong) in Beside.Each(plan.Hubs.Count, i => { var its = new List<Mistake>(); return (CityBuilder.Build(plan.Hubs[i], its).Moved(plan.Hubs[i].X, plan.Hubs[i].Y), its); }))
                {
                    hubs.Add(hub);
                    mistakes.AddRange(wrong);
                }
            else foreach (var h in plan.Hubs)
                foreach (var step in CityBuilder.Steps(h, mistakes))
                {
                    yield return null;
                    if (step != null) hubs.Add(step.Moved(h.X, h.Y));
                }
            var builder = new RegionBuilder(plan, mistakes, hubs);
            foreach (var _ in builder.Run()) yield return null;
            yield return builder._region;
            yield break;
        }
        foreach (var h in plan.Hubs) if (!h.Incomplete) CityBuilder.Build(h, mistakes);
        if (plan.Land != null) yield break;
        foreach (var f in plan.Freeways)
            if (plan.Placed(f.From.Hub) && plan.Placed(f.To.Hub) && LineOf(f) is var line && line.Tightest() is { Radius: < Bend } bend)
                mistakes.Add(new(f.Line, TooTight(f, line, bend) + ". Via points that work are listed here when the other mistakes are gone"));
    }

    RegionBuilder(RegionPlan plan, List<Mistake> mistakes, List<Layout> hubs)
    {
        (_plan, _mistakes) = (plan, mistakes);
        Rect all = new(hubs.Min(h => h.Bounds.X0), hubs.Min(h => h.Bounds.Y0), hubs.Max(h => h.Bounds.X1), hubs.Max(h => h.Bounds.Y1));
        _region = new Region { Plan = plan, Land = new Layout { Bounds = all } };
        _region.Hubs.AddRange(hubs);
        // the land leaves a town out in squares of one meter, and turned lots end anywhere between: a strip would stay open
        if (plan.Land != null)
            for (int i = 0; i < hubs.Count; i++)
                if (plan.Hubs[i].Roads.Exists(r => r.Course != null) && hubs[i].Bounds is var b) hubs[i].Bounds = new(Math.Floor(b.X0), Math.Floor(b.Y0), Math.Ceiling(b.X1), Math.Ceiling(b.Y1));
        for (int i = 0; i < hubs.Count; i++) _region.Raise(i);
    }

    /// <summary>In short steps.</summary>
    IEnumerable<object?> Run()
    {
        CheckHubs();
        CheckLand();
        if (_mistakes.Count > 0 && _plan.Land != null) yield break;
        // finding their ways takes long, and none needs another
        if (Beside.Alone) foreach (var f in _plan.Freeways) { Lay(f, Way(f)); yield return null; }
        else foreach (var (f, on) in _plan.Freeways.Zip(Beside.Each(_plan.Freeways.Count, i => Way(_plan.Freeways[i])))) Lay(f, on);
        foreach (var h in _region.Hubs) foreach (var w in h.Railways) w.Through = null;       // of a town that was built before
        foreach (var r in _plan.Rails)
        {
            if (_plan.Land == null) _mistakes.Add(new(r.Line, $"{r.Name} needs a land to run over, and there is no land.txt"));
            else if (LandRailway.Build(_region, r, _mistakes) is { } rail)
            {
                _region.Rails.Add(rail);
                foreach (var m in rail.Meets.Where(m => m.How == "under").ToArray()) Bridge(rail, m);
                rail.Times = RailTimes.Build(_region, rail, _mistakes);
                if (rail.Times is { } times)
                    foreach (var t in rail.Towns) if (_region.Hubs[t.Hub].Railways[0] is var way) way.Through = RailCrossings.Of(rail, times, t, way, _plan.Hubs[t.Hub].X, _plan.Hubs[t.Hub].Y);
            }
            yield return null;
        }
        // only now that no line changes a road any more
        foreach (var r in _region.Rails) r.Crossings.AddRange(RoadCrossing.Of(r));
        _plan.Land?.Pass(_region.Ways.ToArray());
        // only now, because that cuts the rivers deeper beside a road, too
        foreach (var _ in LandRails.Lay(_region)) yield return null;
        // those over the land found their way by themselves
        if (_plan.Land == null) foreach (var _ in CheckFreeways()) yield return null;
        for (int i = 0; i < _region.Hubs.Count; i++) foreach (var _ in Clear(i)) yield return null;
        foreach (var h in _region.Hubs) ClearRails(h);
        foreach (var r in _region.Rails) Join(r);
        // the railings run around what is paved
        if (_plan.Land != null && new LandGround(_region) is var ground) foreach (var h in _region.Hubs) { Trim(h, ground); yield return null; }
        for (int i = 0; i < _region.Hubs.Count; i++) { Close(i); yield return null; }
        foreach (var f in _region.Freeways) { Furnish(f); yield return null; }
        foreach (var r in _region.Rails)
            foreach (var c in r.Crossings) { c.Place(_region, r, _region.Land.Add($"level crossing {c.Meet.Road.Plan.Name}/{r.Plan.Name} at {c.Meet.S:0}")); yield return null; }
        if (_plan.Land != null)
        {
            foreach (var h in _region.Hubs) { Settle(h); yield return null; }
            foreach (var f in _region.Ways) { Pipes(f); yield return null; }
            foreach (var s in _plan.Land.Land.Stands)
            {
                if ((s.Road == "" ? s : AtRoad(s)) is not { } placed) continue;
                _region.Stands.Add(placed);
                Stand(placed.What, placed.At, placed.Turn);
                yield return null;
            }
        }
        else if (_plan.Freeways.Count > 0) foreach (var _ in PlaceLand()) yield return null;
        foreach (var l in _region.All) { SetOut(l); yield return null; }
    }

    LandGround? _ground;
    /// <summary>How high something stands on the land. Beside a road the land can be lower than it is without the road. Asked only once the roads have their rails.</summary>
    double Foot(double x, double y) => Math.Min(_plan.Land!.Land.Height(x, y) + GroundMap.Curb, (_ground ??= new(_region)).At(x, y).Z);

    /// <summary>Puts the loose things before their buildings, once those stand where they stay. Each on the ground at its own place.</summary>
    void SetOut(Layout layout)
    {
        foreach (var s in layout.Sections)
            for (int i = s.Pieces.Count - 1; i >= 0; i--)
            {
                var house = s.Pieces[i];
                if (!Catalog.IsBuilding(house.Name) && Catalog.Kind(house.Name) != "shop") continue;
                foreach (var t in Catalog.Before(house.Name))
                {
                    var (dx, dy) = Piece.Rotate(t.X, t.Y, house.Turn);
                    double x = house.X + dx, y = house.Y + dy;
                    bool open = _plan.Land != null && (layout == _region.Land || !layout.Bounds.Contains(x, y));
                    s.Pieces.Add(new Piece(t.Piece, x, y, 0, (house.Turn + t.Turn) % 360) { Base = open ? Foot(x, y) - layout.Rise : null });
                }
            }
    }

    // ------------------------------------------------------------ what can't be
    void CheckHubs()
    {
        for (int i = 0; i < _plan.Hubs.Count; i++)
            for (int j = 0; j < i; j++)
            {
                var (a, b) = (_region.Hubs[i].Bounds, _region.Hubs[j].Bounds);
                if (!a.Overlaps(b)) continue;
                double east = b.X1 - a.X0, west = a.X1 - b.X0, north = b.Y1 - a.Y0, south = a.Y1 - b.Y0, least = Math.Min(Math.Min(east, west), Math.Min(north, south));
                _mistakes.Add(new(_plan.Hubs[i].Line, $"{_plan.Hubs[i].Name} lies over {_plan.Hubs[j].Name}: move it {Math.Ceiling(least):0} m {(least == east ? "east" : least == west ? "west" : least == north ? "north" : "south")}"));
            }
    }

    /// <summary>Towns and roads of land.txt and those of the plan are the same.</summary>
    void CheckLand()
    {
        if (_plan.Land is not { } land)
        {
            foreach (var f in _plan.Freeways)
                foreach (var e in new[] { f.From, f.To }) if (e.Road.Class == "street") _mistakes.Add(new(f.Line, $"{e.Hub.Name}.{e.Road.Name} is a street, and without a land.txt a freeway begins at a main road"));
            return;
        }
        foreach (var h in _plan.Hubs)
            if (land.Town(h.Name) is not { } t) _mistakes.Add(new(h.Line, $"land.txt has no town {h.Name}"));
            else if (t.At != new Spot(h.X, h.Y)) _mistakes.Add(new(h.Line, $"{h.Name} is at {h.X},{h.Y} here and at {t.At} in land.txt"));
        foreach (var f in _plan.Freeways) if (!land.Land.Roads.Exists(r => r.Name == f.Name)) _mistakes.Add(new(f.Line, $"land.txt has no road {f.Name}"));
        else foreach (var e in new[] { f.From, f.To })
            if (e.Road.Class == "street" && land.Land.Roads.Find(r => r.Name == f.Name)!.Lanes > 1) _mistakes.Add(new(f.Line, $"{f.Name} has two lanes each way, and {e.Hub.Name}.{e.Road.Name} is a street: use a main road, or lanes=1 in land.txt"));
    }

    /// <summary>Where a road crosses a ravine on a bank, the water of the ravine goes through a pipe: its mouth on each side, near the foot of the bank.</summary>
    void Pipes(Freeway f)
    {
        const double step = 2, least = 2, far = 24, cover = .3;         // the bank is at least so high; so far from the road its foot is looked for; and so high it still lies there before the mouth
        var land = _plan.Land!.Land;
        var ground = new LandGround(_region);
        var pipes = _region.Land.Add($"pipes under {f.Plan.Name}");
        bool Ravine(double s) => f.Over!.Kind(s) == "" && f.Line.At(s) is var (x, y) && land.Ground(x, y, true) is var (z, water) && water > z && land.Shore(x, y) > 0 && !ground.InTown(x, y, 5);
        for (double from = 0; from < f.Line.Length; from += step)
        {
            if (!Ravine(from)) continue;
            double to = from;
            while (to + step < f.Line.Length && Ravine(to + step)) to += step;
            foreach (int side in new[] { -1, 1 })
                for (double off = f.Half + Landscape.Verge; off < far; off += .5)
                {
                    // the bottom of the ravine there, which can cross at an angle
                    var (z, s, x, y) = Enumerable.Range((int)from - 8, (int)(to - from) + 17).Where(s => s > 0 && s < f.Line.Length).Select(s => f.Line.At(s, side * off) is var (x, y) ? (ground.Natural(x, y).Z, s, x, y) : default).Min();
                    if (off == f.Half + Landscape.Verge && f.Z(s) - z < least) break;                                  // a ditch, no more
                    if (ground.At(x, y).Z - z > cover) continue;
                    var way = f.Line.Way(s);
                    // its back to the road
                    int turn = ((int)Math.Round(Math.Atan2(way.X * side, -way.Y * side) * 180 / Math.PI) + 90 + 360) % 360;
                    pipes.Pieces.Add(new Piece("culvert", x, y, 0, turn, []) { Base = z });
                    break;
                }
            from = to;
        }
    }

    /// <summary>What stands outside of a town stands on the land there.</summary>
    void Settle(Layout hub)
    {
        var land = _plan.Land!.Land;
        foreach (var s in hub.Sections)
        {
            s.Pieces.RemoveAll(p => Catalog.Kind(p.Name) == "hill" || !hub.Bounds.Contains(p.X, p.Y) && land.Shore(p.X, p.Y) < 5);
            for (int i = 0; i < s.Pieces.Count; i++)
                if (s.Pieces[i] is { Base: null } p && !hub.Bounds.Contains(p.X, p.Y)) s.Pieces[i] = p with { Base = Foot(p.X, p.Y) - hub.Rise };
        }
    }

    /// <summary>What a town lays flat on the ground ends where the land is no longer level with it.</summary>
    static void Trim(Layout hub, LandGround ground)
    {
        foreach (var s in hub.Sections)
            for (int i = s.Marks.Count - 1; i >= 0; i--)
            {
                var m = s.Marks[i];
                bool field = m.Kind.StartsWith("field_");
                if (!field && !m.Kind.StartsWith("pave_") || Lies(m.Plot, field)) continue;
                s.Marks.RemoveAt(i);
                // a lot is paved up to the edge of the town, and half a field is none
                var (a, b) = (m.Area, hub.Bounds);
                if (!field && m.Turned == null && a.Overlaps(b)) s.Marks.Insert(i, m with { Area = new(Math.Max(a.X0, b.X0), Math.Max(a.Y0, b.Y0), Math.Min(a.X1, b.X1), Math.Min(a.Y1, b.Y1)) });
            }

        // what is flat is drawn at the height of the town. Beyond the town's box the land falls away under it, or a road runs there
        bool Lies(Plot flat, bool field)
        {
            const double step = 3, most = .1;
            var r = flat.Box;
            int nx = (int)Math.Ceiling((r.X1 - r.X0) / step), ny = (int)Math.Ceiling((r.Y1 - r.Y0) / step);
            for (int i = 0; i <= nx; i++)
                for (int j = 0; j <= ny; j++)
                {
                    var (x, y) = flat.ToLand(r.X0 + (r.X1 - r.X0) * i / nx, r.Y0 + (r.Y1 - r.Y0) * j / ny);
                    bool outside = !hub.Bounds.Contains(x, y);
                    double z = hub.Rise;
                    if ((field || outside) && ground.Roadside(x, y, ref z).Beside < Landscape.Verge) return false;
                    if (outside && Math.Abs(ground.At(x, y).Z - hub.Rise - GroundMap.Curb) > most) return false;
                }
            return true;
        }
    }

    /// <summary>
    /// Beside its road, as close as its yard allows, and facing it. Inside a bend, or where another road comes near, it moves away until its yard is clear of all of them.
    /// Null when the road isn't there or ends before: "citycli check" tells.
    /// </summary>
    Land.Stand? AtRoad(Land.Stand s)
    {
        const double most = 40;
        Written line = new(s.Line, "land.txt");
        if (_region.Freeways.Find(f => f.Plan.Name == s.Road) is not { } road) { _region.Dropped.Add(new(line, $"the {s.What} can't stand on {s.Road}: no freeway line of the plan has that road")); return null; }
        if (s.S > road.Line.Length) { _region.Dropped.Add(new(line, FormattableString.Invariant($"the {s.What} can't stand on {s.Road} at {s.S:0.#}: that road is {Math.Floor(road.Line.Length)} m long"))); return null; }
        double room = Landscape.Verge + s.Yard, near = Math.Max(road.HalfAt(s.S), road.Half) + room;
        Spot Aside(double off) => road.Line.At(s.S, s.Side * off) is var (x, y) ? new(x, y) : default;
        double off = near;
        while (off < near + most && _region.Freeways.Exists(f => Aside(off) is var p && f.Line.Distance(p.X, p.Y, f.Half + room) < f.Half + room - .05)) off += .5;
        if (off >= near + most) off = near;                                              // no room on that side. Check tells when a part of it is on a road
        var way = road.Line.Way(s.S);
        return s with { At = Aside(off), Turn = ((int)Math.Round(Math.Atan2(-way.X * s.Side, way.Y * s.Side) * 180 / Math.PI) + 90 + 360) % 360 };
    }

    /// <summary>What stands by itself on the land, see "stands" in land.txt. Its front faces as a piece does: turn 0 to the south.</summary>
    void Stand(string what, Spot at, int turn)
    {
        var land = _plan.Land!.Land;
        var s = _region.Land.Add(FormattableString.Invariant($"{what} at {at.X:0},{at.Y:0}"));
        void P(string name, double x, double y, double wide, int more = 0, params string[] paint)
        {
            var (dx, dy) = Piece.Rotate(x, y, turn);
            var (px, py) = (at.X + dx, at.Y + dy);
            // on the lowest ground under it, and in the sea on the water: the rest of its foot is under it
            double low = new[] { (0.0, 0.0), (-wide, -wide), (wide, -wide), (-wide, wide), (wide, wide) }.Min(o => Foot(px + o.Item1, py + o.Item2));
            s.Pieces.Add(new Piece(name, px, py, 0, (turn + more + 360) % 360, paint) { Base = Math.Max(low, GroundMap.Curb - .8) });
        }
        switch (what)
        {
            case "farm":                                                                // as those along the streets of a town that thins out
                P("machiya_74", -4.6, -6, 4, 0, "wall_cream", "roof_gray");
                P("kura", 5.6, -6, 3);
                P("shed", 5, 5, 2);
                P("truck", 1, -9, 1, 90);
                foreach (int i in new[] { -1, 1 }) P($"tree_{(i < 0 ? 1 : 2)}_14", i * 9, 9, .5, 0, "leaf");
                break;
            case "grove":
                for (int i = 0; i < 18; i++) P($"tree_{1 + i % 2}_{(i % 5 == 4 ? 10 : 14)}", Math.Cos(i * 2.4) * 4.4 * Math.Sqrt(i), Math.Sin(i * 2.4) * 4.4 * Math.Sqrt(i), .5, i * 50, "leaf");
                break;
            case "shrine":                                                              // a small one, in a grove that is open in front
                P("torii", 0, -11, 1);
                P("hokora", 0, 0, .5);
                foreach (int i in new[] { -1, 1 }) P("lantern", i * 2.2, -4, .4);
                for (int i = 2; i < 22; i++)
                    if ((Math.Cos(i * 2.4) * 4.2 * Math.Sqrt(i), Math.Sin(i * 2.4) * 4.2 * Math.Sqrt(i)) is var (x, y) && (Math.Abs(x) > 5 || y > 3)) P($"tree_{1 + i % 2}_{(i % 5 == 4 ? 10 : 14)}", x, y, .5, i * 50, "leaf");
                break;
            case "tree": P("crown_camphor_1_12", 0, 0, .4); P("bench", 0, -3.4, .8); break;
            case "hamlet":                                                              // a few houses side by side, with a vending machine at the road
                P("machiya_74", -13, -2, 4, 0, "wall_cream", "roof_gray");
                P("house_86", 0, -1, 4, 0, "white", "roof_brown");
                P("machiya_64", 12, -3, 4, 0, "wood", "roof_blue");
                P("kura", -4, 11, 3);
                P("vending_red", 6.5, -3, .5);
                P("vending_blue", 7.7, -3, .5);
                P("truck", -7, -5, 1);
                foreach (int i in new[] { -1, 1 }) P($"tree_{(i < 0 ? 1 : 2)}_14", i * 10, 13, .5, 0, "leaf");
                break;
            case "torii": P("torii", 0, 0, 0); break;
            case "teahouse":                                                            // a rest on the way: benches in front, under a cherry
                P("hiraya", 0, -4, 3, 0, "wood", "roof_brown");
                foreach (int i in new[] { -1, 1 }) P("bench", i * 2.6, -6.5, .5);
                P("lantern", -5.2, -6, .4);
                P("tree_1_10", 7.5, -4, .5, 0, "blossom");
                P("vending_red", 4.8, -4, .5);
                break;
            case "wayside":                                                             // a shrine as small as a doll's house, right by the road
                P("hokora", 0, 0, .5);
                foreach (int i in new[] { -1, 1 }) P("lantern", i * 1.8, -1.8, .4);
                P("tree_2_14", 3.2, 3.2, .5, 0, "leaf");
                break;
            case "castle":                                                              // its stone base begins at the lowest ground under it
                s.Pieces.Add(new Piece("castle", at.X, at.Y, 0, turn, []) { Base = new[] { (-48, -38), (48, -38), (48, 38), (-48, 38) }.Min(o => land.Height(at.X + o.Item1, at.Y + o.Item2)) - 1 });
                break;
        }
    }

    const double Bend = 250;                                                      // the tightest radius a freeway may have

    static string TooTight(FreewayPlan f, Curve line, (double Radius, double S) bend) =>
        $"freeway {f.Name} bends too tightly near {line.At(bend.S).X:0},{line.At(bend.S).Y:0}: a radius of {bend.Radius:0} m, and it needs {Bend:0}";

    /// <summary>For a freeway with a bend that is too tight: via points that would do, if some are found.</summary>
    void CheckBend(Freeway f)
    {
        if (f.Line.Tightest() is not { Radius: < Bend } bend) return;
        var (a, aOut) = EndOf(f.Plan.From);
        var (b, bOut) = EndOf(f.Plan.To);
        bool Free(double x, double y, bool nearEnd)
        {
            for (int h = 0; h < _region.Hubs.Count; h++)
                if (!(nearEnd && (_plan.Hubs[h] == f.Plan.From.Hub || _plan.Hubs[h] == f.Plan.To.Hub)) && _region.Hubs[h].Bounds.Grow(12).Contains(x, y)) return false;
            return !_plan.Seas.Exists(s => s.Grow(12).Contains(x, y)) && !_region.Freeways.Exists(o => o != f && o.Line.Distance(x, y, 26) < 26);
        }
        string advice = "No via points were found that work between these two ends: put the hubs further apart, or use other ends";
        // the search looks only here and there along a line, so what it finds is measured the way every freeway is
        foreach (var via in ViaSearch.Find((a.X + aOut.X * Mouth, a.Y + aOut.Y * Mouth), aOut, (b.X + bOut.X * Mouth, b.Y + bOut.Y * Mouth), (-bOut.X, -bOut.Y), f.Plan.Via, Bend, Free))
        {
            var line = LineOf(f.Plan with { Via = via });
            if (line.Tightest().Radius < Bend || Hits(line, f).Any()) continue;
            advice = (via.Count == 0 ? "It works without via points" : $"These work: via {string.Join(' ', via.Select(p => FormattableString.Invariant($"{p.X:0},{p.Y:0}")))}")
                + $" (tightest bend {line.Tightest().Radius:0} m, {line.Length:0} m long)";
            break;
        }
        _mistakes.Add(new(f.Plan.Line, $"{TooTight(f.Plan, f.Line, bend)}. {advice}"));
    }

    IEnumerable<object?> CheckFreeways()
    {
        for (int i = 0; i < _region.Freeways.Count; i++)
        {
            var f = _region.Freeways[i];
            CheckBend(f);
            yield return null;
            // two that cross are told once, at the later one
            foreach (var h in Hits(f.Line, f).Where(h => h.Over == null || _region.Freeways.IndexOf(h.Over) < i).DistinctBy(h => h.What))
                _mistakes.Add(new(f.Plan.Line, $"freeway {f.Plan.Name} runs {h.What} near {h.X:0},{h.Y:0}: move its via points"));
            yield return null;
        }
    }

    /// <summary>What a line for this freeway runs through or over.</summary>
    IEnumerable<(string What, double X, double Y, Freeway? Over)> Hits(Curve line, Freeway f)
    {
        for (double t = 0; t <= line.Length; t += 10)
        {
            var (x, y) = line.At(t);
            double end = Math.Min(t, line.Length - t);
            for (int h = 0; h < _region.Hubs.Count; h++)
                if ((end > 60 || _plan.Hubs[h] != f.Plan.From.Hub && _plan.Hubs[h] != f.Plan.To.Hub) && _region.Hubs[h].Bounds.Contains(x, y)) yield return ($"through {_plan.Hubs[h].Name}", x, y, null);
            if (_plan.Seas.Exists(s => s.Contains(x, y))) yield return ("into the sea", x, y, null);
            foreach (var o in _region.Freeways) if (o != f && o.Line.Distance(x, y, 22) < 22) yield return ($"over freeway {o.Plan.Name}", x, y, o);
        }
    }

    // ------------------------------------------------------------ freeways
    static ((double X, double Y) At, (double X, double Y) Out) EndOf(FreewayEnd e) => e.Place() is var (_, _, at, way) ? (at, way) : default;

    static Curve LineOf(FreewayPlan f)
    {
        var (a, aOut) = EndOf(f.From);
        var (b, bOut) = EndOf(f.To);
        var points = new List<(double X, double Y)> { (a.X + aOut.X * Mouth, a.Y + aOut.Y * Mouth) };
        points.AddRange(f.Via);
        points.Add((b.X + bOut.X * Mouth, b.Y + bOut.Y * Mouth));
        return new Curve(points, aOut, (-bOut.X, -bOut.Y));
    }

    Freeway Way(FreewayPlan f)
    {
        var (a, aOut) = EndOf(f.From);
        var (b, bOut) = EndOf(f.To);
        var on = _plan.Land?.Lay(f, (a.X + aOut.X * Mouth, a.Y + aOut.Y * Mouth), aOut, (b.X + bOut.X * Mouth, b.Y + bOut.Y * Mouth), bOut) ?? new Freeway(f, LineOf(f));
        return on.Narrow ? on : on with { Openings = Openings.Find(on) };
    }

    void Lay(FreewayPlan f, Freeway on)
    {
        var line = on.Line;
        _region.Freeways.Add(on);

        var road = _region.Land.Add(LandRails.Section(f));
        foreach (var (e, s) in new[] { (f.From, 0), (f.To, line.Length) })
        {
            var (at, paved, end, way) = e.Place();
            double back = Math.Abs(at - paved);
            if (e.Road.Course != null) { Turned(e, s, end, way, back); continue; }
            var (px, py) = (-way.Y * e.Road.Half, way.X * e.Road.Half);
            var mouth = Rect.Of(end.X - way.X * back + px, end.Y - way.Y * back + py, end.X + way.X * Mouth - px, end.Y + way.Y * Mouth - py);
            _region.Mouths.Add(new(mouth, on, s, null));
            road.Marks.Add(new("road", mouth));
            if (e.Road.Class == "street")
            {
                road.Marks.Add(new("dash", Rect.Of(end.X + way.Y * -.07, end.Y + way.X * -.07, end.X + way.X * Mouth + way.Y * .07, end.Y + way.Y * Mouth + way.X * .07)));
                continue;
            }
            foreach (var u in new[] { -.09, -3.07, 2.93 })                         // the lines of the main road go on
                road.Marks.Add(new(u == -.09 ? "line" : "dash", Rect.Of(end.X + way.Y * u, end.Y + way.X * u, end.X + way.X * Mouth + way.Y * (u + (u == -.09 ? .18 : .14)), end.Y + way.Y * Mouth + way.X * (u + (u == -.09 ? .18 : .14)))));
        }
        // at a road that bends or runs at an angle: strips along the way out
        void Turned(FreewayEnd e, double s, (double X, double Y) end, (double X, double Y) way, double back)
        {
            const double over = .05;                                          // onto the road, whose own line is made of short pieces
            back += over;
            var ahead = new Curve([(end.X - way.X * back, end.Y - way.Y * back), (end.X + way.X * Mouth, end.Y + way.Y * Mouth)], way, way);
            _region.Mouths.Add(new(new(new(-back, -e.Road.Half, Mouth, e.Road.Half), end.X, end.Y, way.X, way.Y), on, s, ahead));
            void Strip(string kind, double from, double to, double right, double left) => road.Strips.Add(new(kind, ahead, back + from, back + to, right, left, right, left));
            Strip("road", -back, Mouth, -e.Road.Half, e.Road.Half);
            if (e.Road.Class == "street")
            {
                foreach (double from in new[] { 1.5, 6.5 }) Strip("line", from, from + 2, -.07, .07);
                return;
            }
            Strip("line", 0, Mouth, -.09, .09);                                // the lines of the main road go on
            foreach (int side in new[] { -1, 1 })
            {
                double edge = OuterLine(0) * side, lane = LaneLine(0) * side;
                Strip("line", 0, Mouth, edge - .06, edge + .06);
                foreach (double from in new[] { 1.5, 6.5 }) Strip("line", from, from + 2, lane - .07, lane + .07);
            }
        }
        if (on.Narrow) { LayNarrow(on, road); return; }
        double length = line.Length;
        double End(double t) => Math.Min(t, length - t);
        var cuts = new List<double>();
        for (double t = 0; t < Merge; t += 5) { cuts.Add(t); cuts.Add(length - t); }
        cuts.Add(Merge);
        cuts.Add(length - Merge);
        foreach (var (from, to) in on.Openings) { cuts.Add(from); cuts.Add(to); }
        cuts.Sort();
        for (int i = 0; i + 1 < cuts.Count; i++)
        {
            double s0 = cuts[i], s1 = cuts[i + 1], e0 = End(s0), e1 = End(s1);
            void Strip(string kind, Func<double, double> middle, int side, double half) =>
                road.Strips.Add(new(kind, line, s0, s1, side * middle(e0) - half, side * middle(e0) + half, side * middle(e1) - half, side * middle(e1) + half));
            road.Strips.Add(new("road", line, s0, s1, -HalfAt(e0), HalfAt(e0), -HalfAt(e1), HalfAt(e1)));
            foreach (int side in new[] { -1, 1 })
            {
                if (!on.Openings.Any(o => o.From == s0)) Strip("line", InnerLine, side, .09);
                Strip("line", OuterLine, side, .1);
                if (on.Over == null) road.Rails.Add(new("rail", line, s0, s1, side * RailAt(e0), side * RailAt(e1)));
            }
        }
        foreach (int side in new[] { -1, 1 })
            for (double t = 0; t + 6 <= length; t += 14)
                road.Strips.Add(new("line", line, t, t + 6, side * LaneLine(End(t)) - .08, side * LaneLine(End(t)) + .08, side * LaneLine(End(t + 6)) - .08, side * LaneLine(End(t + 6)) + .08));
        double begin = BarrierFrom;
        foreach (var (from, to) in on.Openings)
        {
            // its ends are round
            road.Rails.Add(new("barrier", line, begin, from - Rail.Thick, 0, 0));
            begin = to + Rail.Thick;
            // short dashes beside it, which a car may cross
            int n = (int)Math.Round((to - from) / 2);
            for (int i = 1; i < n; i += 2)
                foreach (int side in new[] { -1, 1 })
                    road.Strips.Add(new("line", line, from + (to - from) * i / n, from + (to - from) * (i + 1) / n, side * InnerLine(Merge) - .09, side * InnerLine(Merge) + .09, side * InnerLine(Merge) - .09, side * InnerLine(Merge) + .09));
        }
        road.Rails.Add(new("barrier", line, begin, length - BarrierFrom, 0, 0));
    }

    /// <summary>The surface and the paint of a road without a barrier.</summary>
    void LayNarrow(Freeway f, Layout.Section road)
    {
        var line = f.Line;
        double length = line.Length;
        int n = (int)Math.Ceiling(length / 100);
        var cuts = Enumerable.Range(0, 21).SelectMany(i => new[] { i * 5.0, length - i * 5 }).Concat(Enumerable.Range(1, n - 1).Select(i => 100 + (length - 200) * i / n)).Distinct().Order().ToArray();
        for (int i = 0; i + 1 < cuts.Length; i++)
        {
            double s0 = cuts[i], s1 = cuts[i + 1], h0 = f.HalfAt(s0), h1 = f.HalfAt(s1);
            if (s1 - s0 < .01) continue;
            road.Strips.Add(new("road", line, s0, s1, -h0, h0, -h1, h1));
            foreach (int side in new[] { -1, 1 }) road.Strips.Add(new("line", line, s0, s1, side * (h0 - Edge) - .09, side * (h0 - Edge) + .09, side * (h1 - Edge) - .09, side * (h1 - Edge) + .09));
            foreach (double at in f.Lanes == 1 ? new[] { 0.0 } : [-.17, .17]) road.Strips.Add(new("yellow", line, s0, s1, at - .08, at + .08, at - .08, at + .08));
        }
        if (f.Lanes > 1)
            foreach (int side in new[] { -1, 1 })
                for (double t = 0; t + 6 <= length; t += 14)
                {
                    double Line(double s) => side * Mix(LaneLine(0), (f.Half - Edge) / 2, Math.Min(s, length - s));
                    road.Strips.Add(new("line", line, t, t + 6, Line(t) - .08, Line(t) + .08, Line(t + 6) - .08, Line(t + 6) + .08));
                }
    }

    void Furnish(Freeway f)
    {
        var s = _region.Land.Add($"signs of {f.Plan.Name}");
        void Put(string name, double at, double off, int turn)
        {
            var (x, y) = f.Line.At(at, off);
            if (f.Over?.Kind(at) == "tunnel") return;
            s.Pieces.Add(new Piece(name, x, y, 0, (((int)Math.Round(f.Line.Degrees(at)) + turn) % 360 + 360) % 360) { Base = f.Over?.At(at).Z });
        }
        if (f.Narrow) return;
        foreach (double at in Openings.Lamps(f.Line.Length)) Put("lamp", at, 0, 0);
        // over the left side of each direction, facing the traffic: what comes next, first far out and then just before it
        foreach (int way in new[] { 1, -1 })
        {
            var hub = (way > 0 ? f.Plan.To : f.Plan.From).Hub;
            foreach (double left in Openings.Signs(f.Line.Length))
            {
                double at = way > 0 ? f.Line.Length - left : left;
                Put($"gantry_{hub.Title}_{hub.Name}_{left / 1000:0.0}".Replace(',', '.'), at, way * 5.1, way > 0 ? 270 : 90);
            }
        }
    }

    // ------------------------------------------------------------ making room
    /// <summary>Is a spot closer than margin to the surface of any freeway?</summary>
    bool InTheWay(double x, double y, double margin) => Taker(x, y, margin) != null;

    Freeway? Taker(double x, double y, double margin)
    {
        foreach (var m in _region.Mouths) if (m.Area.Grow(margin).Contains(x, y)) return m.On;
        foreach (var f in _region.Freeways)
            if (f.Line.Locate(x, y, out double s, out double off) && Math.Abs(off) < f.HalfAt(s) + margin) return f;
        return null;
    }

    bool InTheWay(Plot plot, double margin) => Taker(plot, margin) != null;

    Freeway? Taker(Plot plot, double margin)
    {
        var r = plot.Box;
        int nx = (int)Math.Ceiling((r.X1 - r.X0) / 3), ny = (int)Math.Ceiling((r.Y1 - r.Y0) / 3);
        for (int i = 0; i <= nx; i++)
            for (int j = 0; j <= ny; j++)
                if (plot.ToLand(r.X0 + (r.X1 - r.X0) * i / Math.Max(nx, 1), r.Y0 + (r.Y1 - r.Y0) * j / Math.Max(ny, 1)) is var (x, y) && Taker(x, y, margin) is { } f) return f;
        return null;
    }

    /// <summary>Takes out what stands on a freeway: whole lots, and everything else piece by piece. Nothing else in the hub changes.</summary>
    /// <summary>Takes away the trees and the far towers at the edge of a town where a railway over the land runs, as a road does. Anything else stays, and "citycli check" tells.</summary>
    void ClearRails(Layout hub)
    {
        foreach (var rail in _region.Rails)
        {
            if (!rail.Line.Around.Overlaps(hub.Bounds)) continue;
            foreach (var s in hub.Sections)
                s.Pieces.RemoveAll(p => (Catalog.Kind(p.Name) switch { "tree" or "crown" => 3, "tower" => 24, _ => 0 }) is var room and > 0 && rail.Line.Locate(p.X, p.Y, out double at, out double off) && Math.Abs(off) < rail.Aside(at) + Railway.Land + room
                    && rail.Over.Kind(at) != "tunnel" && !rail.Towns.Exists(t => at >= t.From && at <= t.To));
        }
    }

    /// <summary>A road over the land that a railway runs under gets a bridge there, as long as the cut for the rails is wide.</summary>
    void Bridge(RailLine rail, RailMeet meet)
    {
        const double steep = 1.5, spare = 2;                            // how a cut comes up beside a road (LandGround), and how much the bridge reaches past it
        int i = _region.Freeways.FindIndex(f => f.Line == meet.Road.Line);
        var road = _region.Freeways[i];
        double deep = Math.Max(road.Z(meet.At) - rail.Over.At(meet.S).Z, 0), sin = Math.Sin(meet.Angle * Math.PI / 180);
        // at a flat angle the two edges of the road meet the cut at other places than its middle
        double half = (rail.Bed.HalfAt(meet.S) + Landscape.Verge + deep / steep) / sin + road.HalfAt(meet.At) * Math.Sqrt(1 - sin * sin) / sin + spare;
        _region.Freeways[i] = road with { Over = road.Over!.Bridged(meet.At - half, meet.At + half) };
        foreach (var r in _region.Rails)
            for (int k = 0; k < r.Meets.Count; k++) if (r.Meets[k].Road.Line == road.Line) r.Meets[k] = r.Meets[k] with { Road = _region.Freeways[i] };
    }

    /// <summary>A town's own rails end before its edge. From there on the bed of the railway over the land goes on, on the town's ground.</summary>
    void Join(RailLine rail)
    {
        const double step = 5, over = .5;                               // a little past the town's edge, which the line can meet at an angle
        var open = _region.Open(rail);
        double at = 0;
        foreach (var (from, to) in open.Append((From: rail.Length, To: rail.Length)))
        {
            // what lies between two stretches outside is in a town, and the middle of it is that town's own track
            double a = at, b = from;
            at = to;
            if (b - a < .1) continue;
            var parts = new List<(double From, double To)>();
            foreach (var t in rail.Towns.Where(t => t.To > a && t.From < b)) { if (t.From > a) parts.Add((a, t.From)); a = Math.Max(a, t.To); }
            if (b > a) parts.Add((a, b));
            foreach (var (p0, p1) in parts.Where(p => p.To - p.From > .1))
            {
                double s0 = p0 > 0 && open.Exists(o => o.To == p0) ? p0 - over : p0, s1 = open.Exists(o => o.From == p1) ? p1 + over : p1;
                int hub = _region.Hubs.FindIndex(h => rail.Line.At((s0 + s1) / 2) is var (x, y) && h.Bounds.Contains(x, y));
                if (hub < 0) continue;
                int n = Math.Max((int)Math.Ceiling((s1 - s0) / step), 1);
                var line = new Curve(Enumerable.Range(0, n + 1).Select(i => rail.Line.At(s0 + (s1 - s0) * i / n)).ToArray(), rail.Line.Way(s0), rail.Line.Way(s1));
                double r0 = Railway.Half + rail.Aside(s0), r1 = Railway.Half + rail.Aside(s1);
                _region.Hubs[hub].Add(rail.Plan.Name).Strips.Add(new("ballast", line, 0, line.Length, -r0, r0, -r1, r1));
            }
        }
    }

    IEnumerable<object?> Clear(int hub)
    {
        var layout = _region.Hubs[hub];
        foreach (var s in layout.Sections)
            if (s.Land is { } land && Taker(land, .5) is { } road)
            {
                if (s.Landmark is { } m) _region.Dropped.Add(new(m.Line, $"{road.Plan.Name} runs through the land of the {m.Type}: move it along {m.Road.Name}"));
                // a lot with a building goes as a whole, below. One without loses its things one by one
                else if (s.Order is { } o && !s.Pieces.Exists(p => Catalog.IsBuilding(p.Name))) _region.Dropped.Add(new(o.Line, $"{road.Plan.Name} runs through the land of this {o.Type}: move it along {o.Road.Name}"));
            }
        layout.Sections.RemoveAll(s =>
        {
            bool gone = s.Title.StartsWith("lot ") && s.Pieces.Exists(p => Catalog.IsBuilding(p.Name) && InTheWay(p.ToPlot(Catalog.Footprint(p.Name)), 1.3));
            if (gone && s.Order is { } o) _mistakes.Add(new(o.Line, $"a freeway takes the land of this {o.Type}: move it further from the end of the main road"));
            return gone;
        });
        yield return null;
        bool Blocks(Piece p) => Catalog.Kind(p.Name) switch
        {
            "hill" => Elsewhere(p, hub, 62) || Along(p, 78),
            "tower" => Elsewhere(p, hub, 30) || Along(p, 34),
            "mountain" => _plan.Freeways.Count > 0,                               // stands behind everything, see CityGame
            "track" or "train" => false,
            _ => Catalog.Solids(p.Name) is { Length: > 0 } solids ? solids.Any(r => InTheWay(p.ToPlot(r), .5)) : InTheWay(p.X, p.Y, .8),
        };
        foreach (var s in layout.Sections)
        {
            if (s.Pieces.RemoveAll(Blocks) > 0 && s.Over is { } over) _region.Dropped.Add(new(over.Line, $"a freeway runs where this {over.Name} stands: move it further from the end of the road"));
            foreach (var m in _region.Mouths)
            {
                var room = m.Area.Grow(.5);
                for (int i = s.Marks.Count - 1; i >= 0; i--)
                {
                    var a = s.Marks[i];
                    // paving that is turned, or that a turned mouth runs over, is cut where it is drawn: what is left of it is no rectangle
                    if (a.Kind is "road" or "walk" || a.Turned != null || !room.Overlaps(a.Area) || !room.Straight && a.Kind is not ("line" or "dash")) continue;
                    s.Marks.RemoveAt(i);
                    s.Marks.InsertRange(i, (room.Straight ? Without(a.Area, room.Box) : Outside(a.Area, room)).Select(r => a with { Area = r }));
                }
                // paint of a road that bends across the end of the main road
                if (m.Of == s.Title) continue;
                for (int i = s.Strips.Count - 1; i >= 0; i--)
                {
                    var t = s.Strips[i];
                    if (t.Kind is "road" or "walk" or "pave_sidewalk") continue;                     // paving is cut where it is drawn
                    // far from the mouth, as nearly all are. On a bend paint beside the line can be longer than along it, but not twice as long
                    var (hx, hy) = t.Line.At((t.S0 + t.S1) / 2, (t.Right0 + t.Left0) / 2);
                    if (t.S1 - t.S0 > .01 && !room.Grow(t.S1 - t.S0 + 1).Contains(hx, hy)) continue;
                    var left = Outside(v => t.Line.At(v, (t.Right0 + t.Left0) / 2), t.S0, t.S1, room).ToList();
                    if (left.Count == 1 && left[0] == (t.S0, t.S1)) continue;
                    s.Strips.RemoveAt(i);
                    s.Strips.InsertRange(i, left.Select(l => t with { S0 = l.From, S1 = l.To }));
                }
            }
            yield return null;
        }
        bool Along(Piece p, double far) => _region.Freeways.Exists(f => f.Line.Distance(p.X, p.Y, far) < far);
        bool Elsewhere(Piece p, int home, double far) => _plan.Seas.Exists(s => s.Grow(far).Contains(p.X, p.Y)) || _region.Hubs.Where((h, i) => i != home).Any(h => h.Bounds.Grow(far + 10).Contains(p.X, p.Y));
    }

    /// <summary>Puts railings into the gaps where a car could leave the town, and takes away the trees that stand in them.</summary>
    void Close(int hub)
    {
        if (_plan.Open(_plan.Hubs[hub])) return;
        var layout = _region.Hubs[hub];
        var railings = TownEdge.Railings(_plan.Hubs[hub], layout, _region.Freeways, _region.Mouths.Select(m => m.Area)).SelectMany(Gates).ToList();
        layout.Fences.AddRange(railings);
        foreach (var s in layout.Sections)
            s.Pieces.RemoveAll(p => Catalog.Kind(p.Name) is "tree" or "crown" && railings.Exists(r =>
            {
                double dx = r.X1 - r.X0, dy = r.Y1 - r.Y0, t = Math.Clamp(((p.X - r.X0) * dx + (p.Y - r.Y0) * dy) / (dx * dx + dy * dy), 0, 1);
                double x = p.X - r.X0 - dx * t, y = p.Y - r.Y0 - dy * t;
                return x * x + y * y < .5 * .5;
            }));
    }

    /// <summary>What is left of a railing where a railway over the land runs through it.</summary>
    IEnumerable<Fence> Gates(Fence r)
    {
        const double step = .1, beside = .5;
        double length = Math.Sqrt((r.X1 - r.X0) * (r.X1 - r.X0) + (r.Y1 - r.Y0) * (r.Y1 - r.Y0));
        int n = Math.Max((int)Math.Ceiling(length / step), 1);
        (double X, double Y) At(int i) => (r.X0 + (r.X1 - r.X0) * i / n, r.Y0 + (r.Y1 - r.Y0) * i / n);
        bool On(int i) => At(i) is var (x, y) && _region.Rails.Exists(l => l.Line.Locate(x, y, out double s, out double off) && Math.Abs(off) < l.Bed.HalfAt(s) + beside && l.Over.Kind(s) != "tunnel");
        for (int i = 0; i <= n; i++)
        {
            if (On(i)) continue;
            int from = i;
            while (i < n && !On(i + 1)) i++;
            if (from == 0 && i == n) yield return r;
            else if ((i - from) * length / n > .5) yield return r with { X0 = At(from).X, Y0 = At(from).Y, X1 = At(i).X, Y1 = At(i).Y };
        }
    }

    /// <summary>What is left of a line of paint outside of a turned rectangle.</summary>
    static IEnumerable<Rect> Outside(Rect a, Plot room)
    {
        bool x = a.X1 - a.X0 > a.Y1 - a.Y0;
        return Outside(v => x ? (v, (a.Y0 + a.Y1) / 2) : ((a.X0 + a.X1) / 2, v), x ? a.X0 : a.Y0, x ? a.X1 : a.Y1, room).Select(l => x ? a with { X0 = l.From, X1 = l.To } : a with { Y0 = l.From, Y1 = l.To });
    }

    static IEnumerable<(double From, double To)> Outside(Func<double, (double X, double Y)> at, double from, double to, Plot room)
    {
        const double step = .1;
        int n = (int)Math.Ceiling((to - from) / step);
        double begin = from;
        for (int i = 0; i <= n; i++)
        {
            double v = i == n ? to : from + i * step;
            var (x, y) = at(v);
            if (!room.Contains(x, y)) continue;
            if (v - step - begin > .01) yield return (begin, v - step);
            begin = v + step;
        }
        if (to - begin > .01) yield return (begin, to);
    }

    /// <summary>What is left of a when b is cut out of it.</summary>
    public static IEnumerable<Rect> Without(Rect a, Rect b)
    {
        if (!a.Overlaps(b)) return new[] { a };
        double x0 = Math.Max(a.X0, b.X0), x1 = Math.Min(a.X1, b.X1);
        return new Rect[] { new(a.X0, a.Y0, x0, a.Y1), new(x1, a.Y0, a.X1, a.Y1), new(x0, a.Y0, x1, Math.Max(b.Y0, a.Y0)), new(x0, Math.Min(b.Y1, a.Y1), x1, a.Y1) }
            .Where(r => r.X1 - r.X0 > .01 && r.Y1 - r.Y0 > .01);
    }

    // ------------------------------------------------------------ the land beside the freeways
    IEnumerable<object?> PlaceLand()
    {
        const double tile = 48;
        var land = _region.Land;
        double Near(double x, double y, double most) => _region.Freeways.Min(f => f.Line.Distance(x, y, most));
        bool Sea(double x, double y, double margin) => _plan.Seas.Exists(s => s.Grow(margin).Contains(x, y));
        bool Hub(double x, double y, double margin) => _region.Hubs.Exists(h => h.Bounds.Grow(margin).Contains(x, y));
        var all = land.Bounds;
        foreach (var f in _region.Freeways)
            for (double t = 0; t < f.Line.Length; t += 20)
            {
                var (x, y) = f.Line.At(t);
                all = new(Math.Min(all.X0, x), Math.Min(all.Y0, y), Math.Max(all.X1, x), Math.Max(all.Y1, y));
            }
        yield return null;

        // ---- the shore: sand, and strokes of light on the water
        foreach (var sea in _plan.Seas)
        {
            var s = land.Add("shore");
            var near = all.Grow(500);
            foreach (var r in Without(sea.Grow(14), sea))
            {
                var beach = new Rect(Math.Max(r.X0, near.X0), Math.Max(r.Y0, near.Y0), Math.Min(r.X1, near.X1), Math.Min(r.Y1, near.Y1));
                if (beach.X1 <= beach.X0 || beach.Y1 <= beach.Y0) continue;
                var parts = new List<Rect> { beach };
                foreach (var h in _region.Hubs) parts = parts.SelectMany(p => Without(p, h.Bounds.Grow(14))).ToList();
                s.Marks.AddRange(parts.Select(p => new Mark("pave_sand", p)));
            }
            for (int j = (int)Math.Floor(near.Y0 / 14); j * 14 < near.Y1; j++)
            {
                yield return null;
                for (int i = 0; i < 22; i++)
                {
                    var dice = new Dice($"wave {i},{j}");
                    double x = sea.X0 + 6 + i * i * 1.6 + 16 * dice.Unit("x"), y = j * 14 + 12 * dice.Unit("y"), length = 3 + 6 * dice.Unit("l") + i * .5;
                    if (dice.Chance("here", .5) && sea.Contains(x + 1, y) && sea.Contains(x, y + length)) s.Marks.Add(new("wave", new(x, y, x + .22 + i * .03, y + length)));
                }
            }
        }

        // ---- hills, not far off
        var hills = new List<(double X, double Y, double Z)>();
        var section = land.Add("hills");
        var wide = all.Grow(430);
        foreach (var h in _region.Hubs.SelectMany(h => h.Pieces).Where(p => p.Name == "hill")) hills.Add((h.X, h.Y, h.Z));
        for (int j = (int)Math.Floor(wide.Y0 / 110); j * 110 <= wide.Y1; j++)
        {
            yield return null;
            for (int i = (int)Math.Floor(wide.X0 / 110); i * 110 <= wide.X1; i++)
            {
                var dice = new Dice($"land hill {i},{j}");
                double x = i * 110 + 60 * dice.Unit("x"), y = j * 110 + 60 * dice.Unit("y"), z = -5 * dice.Unit("z"), d = Near(x, y, 450);
                if (d is < 95 or > 430 || !dice.Chance("here", d > 250 ? .8 : .42) || Sea(x, y, 75) || Hub(x, y, 85) || hills.Exists(h => Math.Abs(h.X - x) < 60 && Math.Abs(h.Y - y) < 60)) continue;
                hills.Add((x, y, z));
                section.Pieces.Add(new("hill", x, y, z, dice.Below("turn", 12) * 30));
                for (int k = 0; k < 5; k++)
                {
                    double a = 6.28 * dice.Unit($"a {k}"), r = 8 + 34 * dice.Unit($"r {k}");
                    section.Pieces.Add(new($"grove_{1 + dice.Below($"g {k}", 3)}", x + Math.Cos(a) * r, y + Math.Sin(a) * r, z - 15 + 29.4 * Math.Sqrt(1 - r * r / 4900) - .6, dice.Below($"t {k}", 12) * 30));
                }
            }
        }

        // ---- fields, woods and hamlets, tile by tile
        for (int j = (int)Math.Floor(wide.Y0 / tile); j * tile <= wide.Y1; j++)
            for (int i = (int)Math.Floor(wide.X0 / tile); i * tile <= wide.X1; i++)
            {
                if (i % 4 == 0) yield return null;
                double cx = (i + .5) * tile, cy = (j + .5) * tile, d = Near(cx, cy, 330);
                if (d > 300 || Sea(cx, cy, 30) || hills.Exists(h => (h.X - cx) * (h.X - cx) + (h.Y - cy) * (h.Y - cy) < 72 * 72)) continue;
                var dice = new Dice($"land {i},{j}");
                double use = new Dice($"country {i >> 1},{j >> 1}").Unit("use");
                var s = land.Add($"land {i},{j}");
                bool hub = Hub(cx, cy, 42);
                bool Free(Rect r, double margin) => !InTheWay(r, margin) && !_region.Hubs.Exists(h => h.Bounds.Grow(14).Overlaps(r));
                if (use < .5 && !hub)
                {
                    // four fields with paths between them
                    foreach (int a in new[] { 0, 1 })
                        foreach (int b in new[] { 0, 1 })
                        {
                            var field = new Rect(i * tile + 1.5 + a * 24, j * tile + 1.5 + b * 24, i * tile + 22.5 + a * 24, j * tile + 22.5 + b * 24);
                            if (Free(field, 3)) s.Marks.Add(new($"field_{dice.Of($"kind {a}{b}", "rice", "rice", "wheat", "soil", "green")}", field));
                        }
                    if (dice.Chance("tree", .5)) Tree(cx, cy, "tree");
                }
                else if (use < .72 && !hub)
                {
                    // a hamlet: two or three houses around a yard
                    foreach (int a in new[] { -1, 1 })
                    {
                        double x = cx + a * 9, y = cy + 6 * dice.Unit($"y {a}");
                        string house = dice.Of($"house {a}", "house_74", "house_86", "machiya_64", "kura");
                        var p = new Piece(house, x, y, 0, dice.Chance($"turn {a}", .5) ? 0 : 180, dice.Of($"wall {a}", "wall_cream", "white", "wall_mint", "wall_pink"), dice.Of($"roof {a}", "roof_blue", "roof_brown", "roof_gray"));
                        if (Free(p.ToWorld(Catalog.Footprint(house)), 6)) s.Pieces.Add(house == "kura" ? p with { Paint = Array.Empty<string>() } : p);
                    }
                    for (int k = 0; k < 5; k++) Tree(cx - 21 + 42 * dice.Unit($"tx {k}"), cy + (k % 2 == 0 ? -17 : 17) + 4 * dice.Unit($"ty {k}"), $"garden {k}");
                }
                else
                    for (int k = 0; k < (use < .86 ? 9 : 4); k++)
                    {
                        double x = i * tile + 6 + k % 3 * 16 + 6 * dice.Unit($"gx {k}"), y = j * tile + 6 + k / 3 * 16 + 6 * dice.Unit($"gy {k}");
                        if (Free(new(x - 6, y - 6, x + 6, y + 6), 2)) s.Pieces.Add(new($"grove_{1 + dice.Below($"g {k}", 3)}", x, y, 0, dice.Below($"t {k}", 12) * 30));
                    }

                void Tree(double x, double y, string what)
                {
                    if (Free(new(x - 1.5, y - 1.5, x + 1.5, y + 1.5), 1.5)) s.Pieces.Add(new($"tree_{dice.Of(what + " seed", 1, 2)}_{dice.Of(what + " size", 10, 14)}", x, y, 0, dice.Below(what + " turn", 4) * 90, dice.Chance(what + " cherry", .25) ? "blossom" : "leaf"));
                }
            }

        // ---- bushes behind the rails, so that something always goes by
        foreach (var f in _region.Freeways)
        {
            var s = land.Add($"bushes along {f.Plan.Name}");
            for (int side = -1; side <= 1; side += 2)
                for (double t = 60; t < f.Line.Length - 60; t += 9)
                {
                    if ((int)t % 10 == 0) yield return null;
                    var dice = new Dice($"bush {f.Plan.Name} {side} {t:0}");
                    if (!dice.Chance("here", new Dice($"hedge {f.Plan.Name} {side} {(int)t / 90}").Chance("here", .45) ? .85 : .12)) continue;
                    var (x, y) = f.Line.At(t, side * (RailOff + 3.4 + 1.6 * dice.Unit("off")));
                    if (!Hub(x, y, 14) && !Sea(x, y, 4) && !InTheWay(x, y, 2)) s.Pieces.Add(new($"tree_{dice.Of("seed", 1, 2)}_{dice.Of("size", 7, 10)}", x, y, 0, dice.Below("turn", 4) * 90, dice.Chance("cherry", .3) ? "blossom" : "leaf"));
                }
        }
    }
}
