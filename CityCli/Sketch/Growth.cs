using CityGen;
using static CityCli.Sketch.Geometry;
using Point = (double X, double Y);

namespace CityCli.Sketch;

/// <summary>
/// Grows the streets of one town. First the roads that arrive: two pairs of them lead through the middle of a big city as avenues, one through any other town, and the rest join them close to the middle.
/// A street around ties them together near the edge. They cut the land into large pieces: those are its quarters, each with an age and an angle of its own. Then every piece is cut
/// in two by a street from one side to another, and the parts again, until the blocks are as small as that quarter has them. So each street ends at two others, most of them in a T.
/// </summary>
sealed partial class Growth
{
    /// <summary>
    /// Axis: its angle. Block: how large its blocks are, in m². Grid: how much its streets keep to the axis. Kink: m to the side at a corner. Across: how often a street goes on over another one.
    /// First and Last: the kinds of its long and its short streets. Ends: how many of its larger blocks a street leads into that ends there.
    /// </summary>
    sealed record Quarter(string Sort, double Axis, double Block, double Grid, double Kink, double Across, string First, string Last, double Ends = 0);
    /// <summary>A place on the edge of a piece of land.</summary>
    readonly record struct Rim(double X, double Y, Street Street, double U) { public Point P => (X, Y); }
    sealed record Piece(List<Rim> Rims, double Area);
    /// <summary>Where a new street meets one that is there: V on that one, and U on its own.</summary>
    readonly record struct Join(Street On, double V, double U);

    static readonly string[] Names = "Aoi Asahi Azuma Bancho Benten Bizen Chaya Daiku Ebisu Edo Fuji Fukagawa Funaba Gion Hachiman Hagi Hama Hanazono Hashiba Higuchi Hikari Hinode Hiyoshi Hon Ichibancho Ikeda Inari Ishibashi Iwai Izumi Izutsu Jizo Kaede Kagiya Kaji Kamiya Kana Kashiwa Kasuga Kawabata Kawara Kiku Kinoshita Kitano Kobiki Kogane Komeya Koyama Kuwa Kyobashi Maruta Masago Matsuba Matsuya Midori Minato Miyuki Momiji Mori Motomachi Murasaki Nagai Naka Nando Naniwa Nishiki Nunoya Ogawa Okachi Omiya Ota Otowa Renge Sakae Sakura Sanno Sarugaku Sasaya Shimizu Shinmei Shiro Sugi Sumiyoshi Suwa Suzuki Taiko Takara Takeya Tamachi Tenma Teppo Tokiwa Tomoe Tsukiji Uchide Ume Uo Wakaba Yagi Yamabuki Yanagi Yaoya Yayoi Yoko Yoshino Zaimoku".Split(' ');
    static readonly string[] AvenueNames = ["Showa_dori", "Chuo_dori", "Meiji_dori"];

    readonly Brief _brief;
    readonly Random _dice;
    Queue<string> _names = new();
    readonly Point _middle;
    bool City => _brief.Kind is "city" or "grown";
    public readonly List<Street> Streets = new();

    /// <summary>One try, or null when it leaves a side of the town open or a hole in it, or its numbers are none of a real town. The same seed and number give the same plan.</summary>
    /// <summary>wrong: for a grown city, why there is none.</summary>
    public static Growth? Try(Brief brief, int seed, int number, out string wrong)
    {
        var g = new Growth(brief, seed * 1000 + number);
        bool done = g.Grow();
        wrong = g._wrong;
        return done ? g : null;
    }

    Growth(Brief brief, int seed)
    {
        (_brief, _dice) = (brief, new Random(seed));
        var b = brief.Box;
        _middle = brief.Places.Count > 0 ? brief.Places[0].At : ((b.X0 + b.X1) / 2 + Some(.12) * (b.X1 - b.X0), (b.Y0 + b.Y1) / 2 + Some(.12) * (b.Y1 - b.Y0));
    }

    bool Grow()
    {
        NewNames();
        if (_brief.Kind == "grown") return Ages();
        if (FirstRoads() is not { } through) return false;
        int t = 0;
        while (!Around()) if (++t == 16) return false;
        for (int i = 0; i < through.Count; i++) if (!Avenue(through[i], i)) return false;
        // the roads took half of the time, so they get a few fillings
        var roads = Streets.ConvertAll(s => (Street: s, s.Class, Meets: s.Meets.ToArray()));
        for (int k = 0; k < 4; k++)
        {
            Streets.Clear();
            foreach (var (s, type, meets) in roads)
            {
                Streets.Add(s);
                s.Class = type;
                s.Meets.Clear();
                s.Meets.AddRange(meets);
            }
            if (!Fill()) continue;
            Fray();
            if (Real()) return true;
        }
        return false;
    }

    /// <summary>A large town needs more than there are: then there is an eastern one and so on.</summary>
    void NewNames() => _names = new(new[] { "", "Higashi_", "Nishi_", "Kita_", "Minami_" }.SelectMany(part => Names.OrderBy(_ => _dice.Next()).Select(n => part + n)).Except(_brief.Arrivals.Select(a => a.Name).Concat(Streets.Select(s => s.Name))));

