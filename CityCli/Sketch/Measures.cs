using CityGen;

namespace CityCli.Sketch;

/// <summary>
/// The shape of a town's streets in numbers, as they were measured in real towns (WORLD-NOTES.md). Grid: the largest share of street length within 10 degrees of one direction or square to it.
/// Long: the share in straight views of over 250 m, and Longest: the longest of those in m. A view is straight as long as the houses at the inside of a bend don't close it.
/// Tees: how many crossings have three arms. Square: how many have 80 degrees or more. Block: half of the blocks are larger, in hectares. Wide, Middle, Small: shares of the length.
/// </summary>
sealed record Measures(double Km, double Grid, double Long, double Longest, double Tees, double Square, double Block, double Wide, double Middle, double Small)
{
    public const double View = 250;

    public static Measures Of(Plan plan)
    {
        var net = new Net(plan);
        double all = net.Parts.Sum(p => p.Length);
        var ways = new double[90];
        foreach (var p in net.Parts)
            for (int i = 1; i < p.Line.Length; i++)
            {
                double dx = p.Line[i].X - p.Line[i - 1].X, dy = p.Line[i].Y - p.Line[i - 1].Y, d = Math.Atan2(dy, dx) * 180 / Math.PI;
                ways[(int)(d + 360) % 90] += Math.Sqrt(dx * dx + dy * dy);
            }
        double grid = Enumerable.Range(0, 90).Max(i => Enumerable.Range(i, 10).Sum(k => ways[k % 90])) / ways.Sum();

        var (straight, longest) = (0.0, 0.0);
        foreach (var line in Lines(net))
        {
            var (length, most) = Straight(line);
            straight += length;
            longest = Math.Max(longest, most);
        }

        int three = 0, crossings = 0, square = 0;
        foreach (var n in net.Nodes.Where(n => n.Arms.Count >= 3))
        {
            var arms = n.Arms.Select(a => a.Part.Leaves(a.FromA) * 180 / Math.PI).ToList();
            crossings++;
            if (arms.Count == 3) three++;
            var between = arms.SelectMany((a, i) => arms.Take(i).Select(b => Math.Abs(Math.IEEERemainder(a - b, 180)))).Where(d => d > Crossings.GoesOn).ToList();
            if (between.Count > 0 && between.Min() >= 80) square++;
        }
        var blocks = net.Blocks().Select(b => Net.Area(b.SelectMany(p => p.FromA ? p.Part.Line : p.Part.Line.Reverse()).ToList()) / 1e4).Where(a => a > .04).Order().ToList();
        double Share(Func<Road, bool> which) => net.Parts.Where(p => which(p.Road)).Sum(p => p.Length) / all;
        return new(all / 1000, grid, straight / all, longest, three / Math.Max(crossings, 1.0), square / Math.Max(crossings, 1.0), blocks.Count == 0 ? 0 : blocks[blocks.Count / 2],
            Share(r => r.Rank == 0), Share(r => r.Class == "street"), Share(r => r.Rank != 0 && r.Class != "street"));
    }

    /// <summary>A place on a line of view, and how far the houses stand from it.</summary>
    public readonly record struct Spot(double X, double Y, double Wide);

    /// <summary>Streets as a driver follows them, on over each crossing into what runs on nearly straight, also under another name.</summary>
    public static IEnumerable<List<Spot>> Lines(Net net)
    {
        var mate = new Dictionary<(Net.Part, bool), (Net.Part Part, bool FromA)>();
        foreach (var n in net.Nodes)
        {
            var pairs = n.Arms.SelectMany((a, i) => n.Arms.Take(i).Select(b => (A: a, B: b, Bend: Math.PI - Math.Abs(Math.IEEERemainder(a.Part.Leaves(a.FromA) - b.Part.Leaves(b.FromA), 2 * Math.PI))))).Where(p => p.Bend < 35 * Math.PI / 180);
            foreach (var (a, b, _) in pairs.OrderBy(p => p.Bend))
                if (!mate.ContainsKey(a) && !mate.ContainsKey(b)) (mate[a], mate[b]) = (b, a);
        }
        var done = new HashSet<Net.Part>();
        foreach (var p in net.Parts)
        {
            if (done.Contains(p)) continue;
            var (from, back) = ((Part: p, FromA: true), new HashSet<Net.Part> { p });
            while (mate.TryGetValue(from, out var m) && back.Add(m.Part)) from = (m.Part, !m.FromA);
            var line = new List<Spot>();
            for (var k = from; done.Add(k.Part);)
            {
                line.AddRange((k.FromA ? k.Part.Line : k.Part.Line.Reverse()).Select(q => new Spot(q.X, q.Y, k.Part.Road.Half + k.Part.Road.Walk)));
                if (!mate.TryGetValue((k.Part, !k.FromA), out k)) break;
            }
            yield return line;
        }
    }

    /// <summary>How much of a line lies in straight views of over 250 m, and the longest view on it.</summary>
    public static (double Length, double Longest) Straight(IReadOnlyList<Spot> line)
    {
        static double Far(Spot a, Spot b) => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));
        bool Open(int a, int b)
        {
            double dx = line[b].X - line[a].X, dy = line[b].Y - line[a].Y, l = Math.Max(Math.Sqrt(dx * dx + dy * dy), 1e-6);
            for (int i = a + 1; i < b; i++) if (Math.Abs((line[i].X - line[a].X) * dy - (line[i].Y - line[a].Y) * dx) / l > line[i].Wide) return false;
            return true;
        }
        var (longest, length, told, end) = (0.0, 0.0, 0, 0);
        for (int a = 0; a < line.Count; a++)
        {
            end = Math.Max(end, a);
            while (end + 1 < line.Count && Open(a, end + 1)) end++;
            double view = Far(line[a], line[end]);
            longest = Math.Max(longest, view);
            if (view > View)
                for (int i = Math.Max(told, a) + 1; i <= end; i++) { length += Far(line[i - 1], line[i]); told = i; }
        }
        return (length, longest);
    }
}
