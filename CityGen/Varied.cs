namespace CityGen;

/// <summary>
/// What the word varied on a hub line does: no house stands beside its like, and none has a twin nearby. Everything is drawn as without the word, and then only
/// the houses that break this change, in an order that follows from their own IDs instead of from where they stand in the row. So an edit reaches no farther than
/// the few houses around it.
/// </summary>
public sealed partial class CityBuilder
{
    const double Apart = 61;                                                      // m between two that look the same: a little more than "citycli check" counts
    const double Empty = 4.7;                                                     // m that may stay free on a lot which gets a narrower house

    const double Tight = .2;                                                      // m that a lot may be too narrow, as for an ordered one

    /// <summary>A lot with its house, for those that are built after it.</summary>
    readonly record struct Neighbor(string Model, double X, double Y, Road Road, int Side, double From, double To);
    readonly List<Neighbor> _standing = new();
    /// <summary>The houses that the plan asks for, as if they stood already.</summary>
    List<(LotPlan Lot, Neighbor House)>? _ordered;
    /// <summary>A building that may get other colors, and those that it can have.</summary>
    readonly record struct Paintable(Layout.Section Section, Piece House, Colored Walls, Colored Roofs);
    /// <summary>Own: what a type has by itself. All: with the others that the plan allows, for when a twin of each of its own stands nearby.</summary>
    readonly record struct Colored(string[] Own, string[] All);
    readonly List<Paintable> _paintable = new();

    static double Far(double ax, double ay, double bx, double by) => Math.Sqrt((ax - bx) * (ax - bx) + (ay - by) * (ay - by));
    static Colored Allowed(string[]? asked, string[] own)
    {
        if (own.Length == 0 || asked == null) return new(own, own);
        var some = own.Where(asked.Contains).ToArray();
        return new(some.Length > 0 ? some : asked, asked);
    }

    /// <summary>The colors of a type there, without those that the area or the town doesn't allow.</summary>
    (Colored Walls, Colored Roofs) Palette(string type, Road r, int side, double u)
    {
        var (walls, roofs) = Catalog.OwnType(type) is { } own ? (own.Walls, own.Roofs) : Looks.GetValueOrDefault(type, (None, None));
        var (x, y) = r.At(u, side * (r.Front + 1.05));
        var area = _areas[r.Section].Find(a => a.Land.Contains(x, y));
        return (Allowed(area?.Walls ?? _plan.Walls, walls), Allowed(area?.Roofs ?? _plan.Roofs, roofs));
    }

    /// <summary>In how many ways a model can look there. Those with floors have enough.</summary>
    int Ways(string model, Road r, int side, double u)
    {
        string kind = Catalog.Kind(model);
        if (kind is "zakkyo" or "office" or "apartment" or "yard") return int.MaxValue;
        var (walls, roofs) = Palette(kind, r, side, u);
        return Math.Max(walls.All.Distinct().Count(), 1) * Math.Max(roofs.All.Distinct().Count(), 1);
    }