    /// <summary>Whether its numbers are like those of real districts, see WORLD-NOTES.md.</summary>
    bool Real()
    {
        var shape = TownShape.Of(RegionPlan.Parse($"hub A A at 0,0\n{Lines()}\n").Hubs[0]);
        return shape.Grid >= .2 && shape.Grid <= shape.MostGrid && shape.Straight <= TownShape.Limits.Straight && shape.Longest!.Long <= TownShape.Limits.Longest && shape.Forks is >= TownShape.Limits.Forks and < .755;
    }

    /// <summary>As lines of city.txt.</summary>
    public string Lines() => string.Join("\n", Streets.GroupBy(s => s.Quarter).OrderBy(q => q.Key != "").Select(q => $"# {(q.Key == "" ? "the roads that arrive, the street around, and those between the quarters" : q.Key)}\n{string.Join("\n", q.Select(s => s.Text))}").Concat(_brief.Also));

    /// <summary>From -most to most.</summary>
    double Some(double most) => (_dice.NextDouble() * 2 - 1) * most;
    double From(double least, double most) => least + _dice.NextDouble() * (most - least);
    bool Chance(double p) => _dice.NextDouble() < p;
    string Name() => _names.Dequeue();
    const double View = TownShape.Limits.Run - 5;               // m that a driver may look along a street

    /// <summary>m that have to lie between two crossings on a street, where one of this kind joins it: 60 between traffic lights.</summary>
    static double Gap(string on, string type) => on is "avenue" or "main" ? type is "avenue" or "main" or "street" ? 62 : 36 : on == "street" ? 34 : 28;

    bool Crosses(Street s)
    {
        if (_brief.Kind == "grown" && Blocked(s)) return true;
        for (int k = 1; k < s.Line.Length; k++) if (Cut((s.Line[k - 1].X, s.Line[k - 1].Y), (s.Line[k].X, s.Line[k].Y))) return true;
        return false;
    }

    /// <summary>Whether a river or a slope lies between two places.</summary>
    bool Cut(Point p, Point q)
    {
        foreach (var (_, line) in _brief.Barriers)
            for (int i = 1; i < line.Count; i++)
                if (Side(line[i - 1], line[i], p) != Side(line[i - 1], line[i], q) && Side(p, q, line[i - 1]) != Side(p, q, line[i])) return true;
        return false;
        static bool Side(Point a, Point b, Point p) => (b.X - a.X) * (p.Y - a.Y) - (b.Y - a.Y) * (p.X - a.X) > 0;
    }

    void Add(Street s, params Join[] joins)
    {
        Streets.Add(s);
        foreach (var j in joins)
        {
            var way = j.U < 1 ? s.Start : j.U > s.Length - 1 ? (-s.End.X, -s.End.Y) : default;
            j.On.Meets.Add((j.V, s, way));
            bool ends = j.V < 1 || j.V > j.On.Length - 1;
            s.Meets.Add((j.U, j.On, !ends ? default : j.V < 1 ? j.On.Start : (-j.On.End.X, -j.On.End.Y)));
        }
    }

    /// <summary>A wide road through some points: straight pieces with a bend to the side between them, so that no view along it is long. Of several that fit, the one with the gentlest bends.</summary>
    Street? Long(string name, string type, IReadOnlyList<Point> keys, Func<Street, bool> fits, int tries = 150)
    {
        Street? best = null;
        for (int t = 0, found = 0; t < tries && found < 12; t++)
        {
            double wide = type == "main" ? 62 : 32, side = Chance(.5) ? 1 : -1;
            var p = new List<Point> { keys[0] };
            for (int i = 1; i < keys.Count; i++)
            {
                var (a, b) = (keys[i - 1], keys[i]);
                int n = Math.Max((int)Math.Round(Far(a, b) / From(150, 235)), 1);
                for (int k = 1; k < n; k++) p.Add(Go(Go(a, To(a, b), Far(a, b) * (k + Some(.2)) / n), Left(To(a, b)), (side = Chance(.5) ? -side : side) * From(.35, 1) * wide));
                p.Add(b);
            }
            if (Street.Straight(name, type, p) is not { } s || !fits(s) || TownShape.Sees(s.Seen, View)) continue;
            found++;
            // the fewest bends, and then the gentlest
            if (best == null || s.Points.Count + s.Turns < best.Points.Count + best.Turns) best = s;
        }
        return best;
    }

