namespace CityGen;

/// <summary>
/// Closes a town: finds the shortest ring around its roads, sidewalks, parks and the land of its landmarks, and puts a railing wherever that ring
/// crosses open ground. The ring runs free of charge through buildings and what else stops a car, from the left rail of a freeway around the town to its right rail.
/// </summary>
public static class TownEdge
{
    const double Inside = 1.5;                                   // the ring stays this far in front of the end
    const double Narrow = 1.2;                                   // no car gets through a gap like this

    /// <summary>What a railing can end at: a rectangle, or a line from A to B.</summary>
    readonly record struct Anchor(Plot Box, (double X, double Y)? A = null, (double X, double Y) B = default)
    {
        public (double X, double Y) Closest(double x, double y)
        {
            if (A is not { } a) return Box.Closest(x, y);
            double dx = B.X - a.X, dy = B.Y - a.Y, t = Math.Clamp(((x - a.X) * dx + (y - a.Y) * dy) / (dx * dx + dy * dy), 0, 1);
            return (a.X + dx * t, a.Y + dy * t);
        }
    }

    static IEnumerable<Plot> Grounds(Layout hub) => hub.Sections.Where(s => s.Landmark != null || s.Title.StartsWith("plaza ")).SelectMany(s => s.Marks).Where(m => m.Kind.StartsWith("pave")).Select(m => m.Plot);

    /// <summary>Where a town ends for a car that gets past the railings all the same: behind its outermost trees and the land of its landmarks.</summary>
    public static Rect End(Layout hub) => Grounds(hub).Select(r => r.Grow(3.5).Around).Aggregate(hub.Bounds.Grow(10), (a, b) => new(Math.Min(a.X0, b.X0), Math.Min(a.Y0, b.Y0), Math.Max(a.X1, b.X1), Math.Max(a.Y1, b.Y1)));

    public static IEnumerable<Fence> Railings(Plan plan, Layout hub, IReadOnlyList<Freeway> freeways, IEnumerable<Plot> mouths)
    {
        var land = End(hub).Grow(-Inside);
        int nx = (int)(land.X1 - land.X0) + 1, ny = (int)(land.Y1 - land.Y0) + 1;
        const int Open = -1, Kept = -2;
        var cells = new int[nx * ny];                            // Open, Kept: inside the ring, or the number of the anchor there
        Array.Fill(cells, Open);
        (double X, double Y) At(int i) => (land.X0 + i % nx, land.Y0 + i / nx);
        void Fill(Plot plot, int what)
        {
            var r = plot.Around;
            for (int j = Math.Max((int)Math.Ceiling(r.Y0 - land.Y0), 0); j < ny && land.Y0 + j <= r.Y1; j++)
                for (int i = Math.Max((int)Math.Ceiling(r.X0 - land.X0), 0); i < nx && land.X0 + i <= r.X1; i++) if (plot.Straight || plot.Contains(land.X0 + i, land.Y0 + j)) cells[j * nx + i] = what;
        }

        // ---- what lies inside: later ones win
        // and the rails, which a car can drive along, and the roads on pillars with the land below them
        var decks = hub.Decks.SelectMany(d => Enumerable.Range(0, (int)(d.Line.Length / 2) + 1).Select(i => d.Line.At(i * 2) is var (x, y) ? Plot.At(new(-1.2, -d.Edge, 1.2, d.Edge), x, y, d.Line.Degrees(i * 2)) : default));
        var streets = hub.Lands("road", "walk", "ballast", "deck").Concat(mouths).Concat(decks).ToList();
        var kept = Grounds(hub)
            .Concat(plan.Areas.Where(a => a.Zone.Type is "park" or "plaza").Select(a => (Plot)new Rect(a.Land.X0 + plan.X, a.Land.Y0 + plan.Y, a.Land.X1 + plan.X, a.Land.Y1 + plan.Y))).ToList();
        var anchors = new List<Anchor>();
        void Anchored(Plot r) { Fill(r.Grow(.5), anchors.Count); anchors.Add(new(r)); }
        foreach (var r in kept) Fill(r.Grow(.3), Kept);
        foreach (var c in hub.Canals) Anchored(c.Area.Grow(.2));
        foreach (var p in hub.Pieces.Where(p => Catalog.IsBuilding(p.Name) || Catalog.Kind(p.Name) is "railfence" or "containers")) foreach (var r in p.Solids()) Anchored(r);
        foreach (var r in streets) Fill(r.Grow(.3), Kept);
        var rails = new Dictionary<int, (int Freeway, int Side)>();                // by the number of the anchor
        var railCells = new Dictionary<(int, int), List<int>>();
        for (int f = 0; f < freeways.Count; f++)
            foreach (bool end in new[] { false, true })
            {
                if ((end ? freeways[f].Plan.To : freeways[f].Plan.From).Hub != plan) continue;
                var line = freeways[f].Line;
                // as far as it runs through the town's end, or the ring would close around its tip
                double far = 30;
                while (far < 200 && line.At(end ? line.Length - far : far) is var (fx, fy) && land.Contains(fx, fy)) far += .5;
                for (double s = 0; s < far; s += .5)
                    for (double off = -freeways[f].HalfAt(s); off <= freeways[f].HalfAt(s); off += .5) if (line.At(end ? line.Length - s : s, off) is var (x, y)) Fill(new Rect(x - .5, y - .5, x + .5, y + .5), Kept);
                foreach (int side in new[] { -1, 1 })
                {
                    var on = freeways[f];
                    (double, double) Rail(double s) => line.At(end ? line.Length - s : s, side * on.RailAt(s));
                    var list = railCells[(f, side)] = new();
                    for (double s = 0; s < far; s += .5)
                    {
                        var (x, y) = Rail(s);
                        int i = (int)Math.Round(x - land.X0), j = (int)Math.Round(y - land.Y0);
                        if (i < 0 || j < 0 || i >= nx || j >= ny) continue;
                        cells[j * nx + i] = anchors.Count;
                        if (!list.Contains(j * nx + i)) list.Add(j * nx + i);
                    }
                    rails[anchors.Count] = (f, side);
                    anchors.Add(new(default, Rail(0), Rail(12)));
                }
            }
        // a town without a freeway has no gate to begin at
        if (railCells.Count == 0) yield break;

        // ---- the shortest way from one side of a freeway to the other
        var gate = railCells.Keys.First().Item1;
        var cost = new double[cells.Length];
        var before = new int[cells.Length];
        Array.Fill(cost, double.MaxValue);
        Array.Fill(before, -1);
        var next = new PriorityQueue<int, double>();
        void Reach(int to, int from, double c) { if (c < cost[to]) { (cost[to], before[to]) = (c, from); next.Enqueue(to, c); } }
        foreach (int c in railCells[(gate, -1)]) Reach(c, -1, 0);
        int last = -1;
        while (next.TryDequeue(out int c, out double so))
        {
            if (so > cost[c]) continue;
            if (cells[c] >= 0 && rails.TryGetValue(cells[c], out var rail))
            {
                if (rail == (gate, 1)) { last = c; break; }
                if (rail.Freeway != gate) foreach (int o in railCells[(rail.Freeway, -rail.Side)]) Reach(o, c, so);
            }
            int x = c % nx, y = c / nx;
            for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    if (dx == 0 && dy == 0 || x + dx < 0 || x + dx >= nx || y + dy < 0 || y + dy >= ny) continue;
                    int to = c + dy * nx + dx;
                    if (cells[to] == Kept) continue;
                    // a little for the way through a building too, so that the ring doesn't wander
                    Reach(to, c, so + Math.Sqrt(dx * dx + dy * dy) * (cells[to] == Open ? 1 : .001));
                }
        }
        if (last < 0) yield break;
        var way = new List<int>();
        for (int c = last; c >= 0; c = before[c]) way.Add(c);

