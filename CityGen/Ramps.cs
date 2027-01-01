using static System.FormattableString;

namespace CityGen;

/// <summary>
/// Ramps: a lane of its own that leaves the side of a road or a deck, climbs or falls, and joins another one beside its traffic. It is a narrow deck. Along
/// the first and the last Ramp.Lane meters it lies beside the other road at its height, with no wall between the two.
/// </summary>
public sealed partial class CityBuilder
{
    /// <summary>One end of a ramp. At: the place u on the other road, and so far to the left of those who drive there. Way: 1 when they drive toward larger places.</summary>
    sealed record RampSide(string Name, int Way, double Half, double A, double B, Func<double, double, (double X, double Y)> At, Func<double, double> Height, Deck? Deck, List<(double From, double To, string What)> Shut);

    void PlaceRamps()
    {
        foreach (var plan in _plan.Ramps)
        {
            int before = _mistakes.Count;
            var (from, to) = (Side(plan, plan.From), Side(plan, plan.To));
            if (from == null || to == null) continue;
            // where the two run side by side: from the place that the plan names, the way that cars drive
            (double A, double B) leaves = (plan.From.At, plan.From.At + from.Way * Ramp.Lane), joins = (plan.To.At - to.Way * Ramp.Lane, plan.To.At);
            Room(plan, from, leaves, "leaves", plan.From.At);
            Room(plan, to, joins, "joins", plan.To.At);
            if (_mistakes.Count > before) continue;

            double From(RampSide s) => s.Half + Deck.Parapet + Ramp.Half;          // from the middle of the other road to the middle of the ramp
            IEnumerable<(double X, double Y, double Z)> Beside(RampSide s, (double A, double B) along) =>
                Enumerable.Range(0, 11).Select(i => along.A + (along.B - along.A) * i / 10).Select(u => s.At(u, From(s)) is var (x, y) ? (x, y, s.Height(u)) : default);
            var (begins, ends) = (Beside(from, leaves).ToArray(), Beside(to, joins).ToArray());
            var through = begins.Concat(plan.Via.Length > 0 ? plan.Via : Between(begins[^2], begins[^1], ends[0], ends[1])).Concat(ends).ToArray();
            (double, double) Heading((double X, double Y, double Z) a, (double X, double Y, double Z) b) => Math.Sqrt((b.X - a.X) * (b.X - a.X) + (b.Y - a.Y) * (b.Y - a.Y)) is var l ? ((b.X - a.X) / l, (b.Y - a.Y) / l) : default;
            Deck deck;
            try { deck = new Deck(plan.Name, Ramp.Half, 0, through, Heading(through[0], through[1]), Heading(through[^2], through[^1]), false); }
            catch (InvalidOperationException)
            {
                _mistakes.Add(new(plan.Line, $"{plan.Name} can't get from {from.Name} to {to.Name} in one smooth line: move the place where it joins {to.Name} further on, or lead it through points"));
                continue;
            }
            double length = deck.Line.Length, between = length - 2 * Ramp.Lane;
            string apart = plan.Via.Length == 0 ? "Move the place where it leaves {0} and the one where it joins {1} {2:0} m further apart" : "Move its points on the way {2:0} m further apart";
            string Apart(double by) => string.Format(System.Globalization.CultureInfo.InvariantCulture, apart, from.Name, to.Name, Math.Ceiling(by));
            // too steep
            // between the two roads: beside them it is as steep as they are
            var steepest = Enumerable.Range((int)Ramp.Lane, (int)Math.Max(between, 0) + 1).Select(s => (Slope: Math.Abs(deck.At(s).Slope), S: (double)s)).MaxBy(p => p.Slope);
            if (steepest.Slope > Ramp.Steepest + .001 && deck.Line.At(steepest.S) is var (sx, sy))
                _mistakes.Add(new(plan.Line, Invariant($"{plan.Name} is too steep near {sx:0},{sy:0}: 1 in {1 / steepest.Slope:0.#}, and a car needs 1 in {1 / Ramp.Steepest:0} or flatter. {Apart(between * (steepest.Slope / Ramp.Steepest - 1))}")));
            // too tight
            if (deck.Line.Tightest() is var (radius, where) && radius < Ramp.Tightest && deck.Line.At(where) is var (tx, ty))
                _mistakes.Add(new(plan.Line, Invariant($"{plan.Name} bends too tightly near {tx:0},{ty:0}: a radius of {radius:0} m, and it needs {Ramp.Tightest:0}. {Apart(between * (Math.Sqrt(Ramp.Tightest / radius) - 1))}")));
            if (_mistakes.Count > before) continue;

            // no wall between the two where they lie side by side. The other one's begins again where the ramp's own stands clear of it
            deck.Gaps.Add((0, Ramp.Lane, -1, true));
            deck.Gaps.Add((length - Ramp.Lane, length, -1, true));
            // its lane grows out of the edge of the one road and narrows into the edge of the other, and its outer wall with it
            deck.Tapers.Add((Ramp.Taper, 0));
            deck.Tapers.Add((length - Ramp.Taper, length));
            foreach (var (side, along, first) in new[] { (from, leaves, true), (to, joins, false) })
            {
                if (side.Deck is not { } other) continue;
                double far = 0;
                while (far < 60 && deck.Line.At(first ? Ramp.Lane + far : length - Ramp.Lane - far, -Ramp.Half) is var (x, y) && other.Line.Distance(x, y, 30) < other.Edge + .05) far += 1;
                // at the point of the lane the two walls meet. A deck is built in pieces of 2 m: its wall reaches up to one piece into the ramp's, and never ends short of it
                var (a, b) = first ? (along.A + side.Way, along.B + side.Way * far) : (along.A - side.Way * far, along.B - side.Way);
                other.Gaps.Add((Math.Min(a, b), Math.Max(a, b), side.Way, false));
            }
            _layout.Decks.Add(deck);
            _layout.Ramps.Add(new(deck, (from.Name, plan.From.At, from.Way), (to.Name, plan.To.At, to.Way)));
            // where it is still as low as a road it is one, in place of the sidewalk
            double Low(double s) => deck.Line.At(s) is var (x, y) ? deck.At(s).Z - (_relief?.Solid(x, y).Z ?? 0) : 0;
            var foot = _layout.Add($"foot of {plan.Name}");
            foreach (var (start, way) in new[] { (0.0, 1), (length, -1) })
            {
                if ((way > 0 ? from : to).Deck != null) continue;
                double end = start;
                while (Math.Abs(end - start) < length / 2 && Low(end + way) < GroundMap.Curb + .03) end += way;
                // as wide as the lane and its wall are there
                double full = start + way * Math.Min(Ramp.Taper, Math.Abs(end - start));
                foreach (var (a, b) in new[] { (Math.Min(start, full), Math.Max(start, full)), (Math.Min(full, end), Math.Max(full, end)) })
                    if (b > a) foot.Strips.Add(new("road", deck.Line, a, b, -deck.Edge, deck.Left(a) + Deck.Parapet, -deck.Edge, deck.Left(b) + Deck.Parapet));
            }
        }
    }