    /// <summary>Whether it keeps away from all roads there are, except where it joins them, and meets those squarely enough.</summary>
    bool Free(Street s, double room, params Join[] joins) => Apart(s, room, 58, joins);
    string _close = "";                                         // what it kept no room from, for a message
    bool Apart(Street s, double room, double squarely, Join[] joins)
    {
        foreach (var j in joins)
        {
            // where one goes on from the end of another, neither may turn back beside it
            bool goesOn = (j.U < 1 || j.U > s.Length - 1) && (j.V < 1 || j.V > j.On.Length - 1);
            Point mine = j.U < 1 ? s.Start : (-s.End.X, -s.End.Y), its = j.V < 1 ? j.On.Start : (-j.On.End.X, -j.On.End.Y);
            double flat = Between(goesOn ? mine : s.WayAt(j.U), goesOn ? its : j.On.WayAt(j.V));
            if (flat < squarely && !(goesOn && Dot(mine, its) < 0 && flat < Crossings.GoesOn - 3)) { _close = $"{j.On.Name} at too flat an angle"; return false; }
        }
        foreach (var o in Streets)
        {
            var at = joins.Where(j => j.On == o).Select(j => j.U).ToArray();
            for (int i = 0; i < s.Line.Length; i += 2)
            {
                var (x, y, u) = s.Line[i];
                double least = at.Length == 0 ? room : Math.Min(room, at.Min(a => Math.Abs(a - u)) * .7 - 4);
                if (least <= 0) continue;
                for (int k = 0; k < o.Line.Length; k += 2) if ((o.Line[k].X - x) * (o.Line[k].X - x) + (o.Line[k].Y - y) * (o.Line[k].Y - y) < least * least) { _close = FormattableString.Invariant($"{o.Name} near {x:0},{y:0}"); return false; }
            }
        }
        return true;
    }

    // ---- the roads that arrive

    /// <summary>Gives those that become avenues, or null when none fits. In a city two cross at the middle, or one or two others end at the first one, or it is the only one.</summary>
    List<Street>? FirstRoads()
    {
        string type = _brief.Kind == "oldtown" ? "street" : "main";
        var arrivals = _brief.Arrivals.OrderBy(_ => _dice.Next()).ToList();
        var through = new List<Street>();
        int second = City ? _dice.Next(4) : 3;                  // 0: a second one crosses it, 1 and 2: so many end there, 3: none
        if (_brief.OldRoad is { } old) through.Add(Street.Of("Old_road", type, old) ?? throw new CliError("two points of the old road are the same place"));
        foreach (var s in through) Add(s);
        // those that come from nearly opposite sides are one road
        foreach (var (a, b) in arrivals.SelectMany((a, i) => arrivals.Skip(i + 1).Select(b => (A: a, B: b))).OrderBy(p => Math.Abs(Math.IEEERemainder(Angle(To(_middle, p.A.At)) - Angle(To(_middle, p.B.At)) - Math.PI, 2 * Math.PI)) + From(0, .7)).ToList())
        {
            if (through.Count == (second == 0 ? 2 : 1)) break;
            if (!arrivals.Contains(a) || !arrivals.Contains(b)) continue;
            for (int t = 0; t < 20; t++)
            {
                // it runs straight through the middle, and a second one crosses it there
                double way = Angle(To(a.At, b.At)) + Rad(Some(30));
                if (through.Count == 1 && Angle(Left(through[0].WayAt(through[0].Near(_middle).U))) + Rad(Some(28)) is var over) way = Dot(Way(over), To(a.At, b.At)) > 0 ? over : over + Math.PI;
                List<Point> by = _brief.Places.Count > 1 ? [.. _brief.Places.Select(p => p.At).OrderBy(p => Dot(p, To(a.At, b.At)))] : [Go(_middle, Way(way), -75), Go(_middle, Way(way), 75)];
                Join[] Joins(Street s) => through.Count == 0 ? [] : [new(through[0], through[0].Near(_middle).U, s.Near(_middle).U)];
                if (Long(a.Name, type, [a.At, Go(a.At, a.Way, 55), .. by, Go(b.At, b.Way, 55), b.At], s => (through.Count == 0 || Free(s, 90, Joins(s))) && !(City && Wide(s))) is not { } road) continue;
                _ends[road] = b.Name;
                Add(road, Joins(road));
                through.Add(road);
                arrivals.Remove(a);
                arrivals.Remove(b);
                break;
            }
        }
        if (through.Count == 0) return null;
        foreach (var a in arrivals.OrderBy(a => Far(a.At, _middle)))
        {
            // the others join them close to the middle, from their own side
            (Street S, Join At)? best = null;
            double least = double.MaxValue;
            for (int t = 0; t < 80; t++)
            {
                var on = Streets[_dice.Next(Streets.Count)];
                double v = From(.1, .9) * on.Length;
                if (on.Meets.Exists(m => Math.Abs(m.U - v) < 70)) continue;
                var end = on.At(v);
                var side = Left(on.WayAt(v));
                if (Dot(side, To(end, a.At)) < 0) side = (-side.X, -side.Y);
                double cost = Math.Abs(Far(end, _middle) - 90) * 2 + Far(end, a.At) * .5 + From(0, 80);
                if (cost > least) continue;
                if (Long(a.Name, type, [a.At, Go(a.At, a.Way, 55), Go(end, Way(Angle(side) + Rad(Some(25))), 60), end], s => Free(s, 55, new Join(on, v, s.Length))) is { } s) (best, least) = ((s, new(on, v, s.Length)), cost);
            }
            if (best is not { } found) return null;
            Add(found.S, found.At);
            if (second is 1 or 2 && through.Count <= second && Far(found.S.At(found.S.Length), _middle) < 160 && found.At.On == through[0]) through.Add(found.S);
        }
        return !City ? [.. through.Where(_ends.ContainsKey)] : second == 0 && through.Count < 2 ? null : through;
    }
    /// <summary>Whether one could look too far along its part near the middle, once that is an avenue.</summary>
    bool Wide(Street s) => TownShape.Sees([.. s.Line.Where(p => Far((p.X, p.Y), _middle) < 300).Select(p => (p.X, p.Y, 16.1))], View);
    readonly Dictionary<Street, string> _ends = new();          // the name of the other arriving road, for those that lead through