    /// <summary>Gives a lot another house of its area, or two or three, where the one beside it is of the same kind, or where more of its model stand around than it has colors.</summary>
    void Vary(Road r, int side, List<Lot> lots, Measure along, Zone area, string row, ref Lot? head, ref Lot? tail)
    {
        if (lots.Count == 0) return;
        (double U, double X, double Y) Where(Lot l) => along.U(l.Middle) is var u && r.At(u, side * r.Front) is var (x, y) ? (u, x, y) : default;
        var at = lots.Select(Where).ToList();
        // all that is less than Apart from one of these lots, also once it is cut into narrower ones
        double wide = Apart + 2 * lots.Max(l => l.Width);
        var land = new Rect(at.Min(p => p.X) - wide, at.Min(p => p.Y) - wide, at.Max(p => p.X) + wide, at.Max(p => p.Y) + wide);
        // ordered ones stay, also those along streets that are built later
        _ordered ??= _plan.Lots.Select(o => (o, o.Road.At(o.At, o.Side * o.Road.Front) is var (x, y) ? new Neighbor(Sizes(o.Type)[0].Type, x, y, o.Road, o.Side, o.At, o.At) : default)).ToList();
        var around = _standing.Where(n => land.Contains(n.X, n.Y)).Concat(_ordered.Where(p => p.Lot is var o && land.Contains(p.House.X, p.House.Y) && !lots.Exists(l => l.Order == o) && !_standing.Exists(n => n.Road == o.Road && n.Side == o.Side && o.At >= n.From && o.At < n.To)).Select(p => p.House)).ToList();
        IEnumerable<(string Model, double Far)> Others(int i) => around.Select(n => (n.Model, Far(n.X, n.Y, at[i].X, at[i].Y)))
            .Concat(lots.Select((l, j) => (l.Use.Type, j == i ? double.MaxValue : Far(at[j].X, at[j].Y, at[i].X, at[i].Y)))).Where(o => o.Item2 < Apart);
        const double wall = 1.5;                                                  // m between two lots that still stand beside each other
        IEnumerable<string> Beside(int i)
        {
            double a = along.U(lots[i].Start), b = along.U(lots[i].Start + lots[i].Width);
            if (i > 0 && lots[i].Start - lots[i - 1].Start - lots[i - 1].Width < wall) yield return Catalog.Kind(lots[i - 1].Use.Type);
            if (i + 1 < lots.Count && lots[i + 1].Start - lots[i].Start - lots[i].Width < wall) yield return Catalog.Kind(lots[i + 1].Use.Type);
            foreach (var n in _standing) if (n.Road == r && n.Side == side && (Math.Abs(n.To - a) < wall || Math.Abs(n.From - b) < wall)) yield return Catalog.Kind(n.Model);
        }
        foreach (int i in Enumerable.Range(0, lots.Count).Where(i => lots[i].Order == null).OrderBy(i => Roll($"varied {row}/{Whole(along.U(lots[i].Start))}").Unit("turn")).ThenBy(i => i))
        {
            var (lot, u) = (lots[i], at[i].U);
            var beside = Beside(i).ToHashSet();
            var others = Others(i).ToList();
            bool Fits(string model) => !beside.Contains(Catalog.Kind(model)) && others.Count(o => o.Model == model) < Ways(model, r, side, u);
            if (Fits(lot.Use.Type)) continue;
            double empty = Math.Max(Empty, lot.Width - lot.Use.Width);
            if (Can(i).Where(l => l.Width <= lot.Width + Tight && lot.Width - l.Width <= empty && Fits(l.Type)).OrderBy(l => Rarity(i, l) + .03 * (lot.Width - l.Width)).ThenBy(l => l.Type, StringComparer.Ordinal).FirstOrDefault() is { } best) lot.Use = best;
        }
        // where a wide one stands beside its like and no other is as wide, two or three narrow ones take its place
        for (int i = lots.Count - 1; i >= 0; i--)
        {
            var lot = lots[i];
            if (lot.Order != null || !Beside(i).Contains(Catalog.Kind(lot.Use.Type))) continue;
            var (u, beside) = (at[i].U, Beside(i).ToHashSet());
            var others = Others(i).ToList();
            var can = Can(i).Where(l => !beside.Contains(Catalog.Kind(l.Type))).OrderBy(l => l.Type, StringComparer.Ordinal).ToArray();
            List<Land> best = [];
            double score = double.MaxValue;
            void Try(List<Land> so, double left)
            {
                if (so.Count > 1 && left <= Empty && so.Average(l => Rarity(i, l)) + .03 * left is var s && s < score) (score, best) = (s, so.ToList());
                if (so.Count == 3) return;
                foreach (var l in can)
                {
                    if (l.Width > left + Tight || so.Exists(o => Catalog.Kind(o.Type) == Catalog.Kind(l.Type)) || others.Count(o => o.Model == l.Type) >= Ways(l.Type, r, side, u)) continue;
                    so.Add(l);
                    Try(so, left - l.Width);
                    so.RemoveAt(so.Count - 1);
                }
            }
            Try([], lot.Width);
            if (best.Count == 0) continue;
            double pad = (lot.Width - best.Sum(l => l.Width)) / best.Count, start = lot.Start;
            lots.RemoveAt(i);
            at.RemoveAt(i);
            for (int k = 0; k < best.Count; k++)
            {
                lots.Insert(i + k, new Lot { Road = r, Side = side, Index = lot.Index + k, Start = start, Use = best[k], Width = best[k].Width + pad, Corner = k == 0 && lot.Corner < 0 || k == best.Count - 1 && lot.Corner > 0 ? lot.Corner : 0 });
                at.Insert(i + k, Where(lots[i + k]));
                start += best[k].Width + pad;
            }
            if (lot == head) head = lots[i];
            if (lot == tail) tail = lots[i + best.Count - 1];
        }

        IEnumerable<Land> Can(int i) => (Thins(r) ? Uses(area, Density(r, side, at[i].U, false)) : Uses(area)).Where(l => l.Weight > 0);
        // how much of a kind there is around a lot already, by how often the area wants it
        double Rarity(int i, Land l) => (.05 + Others(i).Where(o => Catalog.Kind(o.Model) == Catalog.Kind(l.Type)).Sum(o => 1 / (8 + o.Far))) / Math.Sqrt(l.Weight)
            + .02 * Roll($"varied {row}/{Whole(along.U(lots[i].Start))}").Unit(l.Type);
    }

