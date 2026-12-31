using CityGen;

namespace CityCli;

/// <summary>What reaches into a road on columns: houses, signs, trees and lights beside it that a car up there would drive through.</summary>
static class IntoDecks
{
    const double Car = 4, Reach = 30, Least = .5;           // m over the road that have to be free, how far from it something can stand that reaches into it, and what may, as its edge is no lane

    /// <summary>Each kind of thing is told once for each road, where it reaches in the farthest.</summary>
    public static IEnumerable<Mistake> Find(Region region, int hub, Shapes shapes)
    {
        var (plan, town) = (region.Plan.Hubs[hub], region.Hubs[hub]);
        foreach (var deck in town.Decks)
        {
            var line = plan.Decks.Find(d => d.Name == deck.Name)?.Line ?? plan.Ramps.Find(r => r.Name == deck.Name)!.Line;
            var found = new List<(string Kind, Written Line, double X, double Y, double Deep, double At)>();
            foreach (var s in town.Sections)
                foreach (var p in s.Pieces)
                {
                    if (!deck.Line.Locate(p.X, p.Y, out double at, out double off) || Math.Abs(off) > deck.Edge + Reach || p.Base > deck.At(at).Z - Deck.Thick) continue;
                    double ground = p.Base ?? town.Relief?.At(p.X, p.Y) ?? 0, deep = 0;
                    foreach (var c in shapes.Of(p.Name))
                    {
                        var (dx, dy) = Piece.Rotate(c.X, c.Y, p.Turn);
                        if (!deck.Line.Locate(p.X + dx, p.Y + dy, out double u, out double v) || deck.Edge - Math.Abs(v) <= deep) continue;
                        // where it still lies on the ground it is a road like any other
                        if (deck.At(u).Z is var z && z > 1 && ground + p.Z + c.Z is var top && top > z - Deck.Thick && top < z + Car) (deep, at) = (deck.Edge - Math.Abs(v), u);
                    }
                    if (deep > Least) found.Add((Catalog.Kind(p.Name), s.Order?.Line ?? s.Landmark?.Line ?? line, p.X - plan.X, p.Y - plan.Y, deep, at));
                }
            foreach (var g in found.GroupBy(f => (f.Kind, f.Line)))
                if (g.MaxBy(f => f.Deep) is var most) yield return new(g.Key.Line, FormattableString.Invariant($"{g.Key.Kind} at {most.X:0},{most.Y:0} reaches {most.Deep:0.0} m into {deck.Name}, {most.At:0} m along it{(g.Count() > 1 ? $", and {g.Count() - 1} more of them do" : "")}: move it or {deck.Name} by as much"));
        }
    }
}