    /// <summary>
    /// The middle of a road through the city becomes an avenue: more of the first one than of the second.
    /// Its ends stay main roads, since only those lead out of a town. In a smaller town it only changes its name on the way, at the crossing closest to the middle.
    /// </summary>
    bool Avenue(Street road, int number)
    {
        double middle = road.Near(_middle).U;
        // only at a crossing, where one can get wider
        double Cut(double from, double to) => road.Meets.Where(m => m.U > Math.Min(from, to) && m.U < Math.Max(from, to)).OrderBy(m => Math.Abs(m.U - from)).Select(m => m.U).FirstOrDefault(-1);
        double reach = number == 0 ? 230 : 130, first = Cut(Math.Min(middle - reach, road.Length - 200), 0), last = middle > road.Length - 60 ? road.Length : Cut(middle + reach, road.Length);
        if (!City) first = last = road.Meets.Where(m => m.U > 60 && m.U < road.Length - 60).Select(m => m.U).OrderBy(u => Math.Abs(u - middle)).FirstOrDefault(-1);
        if (first < 0 || last < 0) return false;
        _cuts.AddRange([road.At(first), road.At(last)]);
        var parts = new List<(Street S, double From)>();
        foreach (var (from, to, name, type) in new[] { (0, first, road.Name, City ? "main" : road.Class), (first, last, AvenueNames[number], "avenue"), (last, road.Length, _ends.GetValueOrDefault(road) ?? "", City ? "main" : road.Class) })
        {
            if (to - from < 1) continue;
            if (Part(road, from, to, name, type) is not { } part) return false;
            parts.Add((part, from));
        }
        Streets.Remove(road);
        foreach (var (part, _) in parts) Streets.Add(part);
        foreach (var (u, other, way) in road.Meets)
        {
            // at a cut, both parts meet it
            foreach (var (part, from) in parts.Where(p => u > p.From - 1 && u < p.From + p.S.Length + 3)) part.Meets.Add((Math.Clamp(u - from, 0, part.Length), other, way));
            var its = other.Meets.Find(m => m.Other == road);
            other.Meets.Remove(its);
            other.Meets.Add(its with { Other = parts.Last(p => u > p.From - 1).S });
        }
        for (int i = 1; i < parts.Count; i++)
        {
            parts[i - 1].S.Meets.Add((parts[i - 1].S.Length, parts[i].S, default));
            parts[i].S.Meets.Add((0, parts[i - 1].S, default));
        }
        return true;
    }

    readonly List<Point> _cuts = new();                         // where roads become avenues

    /// <summary>The same line from one place to another, with a point close to each cut, so that it keeps its way there.</summary>
    static Street? Part(Street road, double from, double to, string name, string type)
    {
        if (to - from < 90) return Street.Of(name, type, [road.At(from), road.At((from + to) / 2), road.At(to)]);      // too short for both
        List<Point> points = [road.At(from)];
        if (from > 0) points.Add(road.At(from + 25));
        points.AddRange(road.Points.Where(p => road.Near(p).U is var u && u > from + (from > 0 ? 45 : 5) && u < to - (to < road.Length - 1 ? 45 : 5)));
        if (to < road.Length - 1) points.Add(road.At(to - 25));
        points.Add(road.At(to));
        return Street.Of(name, type, points);
    }

    // ---- the street around