    /// <summary>Gives other colors to a house where another one of its model in the same colors stands around.</summary>
    void Spread()
    {
        if (!_plan.Varied) return;
        var all = _layout.Sections.SelectMany(s => s.Pieces.Where(p => Catalog.IsBuilding(p.Name))).Select(p => new Painted(p)).ToList();
        var free = _paintable.ToDictionary(p => p.House, p => p, (IEqualityComparer<Piece>)ReferenceEqualityComparer.Instance);
        foreach (var h in all) h.Settled = !free.ContainsKey(h.House);
        foreach (var h in all.Where(h => free.ContainsKey(h.House)).OrderBy(h => Roll(free[h.House].Section.Title).Unit("turn")).ThenBy(h => free[h.House].Section.Title, StringComparer.Ordinal))
        {
            h.Settled = true;
            var near = all.Where(o => o != h && Far(o.House.X, o.House.Y, h.House.X, h.House.Y) < Apart).Select(o => (Other: o, Far: Far(o.House.X, o.House.Y, h.House.X, h.House.Y))).ToList();
            double Twin(string[] paint) => near.Where(n => n.Other.Settled && n.Other.Same(h.House.Name, paint)).Select(n => n.Far).Append(Apart).Min();
            if (Twin(h.Paint) >= Apart) continue;
            var (section, house, walls, roofs) = free[h.House];
            var dice = Roll(section.Title);
            h.Paint = (from w in walls.All.Distinct().DefaultIfEmpty(h.Paint.ElementAtOrDefault(0) ?? "") from f in roofs.All.Distinct().DefaultIfEmpty(h.Paint.ElementAtOrDefault(1) ?? "") select h.Paint.Length < 2 ? h.Paint.Length == 0 ? h.Paint : [w] : new[] { w, f })
                .OrderByDescending(Twin).ThenBy(p => (walls.Own.Length > 0 && !walls.Own.Contains(p[0]) ? 1 : 0) + (roofs.Own.Length > 0 && !roofs.Own.Contains(p[1]) ? 1 : 0))
                .ThenBy(p => near.Count(n => !n.Other.Settled && n.Other.Same(h.House.Name, p)))          // so that the others can keep theirs
                .ThenBy(p => near.Where(n => n.Far < 13).Sum(n => n.Other.Paint.Zip(p).Count(c => c.First != "" && c.First == c.Second)))
                .ThenBy(p => dice.Unit(string.Join(' ', p))).First();
            section.Pieces[section.Pieces.FindIndex(p => ReferenceEquals(p, house))] = house with { Paint = h.Paint };
        }
    }

    sealed class Painted(Piece house)
    {
        public readonly Piece House = house;
        public string[] Paint = house.Paint;
        public bool Settled;
        public bool Same(string model, string[] paint) => House.Name == model && Paint.AsSpan().SequenceEqual(paint);
    }
}
