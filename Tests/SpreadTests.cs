using System.Numerics;
using CityCelTest;
using Xunit;

/// <summary>Spread goes on from many places at once. It has to find the same parts as going on from one place after the other.</summary>
public class SpreadTests
{
    [Theory]
    [InlineData(.55)]
    [InlineData(.62)]                                                // about where the parts grow over the whole ground, with the most detours
    [InlineData(.8)]
    public void The_parts_are_those_that_hang_together(double free)
    {
        // over the borders of blocks, and on both sides of 0
        const int From = -150, To = 150;
        var random = new Random(3);
        var open = new HashSet<(int X, int Y)>();
        for (int x = From; x < To; x++) for (int y = From; y < To; y++) if (random.NextDouble() < free) open.Add((x, y));
        var starts = Enumerable.Range(0, 400).Select(_ => (X: random.Next(From, To), Y: random.Next(From, To))).ToArray();

        var part = new Dictionary<(int, int), int>();
        foreach (var start in starts)
        {
            if (!open.Contains(start) || !part.TryAdd(start, part.Count)) continue;
            var (next, number) = (new Queue<(int X, int Y)>([start]), part[start]);
            while (next.TryDequeue(out var c))
                foreach (var n in new[] { (c.X + 1, c.Y), (c.X - 1, c.Y), (c.X, c.Y + 1), (c.X, c.Y - 1) })
                    if (open.Contains(n) && part.TryAdd(n, number)) next.Enqueue(n);
        }

        var found = new Spread(p => open.Contains(((int)p.X, (int)p.Y)), starts);
        var names = new Dictionary<int, int>();
        for (int x = From; x < To; x++)
            for (int y = From; y < To; y++)
            {
                int was = part.GetValueOrDefault((x, y), -1), now = found.Part((x, y));
                Assert.Equal(was < 0, now < 0);
                if (was >= 0 && !names.TryAdd(was, now)) Assert.Equal(names[was], now);
            }
        Assert.Equal(names.Count, names.Values.Distinct().Count());
        Assert.True(names.Count > 1);
    }
}