    /// <summary>False when none fits on one side.</summary>
    bool Around()
    {
        var b = _brief.Box;
        Point center = ((b.X0 + b.X1) / 2, (b.Y0 + b.Y1) / 2);
        // the ends of the roads out, around the town
        var outs = Streets.SelectMany(s => new[] { (Street: s, U: 0.0, In: 1), (Street: s, U: s.Length, In: -1) }).Where(e => !e.Street.Meets.Exists(m => Math.Abs(m.U - e.U) < 2)).OrderBy(e => Angle(To(center, e.Street.At(e.U)))).ToList();
        int joined = 0;
        var added = new List<Street>();
        for (int i = 0; i < outs.Count; i++)
        {
            var (from, to) = (outs[i], outs[(i + 1) % outs.Count]);
            // on one side at most it is a wide road past the town
            string type = City && _around.Count == 0 && Chance(.35) ? "main" : _brief.Kind == "oldtown" && Chance(.8) ? "quiet" : "street", name = Name();
            for (int t = 0; t < 200; t++)
            {
                // deeper and deeper into the town, until one fits
                double inset = From(10, 100);
                // where another sector joined, this one joins too or stays away
                var (u, v) = (Snap(from.Street, from.U + from.In * From(45, 110 + t * 2)), Snap(to.Street, to.U + to.In * From(45, 110 + t * 2)));
                if (Close(from.Street, u) || Close(to.Street, v)) continue;
                var (p, q) = (from.Street.At(u), to.Street.At(v));
                // counterclockwise: seen on the way in, the next road lies to the right of this one
                Point Off(Street s, double at, int into, int side) => Way(Angle(Left(s.WayAt(at))) + (side * into < 0 ? Math.PI : 0) + Rad(Some(25)));
                var (offP, offQ) = (Off(from.Street, u, from.In, -1), Off(to.Street, v, to.In, 1));
                var keys = new List<Point> { p };
                var corners = Corners(Angle(To(center, from.Street.At(from.U))), Angle(To(center, to.Street.At(to.U)))).ToList();
                // a small town has no room for two bends at each corner: one wide one, by way of the middle of its corners
                if (Math.Min(b.X1 - b.X0, b.Y1 - b.Y0) < 600)
                {
                    if (corners.Count > 0 && Far(p, q) > 260) keys.Add(Before(Go((corners.Average(c => c.X), corners.Average(c => c.Y)), To((corners.Average(c => c.X), corners.Average(c => c.Y)), center), inset)));
                }
                else foreach (var c in corners)
                    if (Far(c, p) > 130 && Far(c, q) > 130)
                    {
                        var k = Before(Go(c, To(c, center), inset * 1.4));
                        keys.AddRange([Go(k, To(k, p), 60), Go(k, To(k, q), 60)]);
                    }
                Point half = ((p.X + q.X) / 2, (p.Y + q.Y) / 2);
                if (keys.Count == 1 && Far(p, q) > 260) keys.Add(Before(Go(half, To(half, center), inset)));
                keys.Add(q);
                // it begins and ends more squarely where it would come in too much along the road
                if (Dot(offP, To(p, keys[1])) < .9) keys.Insert(1, Go(p, offP, 72));
                if (Dot(offQ, To(q, keys[^2])) < .9) keys.Insert(keys.Count - 1, Go(q, offQ, 72));
                if (Long(name, type, keys, s => s.Line.All(p => b.Grow(20).Contains(p.X, p.Y)) && !Crosses(s) && Free(s, 50, new(from.Street, u, 0), new(to.Street, v, s.Length)), 25) is not { } street) continue;
                Add(street, new(from.Street, u, 0), new(to.Street, v, street.Length));
                if (type != "main") _around.Add(street);
                added.Add(street);
                joined++;
                break;
            }
            if (joined > i) continue;
            Streets.RemoveAll(added.Contains);
            foreach (var s in Streets) s.Meets.RemoveAll(m => added.Contains(m.Other));
            _around.Clear();
            return false;
        }
        return true;
        // on this side of a river or a slope, with room for houses
        Point Before(Point k)
        {
            double far = Far(center, k);
            for (double m = 0; m < far; m += 5)
                if (Cut(center, Go(center, To(center, k), m + 5))) return Go(center, To(center, k), Math.Max(m - From(25, 60), 0));
            return k;
        }
        double Snap(Street s, double u) => s.Meets.Where(m => Math.Abs(m.U - u) < 62).Select(m => (double?)m.U).FirstOrDefault() ?? u;
        bool Close(Street s, double u) => s.Meets.Exists(m => Math.Abs(m.U - u) is > .5 and < 62);
        IEnumerable<Point> Corners(double a, double z)
        {
            double turn = (z - a + 4 * Math.PI) % (2 * Math.PI);
            return new Point[] { (b.X1, b.Y1), (b.X0, b.Y1), (b.X0, b.Y0), (b.X1, b.Y0) }.Select(c => (C: c, At: (Angle(To(center, c)) - a + 4 * Math.PI) % (2 * Math.PI))).Where(c => c.At < turn).OrderBy(c => c.At).Select(c => c.C);
        }
    }

