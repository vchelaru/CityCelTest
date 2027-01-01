namespace CityGen;

/// <summary>
/// How a town with a center line, or with an area that is only partly built, thins out: how much is built where, and what lies in the gaps.
/// Everything is drawn by where it is, so that an edit somewhere else changes nothing here. A town without these lines uses none of it.
/// </summary>
public sealed partial class CityBuilder
{
    readonly HashSet<string> _thinned;                                            // the sections with streets that a center or an area thins out
    bool Thins(Road r) => _thinned.Contains(r.Section);
    /// <summary>One of a section is for its own streets and for shared ones, as an area is.</summary>
    static bool Counts(CenterPlan c, string section) => section == "" || c.Line.Section == "" || c.Line.Section == section;
    sealed record Gap(Road Road, int Side, double A, double B, double Built, string Id, bool Garden = false);
    readonly List<Gap> _gaps = new();
    readonly List<(Road Road, int Side, double A, double B)> _rows = new();       // houses beside each other

    /// <summary>Whether its streets have houses only around the centers. A center of one section makes shared streets denser, and never empties them.</summary>
    bool Thinned(string section) => _plan.Centers.Exists(c => c.Line.Section == "" || c.Line.Section == section);

    /// <summary>A number from 0 to 1 that changes slowly over the land.</summary>
    double Lump(string what, double x, double y, double size)
    {
        double i = Math.Floor(x / size), j = Math.Floor(y / size), fx = x / size - i, fy = y / size - j;
        (fx, fy) = (fx * fx * (3 - 2 * fx), fy * fy * (3 - 2 * fy));
        double At(double a, double b) => Roll($"{what} {a},{b}").Unit("v");
        return (At(i, j) * (1 - fx) + At(i + 1, j) * fx) * (1 - fy) + (At(i, j + 1) * (1 - fx) + At(i + 1, j + 1) * fx) * fy;
    }

    /// <summary>From 1, where houses stand wall to wall, to 0, where none do. stretch: a place counts as this much farther from a center than it is.</summary>
    double Density(double x, double y, string section, double stretch = 1)
    {
        double built = Thinned(section) ? 0 : 1;
        if (built == 0)
        {
            double uneven = 1 + .5 * (Lump("spread", x, y, 130) - .5);
            foreach (var c in _plan.Centers.Where(c => Counts(c, section)))
            {
                double far = Math.Sqrt((x - c.X) * (x - c.X) + (y - c.Y) * (y - c.Y)) * uneven * stretch;
                built = Math.Max(built, Math.Pow(Math.Clamp((c.Reach - far) / (c.Reach - c.Dense), 0, 1), 1.3));
            }
        }
        return built * (_areas[section].Find(a => a.Land.Contains(x, y))?.Built ?? 1);
    }

    /// <summary>The same beside a road. A town grows along its wide roads first. crossings: and around its crossings.</summary>
    double Density(Road r, int side, double u, bool crossings = true)
    {
        var (x, y) = r.At(u, side * (r.Front + 1));
        double built = Density(x, y, r.Section, r.Rank switch { 0 => .75, 1 => 1, _ => 1.15 });
        if (!crossings) return built;
        // on a shared street, the street of a section counts only on the side where it is
        double near = _crossings[r].Where(c => c.Other.Section == "" || c.Other.Section == r.Section || Leaves(c, side)).Select(c => 1 - Math.Abs(u - c.U) / 45).Append(0).Max();
        return Math.Min(built * (1 + .8 * near), 1);
    }

    /// <summary>What may stand in an area where less is built: fewer high and narrow buildings, and houses among the shops.</summary>
    static Land[] Uses(Zone zone, double built)
    {
        if (built >= 1) return Uses(zone);
        built = Math.Max(built, .05);
        var uses = Uses(zone).Select(l => l with { Weight = l.Weight * Catalog.Kind(l.Type) switch { "zakkyo" or "apartment" or "office" => built < .45 ? 0 : built * built, "townhouse" => built, _ => 1 } }).ToList();
        if (zone.Type == "shopping") uses.AddRange(Houses.Where(l => Catalog.Kind(l.Type) != "apartment").Select(l => l with { Weight = l.Weight * (1 - built) }));
        double scale = Uses(zone).Sum(l => l.Weight) / uses.Sum(l => l.Weight);                 // so that rare means the same
        return uses.Select(l => l with { Weight = l.Weight * scale }).Where(l => l.Weight > .01).ToArray();
    }
    /// <summary>The same for all roads that thin out and for all others, and asked for each road and area and each row of lots.</summary>
    double Deepest(Road r, Zone zone)
    {
        bool thins = Thins(r);
        if (!_depths.TryGetValue((thins, zone), out double deep)) _depths[(thins, zone)] = deep = (thins ? Uses(zone, .5).Concat(Uses(zone)) : Uses(zone)).Max(l => l.Depth);
        return deep;
    }
    readonly Dictionary<(bool Thins, Zone Zone), double> _depths = new();

