using CityGen;

namespace CityCelTest;

/// <summary>
/// The trees of a square of the land: woods where the ground is dark, up to its edges; rows along the roads, a sort for each road, see `trees` in land.txt;
/// and a small grove for the shrine of every village in the fields. They follow from the land, so they are the same every time. No graphics.
/// </summary>
public static class LandTrees
{
    /// <summary>Turn: in degrees, as of a Piece. East, North: how much higher the ground is a meter on that way. A piece of several trees follows it, so that all their trunks stand on it.</summary>
    public readonly record struct Tree(string Model, double X, double Y, double Z, int Turn, float East = 0, float North = 0);
    static readonly string[] Woods = ["cedars", "woods_1", "woods_2"], Edge = ["tree_1_14", "tree_2_14"];
    const string Shrine = "crown_camphor_1_12";

    /// <summary>All models that may stand on this land.</summary>
    public static IEnumerable<string> Models(Land land) => Woods.Concat(Edge).Append(Shrine).Concat(land.Rows.Values.SelectMany(Row)).Distinct();
    static string[] Row(string sort) => sort == "cedars" ? ["cedars"] : [$"crown_{sort}_1_12", $"crown_{sort}_1_8"];

    const double Apart = 10.5;                                       // of the pieces of woods, which are 12 m wide
    public const double Tall = 15;                                          // the highest cedar

    /// <summary>The lowest ground at the foot of a trunk, so that its lower side does not end in the air.</summary>
    static double Low(LandTile tile, double x, double y, double z)
    {
        foreach (var (u, v) in new[] { (Thick, 0d), (-Thick, 0), (0, Thick), (0, -Thick) }) if (tile.At(x + u, y + v)?.Height is { } at) z = Math.Min(z, at);
        return z;
    }
    const double Thick = .4;                                                // from the middle of the thickest trunk to beyond its edge

    /// <summary>A piece of several trees on ground that is about even under it, or null.</summary>
    static Tree? Seat(LandTile tile, string sort, double x, double y, int turn)
    {
        var (sin, cos) = Math.SinCos(turn * Math.PI / 180);
        Span<(double X, double Y, double Z)> feet = stackalloc (double, double, double)[5];
        double mx = 0, my = 0, mz = 0, xx = 0, xy = 0, yy = 0, xz = 0, yz = 0;
        int n = 0;
        foreach (var (a, b) in Catalog.Trunks(sort))
        {
            double u = a * cos - b * sin, v = a * sin + b * cos;
            if (tile.At(x + u, y + v)?.Height is not { } z) return null;
            feet[n++] = (u, v, z);
            (mx, my, mz) = (mx + u / 5, my + v / 5, mz + z / 5.0);
        }
        foreach (var (u, v, z) in feet) (xx, xy, yy, xz, yz) = (xx + (u - mx) * (u - mx), xy + (u - mx) * (v - my), yy + (v - my) * (v - my), xz + (u - mx) * (z - mz), yz + (v - my) * (z - mz));
        double all = xx * yy - xy * xy, east = (xz * yy - yz * xy) / all, north = (yz * xx - xz * xy) / all, middle = mz - east * mx - north * my, off = 0;
        foreach (var (u, v, z) in feet) off = Math.Max(off, Math.Max(z - (middle + east * u + north * v), middle + east * u + north * v - Low(tile, x + u, y + v, z)));
        return off > Uneven || east * east + north * north > Steep * Steep ? null : new(sort, x, y, middle - .2, turn, (float)east, (float)north);
    }
    /// <summary>What the ground may differ from even ground under a piece: less than its trunks go into it, see DEEP in art/countryside.py. And its steepest slope.</summary>
    const double Uneven = 1.2, Steep = 1.3;

