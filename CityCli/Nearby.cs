using CityGen;

namespace CityCli;

/// <summary>All that a car can feel of the towns and of what stands on the land in some part of the city, for the hash of what was found there.</summary>
static class Nearby
{
    /// <summary>Squares of so many meters. What reaches into the square of a place or one of the two around it counts as near.</summary>
    const double Square = 64;
    const int Around = 2;
    static int Index(double v) => (int)Math.Floor(v / Square);

    /// <summary>The squares near a road between two towns. The car drives at most 40 m past its ends.</summary>
    public static HashSet<(int, int)> Of(Freeway road)
    {
        var near = new HashSet<(int, int)>();
        for (double s = 0; s < road.Line.Length + 10; s += 10)
        {
            var (x, y) = road.Line.At(Math.Min(s, road.Line.Length));
            for (int i = -Around; i <= Around; i++) for (int j = -Around; j <= Around; j++) near.Add((Index(x) + i, Index(y) + j));
        }
        return near;
    }

    public static HashSet<(int, int)> Of(Rect r)
    {
        var near = new HashSet<(int, int)>();
        for (int x = Index(r.X0) - Around; x <= Index(r.X1) + Around; x++) for (int y = Index(r.Y0) - Around; y <= Index(r.Y1) + Around; y++) near.Add((x, y));
        return near;
    }

    public static void Write(Bits all, Region region, HashSet<(int, int)> near)
    {
        int x0 = near.Min(n => n.Item1), x1 = near.Max(n => n.Item1), y0 = near.Min(n => n.Item2), y1 = near.Max(n => n.Item2);
        bool Reaches(Rect r)
        {
            for (int x = Math.Max(Index(r.X0), x0); x <= Math.Min(Index(r.X1), x1); x++) for (int y = Math.Max(Index(r.Y0), y0); y <= Math.Min(Index(r.Y1), y1); y++) if (near.Contains((x, y))) return true;
            return false;
        }
        var lines = new Dictionary<Curve, bool>();                            // a road has thousands of strips along one line
        bool Along(Curve line) => lines.TryGetValue(line, out bool reaches) ? reaches : lines[line] = Reaches(line.Around);

        var names = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var l in region.All)
        {
            var end = TownEdge.End(l);
            if (!Reaches(end)) continue;
            int hub = region.Hubs.IndexOf(l);
            all.Write("place").Write((l.Bounds, l.Rise, end, l.Start, hub >= 0 && region.Plan.Open(region.Plan.Hubs[hub]))).Write((l.Relief, l.Decks, l.Piers, l.Canals));
            foreach (var p in l.Platforms) if (Along(p.Line)) all.Write(p);
            foreach (var f in l.Fences) if (Reaches(Rect.Of(f.X0, f.Y0, f.X1, f.Y1))) all.Write(f);
            foreach (var s in l.Sections)
            {
                foreach (var p in s.Pieces)
                {
                    if (!near.Contains((Index(p.X), Index(p.Y)))) continue;
                    all.Write(p.Name).Write(p.X).Write(p.Y).Write(p.Z).Write(p.Turn).Write(p.Base);
                    names.Add(p.Name);
                }
                foreach (var m in s.Marks) if (Reaches(m.Area)) all.Write(m);
                foreach (var t in s.Strips) if (Along(t.Line)) all.Write(t);
                foreach (var r in s.Rails) if (Along(r.Line)) all.Write(r);
            }
        }
        // the beds of the railways over the land change the ground as a road does, and a car can drive on them
        foreach (var bed in region.Ways.Where(f => f.Rail != null && Along(f.Line)))
            for (double s = 0; s < bed.Line.Length; s += 2)
                if (bed.Line.At(s) is var (x, y) && near.Contains((Index(x), Index(y)))) all.Write((x, y, bed.Z(s), bed.HalfAt(s), bed.Over!.Kind(s)));
        foreach (var name in names) all.Write(name).Write(Catalog.Solids(name)).Write(Catalog.IsBuilding(name) ? Catalog.Footprint(name) : default).Write(Catalog.OwnType(name));
    }
}