    /// <summary>The highest buildings stand in the middle.</summary>
    int Floors(int usual, Road r, int side, double u)
    {
        if (!Thinned(r.Section)) return usual;
        var (x, y) = r.At(u, side * r.Front);
        if (_plan.Highest is { } top)
        {
            double far = Math.Sqrt((x - top.X) * (x - top.X) + (y - top.Y) * (y - top.Y)), uneven = .6 + .6 * Roll($"high {r.Name}/{side}/{Whole(u)}").Unit("h");
            int most = (int)Math.Round(2 + (top.Floors - 2) * uneven * Math.Pow(Math.Clamp(1.1 - far / top.Reach, 0, 1), 1.8));
            // 6 and 8 would cost no draws, as all heights share a model (Tall.cs), but they would change the towns that are there
            return new[] { 2, 3, 4, 5, 7, 9 }.Last(f => f <= Math.Max(most, 2));
        }
        double high = _plan.Centers.Where(c => Counts(c, r.Section))
            .Select(c => 1.35 - .6 * Math.Sqrt((x - c.X) * (x - c.X) + (y - c.Y) * (y - c.Y)) / Math.Max(c.Dense, 1)).Append(0).Max();
        return Math.Clamp((int)Math.Round(2 + (usual - 2) * Math.Clamp(high, 0, 1.25)), 2, 9);
    }

    /// <summary>
    /// The lots that get a building. A side of a road is cut into uneven lengths, and each is built up or left open as a whole, so that some houses
    /// stand together and then comes a gap.
    /// </summary>
    List<Lot> Thinned(Road r, int side, List<Lot> lots, Measure along, string row)
    {
        const double length = 34;
        int Span(double u)
        {
            int k = (int)Math.Floor(u / length);
            return u < length * (k + .5 * Roll($"span {row}/{k}").Unit("from")) ? k - 1 : k;
        }
        var spans = lots.Select(l => Span(along.U(l.Middle))).ToArray();
        var built = lots.Select((l, i) => l.Order != null || Roll($"span {row}/{spans[i]}").Unit("built") < Density(r, side, along.U(l.Middle))).ToArray();
        // a gap no wider than a house would look like a missing one
        for (int i = 0; i < lots.Count;)
        {
            int to = i;
            while (to < lots.Count && !built[to]) to++;
            if (i > 0 && to > i && to < lots.Count && lots[to - 1].Start + lots[to - 1].Width - lots[i].Start < 13) Array.Fill(built, true, i, to - i);
            i = to + 1;
        }
        // and farther out, now and then a garden between two houses
        var garden = lots.Select((l, i) => built[i] && l.Order == null && l.Width > 7 && Roll($"garden {row}/{Whole(along.U(l.Start))}").Unit("here") < .6 * (.85 - Density(r, side, along.U(l.Middle)))).ToArray();
        for (int i = 1; i < lots.Count; i++) garden[i] &= !garden[i - 1];
        for (int i = 0; i < lots.Count; i++) built[i] &= !garden[i];
        for (int i = 0; i < lots.Count;)
        {
            int to = i + 1;
            while (to < lots.Count && built[to] == built[i] && !garden[to] && !garden[i] && (built[i] || spans[to] == spans[i])) to++;
            double a = along.U(lots[i].Start), b = along.U(lots[to - 1].Start + lots[to - 1].Width);
            if (!built[i]) _gaps.Add(new(r, side, a, b, Density(r, side, (a + b) / 2), garden[i] ? $"{row}/{Whole(a)} beside" : $"{row}/{spans[i]}", garden[i]));
            else _rows.Add((r, side, a, b));
            if (built[i] && r.Course != null) Paint(_layout.Add($"front {row}/{Whole(a)}"), r, "pave_sidewalk", a, b, side * r.Front, side * (r.Front + 2));
            i = to;
        }
        return lots.Where((_, i) => built[i]).ToList();
    }

