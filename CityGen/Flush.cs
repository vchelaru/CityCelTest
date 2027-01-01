namespace CityGen;

/// <summary>What is drawn on roads without a raised sidewalk: quiet, old and narrow.</summary>
public sealed partial class CityBuilder
{
    /// <summary>m from the outer edge of an old street: the gutter with a stone edge on each side of it.</summary>
    const double Gutter = .44, GutterEdge = .1;

    /// <summary>
    /// From where to where along a road the asphalt of another one lies in a strip beside it, between two offsets. A crossing's Half says that for the carriageways and
    /// for the farthest of their corners; a strip at the edge meets the other road elsewhere, and on each side at another place when the two meet at an angle.
    /// </summary>
    internal static (double From, double To) Mouth(Road r, Meeting c, double off0, double off1)
    {
        double its = c.Other.Flush ? c.Other.Half + c.Other.Walk : c.Other.Half;
        var met = (from off in new[] { off0, off1 } from k in new[] { -1, 1 } select Crossings.Where(r, off, c.Other, k * its, c.U, c.V).U).ToList();
        return (met.Min(), met.Max());
    }

    /// <summary>runs: where nothing comes out on that side of the road, so far from the next crossing. gutters: the same for the gutter of that side, up to the asphalt of what comes out.</summary>
    static void FlushEdges(Road r, Layout.Section s, Func<double, int, IEnumerable<(double A, double B)>> runs, Func<int, IEnumerable<(double A, double B)>> gutters)
    {
        if (r.Class == "narrow") return;
        double outer = r.Half + r.Walk;
        foreach (int side in new[] { -1, 1 })
            foreach (var (a, b) in r.Class == "old" ? gutters(side) : runs(.6, side))
            {
                void Lay(string kind, double off0, double off1) => Paint(s, r, kind, a, b, side * off0, side * off1);
                if (r.Class == "quiet") { Lay("line", r.Half - .06, r.Half + .06); continue; }
                Lay("gutter_edge", outer - Gutter, outer - Gutter + GutterEdge);
                Lay("gutter", outer - Gutter + GutterEdge, outer - GutterEdge);
                Lay("gutter_edge", outer - GutterEdge, outer);
            }
    }

    /// <summary>Stone over the gutter before the door of an old house, or as wide as a car before a gap. Two or three slabs with a joint between them.</summary>
    void Slab(Lot lot)
    {
        var (r, side) = (lot.Road, lot.Side);
        double outer = r.Half + r.Walk, one = .85;
        bool gap = lot.Home?.Instead is "gap" or "yard";
        int n = gap || lot.Width > 7.5 ? 3 : 2;
        double middle = lot.Middle + Along(r, side) * (gap ? lot.Home!.Way * (lot.Width / 2 - 1.7) : Catalog.Door(lot.Use.Type));
        for (int i = 0; i < n; i++)
        {
            double u = middle + (i - n / 2.0) * one;
            Paint(_layout.Sections[^1], r, "slab", lot.U(u + .02), lot.U(u + one - .02), side * (outer - Gutter - .06), side * outer);
        }
    }

    /// <summary>Where nothing stands along a narrow lane, a garden wall or a hedge goes on at the asphalt, as the houses do. Not where another road comes out or a corner is paved.</summary>
    void EdgeLanes()
    {
        const double step = .85;                                                  // so close that the pieces of a meter still meet on the outside of a bend
        if (!_plan.Roads.Exists(r => r.Class == "narrow")) return;
        var taken = new Nearby(Corridors().Concat(_taken).Concat(_layout.Sections.Where(s => s.Title.StartsWith("corner ")).SelectMany(s => s.Marks).Select(m => m.Plot)), 0);
        foreach (var r in _plan.Roads.Where(r => r.Class == "narrow"))
            foreach (int side in new[] { -1, 1 })
            {
                // cars need the room at a mouth to turn in
                bool Mouth(double u) => _crossings[r].Exists(c => Math.Abs(u - c.U) < c.Edge + 3.5);
                bool Free(double u) => !Mouth(u) && u >= r.A + .5 && u <= r.B - .5 && Untouched(taken, Ground(r, side, u, u - .5, u + .5, r.Front + .1, r.Front + .8, 0), 0);
                for (double u = r.A + .5; u <= r.B - .5; u += .1)
                {
                    if (!Free(u)) continue;
                    double from = u;
                    while (Free(u + .1)) u += .1;
                    if (u - from < .6) continue;                                   // shorter than a meter and a half
                    var s = _layout.Add($"edge {r.Name}/{SideName(r, side)}/{Whole(from)}");
                    string piece = Roll(s.Title).Of("piece", "edge_plaster", "edge_plaster", "edge_hedge");
                    int n = (int)Math.Ceiling((u - from) / step);
                    for (int i = 0; i <= n; i++)
                    {
                        double at = from + (u - from) * i / n;
                        bool lit = i > 0 && i < n && Lit(r, side, at);
                        Put(s, r, side, at, r.Front + (lit ? LanternBack : .45), lit ? "lantern" : piece);
                    }
                }
            }
    }
}