    /// <summary>
    /// Points on the way of a ramp for which the plan names none: from b, where it comes from a, to c, where it goes on to d. One even bend, or two when it only
    /// moves to the side, and a height that begins and ends level.
    /// </summary>
    static IEnumerable<(double X, double Y, double Z)> Between((double X, double Y, double Z) a, (double X, double Y, double Z) b, (double X, double Y, double Z) c, (double X, double Y, double Z) d)
    {
        static (double X, double Y) Way((double X, double Y, double Z) p, (double X, double Y, double Z) q) => Math.Sqrt((q.X - p.X) * (q.X - p.X) + (q.Y - p.Y) * (q.Y - p.Y)) is var l ? ((q.X - p.X) / l, (q.Y - p.Y) / l) : default;
        var (from, to) = (Way(a, b), Way(c, d));
        // a quarter of a circle has its handles this far out
        double far = Math.Sqrt((c.X - b.X) * (c.X - b.X) + (c.Y - b.Y) * (c.Y - b.Y)), handle = .39 * far;
        int n = Math.Max((int)(far / 12), 2);
        for (int i = 1; i < n; i++)
        {
            double t = (double)i / n, u = 1 - t, w0 = u * u * u, w1 = 3 * u * u * t, w2 = 3 * u * t * t, w3 = t * t * t;
            yield return (w0 * b.X + w1 * (b.X + from.X * handle) + w2 * (c.X - to.X * handle) + w3 * c.X, w0 * b.Y + w1 * (b.Y + from.Y * handle) + w2 * (c.Y - to.Y * handle) + w3 * c.Y, b.Z + (c.Z - b.Z) * t * t * (3 - 2 * t));
        }
    }

    /// <summary>Where the lane of a ramp lies beside a straight road on this side. The edge line of the road is dashes there.</summary>
    IEnumerable<(double From, double To)> BesideRamps(Road r, int side)
    {
        int way = r.Vertical ? -side : side;
        foreach (var end in _plan.Ramps.SelectMany(p => new[] { (p.From, At: p.From.At), (p.To, At: p.To.At - way * Ramp.Lane) }))
            if (end.Item1.On == r.Name && end.Item1.Side == SideName(r, side)) yield return (Math.Min(end.At, end.At + way * Ramp.Lane), Math.Max(end.At, end.At + way * Ramp.Lane));
    }