    // ---- quarters and blocks
    /// <summary>False when it leaves a hole that nobody can say a reason for.</summary>
    bool Fill()
    {
        var plan = RegionPlan.Parse($"hub A A at 0,0\n{Lines()}\n").Hubs[0];
        var pieces = new Net(plan).Blocks().Select(b => b.SelectMany(p =>
        {
            var s = Streets.Find(s => s.Name == p.Part.Road.Name)!;
            var line = p.Part.Line.Select((q, i) => new Rim(q.X, q.Y, s, p.Part.U0 + p.Part.Length * i / (p.Part.Line.Length - 1)));
            return (p.FromA ? line : line.Reverse()).Skip(1);
        }).ToList()).Select(r => new Piece(r, Area(r))).ToList();

        // the largest are cut into quarters
        double largest = City ? 130000 : 60000;
        var quarters = new List<Piece>();
        while (pieces.Count > 0)
        {
            var p = pieces.MaxBy(p => p.Area)!;
            pieces.Remove(p);
            var plain = new Quarter("", From(0, Math.PI / 2), 0, .1, 22, .8, "", "");
            var two = p.Area < largest * From(.9, 1.2) ? null : (City && Chance(.4) ? Cut(p, plain, "main", "") : null) ?? Cut(p, plain, "street", "");
            if (two == null) quarters.Add(p); else pieces.AddRange(two);
        }

        // the ones at the middle are the busiest. Of the others one was planned at one time, and one is older than all
        double Away(Piece p) => p.Rims.Average(r => Far(r.P, _middle));
        var near = quarters.OrderBy(Away).ToList();
        var far = City ? near.Skip(Math.Min(3, near.Count - 2)).OrderByDescending(p => p.Area).ToList() : near.OrderByDescending(p => p.Area).ToList();
        var planned = far.ElementAtOrDefault(_brief.Kind == "oldtown" ? 1 : 0);
        var old = far.ElementAtOrDefault(_brief.Kind == "oldtown" ? 0 : 1);
        string[] sorts = _brief.Kind switch { "city" => ["station", "offices", "amusement", "market", "homes", "homes"], "oldtown" => ["merchants", "craftsmen", "samurai", "temples"], "station" => ["shops", "homes", "homes"], _ => ["shops", "homes", "homes"] };
        int number = 0;
        // a quarter lies along its longest street, more or less, and the planned one doesn't care
        double Lies(Piece q, bool strict) => q.Rims.GroupBy(r => r.Street).MaxBy(g => g.Count())!.ToList() is var side ? Angle(To(side[0].P, side[^1].P)) + Rad(strict ? From(12, 30) * (Chance(.5) ? 1 : -1) : Some(12)) : 0;
        double common = planned == null ? From(0, Math.PI / 2) : Lies(planned, true);
        foreach (var q in near)
        {
            string sort = q == planned ? "planned" : q == old ? "old" : sorts[Math.Min(number++, sorts.Length - 1)];
            // some follow the planned one, as after an early division of the fields
            double axis = sort == "planned" || sort != "old" && Chance(.7) ? common : Lies(q, false);
            var its = sort switch
            {
                "planned" => new Quarter(sort, axis, 5500, 3, 0, .98, "street", "street"),
                "old" => new(sort, axis, 2600, .05, 9, .35, City ? "street" : "quiet", "quiet", .8),
                "station" or "offices" => new(sort, axis, 11500, .5, 6, .8, "street", "street"),
                "market" => new(sort, axis, 8500, .4, 8, .8, "street", "lane"),
                "amusement" or "shops" or "merchants" => new(sort, axis, 5500, .15, 12, .75, "street", "quiet"),
                "samurai" => new(sort, axis, 6500, .4, 5, .7, "quiet", "quiet"),
                _ => new(sort, axis, 6000, .6, 10, .9, City ? "street" : "quiet", "quiet"),
            };
            string title = $"{sort}{(sort == "homes" ? $" {number}" : "")}, turned {(axis * 180 / Math.PI + 720) % 90:0} degrees";
            var rest = new Stack<Piece>([q]);
            while (rest.TryPop(out var p))
            {
                if (p.Area > its.Block * From(1.3, 1.9) && !(its.Ends > 0 && p.Area < 9000 && Chance(.4)) && Cut(p, its, p.Area > its.Block * 5 ? its.First : its.Last, title) is { } two) foreach (var part in two) rest.Push(part);
                else if (p.Area > (City ? 32000 : 20000) && !_brief.Barriers.Exists(b => b.Line.Exists(q => p.Rims.Exists(r => Far(r.P, q) < 120)))) return false;
                else if (Chance(its.Ends)) End(p, title);
            }
        }
        return true;
    }

    /// <summary>
    /// No town that grew has a street all around it, so parts of it between two crossings are taken away. What stays joins the streets that ended there in pairs, as small loops.
    /// Now and then one is left alone and leads out to the fields. It becomes a street, since only on those cars turn around at an open end.
    /// </summary>
    void Fray()
    {
        foreach (var s in _around)
        {
            var at = s.Meets.Where(m => m.U > 25 && m.U < s.Length - 25).Select(m => m.U).Distinct().Order().Prepend(0).Append(s.Length).ToList();
            int parts = at.Count - 1;
            bool Kept(double u) => _cuts.Exists(c => Far(c, s.At(u)) < 8);
            bool alone = false;
            var stays = new bool[parts];
            for (int i = 0; i < parts; i++)
            {
                bool gone = i > 0 && !stays[i - 1], twice = gone && (i == 1 || stays[i - 2]);
                // the two parts beside a street that is left alone go both
                if (twice && !alone && Chance(_brief.Kind == "grown" ? .7 : .25) && s.Meets.Find(m => m.U == at[i]).Other.Length > 60) alone = true;
                else stays[i] = gone || i == 0 && Kept(0) || i == parts - 1 && Kept(s.Length) || Chance(.35);
            }
            if (!stays.Contains(false)) continue;
            // the parts that stay, or none of it changes when one of them would get a tight bend
            var left = new List<Street?>();
            for (int i = 0; i < parts; i++)
            {
                if (!stays[i]) continue;
                int k = i;
                while (k + 1 < parts && stays[k + 1]) k++;
                left.Add(Part(s, at[i], at[k + 1], i == 0 ? s.Name : Name(), s.Class));
                i = k;
            }
            if (left.Exists(p => p == null || p.Radius < 30)) continue;
            Streets.Remove(s);
            Streets.AddRange(left!);
            for (int i = 0; i < parts; i++)
            {
                if (i > 0 && !stays[i] && !stays[i - 1] && s.Meets.Find(m => m.U == at[i]).Other is { Class: "quiet" or "lane" or "old" } open) open.Class = "street";
            }
        }
    }
    readonly List<Street> _around = new();                      // but for the wide one

