using CityGen;
using static CityCli.Sketch.Geometry;
using Point = (double X, double Y);

namespace CityCli.Sketch;

/// <summary>
/// A city of several ages. Its first roads come from the brief, in the order of their age: a later one meets or crosses those before it. Each part between them is filled as what it is,
/// and the more so the closer it lies to a center. Beyond them short streets lead out, fewer and fewer, until only fields are left.
/// </summary>
sealed partial class Growth
{
    bool Ages()
    {
        foreach (var way in _brief.Ways) if (!Lay(way)) return false;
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
            NewNames();
            Parts();
            Fray();
            Sprout();
            Thin();
            var shape = TownShape.Of(RegionPlan.Parse($"hub A A at 0,0\n{Lines()}\n").Hubs[0]);
            if (shape.Grid <= shape.MostGrid && shape.Straight <= TownShape.Limits.Straight && shape.Longest!.Long <= TownShape.Limits.Longest && shape.Forks is >= TownShape.Limits.Forks
                // in a large city some streets have to go on across others, or no way through it is short
                && (shape.Length < 10_000 || shape.Forks < .755)) return true;
        }
        _wrong = $"its first roads have lines, and the streets between them don't come out as in Japanese towns ({TownShape.Of(RegionPlan.Parse($"hub A A at 0,0\n{Lines()}\n").Hubs[0]).Line}). Give it more quarters or longer first roads";
        return false;
    }

    /// <summary>
    /// How much of a town stands at a place: 1 in the middle, 0 where the fields begin. It follows the first roads, which are built up farther out than the land between them,
    /// and behind the rails, seen from a center, there is less of it.
    /// </summary>
    public static double Dense(Brief brief, Point p)
    {
        double road = brief.Ways.Where(w => !w.Rim).Min(w => w.Through.Zip(w.Through.Skip(1)).Min(l => Off(l.First.At, l.Second.At, p)));
        double Of(((double X, double Y) At, double Reach, double Top) c)
        {
            bool behind = brief.Rail is { } r && r.Zip(r.Skip(1)).Any(l => Side(l.First, l.Second, p) != Side(l.First, l.Second, c.At) && Side(p, c.At, l.First) != Side(p, c.At, l.Second));
            return Math.Min((1 - Far(c.At, p) / (c.Reach * (.72 + .6 * Math.Exp(-road / 45)))) * (behind ? .6 : 1), c.Top);
        }
        // a village was there before, and what was planned was built all over
        double own = brief.Quarters.Where(q => q.Sort is "planned" or "village").Select(q => .55 - Far(q.At, p) / 420).DefaultIfEmpty(0).Max();
        return Math.Clamp(Math.Max(brief.Centers.Max(Of), Math.Min(own, .4)), 0, 1);
        static bool Side(Point a, Point b, Point p) => (b.X - a.X) * (p.Y - a.Y) - (b.Y - a.Y) * (p.X - a.X) > 0;
    }

    /// <summary>What the part of it is where a place lies.</summary>
    public static string Sort(Brief brief, Point p) => brief.Quarters.MinBy(q => Far(q.At, p)).Sort;

    /// <summary>m from a place to a straight piece of a line.</summary>
    static double Off(Point a, Point b, Point p)
    {
        double l = Far(a, b), t = l < 1e-6 ? 0 : Math.Clamp(Dot((p.X - a.X, p.Y - a.Y), To(a, b)), 0, l);
        return Far(Go(a, To(a, b), t), p);
    }

    const double Track = 24;                                    // m that a street keeps from the rails
    double OffRail(Point p) => _brief.Rail is { } r ? r.Zip(r.Skip(1)).Min(l => Off(l.First, l.Second, p)) : 1e9;
    /// <summary>Whether a crossing there would be too close to a level crossing.</summary>
    bool BesideRail(Point p) => _brief.Kind == "grown" && OffRail(p) < 38;
    /// <summary>Whether it comes too close to the rails or into a gap. Only the first roads may.</summary>
    bool Blocked(Street s) => s.Line.Any(l => OffRail((l.X, l.Y)) < Track || _brief.Gaps.Exists(g => In(g.Edge, (l.X, l.Y))));

    /// <summary>Whether a place lies in a piece of land or right beside it.</summary>
    static bool In(List<Point> edge, Point p)
    {
        bool inside = false;
        for (int i = 0, k = edge.Count - 1; i < edge.Count; k = i++)
        {
            if (Off(edge[k], edge[i], p) < 14) return true;
            if (edge[i].Y > p.Y != edge[k].Y > p.Y && p.X < (edge[k].X - edge[i].X) * (p.Y - edge[i].Y) / (edge[k].Y - edge[i].Y) + edge[i].X) inside = !inside;
        }
        return inside;
    }

    string _wrong = "";

    /// <summary>One of the first roads, or a lane at the rim, of which only parts stay. At a place where an older one runs, it meets that one: it ends there, or crosses it straight on.</summary>
    bool Lay(Brief.FirstRoad way)
    {
        const double near = 45;
        var at = way.Through.Select(t => t.At).ToList();
        (Street On, double V, Point P)? Older(Point p) => Streets.Select(s => (S: s, N: s.Near(p))).Where(s => Far((s.N.X, s.N.Y), p) < near).OrderBy(s => Far((s.N.X, s.N.Y), p)).Select(s => ((Street, double, Point)?)(s.S, End(s.S, s.N.U), s.S.At(End(s.S, s.N.U)))).FirstOrDefault();
        static double End(Street s, double u) => u < near ? 0 : u > s.Length - near ? s.Length : u;
        var older = at.ConvertAll(Older);
        // all that meet at a place
        Join[] Joins(Street s) => [.. older.SelectMany((o, i) => o is not { } j ? [] : Streets.Select(x => (X: x, N: x.Near(j.P))).Where(x => x.X == j.On || Far((x.N.X, x.N.Y), j.P) < 6).Select(x => new Join(x.X, x.X == j.On ? j.V : End(x.X, x.N.U), i == 0 ? 0 : i == at.Count - 1 ? s.Length : s.Near(j.P).U)))];
        Street? best = null;
        var wrong = new Dictionary<string, int>();
        void No(string why) => wrong[why] = wrong.GetValueOrDefault(why) + 1;
        for (int t = 0, found = 0; t < 900 && found < 14; t++)
        {
            var p = new List<Point>();
            for (int i = 0; i < at.Count; i++)
            {
                var here = older[i]?.P ?? (i == 0 || i == at.Count - 1 ? at[i] : (at[i].X + Some(18), at[i].Y + Some(18)));
                bool first = i == 0, last = i == at.Count - 1;
                if (!first)
                {
                    // on a long piece one bend or two, each to its own side and at its own distance
                    var from = p[^1];
                    double far = Far(from, here);
                    int n = way.Through[i - 1].Long ? 1 : (int)Math.Ceiling(far / From(215, 300));
                    for (int k = 1; k < n; k++) p.Add(Go(Go(from, To(from, here), far * (k + Some(.3)) / n), Left(To(from, here)), (Chance(.5) ? 1 : -1) * From(14, 60)));
                }
                if (older[i] is { } o)
                {
                    // straight over the other one, and squarely enough
                    var go = first ? To(here, at[1]) : last ? To(at[^2], here) : To(at[i - 1], at[i + 1]);
                    var (on, v, _) = o;
                    bool end = (first || last) && (v < 1 || v > on.Length - 1);
                    if (!end && Between(go, on.WayAt(v)) < 54)
                    {
                        var square = Left(on.WayAt(v));
                        if (Dot(square, go) < 0) square = (-square.X, -square.Y);
                        go = Way(Angle(square) + Rad(Some(34)));
                    }
                    if (!first) p.Add(Go(here, go, -Math.Min(From(48, 75), Far(here, older[i - 1]?.P ?? at[i - 1]) * .33)));
                    p.Add(here);
                    if (!last) p.Add(Go(here, go, Math.Min(From(48, 75), Far(here, older[i + 1]?.P ?? at[i + 1]) * .33)));
                }
                else p.Add(here);
            }
            if (Street.Straight(way.Name, way.Type, p) is not { } s) { No("a bend is too tight"); continue; }
            var joins = Joins(s);
            if (!Apart(s, 58, 48, joins)) { No($"it runs into {_close}"); continue; }
            if (!way.Through.Exists(w => w.Long) && TownShape.Sees(s.Seen, View) || TownShape.Sees(s.Seen, TownShape.Limits.Longest - 10)) { No("one sees too far along it"); continue; }
            found++;
            if (best == null || s.Turns < best.Turns) best = s;
        }
        if (best == null)
        {
            _wrong = $"{way.Name} finds no line: {string.Join(", ", wrong.OrderByDescending(w => w.Value).Take(3).Select(w => $"{w.Key} ({w.Value} of 900 tries)"))}";
            return false;
        }
        if (way.Rim) _around.Add(best);
        Add(best, Joins(best));
        return true;
    }

    /// <summary>The land between the first roads: large pieces are cut into quarters, and each of those into blocks that get larger toward the fields.</summary>
    void Parts()
    {
        var pieces = new Stack<Piece>(Faces());
        while (pieces.TryPop(out var p))
        {
            Point middle = (p.Rims.Average(r => r.X), p.Rims.Average(r => r.Y));
            double dense = Dense(_brief, middle);
            if (p.Area > 130000 && dense > .12 && Cut(p, new Quarter("", From(0, Math.PI / 2), 0, .1, 22, .5, "", ""), "street", "") is { } two)
            {
                foreach (var part in two) pieces.Push(part);
                continue;
            }
            var (sort, _, turned) = _brief.Quarters.MinBy(q => Far(q.At, middle));
            var side = p.Rims.GroupBy(r => r.Street).MaxBy(g => g.Count())!.ToList();
            double axis = turned is { } d ? Rad(d) : Angle(To(side[0].P, side[^1].P)) + Rad(Some(14)), wide = sort is "old" or "village" or "planned" && dense > .12 || dense > .6 ? 1 : dense > .3 ? 1.35 : dense > .15 ? 2.2 : 5;
            Quarter its = sort switch
            {
                "planned" => new(sort, axis, 5500, 3, 0, .98, "street", "street"),
                "old" => new(sort, axis, 1900, .05, 9, .5, "old", "old"),
                "village" => new(sort, axis, 2600, .05, 14, .35, "old", "old", .2),
                "station" or "offices" => new(sort, axis, 9500, .5, 6, .9, "street", "street"),
                "market" => new(sort, axis, 8500, .4, 8, .7, "street", "lane"),
                "amusement" => new(sort, axis, 5000, .15, 12, .85, "street", "quiet"),
                _ => new(sort, axis, 5600, .25, 12, .85, "street", "quiet", .15),
            };
            string title = FormattableString.Invariant($"{sort} at {middle.X:0},{middle.Y:0}");
            var rest = new Stack<Piece>([p]);
            while (rest.TryPop(out var q))
                if (Dense(_brief, (q.Rims.Average(r => r.X), q.Rims.Average(r => r.Y))) < Few) continue;
                else if (q.Area > its.Block * wide * From(1.3, 1.9) && Cut(q, its, q.Area > its.Block * wide * 5 ? its.First : its.Last, title) is { } cut) foreach (var part in cut) rest.Push(part);
                else if (Chance(wide > 2 ? .5 : its.Ends)) End(q, title);
        }
    }

    const double Few = .07;                                     // how dense it is where hardly anybody lives

    /// <summary>Takes away streets with no houses on them, but for the first roads and three that end at a field.</summary>
    void Thin()
    {
        var first = _brief.Ways.Where(w => !w.Rim).Select(w => w.Name).ToHashSet();
        int left = 3;
        for (bool more = true; more;)
        {
            more = false;
            foreach (var s in Streets.Where(s => !first.Contains(s.Name) && s.Line.Average(l => Dense(_brief, (l.X, l.Y))) < Few).ToList())
            {
                // another one ends here
                if (s.Meets.Exists(m => Streets.Contains(m.Other) && (m.Other.Meets.Find(o => o.Other == s) is var o && (o.U < 1 || o.U > m.Other.Length - 1)) && m.Other.Line.Average(l => Dense(_brief, (l.X, l.Y))) >= Few)) continue;
                if (s.Class == "street" && s.Meets.Count == 1 && left-- > 0) { first.Add(s.Name); continue; }
                Streets.Remove(s);
                foreach (var o in Streets) o.Meets.RemoveAll(m => m.Other == s);
                more = true;
            }
        }
    }

    List<Piece> Faces()
    {
        var plan = RegionPlan.Parse($"hub A A at 0,0\n{Lines()}\n").Hubs[0];
        return new Net(plan).Blocks().Select(b => b.SelectMany(p =>
        {
            var s = Streets.Find(s => s.Name == p.Part.Road.Name)!;
            var line = p.Part.Line.Select((q, i) => new Rim(q.X, q.Y, s, p.Part.U0 + p.Part.Length * i / (p.Part.Line.Length - 1)));
            return (p.FromA ? line : line.Reverse()).Skip(1);
        }).ToList()).Select(r => new Piece(r, Area(r))).ToList();
    }

    /// <summary>Streets that lead out into the open, and others from those: many where the town is dense, few toward the fields. Some join two of them.</summary>
    void Sprout()
    {
        for (int t = 0; t < 9000; t++)
        {
            var on = Streets[_dice.Next(Streets.Count)];
            double v = From(30, on.Length - 30), l = From(50, 190);
            if (on.Length < 70 || on.Meets.Exists(m => Math.Abs(m.U - v) < Gap(on.Class, "street"))) continue;
            var from = on.At(v);
            if (BesideRail(from) || !Chance(.12 + Dense(_brief, from) * .9)) continue;
            var way = Way(Angle(Left(on.WayAt(v))) + (Chance(.5) ? Math.PI : 0) + Rad(Some(18)));
            Point half = Go(Go(from, way, l * From(.4, .6)), Left(way), Some(12)), end = Go(from, way, l);
            if (!_brief.Box.Contains(end.X, end.Y)) continue;
            // one that comes close to another street goes on to it
            Join[] joins = [new(on, v, 0)];
            var close = Streets.Where(s => s != on && s.Length > 70).Select(s => (S: s, N: s.Near(end))).MinBy(s => Far((s.N.X, s.N.Y), end));
            if (close.S != null && Far((close.N.X, close.N.Y), end) < 55)
            {
                if (close.N.U < 30 || close.N.U > close.S.Length - 30 || BesideRail((close.N.X, close.N.Y)) || close.S.Meets.Exists(m => Math.Abs(m.U - close.N.U) < Gap(close.S.Class, "street"))) continue;
                end = (close.N.X, close.N.Y);
                joins = [joins[0], new(close.S, close.N.U, 0)];
            }
            if (Street.Straight("?", "street", [from, half, end]) is not { } s) continue;
            if (joins.Length == 2) joins[1] = joins[1] with { U = s.Length };
            if (Crosses(s) || !Free(s, 48, joins) || TownShape.Sees(s.Seen, View)) continue;
            var made = Street.Of(Name(), "street", s.Points)!;
            made.Quarter = "toward the fields";
            Add(made, joins);
        }
    }
}