    /// <summary>Where a side of a road has a sidewalk: along houses and landmarks and at crossings. Between fields grass goes up to the road.</summary>
    List<(double A, double B)> Sidewalks(Road r, int side)
    {
        double from = r.A - Reach(r, r.A, true), to = r.B + Reach(r, r.B, true);
        var paved = new List<(double A, double B)>();
        foreach (var (a, b) in _rows.Where(h => h.Road == r && h.Side == side).Select(h => (h.A - 5, h.B + 5))
            .Concat(_crossings[r].Select(c => (c.U - c.Edge - 5, c.U + c.Edge + 5)))
            .Concat(_plan.Landmarks.Where(m => m.Road == r && m.Side == side).Select(m => (m.At - 30, m.At + 30)))
            .Select(p => (Math.Max(p.Item1, from), Math.Min(p.Item2, to))).Order())
            if (paved.Count > 0 && a < paved[^1].B + 45) paved[^1] = (paved[^1].A, Math.Max(paved[^1].B, b));
            else paved.Add((a, b));
        return paved;
    }

    // ------------------------------------------------------------ what lies between the houses
    static bool Untouched(Nearby taken, Plot land, double margin) => !taken.Over(land.Around.Grow(margin)).Exists(t => t.Grow(margin).Overlaps(land));

    static readonly string[] Crops = { "field_rice", "field_rice", "field_green", "field_wheat", "field_soil" };

    IEnumerable<object?> FillGaps()
    {
        if (_gaps.Count == 0) yield break;
        var taken = new Nearby(Corridors().Concat(_taken), 0);
        void Take(Plot land) { _taken.Add(land); taken.Add(land); }
        foreach (var g in _gaps)
        {
            yield return null;
            var (r, side, dice) = (g.Road, g.Side, Roll($"gap {g.Id}"));
            double at = (g.A + g.B) / 2, half = (g.B - g.A) / 2, back = Back(r, side, at, half), roll = g.Garden ? .7 : dice.Unit("what");
            if (half < 3) continue;
            Plot Land(double x0, double x1, double y0, double y1) => Ground(r, side, at, at + Along(r, side) * x0, at + Along(r, side) * x1, r.Front + y0, r.Front + y1, back);
            // as deep as there is room
            double Room(params double[] deep) => deep.FirstOrDefault(d => Untouched(taken, Land(-half + 1, half - 1, 1, d), .5));
            Layout.Section New(string what) => _layout.Add($"{what} {g.Id}");
            void P(Layout.Section s, string name, double lx, double ly, int turn = 0, params string[] paint) => Put(s, r, side, at, r.Front + back, name, lx, ly, 0, turn, paint);

            if (g.Built < .12 && half > 11 && roll < .16 && Back(r, side, at, 11) < 1 && Room(20) > 0)
            {
                Farm(New("lot farm"));
                continue;
            }
            if (!g.Garden && g.Built < .02 && roll > .55) continue;                   // open land
            double deep = g.Garden ? Room(16, 11, 8) : g.Built > .5 ? Room(22, 16, 11) : Room(46, 36, 27, 20, 14);
            if (deep == 0) continue;
            if (roll < (g.Built > .5 ? .25 : .62))
            {
                var s = New("field");
                var land = Land(-half + 1, half - 1, 1.4, deep);
                s.Marks.Add(Mark.On(dice.Of("crop", Crops), land));
                Take(land);
                if (g.Built > .5) continue;
                // now and then something to look at on the way through the fields
                double extra = dice.Unit("extra"), x = (dice.Unit("extra x") - .5) * half;
                if (extra < .22) P(s, "scarecrow", x, 5 + 5 * dice.Unit("extra y"), dice.Below("extra turn", 60) - 30);
                else if (extra < .4) for (int i = 0; i < 2 + dice.Below("racks", 2); i++) P(s, "hasa", x * .5, 6 + i * 4.5);
                else if (extra < .5) P(s, "hokora", x, .1);
                else if (extra < .65) for (int i = 0; i < 5; i++) P(s, "pampas", x + (i - 2) * 1.5, .3 + .8 * dice.Unit($"grass {i}"), dice.Below($"grass turn {i}", 360));
            }
            else if (roll < .5 && half < 13 && deep > 11)
            {
                var s = New("parking");
                var land = Land(-half + .4, half - .4, -.05, 13);
                s.Marks.Add(Mark.On("pave_concrete", land));
                for (double x = -half + 2.2; x < half - 1.6; x += 2.8)
                    if (dice.Chance($"car {Whole(x * 10)}", .7)) P(s, "car", x, 9.6, 90, dice.Of($"color {Whole(x * 10)}", "teal", "yellow", "gray", "white", "blue", "green", "pink"));
                Take(land);
            }
            else if (roll < .85)
            {
                // a garden: low in front, one or two trees at the back
                var s = New("garden");
                for (int i = 0; i < half * 1.3; i++)
                    P(s, dice.Of($"plant {i}", "flowers_white_yellow", "flowers_pink_white", "flowers_yellow_orange", "shrub", "tuft"), (dice.Unit($"x {i}") * 2 - 1) * (half - 1.5), 2 + (deep - 4) * dice.Unit($"y {i}"), dice.Below($"turn {i}", 360));
                for (int i = 0; i < 1 + dice.Below("trees", 2); i++)
                    P(s, $"tree_{dice.Of($"seed {i}", 1, 2)}_7", (dice.Unit($"tx {i}") * 2 - 1) * (half - 2.5), deep - 2 - 3 * dice.Unit($"ty {i}"), 0, dice.Chance($"cherry {i}", .3) ? "blossom" : "leaf");
                if (deep > 10 && half > 4 && dice.Chance("vegetables", .5)) s.Marks.Add(Mark.On(dice.Of("bed", "field_soil", "field_green"), Land(-half + 1.8, half - 1.8, 4, 9)));
                Take(Land(-half + 1, half - 1, 1, deep));
            }
            else
            {
                var s = New("trees");
                for (int i = 0; i < half * .8; i++)
                    P(s, $"tree_{dice.Of($"seed {i}", 1, 2)}_{dice.Of($"size {i}", 7, 10, 10)}", (dice.Unit($"x {i}") * 2 - 1) * (half - 2), 3.5 + (deep - 6) * dice.Unit($"y {i}"), 0, "leaf");
                Take(Land(-half + 1, half - 1, 1, deep));
            }

            void Farm(Layout.Section s)
            {
                (s.On, s.Along) = ((r, side), (g.A, g.B));
                back = Back(r, side, at, 11);
                Farmstead(s, r, side, at, back, dice, false);
                Take(Land(-11, 11, 0, 20));
            }
        }
    }