    static double Area(List<Rim> rims) => Net.Area(rims.ConvertAll(r => r.P));

    /// <summary>The best street of many that cuts a piece of land in two, or null when none fits.</summary>
    Piece[]? Cut(Piece land, Quarter q, string type, string title)
    {
        var rims = land.Rims;
        int n = rims.Count;
        (Street S, Rim A, Rim B, Piece[] Parts)? best = null;
        double least = double.MaxValue;
        var starts = Enumerable.Range(0, n).Select(i => (I: i, Start: Start(rims, i, type))).Where(s => s.Start != null && !BesideRail(s.Start.Value.At.P)).Select(s => (s.I, Start: s.Start!.Value)).ToList();
        if (starts.Count < 2) return null;
        for (int t = 0, found = 0; t < 4000 && found < 14; t++)
        {
            var (i, (a, inA, onA)) = starts[_dice.Next(starts.Count)];
            // a planned street runs along the axis, any other one about squarely to where it begins
            var wayA = q.Grid < 1 ? onA ? inA : Way(Angle(inA) + Rad(Some(16))) : Enumerable.Range(0, 4).Select(k => Way(q.Axis + k * Math.PI / 2)).MaxBy(w => Dot(w, inA));
            var ahead = starts.Where(s => s.I != i && To(a.P, s.Start.At.P) is var w && Dot(w, wayA) > .86 && -Dot(w, s.Start.In) > .7).ToList();
            if (ahead.Count == 0) continue;
            var across = ahead.Where(s => s.Start.Across && (q.Grid < 1 || Between(To(a.P, s.Start.At.P), wayA) < 5)).ToList();
            var (j, (b, inB, onB)) = across.Count > 0 && Chance(q.Across) ? across[_dice.Next(across.Count)] : q.Grid < 1 ? ahead[_dice.Next(ahead.Count)] : ahead.MinBy(s => Between(To(a.P, s.Start.At.P), wayA));
            if (Street.Straight("?", type, Corners(a.P, inA, onA ? 4 : 28, b.P, inB, onB ? 4 : 28, q.Kink)) is not { } s) continue;
            if (!Joins(s.Start, a, onA) || !Joins(s.End, b, onB) || Crosses(s)) continue;

            // both parts, each with the new street on its edge
            var line = s.Line.Skip(1).SkipLast(1).Select(p => new Rim(p.X, p.Y, s, p.U)).ToList();
            List<Rim> Arc(int from, int to) { var l = new List<Rim>(); for (int k = from; ; k = (k + 1) % n) { l.Add(rims[k]); if (k == to) return l; } }
            List<Rim> one = [.. Arc(i, j), .. Enumerable.Reverse(line)], two = [.. Arc(j, i), .. line];
            var (area1, area2) = (Area(one), Area(two));
            if (area1 < 0 || area2 < 0 || Math.Min(area1, area2) < Math.Max(land.Area * .24, Math.Min(q.Block * .5, 1500))) continue;
            if (Tight(line, rims, s.Length, q.Block < 4000 && type is "quiet" or "old" ? 26 : 32)) continue;
            if (TownShape.Sees(s.Seen, View) || onA && TownShape.Sees(Chain(s, a, true), View) || onB && TownShape.Sees(Chain(s, b, false), View)) continue;

            found++;
            double Thin(List<Rim> r, double area) { double l = 0; for (int k = 0; k < r.Count; k++) l += Far(r[k].P, r[(k + 1) % r.Count].P); return l * l / 16 / area; }
            double cost = Math.Abs(area1 - area2) / land.Area + .5 * s.Length / Math.Sqrt(land.Area) + .3 * Math.Max(Thin(one, area1), Thin(two, area2))
                + q.Grid * Math.Abs(Math.IEEERemainder(Angle(To(a.P, b.P)) - q.Axis, Math.PI / 2)) / (Math.PI / 4) + From(0, .3) - ((onA ? .9 : 0) + (onB ? .9 : 0)) * q.Across;
            if (cost < least) (least, best) = (cost, (s, a, b, [new(one, area1), new(two, area2)]));
        }
        if (best is not { } cut) return null;
        var made = Street.Of(Name(), type, cut.S.Points)!;
        made.Quarter = title;
        Add(made, new(cut.A.Street, cut.A.U, 0), new(cut.B.Street, cut.B.U, made.Length));
        return cut.Parts.Select(p => p with { Rims = p.Rims.ConvertAll(r => r.Street == cut.S ? r with { Street = made } : r) }).ToArray();

        static bool Joins(Point way, Rim at, bool across) => Between(way, at.Street.WayAt(at.U)) >= (across ? 55 : 60)
            && (!across || Between(way, at.Street.Meets.First(m => Math.Abs(m.U - at.U) < 1).Way) < 8);
        // with the street that it goes on from
        static List<(double X, double Y, double Front)> Chain(Street s, Rim at, bool first)
        {
            var o = at.Street.Meets.First(m => Math.Abs(m.U - at.U) < 1).Other;
            var (its, mine) = (o.Seen, s.Seen);
            if (Far((o.Line[0].X, o.Line[0].Y), at.P) < 8) its.Reverse();
            if (!first) mine.Reverse();
            return [.. its, .. mine];
        }
    }

