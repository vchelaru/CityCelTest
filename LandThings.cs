using CityGen;
using Tree = CityCelTest.LandTrees.Tree;

namespace CityCelTest;

/// <summary>
/// Small things in clusters on open ground: grass, flowers, shrubs and stones in the plain, fences beside the roads, reeds on the banks, driftwood and boats on the beaches.
/// Rocks, buoys and fishing boats in the sea.
/// Most of them lie where nothing else is, with calm ground between them. They follow from the land and its trees, so they are the same every time. A car drives through the soft
/// ones, and stones, driftwood, boats and fences stop it. No graphics.
/// </summary>
public static class LandThings
{
    const string White = "flowers_white_yellow", Yellow = "flowers_yellow_orange", Pink = "flowers_pink_white", Wood = "driftwood", Boat = "rowboat", Fence = "fence", Reeds = "reeds", Stones = "rocks", Skerry = "skerry", Buoy = "buoy", Floats = "floats", Trawler = "trawler";
    /// <summary>All models, and how much farther away than a tree each counts for its level of detail. Where a tree would change to its third model it is gone.</summary>
    static readonly Dictionary<string, float> Farther = new()
    {
        ["tuft"] = 3, [White] = 2.6f, [Yellow] = 2.6f, [Pink] = 2.6f, ["pampas"] = 2, [Reeds] = 2, ["shrub"] = 1.6f, [Stones] = 1.8f, [Wood] = 1.8f, [Boat] = 1.4f, [Fence] = 1.8f,
        [Skerry] = .8f, [Buoy] = 1.1f, [Floats] = 1.6f, [Trawler] = .6f,
    };
    public static IEnumerable<string> Models => Farther.Keys;
    public static bool Is(string model) => Farther.ContainsKey(model);
    public static float Far(string model) => Farther[model];

    /// <summary>One that stops a car stands so far from all others and from trunks that no car gets stuck between them.</summary>
    public const double Room = 4;
    const double High = 1.1;
    /// <summary>The side of a fence is a wall for a car, as in the towns.</summary>
    public const double Post = .08;
    /// <summary>So far behind a fence, seen from the road, its field has begun.</summary>
    public const double Behind = 2;

    public static bool Stops(string model) => model is Stones or Wood or Boat or Fence or Skerry or Buoy or Trawler;
    /// <summary>It lies on the water and moves a little with it.</summary>
    public static bool Floating(string model) => model is Buoy or Floats or Trawler;
    /// <summary>What stops a car, and up to which height.</summary>
    public static IEnumerable<(Rect At, float Top)> Solids(Tree t) => new Piece(t.Model, t.X, t.Y, 0, t.Turn).Solids().Select(r => (r.Around, (float)(t.Z + High)));
    /// <summary>Both ends of a fence.</summary>
    public static (double X0, double Y0, double X1, double Y1)? Rail(Tree t) => t.Model != Fence ? null : Math.SinCos(t.Turn * Math.PI / 180) is var (s, c) ? (t.X - 3 * c, t.Y - 3 * s, t.X + 3 * c, t.Y + 3 * s) : null;

