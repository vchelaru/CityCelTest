using CityGen;

namespace CityCelTest;

/// <summary>
/// The trees of a square of the land: woods where the ground is dark, up to its edges; rows along the roads, a sort for each road, see `trees` in land.txt;
/// and a small grove for the shrine of every village in the fields. They follow from the land, so they are the same every time. No graphics.
/// </summary>
public static class LandTrees
{
    /// <summary>Turn: in degrees, as of a Piece. East, North: how much higher the ground is a meter on that way. A piece of several trees follows it, so that all their trunks stand on it.</summary>
    public readonly record struct Tree(string Model, double X, double Y, double Z, int Turn, float East = 0, float North = 0, int Sizes = 0);

    /// <summary>Of each of the up to five trees of a piece 4 bits: 0 none, or 1 to 15, see Grown in Cel.fx. The next 4 are for the colors. All 0: as they were made.</summary>
    internal static int Size(double high, double wide) => 1 + 3 * (int)Math.Clamp(Math.Round((high - .4) / .27), 0, 4) + (int)Math.Clamp(wide * 3, 0, 2);
    public const double Highest = 1.48;
    public const float Widest = 1.64f;

    /// <summary>The trunks that are there.</summary>
    public static IEnumerable<Rect> Trunks(Tree t) => new Piece(t.Model, t.X, t.Y, 0, t.Turn).Solids().Where((_, k) => t.Sizes == 0 || (t.Sizes >> 4 * k & 15) > 0);

    static readonly string[] Woods = ["cedars", "woods_1", "woods_2"], Edge = ["tree_1_14", "tree_2_14"];
    const string Shrine = "crown_camphor_1_12", Color = "crown_cherry_1_8";

    /// <summary>All models that may stand on this land.</summary>
    public static IEnumerable<string> Models(Land land) => Woods.Concat(Edge).Append(Shrine).Append(Color).Concat(land.Rows.Values.SelectMany(Row)).Distinct();
    static string[] Row(string sort) => sort == "cedars" ? ["cedars"] : [$"crown_{sort}_1_12", $"crown_{sort}_1_8"];

    const double Apart = 10.5;                                       // of the pieces of woods, which are 12 m wide
    public const double Tall = 14.5 * Highest;                                         // the highest cedar

    /// <summary>The lowest ground at the foot of a trunk, so that its lower side does not end in the air.</summary>
    static double Low(LandTile tile, double x, double y, double z)
    {
        foreach (var (u, v) in new[] { (Thick, 0d), (-Thick, 0), (0, Thick), (0, -Thick) }) if (tile.At(x + u, y + v)?.Height is { } at) z = Math.Min(z, at);
        return z;
    }
    const double Thick = .4;                                                // from the middle of the thickest trunk to beyond its edge

    /// <summary>A piece of several trees on ground that is about even under it, or null.</summary>
    static Tree? Seat(LandTile tile, string sort, double x, double y, int turn, int sizes)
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
        return off > Uneven || east * east + north * north > Steep * Steep ? null : new(sort, x, y, middle - .2, turn, (float)east, (float)north, sizes);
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

        // how the ground bends: above 0 in a valley, below on a ridge
        double Bends(double x, double y) => (Kind(F - 2, x + 24, y) - Kind(F - 2, x - 24, y) + Kind(F - 1, x, y + 24) - Kind(F - 1, x, y - 24)) / 48;

        // some slopes have a small group of cherries or two, most have none
        bool Blossoms(double x, double y)
        {
            const double each = 300;
            double a = Math.Floor(x / each), b = Math.Floor(y / each);
            if (Hash(a + 3, b + 40) > .42) return false;
            double u = x - (a + .2 + .6 * Hash(a, b + 41)) * each, v = y - (b + .2 + .6 * Hash(b, a + 42)) * each, r = 11 + 7 * Hash(a + 5, b + 43);
            return u * u + v * v < r * r;
        }
        // larger places of a lighter or a darker green, in which each piece differs a little
        int Green(double x, double y, double own) => (int)(15.9 * Math.Clamp(LandLook.Noise(x / 210 + 33, y / 210) * 1.5 - .25 + .3 * (own - .5), 0, 1)) << 20;