    /// <summary>A farm: the house, a storehouse beside it and a shed, around a yard that is open to the road. at: its middle along the road. ordered: by a lot line, so it has all its parts.</summary>
    void Farmstead(Layout.Section s, Road r, int side, double at, double back, Dice dice, bool ordered)
    {
        Plot Land(double x0, double x1, double y0, double y1) => Ground(r, side, at, at + Along(r, side) * x0, at + Along(r, side) * x1, r.Front + y0, r.Front + y1, back);
        void P(string name, double lx, double ly, int turn = 0, params string[] paint) => Put(s, r, side, at, r.Front + back, name, lx, ly, 0, turn, paint);
        int k = dice.Chance("mirrored", .5) ? 1 : -1;
        Paint(s, r, "walk", at - 7, at + 7, 0, side * (r.Half + r.Walk));          // the way in
        s.Marks.Add(Mark.On("pave_sand", Land(-10.5, 10.5, -.05, 15)));
        P(dice.Of("house", "machiya_74", "house_86", "machiya_64"), -k * 4.6, 3.6, 0, dice.Of("wall", "wall_cream", "white", "wood"), dice.Of("roof", "roof_gray", "roof_brown", "roof_blue"));
        string[] walls = ["wall_cream", "white", "wood"], roofs = ["roof_gray", "roof_brown", "roof_blue"];
        if (_plan.Varied) _paintable.Add(new(s, s.Pieces[^1], new(walls, walls), new(roofs, roofs)));
        // a storehouse has no other colors
        var (hx, hy) = r.At(at, side * r.Front);
        if (ordered || !_plan.Varied || !_layout.Pieces.Any(p => p.Name == "kura" && Far(p.X, p.Y, hx, hy) < Apart + 8)) P("kura", k * 5.6, 3.4);
        P("shed", k * 5, 13.4);
        if (dice.Chance("truck", .6)) P("truck", k * 1.3, 2.2, 90);
        foreach (int i in new[] { -1, 1 }) P($"tree_{(i < 0 ? 1 : 2)}_14", i * 8.5, 17.5, 0, "leaf");
    }