    /// <summary>In short steps, see Beside.</summary>
    public static IEnumerable<Tree[]?> Of(LandTile tile)
    {
        var look = tile.Look;
        var ground = look.Ground;
        var land = tile.Land;
        var trees = new List<Tree>();
        const int n = (int)(LandTile.Size / LandLook.Rough) + 1;
        int F = LandLook.Values;
        var kinds = new float[n * n * F];
        foreach (var _ in look.Lie(tile.X0, tile.Y0, n, n, 1, kinds)) yield return null;
        float Kind(int f, double x, double y)
        {
            double u = Math.Clamp((x - tile.X0) / LandLook.Rough, 0, n - 1.001), v = Math.Clamp((y - tile.Y0) / LandLook.Rough, 0, n - 1.001);
            int i = (int)u, j = (int)v, k = (j * n + i) * F + f;
            (u, v) = (u - i, v - j);
            return (float)((kinds[k] * (1 - u) + kinds[k + F] * u) * (1 - v) + (kinds[k + n * F] * (1 - u) + kinds[k + n * F + F] * u) * v);
        }
        // free: from the edge of the strip beside a road, and from water. It stands where the land is as it was, neither cut nor filled
        double? Foot(double x, double y, double free)
        {
            if (!land.Contains(x, y) || ground.InTown(x, y, 14)) return null;
            var g = ground.At(x, y);
            if (g.Beside < Landscape.Verge + free || g.Bank < free + 3 || g.Land > g.High - .2 || g.Low > g.Land + .2) return null;
            if (tile.At(x, y)?.Height is not { } z) return null;
            // under a bridge, or right beside it, only where it is high enough
            foreach (var f in ground.Roads)
                if (f.Line.Locate(x, y, out double s, out double off) && Math.Abs(off) < f.HalfAt(s) + 9 && (f.Over!.Kind(s) == "bridge" || f.Over.Kind(s - 9) == "bridge" || f.Over.Kind(s + 9) == "bridge") && z + Uneven + Tall > f.Z(s) - Landscape.Beam) return null;
            return z;
        }
        double Hash(double a, double b) => LandLook.Hash(a, b);

        // ---- woods
        for (int j = (int)Math.Floor(land.Y0 / Apart); j * Apart < land.Y1; j++)
        {
            for (int i = (int)Math.Floor(land.X0 / Apart); i * Apart < land.X1; i++)
            {
                double x = (i + .5 + .55 * (Hash(i, j) - .5)) * Apart, y = (j + .5 + .55 * (Hash(j, i + 9) - .5)) * Apart;
                if (!land.Contains(x, y)) continue;
                float wood = Kind(LandLook.Woods, x, y);
                if (wood < -.25 || Kind(0, x, y) > -.2 || Kind(4, x, y) > -.2 || Kind(5, x, y) > -.2 || Kind(6, x, y) > -.2) continue;
                // before the wood, single trees
                bool edge = wood < .2;
                if (edge && Hash(i + 2, j + 8) > .35 + wood) continue;
                if (Foot(x, y, edge ? 2 : 6) is not { } z) continue;
                int turn = (int)(Hash(i + 5, j) * 360);
                string sort = Kind(LandLook.Cedar, x, y) > 0 ? Woods[0] : Woods[Hash(i, j + 3) < .5 ? 1 : 2];
                // on a ridge or in a gully the trunks of a piece have no even ground: a single tree has
                if (!edge && Seat(tile, sort, x, y, turn) is { } seated) trees.Add(seated);
                else trees.Add(new(Edge[Hash(i, j + 3) < .5 ? 0 : 1], x, y, Low(tile, x, y, z) - .3, turn));
            }
            if (j % 6 == 0) yield return null;
        }

        // ---- rows along the roads, with gaps for the view
        foreach (var f in ground.Roads)
        {
            if (!look.Rows.TryGetValue(f.Plan.Name, out var sort)) continue;
            var models = Row(sort);
            double apart = f.Narrow ? 13 : 22;
            int seed = f.Plan.Name.Sum(c => c);
            for (int i = 1; i * apart < f.Line.Length; i++)
            {
                if (i % 64 == 0) yield return null;
                double s = i * apart;
                var (mx, my) = f.Line.At(s);
                if (!land.Grow(40).Contains(mx, my) || f.Over!.Kind(s) != "" || f.Over.Kind(s - 15) != "" || f.Over.Kind(s + 15) != "") continue;
                foreach (int side in new[] { -1, 1 })
                {
                    if (LandLook.Noise(s / 210 + seed, side * 3) < .47) continue;
                    double off = f.HalfAt(s) + Landscape.Verge + 3.5 + 1.5 * Hash(i + seed, side);
                    var (x, y) = f.Line.At(s, side * off);
                    if (Kind(LandLook.Woods, x, y) > .2 || Foot(x, y, 1.5) is not { } z || Math.Abs(z - f.Z(s)) > 2.5) continue;
                    int turn = (int)(Hash(i + 3, side) * 360);
                    if (sort != Woods[0]) trees.Add(new(models[Hash(i, side + seed) < .6 ? 0 : models.Length - 1], x, y, Low(tile, x, y, z) - .1, turn));
                    else if (Seat(tile, sort, x, y, turn) is { } seated) trees.Add(seated);
                }
            }
        }

        // ---- the groves of the villages
        var villages = new List<Spot>();
        look.Villages((land.X0 + land.X1) / 2, (land.Y0 + land.Y1) / 2, villages);
        foreach (var v in villages)
            for (int k = 0; k < 9; k++)
            {
                var (sin, cos) = Math.SinCos(k * 2.4);
                double x = v.X + 5.6 * Math.Sqrt(k) * cos, y = v.Y + 5.6 * Math.Sqrt(k) * sin;
                if (!land.Contains(x, y) || Kind(LandLook.Farm, x, y) < .1 || Foot(x, y, 8) is not { } z) continue;
                trees.Add(new(Shrine, x, y, Low(tile, x, y, z) - .1, (int)(Hash(k, v.X) * 360)));
            }
        yield return trees.ToArray();
    }
}