    /// <summary>The road or the deck that a ramp leaves or joins, or null with a mistake.</summary>
    RampSide? Side(RampPlan plan, RampEnd end)
    {
        void Bad(string m) => _mistakes.Add(new(plan.Line, m));
        if (_plan.Roads.Find(r => r.Name == end.On) is { } road)
        {
            if (road.Course != null) { Bad($"{plan.Name} leaves or joins {road.Name}, which bends or runs at an angle. So far only streets straight along x or y can have a ramp"); return null; }
            if (road.Rank != 0) { Bad($"{plan.Name} leaves or joins {road.Name}, which is a {road.Class}: a ramp needs an avenue or a main road"); return null; }
            if (end.Side != road.Sides.Plus && end.Side != road.Sides.Minus) { Bad($"'{end.Side}' is not a side of {road.Name}: {road.Sides.Plus} or {road.Sides.Minus}. Traffic keeps left, so the side says which way the ramp runs"); return null; }
            int side = end.Side == road.Sides.Plus ? 1 : -1;
            // a crossing with its zebras and the cars that wait there, and where a freeway takes over
            var shut = _crossings[road].Select(c => (c.U - c.Half - 12, c.U + c.Half + 12, $"{c.Other.Name} crosses")).ToList();
            return new(road.Name, road.Vertical ? -side : side, road.Half, road.A, road.B, (u, left) => road.At(u, side * left), u => road.At(u, 0) is var (x, y) ? _relief?.At(x, y) ?? 0 : 0, null, shut);
        }
        if (_layout.Decks.Find(d => d.Name == end.On) is { } deck && !_layout.Ramps.Exists(r => r.Deck == deck))
        {
            if (end.Side is not ("left" or "right")) { Bad($"'{end.Side}' is not a side of {deck.Name}: left or right, seen from its first point. Traffic keeps left, so the side says which way the ramp runs"); return null; }
            if (deck.Walk > 0) { Bad($"{plan.Name} leaves or joins {deck.Name}, which has sidewalks: so far a ramp can't cross them"); return null; }
            int side = end.Side == "left" ? 1 : -1;
            return new(deck.Name, side, deck.Half, 0, deck.Line.Length, (s, left) => deck.Line.At(s, side * left), s => deck.At(s).Z, deck, []);
        }
        Bad($"there is no road or deck '{end.On}' above this line. A ramp leaves or joins one of: {string.Join(", ", _plan.Roads.Where(r => r.Rank == 0 && r.Course == null).Select(r => r.Name).Concat(_plan.Decks.Select(d => d.Name)))}");
        return null;
    }

    /// <summary>Its lane beside the other road needs all of its length there, without a crossing.</summary>
    void Room(RampPlan plan, RampSide s, (double A, double B) along, string does, double at)
    {
        var (lo, hi) = (Math.Min(along.A, along.B), Math.Max(along.A, along.B));
        var shut = s.Shut.Prepend((double.NegativeInfinity, s.A, $"{s.Name} begins")).Append((s.B, double.PositiveInfinity, $"{s.Name} ends")).Where(o => o.Item1 < hi && o.Item2 > lo).ToList();
        if (shut.Count == 0) return;
        // the closest places on both sides where it fits
        bool Fits(double by) => lo + by >= s.A && hi + by <= s.B && !s.Shut.Exists(o => o.From < hi + by && o.To > lo + by);
        var moves = new[] { -1, 1 }.Select(way => Enumerable.Range(1, 2000).Select(i => (double)way * i).Where(Fits).Select(by => (double?)by).FirstOrDefault()).OfType<double>().Select(by => Invariant($"{at + by:0}")).ToList();
        string what = string.Join(" and ", shut.Select(o => o.Item3).Distinct());
        _mistakes.Add(new(plan.Line, Invariant($"{plan.Name} {does} {s.Name} at {at:0} with too little room to {(does == "leaves" ? "leave" : "merge")}: its lane runs beside {s.Name} for {Ramp.Lane:0} m, from {lo:0} to {hi:0}, and {what} there. ")
            + (moves.Count > 0 ? $"Write {string.Join(" or ", moves)} in place of {Invariant($"{at:0}")}" : $"{s.Name} has no {Ramp.Lane:0} m without a crossing")));
    }
}