    /// <summary>Fields on the open land behind the streets, in groups that lie the same way.</summary>
    IEnumerable<object?> PlaceFields()
    {
        var taken = new Nearby(Corridors().Concat(_taken), 0);
        foreach (var _ in PlaceYards(taken)) yield return null;
        var s = _layout.Add("fields");
        var woods = _areas[""].Where(a => a.Trees > 0).Select(a => a.Land).ToArray();
        const double group = 150;
        var land = _layout.Bounds.Grow(20);
        for (int j = (int)Math.Floor(land.Y0 / group); j * group < land.Y1; j++)
            for (int i = (int)Math.Floor(land.X0 / group); i * group < land.X1; i++)
            {
                yield return null;
                var dice = Roll($"fields {i},{j}");
                double turn = Math.Round(dice.Unit("turn") * 70 - 35), cx = (i + .3 + .4 * dice.Unit("x")) * group, cy = (j + .3 + .4 * dice.Unit("y")) * group;
                // rows of fields with paths between them, each row cut up in its own way
                double v = -group / 2;
                for (int row = 0; v < group / 2 - 14; row++)
                {
                    double deep = 18 + 16 * dice.Unit($"deep {row}"), u = -group / 2 + 14 * dice.Unit($"from {row}");
                    for (int k = 0; u < group / 2 - 16; k++)
                    {
                        double wide = 16 + 34 * dice.Unit($"wide {row} {k}");
                        var field = Plot.At(new(u, v, u + wide, v + deep), cx, cy, turn);
                        u += wide + 2.2;
                        var (x, y) = field.ToLand((field.Box.X0 + field.Box.X1) / 2, (field.Box.Y0 + field.Box.Y1) / 2);
                        if (Lump("fields", x, y, 210) < .45 || Density(x, y, "") > .5 || !Untouched(taken, field, 2) || Array.Exists(woods, w => w.Overlaps(field.Around))) continue;
                        s.Marks.Add(Mark.On(dice.Of($"crop {row} {k}", Crops), field));
                        _taken.Add(field);
                        taken.Add(field);
                    }
                    v += deep + 2.2;
                }
            }
    }

    /// <summary>What lies behind the rows where the town is dense, as it shows through gaps and from lanes: vegetable beds, gardens and sheds, set out along the closest street.</summary>
    IEnumerable<object?> PlaceYards(Nearby taken)
    {
        const double cell = 13;
        var s = _layout.Add("yards");
        var land = _layout.Bounds;
        for (int j = (int)Math.Floor(land.Y0 / cell); j * cell < land.Y1; j++)
        {
            yield return null;
            for (int i = (int)Math.Floor(land.X0 / cell); i * cell < land.X1; i++)
            {
                var dice = Roll($"yard {i},{j}");
                double x = (i + .35 + .3 * dice.Unit("x")) * cell, y = (j + .35 + .3 * dice.Unit("y")) * cell, far = 60, turn = 0;
                if (Density(x, y, "") <= .5) continue;
                foreach (var r in _plan.Roads)
                    if (r.Locate(x, y, out double u, out double off) && Math.Abs(off) < far)
                        (far, turn) = (Math.Abs(off), Facing(r, off > 0 ? 1 : -1, u));
                var yard = Plot.At(new(-5, -4, 5, 4), x, y, turn);
                if (far == 60 || !Untouched(taken, yard, .7)) continue;
                _taken.Add(yard);
                taken.Add(yard);
                void P(string name, double lx, double ly, int more = 0, params string[] paint) => s.Pieces.Add(yard.ToLand(lx, ly) is var (px, py) ? new(name, px, py, 0, (((int)turn + more) % 360 + 360) % 360, paint) : null!);
                double what = dice.Unit("what");
                if (what < .45) s.Marks.Add(Mark.On(dice.Of("bed", "field_soil", "field_green"), yard with { Box = new(-4.5, -3.5, what <= .2 ? 4.5 : -.5, 2) }));
                if (what is > .2 and < .7) P("shed", 2.2, -.5);
                else if (what >= .7) P($"tree_{dice.Of("seed", 1, 2)}_7", 3, 1.5, 0, dice.Chance("cherry", .3) ? "blossom" : "leaf");
                if (what >= .45) for (int k = 0; k < 4; k++) P(dice.Of($"plant {k}", "shrub", "shrub", "flowers_pink_white", "flowers_white_yellow", "tuft"), -4.3 + k * 1.3, -2.5 + 3 * dice.Unit($"at {k}"), dice.Below($"turn {k}", 360));
            }
        }
    }

    /// <summary>How likely a tree is: groves with open land between them, and some trees behind the houses. Few alone on open land: they are most of the triangles of such a town.</summary>
    double Wooded(double x, double y) => (Lump("groves", x, y, 85) > .64 ? .36 : .01 + .1 * Density(x, y, "")) * _plan.Centers.Select(c => c.Trees).DefaultIfEmpty(1).Min();
}
