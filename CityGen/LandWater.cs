namespace CityGen;

/// <summary>The rivers as they are drawn: each a line with a level that only falls, from where its valley is no longer steep to the sea or into another one.</summary>
public sealed partial class Land
{
    /// <summary>Half: half the width of the water.</summary>
    public sealed record Stream(string Name, (Spot At, double Level, double Half)[] Points);
    public readonly List<Stream> Streams = new();

    /// <summary>What the land is at a place, in smooth parts. Water: the level of the closest water. Bank: meters to its edge, below 0 on the water.</summary>
    public readonly record struct Shape(double Z, double Water, double Bank);

    /// <summary>How far from its edge the level of a river is known.</summary>
    public const double Banks = 40;
    readonly record struct Reach(Spot A, Spot Way, double Per, double Level, double Dlevel, double Half, double Dhalf, int Stream, double From, double Long);
    readonly Dictionary<(int, int), List<Reach>> _reaches = new();
    const double Steepest = .3, Away = 62;                    // as far as a town levels the ground around it, see LandGround.Natural

    void Pour()
    {
        foreach (var r in Rivers.Where(r => r.Level < 3))
        {
            // a point every few meters, on a line without corners
            var line = Round(Round(r.Nodes)).Select(n => n.At).ToList();
            line = Even(Past(Even(line, 8), 1 + r.To / 2), 8);
            line = Even(Round(Round(line.Select(p => new Node(p, 0, 0)).ToArray())).Select(n => n.At).ToList(), 8);
            int n = line.FindIndex(p => !Bounds.Contains(p.X, p.Y)) is >= 0 and var over ? over : line.Count;
            if (n < 60) continue;
            line = line.Take(n).ToList();
            var ground = line.Select(p => Dry(p.X, p.Y, true) is var g && g.Water > -1e8 ? g.Water : g.Z - .7).ToArray();
            var level = ground.ToArray();
            for (int i = 1; i < n; i++) level[i] = Math.Min(level[i], level[i - 1]);
            // into another one that is there already, at its level
            var last = line[^1];
            var into = Streams.Where(s => s.Name != r.Name).Select(s => (s, At: s.Points.MinBy(p => (p.At - last).Length))).Where(s => (s.At.At - last).Length < s.At.Half + 30).OrderBy(s => (s.At.At - last).Length).Select(s => (double?)s.At.Level).FirstOrDefault();
            double end = into ?? (level[^1] < 6 ? 0 : -1e9);
            if (end > -1e8)
                for (int i = 0; i < n; i++)
                {
                    double t = Smooth(1 - (n - 1 - i) * 8 / 160.0);
                    level[i] = Math.Max(level[i] + (Math.Min(end, level[i]) - level[i]) * t, end);
                }
            // level pools and steps become an even fall
            var even = new double[n];
            for (int i = 0; i < n; i++)
            {
                int k = Math.Min(Math.Min(i, n - 1 - i), 8);
                for (int j = i - k; j <= i + k; j++) even[i] += level[j] / (2 * k + 1);
            }
            for (int i = 1; i < n; i++) even[i] = Math.Min(even[i], even[i - 1]);
            int first = 0;
            for (int i = 12; i < n; i++) if (even[i - 12] - even[i] > Steepest * 12 * 8 || ground[i] > even[i] + 12) first = i;
            if (n - first < 60) continue;
            var points = Enumerable.Range(first, n - first).Select(i => (line[i], even[i], Math.Max(r.From + (r.To - r.From) * i / (n - 1), 5) / 2)).ToArray();
            Streams.Add(new(r.Name, points));
        }
        Reaches();
    }