        // ---- woods
        for (int j = (int)Math.Floor(land.Y0 / Apart); j * Apart < land.Y1; j++)
        {
            for (int i = (int)Math.Floor(land.X0 / Apart); i * Apart < land.X1; i++)
            {
                double x = (i + (j & 1) * .5 + .85 * Hash(i, j)) * Apart, y = (j + .85 * Hash(j, i + 9)) * Apart;
                if (!land.Contains(x, y)) continue;
                float wood = Kind(LandLook.Woods, x, y);
                if (wood < -.25 || Kind(0, x, y) > -.2 || Kind(4, x, y) > -.2 || Kind(5, x, y) > -.2 || Kind(6, x, y) > -.2) continue;
                // before the wood, single trees and bushes
                bool edge = wood < .2;
                if (edge && Hash(i + 2, j + 8) > .4 + wood) continue;
                // thick and thin places, and clearings
                double thick = LandLook.Noise(x / 75 + 7, y / 75) * .65 + LandLook.Noise(x / 27, y / 27 + 5) * .35;
                if (!edge && thick < .19) continue;
                if (Foot(x, y, edge ? 2 : 6) is not { } z) continue;
                int turn = (int)(Hash(i + 5, j) * 360), hue = Green(x, y, Hash(i + 1, j + 4));
                // low at the edge and on ridges, high in valleys
                double high = (.66 + .34 * Math.Clamp((wood - .1) / 1.1, 0, 1)) * (1 + Math.Clamp(Bends(x, y) * 40, -.25, .2));
                int One(int k)
                {
                    double age = Hash(i * 5 + k, j + 31);
                    return Size(high * (age > .91 ? 1.6 : age < .3 ? .4 + .9 * age : .84 + .7 * (age - .3)), Hash(i + 17, j * 5 + k));
                }
                int sizes = 0;
                for (int k = 0; k < 5; k++) if (k == 0 || Hash(i * 5 + k + 3, j + 77) > .3 - 1.6 * (thick - .19) + .3 * Math.Clamp(.8 - wood, 0, 1)) sizes |= One(k) << 4 * k;
                // where they meet, both kinds stand among each other, and a few everywhere
                double cedar = Math.Clamp(Kind(LandLook.Cedar, x, y) / 2.4 + .5 + .7 * (LandLook.Noise(x / 38 + 21, y / 38) - .5), .03, .96);
                string sort = Hash(i + 13, j + 3) < cedar ? Woods[0] : Woods[Hash(i, j + 3) < .5 ? 1 : 2];
                bool color = Blossoms(x, y);
                // on a ridge or in a gully the trunks of a piece have no even ground: a single tree has
                if (color) trees.Add(new(Color, x, y, Low(tile, x, y, z) - .3, turn, Sizes: hue | Size(1.1 + .5 * Hash(i, j + 21), .9)));
                else if (!edge && Seat(tile, sort, x, y, turn, sizes | hue) is { } seated) trees.Add(seated);
                else trees.Add(new(Edge[Hash(i, j + 3) < .5 ? 0 : 1], x, y, Low(tile, x, y, z) - .3, turn, Sizes: hue | One(0)));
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
                double s = (i + .3 * (Hash(i, seed) - .5)) * apart;
                var (mx, my) = f.Line.At(s);
                if (!land.Grow(40).Contains(mx, my) || f.Over!.Kind(s) != "" || f.Over.Kind(s - 15) != "" || f.Over.Kind(s + 15) != "") continue;
                foreach (int side in new[] { -1, 1 })
                {
                    if (LandLook.Noise(s / 210 + seed, side * 3) < .47) continue;
                    double off = f.HalfAt(s) + Landscape.Verge + 3.5 + 1.5 * Hash(i + seed, side);
                    var (x, y) = f.Line.At(s, side * off);
                    if (Kind(LandLook.Woods, x, y) > .2 || Foot(x, y, 1.5) is not { } z || Math.Abs(z - f.Z(s)) > 2.5) continue;
                    int turn = (int)(Hash(i + 3, side) * 360), sizes = (int)(Hash(i + 9, side) * 16) << 20;
                    for (int k = 0; k < (sort == Woods[0] ? 5 : 1); k++) sizes |= Size(.84 + .42 * Hash(i * 5 + k, side + seed), Hash(i, side + k)) << 4 * k;
                    if (sort != Woods[0]) trees.Add(new(models[Hash(i, side + seed) < .6 ? 0 : models.Length - 1], x, y, Low(tile, x, y, z) - .1, turn, Sizes: sizes));
                    else if (Seat(tile, sort, x, y, turn, sizes) is { } seated) trees.Add(seated);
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
                trees.Add(new(Shrine, x, y, Low(tile, x, y, z) - .1, (int)(Hash(k, v.X) * 360), Sizes: Size(.7 + .56 * Hash(k, v.Y), Hash(k + 4, v.Y)) | (int)(Hash(k + 2, v.X) * 16) << 20));
            }
        foreach (var things in LandThings.Of(tile, Kind, trees)) if (things == null) yield return null; else tile.Things = things;
        yield return trees.ToArray();
    }
}
