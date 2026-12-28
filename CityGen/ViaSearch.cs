namespace CityGen;

/// <summary>Looks for via points that give a freeway no tight bend and lead it past everything in its way.</summary>
static class ViaSearch
{
    /// <summary>
    /// The sets found, in whole meters: first the plan's own points, moved as little as it found, then others, short lines first. The same question always gets
    /// the same answer. free says whether a freeway can run at a place; its last argument is true near the two ends.
    /// </summary>
    public static List<List<(double X, double Y)>> Find((double X, double Y) from, (double X, double Y) fromWay, (double X, double Y) to, (double X, double Y) toWay,
        IReadOnlyList<(double X, double Y)> own, double radius, Func<double, double, bool, bool> free)
    {
        var random = new Random(1);
        double apart = Math.Max(Far(from, to), 300), limit = 1 / (radius * 1.04);
        var good = new List<(List<(double X, double Y)> Via, bool Own, double Length)>();

        // starts: the plan's points, none, and points on arcs to both sides, for lines that leave one end and reach the other gently
        var starts = new List<List<(double X, double Y)>> { own.ToList(), new() };
        for (int i = 0; i < 1500; i++)
        {
            int count = 1 + i % 3;
            double side = (random.NextDouble() - .5) * apart * 1.6, reachA = (.3 + random.NextDouble()) * 400, reachB = (.3 + random.NextDouble()) * 400;
            (double X, double Y) a = (from.X + fromWay.X * reachA, from.Y + fromWay.Y * reachA), b = (to.X - toWay.X * reachB, to.Y - toWay.Y * reachB);
            starts.Add(Enumerable.Range(0, count).Select(k =>
            {
                double t = count == 1 ? .5 : k / (count - 1.0), bulge = side * 4 * t * (1 - t);
                return (a.X + (b.X - a.X) * t - (b.Y - a.Y) / apart * bulge, a.Y + (b.Y - a.Y) * t + (b.X - a.X) / apart * bulge);
            }).ToList());
        }
        foreach (var (start, i) in starts.Select((s, i) => (s, i)))
        {
            if (i >= 90 && good.Count > 0) break;                                 // it looks longer only when nothing is found
            var via = start.ToList();
            double cost = Cost(via), stride = 160;
            for (int n = 0; n < 160 && cost > 0 && via.Count > 0; n++)
            {
                int k = random.Next(via.Count);
                var old = via[k];
                double angle = random.NextDouble() * 2 * Math.PI, far = stride * random.NextDouble();
                via[k] = (old.X + Math.Cos(angle) * far, old.Y + Math.Sin(angle) * far);
                double now = Cost(via);
                if (now < cost) cost = now;
                else (via[k], stride) = (old, Math.Max(stride * .985, 12));
            }
            if (cost > 0) continue;
            via = via.Select(p => (Math.Round(p.X), Math.Round(p.Y))).ToList();
            good.Add((via, start == starts[0], Along(Look(via))[^1]));
        }
        return good.OrderBy(g => !g.Own).ThenBy(g => g.Length).Select(g => g.Via).ToList();

        List<(double X, double Y, double Bend)> Look(List<(double X, double Y)> via) => Curve.Look(via.Prepend(from).Append(to).ToList(), fromWay, toWay, 15);

        // 0 when everything is right, and otherwise how much is wrong
        double Cost(List<(double X, double Y)> via)
        {
            var line = Look(via);
            var at = Along(line);
            double cost = 0;
            for (int i = 0; i < line.Count; i++)
            {
                if (line[i].Bend > limit) cost += Math.Min(line[i].Bend / limit - 1, 20);
                if (!free(line[i].X, line[i].Y, Math.Min(at[i], at[^1] - at[i]) <= 60)) cost += 3;
            }
            // it may not come near itself again
            for (int i = 0; i < line.Count; i += 2)
                for (int j = i + 1; j < line.Count; j += 2)
                    if (at[j] - at[i] > 120 && Far((line[i].X, line[i].Y), (line[j].X, line[j].Y)) < 60) cost += 3;
            return cost;
        }

        static double[] Along(List<(double X, double Y, double Bend)> line)
        {
            var at = new double[line.Count];
            for (int i = 1; i < line.Count; i++) at[i] = at[i - 1] + Far((line[i].X, line[i].Y), (line[i - 1].X, line[i - 1].Y));
            return at;
        }
    }

    static double Far((double X, double Y) a, (double X, double Y) b) => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));
}