    /// <summary>Which piece of which river is near each place.</summary>
    void Reaches()
    {
        _reaches.Clear();
        for (int stream = 0; stream < Streams.Count; stream++)
        {
            var points = Streams[stream].Points;
            double from = 0;
            for (int i = 0; i + 1 < points.Length; i++)
            {
                var (a, b) = (points[i], points[i + 1]);
                var way = b.Item1 - a.Item1;
                var reach = new Reach(a.Item1, way, 1 / Math.Max(way.X * way.X + way.Y * way.Y, 1e-9), a.Item2, b.Item2 - a.Item2, a.Item3, b.Item3 - a.Item3, stream, from, way.Length);
                from += way.Length;
                double far = Banks + Math.Max(a.Item3, b.Item3) + 1;
                for (int x = (int)Math.Floor((Math.Min(a.Item1.X, b.Item1.X) - far) / Cell); x <= (int)Math.Floor((Math.Max(a.Item1.X, b.Item1.X) + far) / Cell); x++)
                    for (int y = (int)Math.Floor((Math.Min(a.Item1.Y, b.Item1.Y) - far) / Cell); y <= (int)Math.Floor((Math.Max(a.Item1.Y, b.Item1.Y) + far) / Cell); y++)
                    {
                        if (!_reaches.TryGetValue((x, y), out var l)) _reaches[(x, y)] = l = new();
                        l.Add(reach);
                    }
            }
        }
    }

    /// <summary>
    /// Leads a river lower where a bridge leaves it no room, and where the ground on one side of it is lower than its water, as on the side of a mountain. least: the highest that its water can be
    /// under a bridge. It falls sooner before there, a bit steeper than it did, and goes on level after it until its bed is as low, so it still only runs down. The rest of it stays as it was.
    /// The roads are laid before this, so none of them moves for it.
    /// </summary>
    public void Lower(Func<Spot, double> least)
    {
        const double steeper = .08;
        bool lower = false;
        for (int r = 0; r < Streams.Count; r++)
        {
            var points = Streams[r].Points;
            // it still ends at the level of the river that it runs into, which may be lower now
            var last = points[^1];
            double end = last.Level;
            for (int o = 0; o < r; o++) if (Streams[o].Points.MinBy(p => (p.At - last.At).Length) is var to && (to.At - last.At).Length < to.Half + 30) end = Math.Min(end, to.Level);
            var level = points.Select((p, i) => Math.Min(Math.Min(p.Level, least(p.At)), Math.Max(LowSide(points, i), end))).ToArray();
            level[^1] = Math.Min(level[^1], end);
            if (level.Zip(points, (l, p) => l < p.Level).All(l => !l)) continue;
            for (int i = 1; i < level.Length; i++) level[i] = Math.Min(level[i], level[i - 1]);
            for (int i = level.Length - 2; i >= 0; i--) level[i] = Math.Min(level[i], points[i].Level - (points[i + 1].Level - level[i + 1]) + steeper * (points[i + 1].At - points[i].At).Length);
            Streams[r] = Streams[r] with { Points = points.Select((p, i) => p with { Level = level[i] }).ToArray() };
            lower = true;
        }
        if (lower) Reaches();
    }

    /// <summary>How high the ground beside a river is on its lower side, 10 and 15 m from the water. Ground under the sea or a lake does not count.</summary>
    double LowSide((Spot At, double Level, double Half)[] points, int i)
    {
        var way = (points[Math.Min(i + 1, points.Length - 1)].At - points[Math.Max(i - 1, 0)].At).Unit;
        double low = 1e9;
        foreach (double off in new[] { -15, -10, 10, 15 })
        {
            var p = points[i].At + new Spot(-way.Y, way.X) * (off + Math.Sign(off) * points[i].Half);
            if (Dry(p.X, p.Y, true) is var g && g.Water < -1e8) low = Math.Min(low, g.Z);
        }
        return low;
    }

    static List<Spot> Even(List<Spot> line, double step)
    {
        double length = 0;
        for (int i = 1; i < line.Count; i++) length += (line[i] - line[i - 1]).Length;
        int n = Math.Max((int)(length / step), 1);
        var even = new List<Spot> { line[0] };
        double at = 0;
        for (int i = 1; i < line.Count; i++)
        {
            double l = (line[i] - line[i - 1]).Length;
            while (even.Count < n && even.Count * length / n <= at + l) even.Add(line[i - 1] + (line[i] - line[i - 1]) * ((even.Count * length / n - at) / Math.Max(l, 1e-9)));
            at += l;
        }
        even.Add(line[^1]);
        return even;
    }

