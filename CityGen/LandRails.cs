using static CityGen.FreewayShape;

namespace CityGen;

/// <summary>Rails where the ground falls away beside a road over the land: along the whole of a freeway, and on bridges. In a tunnel, walls.</summary>
static class LandRails
{
    public static string Section(FreewayPlan f) => $"freeway {f.Name}";

    /// <summary>In short steps. beside: only along the roads that pass this place, which has changed the ground around it.</summary>
    public static IEnumerable<object?> Lay(Region region, Rect? beside = null)
    {
        var roads = region.Freeways.Where(f => f.Over != null && (beside is not { } r || r.Grow(LandGround.Around).Overlaps(f.Line.Around))).ToArray();
        if (roads.Length == 0) yield break;
        var ground = new LandGround(region);
        foreach (var f in roads)
        {
            var rails = region.Land.Sections.Find(s => s.Title == Section(f.Plan))!.Rails;
            rails.RemoveAll(r => r.Kind != "barrier");
            Guard(f, rails, ground, region.Rails.SelectMany(r => r.Crossings).Where(c => c.Meet.Road.Line == f.Line).ToArray(),
                region.Rails.SelectMany(r => r.Meets).Where(m => m.How == "under" && m.Road.Line == f.Line).Select(m => m.At).ToArray());
            yield return null;
        }
    }

    static void Guard(Freeway f, List<Rail> rails, LandGround ground, RoadCrossing[] crossings, double[] cuts)
    {
        const double step = 4;
        var line = f.Line;
        int n = (int)Math.Ceiling(line.Length / step);
        double At(int i) => line.Length * i / n;
        // a railway that goes through below at an angle has its cut beside the road before the bridge begins
        bool Cut(double s, int side)
        {
            if (!Array.Exists(cuts, c => Math.Abs(c - s) < 60)) return false;
            for (double beside = Landscape.Verge; beside < 8; beside += .75)
                if (line.At(s, side * (f.HalfAt(s) + beside)) is var (x, y) && ground.At(x, y).Z < f.Z(s) - 1.6) return true;
            return false;
        }
        foreach (int side in new[] { -1, 1 })
        {
            // at both ends of each piece, so that none begins behind the edge
            var drops = Beside.Each(n + 1, i => !f.Narrow || ground.Drops(f, At(i), side) || Cut(At(i), side));
            var kinds = Enumerable.Range(0, n).Select(i => f.Over!.Kind(At(i) + step / 2) is var kind && kind == "" && (drops[i] || drops[i + 1]) ? "rail" : kind).ToArray();
            // no short gaps
            for (int i = 1, last = kinds[0] == "" ? -99 : 0; i < n; i++) if (kinds[i] != "") { if (i - last is > 1 and < 6) for (int k = last + 1; k < i; k++) kinds[k] = "rail"; last = i; }
            // and none across the track of a railway
            for (int i = 0; i < n; i++) if (Array.Exists(crossings, c => At(i + 1) > c.Meet.At - c.Reach - 1.5 && At(i) < c.Meet.At + c.Reach + 1.5)) kinds[i] = "";
            for (int i = 0; i < n;)
            {
                int k = i;
                while (k < n && kinds[k] == kinds[i] && k - i < 25) k++;
                if (kinds[i] != "")
                {
                    // near the ends the road gets wider
                    for (int m = i; m < k; m = At(m) < Merge + step || At(m) > line.Length - Merge - step ? m + 1 : k)
                    {
                        int to = At(m) < Merge + step || At(m) > line.Length - Merge - step ? m + 1 : k;
                        rails.Add(new(kinds[i], line, At(m), At(to), side * f.RailAt(At(m)), side * f.RailAt(At(to))));
                    }
                }
                i = k;
            }
        }
    }
}
