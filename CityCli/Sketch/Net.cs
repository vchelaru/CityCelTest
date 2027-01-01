using CityGen;

namespace CityCli.Sketch;

/// <summary>The streets of a town as crossings and the pieces of street between them, and the blocks that lie between those.</summary>
sealed class Net
{
    public const double Step = 4;
    public sealed class Node { public double X, Y; public readonly List<(Road Road, double U)> On = new(); public readonly List<(Part Part, bool FromA)> Arms = new(); }
    /// <summary>One piece of a road, from one crossing or end to the next. Line: places on it, about every Step meters.</summary>
    public sealed record Part(Road Road, double U0, double U1, Node A, Node B, (double X, double Y)[] Line)
    {
        public double Length => U1 - U0;
        /// <summary>The way it leaves one of its ends, seen 12 m on, in radians.</summary>
        public double Leaves(bool fromA)
        {
            double far = Math.Min(12, Length), u = fromA ? U0 : U1;
            var (p, q) = (Road.At(u, 0), Road.At(fromA ? u + far : u - far, 0));
            return Math.Atan2(q.Y - p.Y, q.X - p.X);
        }
    }

    public readonly List<Node> Nodes = new();
    public readonly List<Part> Parts = new();

    public Net(Plan plan)
    {
        var crossings = new Crossings(plan);
        Node At(Road r, double u)
        {
            var (x, y) = r.At(u, 0);
            var n = Nodes.Find(n => (n.X - x) * (n.X - x) + (n.Y - y) * (n.Y - y) < 36);
            if (n == null) Nodes.Add(n = new() { X = x, Y = y });
            if (!n.On.Exists(o => o.Road == r && Math.Abs(o.U - u) < 6)) n.On.Add((r, u));
            return n;
        }
        foreach (var r in plan.Roads)
        {
            var at = new List<double>();
            foreach (double u in crossings[r].Select(c => c.U).Concat(crossings.Joints.Where(j => j.A == r).Select(j => j.U)).Concat(crossings.Joints.Where(j => j.B == r).Select(j => j.V)).Append(r.A).Append(r.B).Select(u => Math.Clamp(u, r.A, r.B)).Order())
                if (at.Count == 0 || u - at[^1] >= 6) at.Add(u);
                else if (u == r.B && at.Count > 1) at[^1] = u;
            var nodes = at.ConvertAll(u => At(r, u));
            for (int i = 1; i < at.Count; i++)
            {
                if (nodes[i] == nodes[i - 1]) continue;
                int n = Math.Max((int)((at[i] - at[i - 1]) / Step), 1);
                var (from, to) = (at[i - 1], at[i]);
                var part = new Part(r, from, to, nodes[i - 1], nodes[i], [.. Enumerable.Range(0, n + 1).Select(k => r.At(from + (to - from) * k / n, 0))]);
                Parts.Add(part);
                part.A.Arms.Add((part, true));
                part.B.Arms.Add((part, false));
            }
        }
    }

    /// <summary>Every block: the pieces around it, counterclockwise. Streets that end inside of one are left out.</summary>
    public List<List<(Part Part, bool FromA)>> Blocks()
    {
        var gone = new HashSet<Part>();
        for (bool more = true; more;)
        {
            more = false;
            foreach (var n in Nodes)
                if (n.Arms.Where(a => !gone.Contains(a.Part)).ToList() is { Count: 1 } last) { gone.Add(last[0].Part); more = true; }
        }
        var next = new Dictionary<(Part, bool), (Part, bool)>();
        foreach (var n in Nodes)
        {
            var arms = n.Arms.Where(a => !gone.Contains(a.Part)).OrderBy(a => a.Part.Leaves(a.FromA)).ToList();
            // whoever comes in by one leaves by the next one clockwise, and so has the block on the left
            for (int i = 0; i < arms.Count; i++) next[(arms[i].Part, !arms[i].FromA)] = arms[(i + arms.Count - 1) % arms.Count];
        }
        var (seen, blocks) = (new HashSet<(Part, bool)>(), new List<List<(Part, bool)>>());
        foreach (var first in next.Keys)
        {
            var block = new List<(Part Part, bool FromA)>();
            for (var k = first; seen.Add(k); k = next[k]) block.Add(k);
            if (block.Count > 0 && Area(block.SelectMany(b => b.FromA ? b.Part.Line : b.Part.Line.Reverse()).ToList()) > 0) blocks.Add(block);
        }
        return blocks;
    }

    /// <summary>In m², more than 0 when the line runs counterclockwise.</summary>
    public static double Area(IReadOnlyList<(double X, double Y)> line)
    {
        double a = 0;
        for (int i = 0; i < line.Count; i++) a += line[i].X * line[(i + 1) % line.Count].Y - line[i].Y * line[(i + 1) % line.Count].X;
        return a / 2;
    }
}