    /// <summary>The same line led around the towns, which have no bed for it.</summary>
    List<Spot> Past(List<Spot> line, double half)
    {
        foreach (var t in Towns)
        {
            var r = t.Level.Grow(half + Away);
            int a = line.FindIndex(p => r.Contains(p.X, p.Y)), b = line.FindLastIndex(p => r.Contains(p.X, p.Y));
            if (a <= 0 || b >= line.Count - 1) continue;
            // along the edge, the shorter way
            double w = r.X1 - r.X0, h = r.Y1 - r.Y0, whole = 2 * (w + h);
            double Along(Spot p)
            {
                double left = p.X - r.X0, right = r.X1 - p.X, low = p.Y - r.Y0, high = r.Y1 - p.Y, least = Math.Min(Math.Min(left, right), Math.Min(low, high));
                return least == low ? left : least == right ? w + low : least == high ? w + h + right : 2 * w + h + high;
            }
            Spot On(double s) => (s = (s % whole + whole) % whole) < w ? new(r.X0 + s, r.Y0) : s < w + h ? new(r.X1, r.Y0 + s - w) : s < 2 * w + h ? new(r.X1 - (s - w - h), r.Y1) : new(r.X0, r.Y1 - (s - 2 * w - h));
            double from = Along(line[a]), by = Along(line[b]) - from;
            if (by > whole / 2) by -= whole; else if (by < -whole / 2) by += whole;
            int n = Math.Max((int)(Math.Abs(by) / 30), 1);
            line = [.. line.Take(a), .. Enumerable.Range(0, n + 1).Select(i => On(from + by * i / n)), .. line.Skip(b + 1)];
        }
        return line;
    }

    /// <summary>The closest river: meters to its edge, below 0 on the water, and its level.</summary>
    public (double Bank, double Level) ToStream(double x, double y)
    {
        double best = 1e3, level = 0;
        if (_reaches.TryGetValue(((int)Math.Floor(x / Cell), (int)Math.Floor(y / Cell)), out var near))
            foreach (var r in near)
            {
                var (d, t) = To(new(x, y), r.A, r.Way, r.Per);
                d -= r.Half + r.Dhalf * t;
                if (d < best) (best, level) = (d, r.Level + r.Dlevel * t);
            }
        return (best, level);
    }

    /// <summary>
    /// The level of the highest water beside a road, or a lot below 0 when there is none: up to 60 m from its edge, as far as one sees both at once.
    /// Not water behind a ridge, and not a stream that comes down a slope across the road: it falls more steeply than a road can climb, and runs to the bridge from above. way: along the road; half: half its width.
    /// </summary>
    public double Beside(Spot at, Spot way, double half)
    {
        const double far = 60, step = 2, across = 40 * Math.PI / 180, ridge = 2, steep = .08;
        double level = -1e9;
        foreach (int side in new[] { -1, 1 })
        {
            double top = -1e9;
            for (double off = half; off <= half + far; off += step)
            {
                var p = at + new Spot(-way.Y, way.X) * (off * side);
                var (z, water, bank) = Shaped(p.X, p.Y);
                if (bank >= 0) { top = Math.Max(top, z); continue; }
                if (water <= level || top > water + ridge) continue;
                if (Along(p) is var (river, falls) && falls > steep && Math.Abs(river.X * way.X + river.Y * way.Y) < Math.Cos(across)) continue;
                level = water;
            }
        }
        return level;
    }

    /// <summary>The way a river runs at a place on its water, and how steeply it falls there. Nothing where there is none.</summary>
    public (Spot Way, double Falls) Along(Spot p)
    {
        double best = 0;
        (Spot, double) along = default;
        if (_reaches.TryGetValue(((int)Math.Floor(p.X / Cell), (int)Math.Floor(p.Y / Cell)), out var near))
            foreach (var r in near)
            {
                var (d, t) = To(p, r.A, r.Way, r.Per);
                d -= r.Half + r.Dhalf * t;
                if (d < best) (best, along) = (d, (r.Way.Unit, -r.Dlevel / r.Long));
            }
        return along;
    }