        // ---- a railing for each length of it over open ground
        var inside = streets.Concat(kept).ToList();
        for (int i = 0; i + 1 < way.Count; i++)
        {
            int k = i + 1;
            while (k < way.Count && cells[way[k]] == Open) k++;
            if (k == way.Count) break;
            var (from, to) = (cells[way[i]], cells[way[k]]);
            if (from == to && k == i + 1 || rails.TryGetValue(from, out var ra) && rails.TryGetValue(to, out var rb) && ra.Freeway == rb.Freeway) { i = k - 1; continue; }
            var points = way.GetRange(i, k - i + 1).Select(At).ToList();
            i = k - 1;
            bool Free((double X, double Y) a, (double X, double Y) b)
            {
                int n = (int)(Math.Sqrt((b.X - a.X) * (b.X - a.X) + (b.Y - a.Y) * (b.Y - a.Y)) * 4) + 1;
                for (int m = 0; m <= n; m++) if (inside.Exists(r => r.Contains(a.X + (b.X - a.X) * m / n, a.Y + (b.Y - a.Y) * m / n))) return false;
                return true;
            }
            // straight from one to the other where that leaves the streets free, and otherwise around them
            var (p, q) = (points[0], points[^1]);
            for (int m = 0; m < 20; m++) { q = anchors[to].Closest(p.X, p.Y); p = anchors[from].Closest(q.X, q.Y); }
            var line = new List<(double X, double Y)> { p };
            if (!Free(p, q))
            {
                (points[0], points[^1]) = (anchors[from].Closest(points[1].X, points[1].Y), anchors[to].Closest(points[^2].X, points[^2].Y));
                line[0] = points[0];
                q = points[^1];
                for (int a = 0; a < points.Count - 1;)
                {
                    int b = points.Count - 1;
                    while (b > a + 1 && !Free(points[a], points[b])) b--;
                    if (b < points.Count - 1) line.Add(points[b]);
                    a = b;
                }
            }
            line.Add(q);
            for (int a = 0; a + 1 < line.Count; a++)
            {
                var (u, v) = (line[a], line[a + 1]);
                double length = Math.Sqrt((v.X - u.X) * (v.X - u.X) + (v.Y - u.Y) * (v.Y - u.Y));
                if (length < (line.Count == 2 ? Narrow : .05)) continue;
                int parts = (int)Math.Ceiling(length / 4);                         // short enough to follow a slope
                for (int m = 0; m < parts; m++)
                    if (!freeways.Any(f => f.Line.Locate(u.X + (v.X - u.X) * (m + .5) / parts, u.Y + (v.Y - u.Y) * (m + .5) / parts, out double s, out double off) && Math.Abs(off) < f.RailAt(s) - .3))      // one that bends soon after the town can be in the way
                    yield return new(u.X + (v.X - u.X) * m / parts, u.Y + (v.Y - u.Y) * m / parts, u.X + (v.X - u.X) * (m + 1) / parts, u.Y + (v.Y - u.Y) * (m + 1) / parts, true);
            }
        }
    }
}