    /// <summary>kind: see LandLook.Kinds. In short steps, see Beside.</summary>
    public static IEnumerable<Tree[]?> Of(LandTile tile, Func<int, double, double, float> kind, IReadOnlyList<Tree> trees)
    {
        var things = new List<Tree>();
        var (look, ground, land, corners) = (tile.Look, tile.Look.Ground, tile.Land, tile.Corners);
        static double Hash(double a, double b) => LandLook.Hash(a, b);
        LandTile.Corner Near(double x, double y) => corners[(int)Math.Clamp(Math.Round((y - tile.Y0) / LandTile.Step), 0, LandTile.N) * (LandTile.N + 1) + (int)Math.Clamp(Math.Round((x - tile.X0) / LandTile.Step), 0, LandTile.N)];

        // the trees by squares, and with them what is solid here
        // Plain arrays: a browser interprets generic calls over structs, which takes many times as long
        const double square = 16;
        const int squares = (int)(LandTile.Size / square);
        var (first, next, standX, standY, standR, trunk, stands) = (new int[squares * squares], new int[trees.Count + 256], new double[trees.Count + 256], new double[trees.Count + 256], new double[trees.Count + 256], new bool[trees.Count + 256], 0);
        void Stand(double x, double y, double r, bool tree)
        {
            int i = (int)((x - tile.X0) / square), j = (int)((y - tile.Y0) / square);
            if (i < 0 || j < 0 || i >= squares || j >= squares) return;
            if (++stands == next.Length)
            {
                int more = stands * 2;
                Array.Resize(ref next, more); Array.Resize(ref standX, more); Array.Resize(ref standY, more); Array.Resize(ref standR, more); Array.Resize(ref trunk, more);
            }
            (next[stands], standX[stands], standY[stands], standR[stands], trunk[stands]) = (first[j * squares + i], x, y, r, tree);
            first[j * squares + i] = stands;                       // 0: none
        }
        for (int i = 0; i < trees.Count; i++)
        {
            Stand(trees[i].X, trees[i].Y, CityFiles.HasFarthest(trees[i].Model) ? 4 : .4, true);
            if (i % 4000 == 3999) yield return null;
        }
        bool Free(double x, double y, double r)
        {
            int i = (int)((x - tile.X0) / square), j = (int)((y - tile.Y0) / square);
            for (int b = Math.Max(j - 1, 0); b <= Math.Min(j + 1, squares - 1); b++)
                for (int a = Math.Max(i - 1, 0); a <= Math.Min(i + 1, squares - 1); a++)
                    for (int k = first[b * squares + a]; k != 0; k = next[k])
                        if ((standX[k] - x) * (standX[k] - x) + (standY[k] - y) * (standY[k] - y) < (standR[k] + r + Room) * (standR[k] + r + Room)) return false;
            return true;
        }
        // how much there is to see already: 0 where nothing stands
        double Busy(double x, double y, int wide = 3)
        {
            int i = (int)((x - tile.X0) / square), j = (int)((y - tile.Y0) / square), n = 0;
            for (int b = Math.Max(j - wide, 0); b <= Math.Min(j + wide, squares - 1); b++)
                for (int a = Math.Max(i - wide, 0); a <= Math.Min(i + wide, squares - 1); a++)
                    for (int k = first[b * squares + a]; k != 0 && n < 6; k = next[k]) if (trunk[k]) n++;
            return Math.Min(n / 6.0, 1) * .8 + (ground.InTown(x, y, 90) ? .5 : 0);
        }

        // Beside a tight bend nothing high stands on its inner side, where one looks across it
        bool Blocks(double x, double y)
        {
            foreach (var f in ground.Roads)
            {
                if (!f.Line.Locate(x, y, out double s, out double off)) continue;
                var (a, b) = (f.Line.Way(Math.Max(s - 25, 0)), f.Line.Way(Math.Min(s + 25, f.Line.Length)));
                double turns = Math.Asin(Math.Clamp(a.X * b.Y - a.Y * b.X, -1, 1)) / 50;                   // per meter, to the left
                if (turns * off > 0 && Math.Abs(off) - f.HalfAt(s) < Math.Min(Sight * Sight * Math.Abs(turns) / 8, 20)) return true;
            }
            return false;
        }

        // Turn, or null where nothing may stand: on roads and right beside them, on cuts, what is solid on fills either, in water, at the mouths of tunnels and at bridges
        double? Foot(string model, double x, double y, double solid)
        {
            if (!land.Grow(solid > 0 ? -Room - 3 : 0).Contains(x, y) || ground.InTown(x, y, 8) || ground.InYard(x, y) || solid > 0 && Playground.Near(x, y)) return null;
            var c = Near(x, y);
            if (c.Beside < Landscape.Verge + (solid > 0 ? 1.8 + solid : 1) || c.Bank < .5 || c.High < Math.Max(c.Land, c.Low) + .2 || solid > 0 && c.Low > c.Land - .2) return null;
            foreach (var (r, _) in ground.Mouths) if (r.Grow(12).Contains(x, y)) return null;
            foreach (var f in ground.Roads)
                if (f.Line.Locate(x, y, out double s, out double off) && Math.Abs(off) < f.HalfAt(s) + 14 && (f.Over!.Kind(s) != "" || f.Over.Kind(s - 20) != "" || f.Over.Kind(s + 20) != "")) return null;
            if (kind(0, x, y) > -.2 || kind(4, x, y) > -.2 || kind(5, x, y) > -.2 || kind(6, x, y) > -.2) return null;
            if (model is not (White or Yellow or Pink or "tuft" or Stones or Wood) && Blocks(x, y)) return null;
            if (solid > 0 && !Free(x, y, solid)) return null;
            // the corners are 4 m apart, and a stream can be narrower
            if (c.Bank > 8 && c.High > Math.Max(c.Land, c.Low) + 4) return tile.At(x, y)?.Height;
            var g = ground.At(x, y);
            return g.Bank < .3 || g.High < Math.Max(g.Land, g.Low) + .05 ? null : tile.At(x, y)?.Height;
        }
        void Put(string model, double x, double y, int turn, int size = 0)
        {
            double solid = model switch { Stones => 1.7, Wood => 2, Boat => 2.4, _ => 0 };
            if (Foot(model, x, y, solid) is not { } z) return;
            // what is long lies on even ground only
            if (solid > 0)
            {
                var (sin, cos) = Math.SinCos(turn * Math.PI / 180);
                foreach (int k in new[] { -1, 1 }) if (tile.At(x + k * solid * cos, y + k * solid * sin)?.Height is not { } end || Math.Abs(end - z) > .3) return;
                Stand(x, y, solid, false);
            }
            things.Add(new(model, x, y, z - (solid > 0 ? .06 : .02), turn, Sizes: size));
        }
        // Lies in the shape of a bean, thick in the middle, so that nothing stands in a row. way: how it lies, in radians
        void Cluster(int i, int j, double x, double y, string[] models, int count, double length, double width, double way)
        {
            var (sin, cos) = Math.SinCos(way);
            if (models[0].StartsWith("flowers")) count = count * 3 / 2;                             // so close that they are one field of color
            for (int k = 0; k < count; k++)
            {
                var (s, c) = Math.SinCos(Hash(i * 7 + k, j) * Math.Tau);
                double r = Math.Pow(Hash(j * 5 + k, i + 3), .8), u = length * r * c, v = width * r * s + u * u / length * .3 * (Hash(i, j + 2) - .5);
                string model = models[(int)(Hash(i + k, j * 5) * models.Length)];
                // small at the edge. The colors a little lighter or darker
                int size = LandTrees.Size((r < .5 ? 1.2 : .94) + .27 * (Hash(k, i * 3 + j) - .5), Hash(k + 9, i + j)) | (int)(4 + 8 * Hash(k + 3, i + j)) << 20;
                Put(model, x + u * cos - v * sin, y + u * sin + v * cos, (int)(Hash(k, i + j) * 360), Farther[model] < 2 && model != "shrub" ? 0 : size);
            }
        }
        // the same few plants within some hundred meters
        string[] Sort(double x, double y, double own) => Hash(Math.Floor(x / 230), Math.Floor(y / 230)) * .75 + own * .25 is var h && h < .27 ? ["pampas", "pampas", "tuft"] : h < .45 ? [White, White, "tuft"]
            : h < .58 ? [Yellow, Yellow, "tuft"] : h < .68 ? ["shrub", "shrub", Stones, "tuft"] : h < .8 ? [Pink, "tuft"] : ["pampas", "shrub", White, "tuft"];

        // high up it is stones and low shrubs, and flowers in a few places
        string[] High(double own) => own < .45 ? ["shrub", "shrub", Stones, "tuft"] : own < .7 ? [Stones, "tuft", "tuft"] : own < .82 ? [White, White, "tuft"] : ["pampas", "shrub", "tuft"];

        // ---- the plain and the slopes
        const double each = 38;
        var villages = new List<Spot>();
        for (int j = (int)Math.Floor(land.Y0 / each) - 1; j * each < land.Y1; j++)
        {
            yield return null;
            for (int i = (int)Math.Floor(land.X0 / each) - 1; i * each < land.X1; i++)
            {
                double x = (i + Hash(i, j)) * each, y = (j + Hash(j, i + 5)) * each;
                // some wide places have many, others none
                double often = .15 + .75 * Math.Clamp(LandLook.Noise(x / 240 + 3, y / 240) * 2 - .5, 0, 1);
                if (!land.Contains(x, y) || Hash(i + 1, j + 4) > often || kind(1, x, y) > -.1 || kind(LandLook.Woods, x, y) > 0 || Hash(i + 6, j) > 1 - Busy(x, y)) continue;
                double way = Hash(j + 2, i) * Math.PI, thin = 1;
                if (kind(LandLook.Farm, x, y) > 0)
                {
                    // among crops mostly at the end of a field
                    var (v, _, b, crop) = look.Field(x, y, villages);
                    var (turn, _, high) = look.Fields(v);
                    var (s, c) = Math.SinCos(turn);
                    var (bx, by) = LandLook.Bent(x, y);
                    double u = bx * c + by * s, w = by * c - bx * s;
                    if (crop != "field")
                    {
                        double off = w - b * high;
                        if (off < 14) { w = b * high - 1.4; (x, y) = LandLook.Straight(u * c - w * s, u * s + w * c); (way, thin) = (turn, .3); }
                        else if (off < high - 5 && Hash(i + 2, j + 9) < .6) continue;
                    }
                }
                Cluster(i, j, x, y, Near(x, y).Land > 260 ? High(Hash(j + 7, i)) : Sort(x, y, Hash(j + 7, i)), 8 + (int)(16 * Hash(j, i)), 4.5 + 8 * Hash(i + 8, j), (2 + 2.8 * Hash(i, j + 8)) * thin, way);
            }
        }

        // ---- beside the roads, where the car passes them
        foreach (var f in ground.Roads.Where(f => f.Rail == null))
        {
            const double part = 34;
            int seed = f.Plan.Name.Sum(c => c);
            for (int i = 0; (i + 1) * part < f.Line.Length; i++)
            {
                if (i % 16 == 0) yield return null;
                var (mx, my) = f.Line.At((i + .5) * part);
                if (!land.Grow(80).Contains(mx, my)) continue;
                foreach (int side in new[] { -1, 1 })
                {
                    double s = (i + Hash(i + seed, side)) * part, edge = f.HalfAt(s) + Landscape.Verge, h = Hash(side + 5, i + seed);
                    var (x, y) = f.Line.At(s, side * (edge + 3 + 12 * h * h));
                    if (!land.Contains(x, y) || Hash(i + 3, seed + side) > .85 * (1 - Busy(x, y, 0)) || kind(LandLook.Woods, x, y) > .2) continue;
                    // on top of a cut they would stand in a row along its edge
                    if (Near(x, y).Land > f.Z(s) + 2) continue;
                    var way = f.Line.Way(s);
                    double along = Math.Atan2(way.Y, way.X);
                    bool sand = kind(1, x, y) > 0;
                    if (!sand && Hash(i + 9, side * 3 + seed) < .3 ) Fenced(f, s, side, edge + 3 + 2.5 * h, 3 + (int)(4 * Hash(seed, i)));
                    if (sand) Cluster(i, seed + side, x, y, ["pampas", "tuft"], 10, 7, 2.4, along);
                    else Cluster(i, seed + side, x, y, Sort(x, y, Hash(i, seed + side)), 9 + (int)(17 * Hash(seed + side, i)), 5 + 9 * Hash(i, seed), 1.6 + 2.6 * h, along + .7 * (Hash(i, side) - .5));
                }
            }
        }
        // A few pieces in a line that follows the road, all of them or none: only along the edge of a field that looks like one from there. In a meadow a fence has no reason
        void Fenced(Freeway f, double s, int side, double off, int pieces)
        {
            var line = new List<Tree>();
            var (x0, y0) = f.Line.At(s, side * off);
            for (int k = 0; k < pieces; k++)
            {
                // where the next one ends, 6 m on along the line
                double on = s + 6;
                var (x1, y1) = f.Line.At(on, side * off);
                for (int n = 0; n < 3; n++) { on += 6 - Math.Sqrt((x1 - x0) * (x1 - x0) + (y1 - y0) * (y1 - y0)); (x1, y1) = f.Line.At(on, side * off); }
                double x = (x0 + x1) / 2, y = (y0 + y1) / 2;
                if (on > f.Line.Length - 30 || Foot(Fence, x, y, .5) is not { } z || Foot(Fence, x1, y1, .5) is not { } z1 || tile.At(x0, y0)?.Height is not { } z0 || Math.Abs(z1 - z0) > .18 || Math.Abs(z - f.Z(s)) > 2) break;
                var way = f.Line.Way(s);
                double bx = x - way.Y * side * Behind, by = y + way.X * side * Behind;
                if (kind(LandLook.Farm, bx, by) < 0 || !LandLook.Golden(look.Field(bx, by, villages).Crop)) break;
                // no other road passes over or under it
                bool other = false;
                foreach (var o in ground.Roads) other |= o != f && o.Line.Locate(x, y, out double at, out double far) && Math.Abs(far) < o.HalfAt(at) + 14;
                if (other) break;
                line.Add(new(Fence, x, y, z, (int)Math.Round(Math.Atan2(y1 - y0, x1 - x0) * 180 / Math.PI)));
                (s, x0, y0) = (on, x1, y1);
            }
            if (line.Count < 3) return;
            foreach (var t in line) { things.Add(t); Stand(t.X, t.Y, 3, false); }
        }

        // ---- the beaches
        const double apart = 17;
        for (int j = (int)Math.Floor(land.Y0 / apart) - 1; j * apart < land.Y1; j++)
        {
            if (j % 8 == 0) yield return null;
            for (int i = (int)Math.Floor(land.X0 / apart) - 1; i * apart < land.X1; i++)
            {
                double x = (i + Hash(i + 11, j)) * apart, y = (j + Hash(j, i + 33)) * apart;
                if (!land.Contains(x, y) || kind(1, x, y) < .1 || Near(x, y).Bank is not (> 4 and var bank)) continue;
                double h = Hash(i + 3, j), way = Hash(j, i + 2) * Math.PI;
                int turn = (int)(Hash(j, i + 2) * 360);
                // the wood where the last storm left it, the boats out of its reach, the grass behind both
                if (h < .17) Put(Wood, x, y, turn);
                else if (h < .24 && bank > 9) for (int k = 0; k < 1 + (int)(2.9 * Hash(i, j + 1)); k++) Put(Boat, x + k * 8.9 * Math.Cos(way + 1.4), y + k * 8.9 * Math.Sin(way + 1.4), (int)(way * 180 / Math.PI) + (int)(24 * Hash(k, i)));
                else if (h < .3) Cluster(i, j, x, y, [Stones, Stones, "tuft"], 4, 6, 4, way);
                else if (h > .68 && bank > 12) Cluster(i, j, x, y, ["pampas", "tuft", "tuft"], 8 + (int)(9 * Hash(j, i)), 6, 2.8, way);
            }
        }

        // ---- the banks of lakes and rivers, on dry ground
        for (int j = 1; j < LandTile.N; j++)
        {
            if (j % 32 == 0) yield return null;
            for (int i = 1; i < LandTile.N; i++)
            {
                int k = j * (LandTile.N + 1) + i;
                if (corners[k] is not { Bank: > -3f and < 4.5f, Water: > .28f } c) continue;
                double x = tile.X0 + i * LandTile.Step, y = tile.Y0 + j * LandTile.Step;
                if (LandLook.Noise(x / 34 + 3, y / 34) < .6 || Hash(x, y) > .6) continue;
                double dx = (corners[k + 1].Bank - corners[k - 1].Bank) / (2 * LandTile.Step), dy = (corners[k + LandTile.N + 1].Bank - corners[k - LandTile.N - 1].Bank) / (2 * LandTile.Step), steep = dx * dx + dy * dy;
                if (steep < .2) continue;
                double on = (.7 + 1.1 * Hash(y, x) - c.Bank) / steep, wide = 3 * (Hash(y + 1, x) - .5), l = Math.Sqrt(steep);
                (x, y) = (x + dx * on - dy / l * wide, y + dy * on + dx / l * wide);
                int turn = (int)(Math.Atan2(dy, dx) * 180 / Math.PI) + 60 + (int)(60 * Hash(x, y + 5));
                if (Foot(Reeds, x, y, 0) is { } z && z - c.Water is > -.1 and < 1.6) things.Add(new(Reeds, x, y, z - .05, turn, Sizes: LandTrees.Size(.67 + .4 * Hash(x, y), .5) | 7 << 20));
            }
        }
        // ---- in the sea: rocks in groups off some shores, buoys, floats and a boat here and there farther out. None where a road or a town is close
        const double open = 34;
        for (int j = (int)Math.Floor(land.Y0 / open) - 1; j * open < land.Y1; j++)
        {
            if (j % 8 == 0) yield return null;
            for (int i = (int)Math.Floor(land.X0 / open) - 1; i * open < land.X1; i++)
            {
                double x = (i + Hash(i + 21, j)) * open, y = (j + Hash(j, i + 41)) * open, h = Hash(i + 1, j + 6);
                if (!land.Grow(-14).Contains(x, y) || Near(x, y) is not { Bank: < -7 and var bank, Water: < .2f and > -1 }) continue;
                string? model = bank > -38 ? h < .55 && LandLook.Noise(x / 190 + 5, y / 190) > .56 ? Skerry : null
                    : bank > -260 && h > .97 ? Buoy : bank is < -60 and > -400 && h is > .90 and < .912 ? Floats : bank < -90 && h is > .885 and < .892 ? Trawler : null;
                if (model == null || ground.InTown(x, y, 60) || ground.InYard(x, y) || ground.InRiver(x, y)) continue;
                double wide = model switch { Skerry => 3, Trawler => 5, Floats => 9, _ => 1 };
                bool near = false;
                foreach (var f in ground.Roads) near |= f.Line.Locate(x, y, out double s, out double off) && Math.Abs(off) < f.HalfAt(s) + 12 + wide;
                if (near || model != Floats && !Free(x, y, wide)) continue;
                things.Add(new(model, x, y, 0, (int)(Hash(j, i + 5) * 360)));
                if (model != Floats) Stand(x, y, wide, false);
            }
        }
        yield return things.ToArray();
    }
    /// <summary>So far one sees ahead at least in a bend.</summary>
    const double Sight = 60;
}
