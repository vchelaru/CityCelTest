using System.Numerics;

namespace CityCelTest;

/// <summary>
/// The parts of a ground that hang together, in squares of a meter with whole numbers in their middles: from each free one it goes on to the four beside it. It begins at many
/// places at once and works on all processors, block by block. Only what can be reached from these places is looked at.
/// </summary>
sealed class Spread
{
    const int Side = 64;
    /// <summary>Of: by square, 0: nobody looked yet, -1: not free, or the number of the part that it was found in.</summary>
    sealed class Block { public readonly int[] Of = new int[Side * Side]; }
    readonly record struct Step(int X, int Y, int From);             // From: the part that comes from the block beside it, or 0

    readonly Dictionary<(int, int), Block> _blocks = new();
    readonly List<int> _same = [0];                                  // of a part: another one that it hangs together with, or itself

    public Spread(Func<Vector2, bool> free, IEnumerable<(int X, int Y)> starts)
    {
        var next = starts.Select(s => new Step(s.X, s.Y, 0));
        int parts = 0;
        while (true)
        {
            var work = next.GroupBy(s => (s.X >> 6, s.Y >> 6)).Select(g => (Block: _blocks.TryGetValue(g.Key, out var b) ? b : _blocks[g.Key] = new(), Steps: g.ToArray())).ToArray();
            if (work.Length == 0) break;
            var done = work.AsParallel().Select(w => Fill(w.Block, w.Steps)).ToArray();
            while (_same.Count <= parts) _same.Add(_same.Count);
            foreach (var (a, b) in done.SelectMany(d => d.Meets)) _same[Root(a)] = Root(b);
            next = done.SelectMany(d => d.Out);
        }

        (List<Step> Out, List<(int, int)> Meets) Fill(Block block, Step[] steps)
        {
            var (leave, meets, line) = (new List<Step>(), new List<(int, int)>(), new Queue<(int, int)>());
            foreach (var s in steps)
            {
                int part = s.From;
                Try(s.X, s.Y);
                while (line.TryDequeue(out var c))
                {
                    Go(c.Item1 + 1, c.Item2);
                    Go(c.Item1 - 1, c.Item2);
                    Go(c.Item1, c.Item2 + 1);
                    Go(c.Item1, c.Item2 - 1);
                }

                void Go(int x, int y)
                {
                    if (x >> 6 != s.X >> 6 || y >> 6 != s.Y >> 6) leave.Add(new(x, y, part));
                    else Try(x, y);
                }
                void Try(int x, int y)
                {
                    ref int of = ref block.Of[(y & Side - 1) * Side + (x & Side - 1)];
                    if (of == 0)
                    {
                        if (!free(new(x, y))) { of = -1; return; }
                        if (part == 0) part = Interlocked.Increment(ref parts);
                        of = part;
                        line.Enqueue((x, y));
                    }
                    else if (of > 0 && of != part && part != 0) meets.Add((part, of));
                }
            }
            return (leave, meets);
        }
    }

    int Root(int part)
    {
        while (_same[part] != part) part = _same[part] = _same[_same[part]];
        return part;
    }

    /// <summary>The part that a square is in: the same number for all that hang together. -1: it is not free, or can't be reached from any of the places.</summary>
    public int Part((int X, int Y) at) => _blocks.TryGetValue((at.X >> 6, at.Y >> 6), out var b) && b.Of[(at.Y & Side - 1) * Side + (at.X & Side - 1)] is > 0 and var part ? Root(part) : -1;
}
