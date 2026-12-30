using CityGen;
using Microsoft.Xna.Framework;
using Tree = CityCelTest.LandTrees.Tree;

namespace CityCelTest;

/// <summary>
/// The woods on the squares of the land that are too far away for their own ground and trees: the same trees at the same places, as models of a few triangles each on the rough
/// land. The farther away, the fewer of them are drawn, down to none, and there the color of the ground is all that is left of a wood. No graphics but the models.
/// </summary>
static class LandWoods
{
    /// <summary>m. None is drawn farther away.</summary>
    public const float Reach = 5000;
    /// <summary>A square farther away than this has only the trees that are drawn there.</summary>
    public const float Thin = 2700;
    /// <summary>Which share of the trees is drawn so far away. Always the same ones first, so that they come one by one.</summary>
    public static float Share(float far) => MathF.Pow(1500 / Math.Max(far, 1500), 1.7f) * Math.Clamp((Reach - far) / 900, 0, 1);

    const string Cedars = "distant_cedars", Leaves = "distant_woods_1", Leaves2 = "distant_woods_2", One = "distant_tree", Pink = "distant_cherry";
    public static readonly string[] Models = [Cedars, Leaves, Leaves2, One, Pink];
    public static bool Is(string model) => model.StartsWith("distant_");
    static string Of(string model) => model switch { "cedars" => Cedars, "woods_1" => Leaves, "woods_2" => Leaves2, LandTrees.Color => Pink, _ => One };

    /// <summary>By model, in short steps, see Beside. thin: only those that are drawn beyond Thin.</summary>
    public static IEnumerable<(string, Batch)?> Batches(LandTiles tiles, int tile, PieceModels models, bool thin)
    {
        var at = tiles.At(tile);
        var rough = tiles.Rough;
        var ground = tiles.Look.Ground;
        var found = new List<(double Turn, Tree Tree)>();
        float share = thin ? Share(Thin) : 1;
        var from = CarPhysics.Car.Near(new((float)(at.X0 + at.X1) / 2, (float)(at.Y0 + at.Y1) / 2));
        for (int j = (int)Math.Floor(at.Y0 / LandTrees.Apart); j * LandTrees.Apart < at.Y1; j++)
        {
            for (int i = (int)Math.Floor(at.X0 / LandTrees.Apart); i * LandTrees.Apart < at.X1; i++)
            {
                double turn = LandLook.Hash(i + 23, j + 29);
                if (turn >= share || LandTrees.Grows(i, j, rough.Kind) is not { } g || !at.Contains(g.X, g.Y)) continue;
                if (rough.Water(g.X, g.Y) < 12 || ground.InTown(g.X, g.Y, 14) || OnRoad(g.X, g.Y)) continue;
                var (z, east, north) = rough.At(g.X, g.Y);
                var t = LandTrees.Piece(g, rough.Kind);
                found.Add((turn, t with { Z = z - LandFar.Raised * Math.Clamp(rough.Kind(LandLook.Woods, g.X, g.Y) * 1.5f, 0, 1) - .3, East = (float)east, North = (float)north }));
            }
            if (j % 8 == 0) yield return null;
        }
        bool OnRoad(double x, double y)
        {
            foreach (var f in ground.Roads) if (f.Line.Locate(x, y, out double s, out double off) && Math.Abs(off) < f.HalfAt(s) + Landscape.Verge + 6 && f.Over!.Kind(s) != "tunnel") return true;
            return false;
        }
        // in each group of a batch those that are drawn first come first
        var order = found.ToArray();
        Array.Sort(order, (a, b) => a.Turn.CompareTo(b.Turn));
        yield return null;
        foreach (var name in Models)
        {
            var copies = new List<Copy>();
            foreach (var (_, t) in order)
                if (Of(t.Model) == name) copies.Add(new(new Vector4((float)(t.X - from.X), (float)(t.Y - from.Y), (float)t.Z, (float)(t.Turn * Math.PI / 180)), Copy.Leaning(t.East, t.North, t.Sizes)));
            if (copies.Count == 0) continue;
            yield return (name, new Batch(models[name].Model, copies.ToArray(), false, part: true, cell: 256, trees: true) { From = from, Full = share });
            yield return null;
        }
    }

    /// <summary>Trees without trunks, as wide and high as those they stand for.</summary>
    public static IEnumerable<CelModel?> Model(ToGraphics? graphics, string name, Palette palette)
    {
        bool cedar = name == Cedars;
        var trunks = name is One or Pink ? [(0d, 0d)] : Catalog.Trunks(name["distant_".Length..]).ToArray();
        // height and half the width of each ring, from below
        (float Z, float R)[] rings = cedar ? [(1.6f, 2), (14.2f, 0)] : name == One ? [(1.2f, 2.1f), (3.8f, 2.2f), (5.4f, 0)] : name == Pink ? [(2.2f, 3), (5.2f, 3.1f), (7.6f, 0)] : [(3.4f, 2.7f), (7.8f, 2.7f), (10.9f, 0)];
        int sides = cedar ? 5 : 4;
        var (light, mid, shade) = palette[cedar ? "cedar" : name == Pink ? "blossom" : "leaf"];
        var (v, ix, middles) = (new List<SolidVertex>(), new List<int>(), new List<Vector3>());
        for (int t = 0; t < trunks.Length; t++)
        {
            var middle = new Vector3(MathF.Round((float)trunks[t].Item1 * 2) / 2, MathF.Round((float)trunks[t].Item2 * 2) / 2, t);
            float size = cedar || trunks.Length == 1 ? 1 : 1.06f - .06f * t;                        // as in the closer models, no two are the same
            int first = v.Count;
            for (int r = 0; r < rings.Length; r++)
            {
                bool tip = rings[r].R == 0;
                for (int k = 0; k < (tip ? 1 : sides); k++)
                {
                    var (s, c) = MathF.SinCos((k + .4f * t) * MathF.Tau / sides);
                    var way = tip ? Vector3.UnitZ : Vector3.Normalize(new(c, s, cedar ? .16f : r == 0 ? -.35f : .55f));
                    v.Add(new() { Position = new(middle.X + rings[r].R * c, middle.Y + rings[r].R * s, rings[r].Z * size), Normal = new(new Vector4(way, 0)), Light = light, Mid = mid, Shade = shade });
                    middles.Add(middle);
                }
                if (r == 0) continue;
                int below = first + (r - 1) * sides, own = below + sides;
                for (int k = 0; k < sides; k++)
                {
                    int next = (k + 1) % sides;
                    if (tip) ix.AddRange([below + k, below + next, own]);
                    else ix.AddRange([below + k, below + next, own + next, below + k, own + next, own + k]);
                }
            }
        }
        return CelModel.Trees(graphics, name, v.ToArray(), ix.ToArray(), middles.ToArray());
    }
}