    /// <summary>
    /// Where a street may leave from the edge of a piece of land: away from other crossings, or right across from a street that ends there from the other side.
    /// At: the place. In: the way into this piece. Across: it goes on from that other street.
    /// </summary>
    static (Rim At, Point In, bool Across)? Start(List<Rim> rims, int i, string type)
    {
        int n = rims.Count;
        var (r, before, after) = (rims[i], rims[(i + n - 1) % n], rims[(i + 1) % n]);
        if (before.Street != r.Street || after.Street != r.Street) return null;
        var (inside, gap) = (Left(To(before.P, after.P)), Gap(r.Street.Class, type));
        foreach (var m in r.Street.Meets)
        {
            if (Math.Abs(m.U - r.U) > gap) continue;
            if (Math.Abs(m.U - r.U) > Net.Step / 2 + .1 || m.U < 2 || m.U > r.Street.Length - 2) return null;
            Point on = (-m.Way.X, -m.Way.Y);
            if (Dot(on, inside) < .8 || r.Street.Meets.Exists(o => o != m && Math.Abs(o.U - m.U) < gap)) return null;
            // at the very point of the other one, or they would cross beside it
            var (x, y) = Far(m.Other.Points[0], r.P) < Far(m.Other.Points[^1], r.P) ? m.Other.Points[0] : m.Other.Points[^1];
            return (new(x, y, r.Street, m.U), on, true);
        }
        return r.U < gap * .8 || r.U > r.Street.Length - gap * .8 ? null : (r, inside, false);
    }

    /// <summary>From a to b with a corner or two in between. It leaves each by its own way, when that is more than so many degrees off the straight one.</summary>
    List<Point> Corners(Point a, Point wayA, double offA, Point b, Point wayB, double offB, double kink)
    {
        double l = Far(a, b), lead = Math.Min(48, l / 2.6);
        bool turnsA = Between(wayA, To(a, b)) > offA, turnsB = Between(wayB, To(a, b)) > offB;
        var (p, q) = (turnsA ? Go(a, wayA, lead) : a, turnsB ? Go(b, wayB, lead) : b);
        List<Point> line = turnsA ? [a, p] : [a];
        int n = kink == 0 || Far(p, q) < 90 ? 1 : (int)Math.Round(Far(p, q) / From(65, 130));
        for (int k = 1; k < n; k++) line.Add(Go(Go(p, To(p, q), Far(p, q) * (k + Some(.2)) / n), Left(To(p, q)), Some(kink)));
        return turnsB ? [.. line, q, b] : [.. line, b];
    }

    /// <summary>A short street into a block, which ends there. It is as wide as a street, since only there cars turn around.</summary>
    void End(Piece land, string title)
    {
        const double room = 24;
        Street? best = null;
        Rim from = default;
        for (int i = 0; i < land.Rims.Count; i++)
        {
            if (Start(land.Rims, i, "street") is not ({ } at, var inside, false)) continue;
            for (double l = 75; l >= 38; l -= 6)
            {
                var end = Go(at.P, inside, l);
                if (best != null && l <= best.Length || land.Rims.Exists(r => Far(r.P, end) < room)) continue;
                var middle = Go(Go(at.P, inside, l / 2), Left(inside), Some(3));
                if (Street.Of("?", "street", [at.P, middle, end]) is not { } s || Crosses(s) || Tight(s.Line.Select(p => new Rim(p.X, p.Y, s, Math.Min(p.U, s.Length / 2))).ToList(), land.Rims, s.Length, room)) continue;
                (best, from) = (s, at);
            }
        }
        if (best == null) return;
        var made = Street.Of(Name(), "street", best.Points)!;
        made.Quarter = title;
        Add(made, new Join(from.Street, from.U, 0));
    }

    /// <summary>Whether it runs too close along the edge of the land, except near its ends.</summary>
    static bool Tight(List<Rim> line, List<Rim> rims, double length, double room)
    {
        for (int i = 0; i < line.Count; i += 2)
        {
            double end = Math.Min(line[i].U, length - line[i].U), least = Math.Min(room, end * .75);
            foreach (var r in rims) if ((r.X - line[i].X) * (r.X - line[i].X) + (r.Y - line[i].Y) * (r.Y - line[i].Y) < least * least) return true;
        }
        return false;
    }
}
