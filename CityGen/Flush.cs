namespace CityGen;

/// <summary>What is drawn on roads without a raised sidewalk: quiet, old and narrow.</summary>
public sealed partial class CityBuilder
{
    /// <summary>m from the outer edge of an old street: the gutter with a stone edge on each side of it.</summary>
    const double Gutter = .44, GutterEdge = .1;

    /// <summary>runs: where nothing comes out on that side of the road, so far from the next crossing.</summary>
    static void FlushEdges(Road r, Layout.Section s, Func<double, int, IEnumerable<(double A, double B)>> runs)
    {
        if (r.Class == "narrow") return;
        double outer = r.Half + r.Walk;
        foreach (int side in new[] { -1, 1 })
            foreach (var (a, b) in runs(r.Class == "old" ? 0 : .6, side))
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
        bool gap = lot.Home?.Instead == "gap";
        int n = gap ? 3 : lot.Width > 7.5 ? 3 : 2;
        double middle = lot.Middle + Along(r, side) * (gap ? lot.Home!.Way * (lot.Width / 2 - 1.7) : lot.Width * .2);
        for (int i = 0; i < n; i++)
        {
            double u = middle + (i - n / 2.0) * one;
            Paint(_layout.Sections[^1], r, "slab", lot.U(u + .02), lot.U(u + one - .02), side * (outer - Gutter - .06), side * outer);
        }
    }
}
