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
    /// <summary>m. None is drawn farther away. A mountain across a valley is 5 to 8 km away, and without its trees it looks bare (mark 151).</summary>
    public const float Reach = 9000;
    /// <summary>A square farther away than this has only the trees that are drawn there.</summary>
    public const float Thin = 3000;
    /// <summary>All are drawn up to here. A square gets its own trees as a whole, the back of it too: with fewer there, the wood would close up at that moment.</summary>
    const float All = 2400;
    /// <summary>Which share of the trees is drawn so far away. Always the same ones first, so that they come one by one.</summary>
    public static float Share(float far) => MathF.Pow(All / Math.Max(far, All), 2.8f) * Math.Clamp((Reach - far) / 900, 0, 1);

    /// <summary>Which share of those is round, and the others plain, see Model. Always the same ones first, here too.</summary>
    public static float Round(float far) => Math.Clamp((2500 - far) / 800, 0, 1);

    const string Cedars = "distant_cedars", Leaves = "distant_woods_1", Leaves2 = "distant_woods_2", One = "distant_tree", Pink = "distant_cherry";
    public static readonly string[] Models = [Cedars, Leaves, Leaves2, One, Pink];
    public static bool Is(string model) => model.StartsWith("distant_");
    static string Of(string model) => model switch { "cedars" => Cedars, "woods_1" => Leaves, "woods_2" => Leaves2, LandTrees.Color => Pink, _ => One };

    /// <summary>What stands for a tree or a piece of woods from far away. Null: nothing was made to look like it.</summary>
    public static string? For(string model) => CityFiles.HasFarthest(model) || model is "tree_1_14" or "tree_2_14" or LandTrees.Color ? Of(model) : null;

    /// <summary>Whether a square with its trees can be seen over the hills between. If in doubt, yes.</summary>
    public sealed class Sight(LandFar.Rough rough, double x0, double y0)
    {
        /// <summary>m. The highest trees and a bit; how much higher than the line of sight a hill has to be; how far the eye may move until it is looked at again; and beyond that it is somewhere else.</summary>
        const float Trees = 27, Clear = 8, Again = 30, Elsewhere = 300;
        const int N = 8;
        readonly Vector3[] _tops = new Vector3[N * N];
        Vector3? _from;
        public bool Seen { get; private set; } = true;
        /// <summary>Whether the eye has moved since.</summary>
        public bool Old(Vector3 eye)
        {
            if (_from is not { } from) return true;
            float moved = Vector3.DistanceSquared(from, eye);
            if (moved > Elsewhere * Elsewhere) Seen = true;
            return moved > Again * Again;
        }

        /// <summary>The same for the ground alone, which would leave a hole. m: how far the eye may move until it is looked at again, and until it counts as seen if its turn to be looked at hasn't come.
        /// Upward counts Climb times, because that is how the eye gets to see over a hill. The trees that Look adds to the height of the ground are the margin.</summary>
        internal const float Soon = 12, Sure = 30, Climb = 4;
        float Moved(Vector3 eye) => _from is { } from ? new Vector3(eye.X - from.X, eye.Y - from.Y, (eye.Z - from.Z) * Climb).Length() : float.MaxValue;
        public bool OldGround(Vector3 eye) => Moved(eye) > Soon;
        public bool HidesGround(Vector3 eye) => !Seen && Moved(eye) <= Sure;

        /// <summary>eye: in the world.</summary>
        public void Look(Vector3 eye)
        {
            const double cell = LandTile.Size / N;
            if (_from == null)
                for (int k = 0; k < _tops.Length; k++)
                {
                    double x = x0 + k % N * cell, y = y0 + k / N * cell, high = double.MinValue;
                    for (int c = 0; c < 25; c++) high = Math.Max(high, rough.At(x + c % 5 * cell / 4, y + c / 5 * cell / 4).Z);
                    _tops[k] = new((float)(x + cell / 2), (float)(y + cell / 2), (float)high + Trees);
                }
            (_from, Seen) = (eye, false);
            for (int k = 0; k < _tops.Length && !Seen; k++) Seen = !Hidden(eye, _tops[k]);
        }

        bool Hidden(Vector3 eye, Vector3 top)
        {
            const float step = 48;
            float far = Vector2.Distance(new(eye.X, eye.Y), new(top.X, top.Y));
            for (float s = 200; s < far - 150; s += step)
            {
                var p = Vector3.Lerp(eye, top, s / far);
                if (rough.At(p.X, p.Y).Z > p.Z + Clear) return true;
            }
            return false;
        }
    }

    /// <summary>By model, in short steps, see Beside. thin: only those that are drawn beyond Thin.</summary>
    public static IEnumerable<(string, Batch)?> Batches(LandTiles tiles, int tile, PieceModels models, bool thin)
    {
        var at = tiles.At(tile);
        var rough = tiles.Rough;
        var ground = tiles.Look.Ground;
        var found = new List<(double Turn, Tree Tree)>();
        Func<int, double, double, float> kind = rough.Kind;             // one for all trees
        float share = thin ? Share(Thin) : 1;
        var from = CarPhysics.Car.Near(new((float)(at.X0 + at.X1) / 2, (float)(at.Y0 + at.Y1) / 2));
        for (int j = (int)Math.Floor(at.Y0 / LandTrees.Apart); j * LandTrees.Apart < at.Y1; j++)
        {
            for (int i = (int)Math.Floor(at.X0 / LandTrees.Apart); i * LandTrees.Apart < at.X1; i++)
            {
                double turn = LandLook.Hash(i + 23, j + 29);
                if (turn >= share || LandTrees.Grows(i, j, kind) is not { } g || !at.Contains(g.X, g.Y)) continue;
                if (rough.Water(g.X, g.Y) < 12 || ground.InTown(g.X, g.Y, 14) || ground.InYard(g.X, g.Y) || Playground.Near(g.X, g.Y) || OnRoad(g.X, g.Y)) continue;
                var (z, east, north) = rough.At(g.X, g.Y);
                var t = LandTrees.Piece(g, kind);
                found.Add((turn, t with { Z = z - LandFar.Raised * Math.Clamp(kind(LandLook.Woods, g.X, g.Y) * 1.5f, 0, 1) - .3, East = (float)east, North = (float)north }));
            }
            if (j % 8 == 0) yield return null;
        }
        bool OnRoad(double x, double y)
        {
            foreach (var f in ground.Roads) if (f.Line.Locate(x, y, out double s, out double off) && Math.Abs(off) < f.HalfAt(s) + Landscape.Verge + 6 && f.Over!.Kind(s) != "tunnel") return true;
            return false;
        }
        // a square is one group, and those that are drawn first come first
        var order = found.ToArray();
        Array.Sort(order, (a, b) => a.Turn.CompareTo(b.Turn));
        yield return null;
        var sight = new Sight(rough, at.X0, at.Y0);
        foreach (var name in Models)
        {
            var copies = new List<Copy>();
            foreach (var (_, t) in order)
                if (Of(t.Model) == name) copies.Add(new(new Vector4((float)(t.X - from.X), (float)(t.Y - from.Y), (float)t.Z, (float)(t.Turn * Math.PI / 180)), Copy.Leaning(t.East, t.North, t.Sizes)));
            if (copies.Count == 0) continue;
            yield return (name, new Batch(models[name].Model, copies.ToArray(), false, part: true, cell: float.PositiveInfinity, trees: true) { From = from, Full = share, Far = models[name].Far, Sight = sight });
            yield return null;
        }
    }

    /// <summary>Trees without trunks, as wide and high as those they stand for, and with as much of them in the light: the numbers are fitted to the farthest models of those,
    /// or a whole slope would change its color when a car comes closer. plain: with a ring less, for those that are farther away still, see Round.</summary>
    public static IEnumerable<CelModel?> Model(ToGraphics? graphics, string name, Palette palette, bool plain)
    {
        bool cedar = name == Cedars;
        var trunks = name is One or Pink ? [(0d, 0d)] : Catalog.Trunks(name["distant_".Length..]).ToArray();
        // height and half the width of each ring, from below, and how much it faces up. In the last one, the tip, each side has a corner of its own: with one for all, the
        // light on the ground would be on every tree
        (float Z, float R, float Up)[] rings = name switch
        {
            Cedars => [(1.7f, 2.5f, .1f), (14.3f, 0, .1f)],
            One when plain => [(.4f, 3.9f, -.4f), (6, 0, .9f)],
            Pink when plain => [(1.6f, 5, -.4f), (9.2f, 0, .9f)],
            _ when plain => [(2.5f, 4.8f, -.4f), (12, 0, .9f)],
            One => [(1, 2.4f, -.6f), (3.5f, 2.7f, .3f), (5.8f, 0, .9f)],
            Pink => [(2.6f, 3.8f, -.3f), (5.4f, 4.1f, -.1f), (8.7f, 0, 1.5f)],
            _ => [(3.1f, 2.95f, -.6f), (7.8f, 3.2f, .1f), (11.6f, 0, .9f)]
        };
        int sides = cedar || plain && trunks.Length > 1 ? 3 : 4;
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
                for (int k = 0; k < sides; k++)
                {
                    var (s, c) = MathF.SinCos((k + (tip ? .5f : 0) + .4f * t) * MathF.Tau / sides);
                    var way = Vector3.Normalize(new(c, s, rings[r].Up));
                    v.Add(new() { Position = new(middle.X + rings[r].R * c, middle.Y + rings[r].R * s, rings[r].Z * size), Normal = new(new Vector4(way, 0)), Light = light, Mid = mid, Shade = shade });
                    middles.Add(middle);
                }
                if (r == 0) continue;
                int below = first + (r - 1) * sides, own = below + sides;
                for (int k = 0; k < sides; k++)
                {
                    int next = (k + 1) % sides;
                    if (tip) ix.AddRange([below + k, below + next, own + k]);
                    else ix.AddRange([below + k, below + next, own + next, below + k, own + next, own + k]);
                }
            }
        }
        return CelModel.Trees(graphics, name, v.ToArray(), ix.ToArray(), middles.ToArray());
    }
}