    /// <summary>The river whose water is at a place, by its number in Streams, or -1.</summary>
    public int StreamAt(double x, double y) => StreamBy(x, y, 0);

    /// <summary>The closest river, by its number, or -1. most: no farther from its edge than this.</summary>
    public int StreamBy(double x, double y, double most = Banks)
    {
        double best = most;
        int stream = -1;
        if (_reaches.TryGetValue(((int)Math.Floor(x / Cell), (int)Math.Floor(y / Cell)), out var near))
            foreach (var r in near)
            {
                var (d, t) = To(new(x, y), r.A, r.Way, r.Per);
                d -= r.Half + r.Dhalf * t;
                if (d < best) (best, stream) = (d, r.Stream);
            }
        return stream;
    }

    /// <summary>
    /// Where a place in a river is: meters down along it and to the left of its middle, and how much it flows there, 0 to 1. Close to where a river ends in another one, in a lake or in the
    /// sea it is 0 for both, so that what is painted along the one goes over into the other.
    /// </summary>
    public (double Along, double Left, double Flows) Flow(int stream, double x, double y)
    {
        double best = 1e9, along = 0, left = 0;
        var p = new Spot(x, y);
        if (_reaches.TryGetValue(((int)Math.Floor(x / Cell), (int)Math.Floor(y / Cell)), out var near))
            foreach (var r in near)
            {
                if (r.Stream != stream) continue;
                var (d, t) = To(p, r.A, r.Way, r.Per);
                if (d >= best) continue;
                (best, along) = (d, r.From + t * r.Long);
                left = (r.Way.X * (y - r.A.Y) - r.Way.Y * (x - r.A.X)) / r.Long;
            }
        double calm = Shaped(x, y, false).Bank;
        foreach (var s in Streams) calm = Math.Min(calm, (s.Points[^1].At - p).Length - 25);
        return (along, left, Math.Clamp(calm / 40, 0, 1));
    }

    /// <summary>The land with a shore for each water, for what is drawn and driven on. streams: also the rivers, not only the sea and the lakes.</summary>
    public Shape Shaped(double x, double y, bool streams = true)
    {
        var (z, _, _, _) = Dry(x, y, true);
        double water = -1e9, bank = 1e3;
        void Shore(double off, double level, double deep)
        {
            if (off >= Banks) return;
            z = Math.Min(z, Math.Max(level + .4 * off + 1.5 * Math.Max(off - 5, 0), level - deep));
            if (off < bank) (water, bank) = (level, off);
        }
        if (z < 45) Shore(this.Shore(x, y), 0, 40);
        foreach (var lake in Lakes)
            if (Math.Abs(lake.Edge[0].X - x) < 1500 && Math.Abs(lake.Edge[0].Y - y) < 1500)
            {
                var p = new Spot(x, y);
                double d = 1e9;
                for (int i = 0; i < lake.Edge.Length; i++) { Spot a = lake.Edge[i], w = lake.Edge[(i + 1) % lake.Edge.Length] - a; d = Math.Min(d, To(p, a, w, 1 / Math.Max(w.X * w.X + w.Y * w.Y, 1e-9)).D); }
                if (Inside(lake.Edge, x, y)) d = -d;
                if (d < Banks && bank > 0) z = Math.Max(z, lake.Z + .4 - .4 * Math.Max(d - 4, 0));
                Shore(d, lake.Z, 1.5);
            }
        if (!streams) return new(z, water, bank);
        var (off, level) = ToStream(x, y);
        // on the low side of a slope the bank holds the water
        if (off < Banks && bank > 0) z = Math.Max(z, level + .4 - .4 * Math.Max(off - 4, 0));
        foreach (var t in Towns) if (off < Banks) off = Math.Max(off, 16 - Math.Max(Math.Max(t.Level.X0 - x, x - t.Level.X1), Math.Max(t.Level.Y0 - y, y - t.Level.Y1)));
        Shore(off, level, 2.5);
        return new(z, water, bank);
    }
}
