using System.Numerics;
using System.Runtime.InteropServices;
using CityGen;
using Microsoft.Xna.Framework;
using Vector2 = Microsoft.Xna.Framework.Vector2;
using Vector3 = Microsoft.Xna.Framework.Vector3;
using Vector4 = Microsoft.Xna.Framework.Vector4;

namespace CityCelTest;

/// <summary>
/// The shop fronts of all kinds and widths in one model, or two: those with crates before them have many more triangles. So all fronts in the picture take the draws of one
/// model. What fronts have in common is there once. Each corner tells in its height whose it is, and the vertex shader folds away what isn't of the copy, see OfFront in Cel.fx.
/// Culling still looks at each kind and width on its own (Batch.Sources), so the same copies are drawn in the same levels of detail.
/// </summary>
sealed class Fronts
{
    /// <summary>The numbers in the height: 0 for all, or 1 more than the number of the kind, of the width and of Moves. As in Cel.fx.</summary>
    const int Kinds = 8, Widths = 3;
    const float High = 4;
    /// <summary>What isn't in the middle of a front moves by so much for each meter that one is wider.</summary>
    static readonly float[] Moves = [0, -.2f, -.42f];
    /// <summary>What only one kind has and is smaller than this is a letter. They stand out of their boards by 1 cm, less than a texel of the shadow maps.</summary>
    const float Letter = .5f;
    static readonly HashSet<string> Crates = ["fish", "flower", "fruit"];

    /// <summary>A model with everything, the pieces it is for, and what the copies of each piece tell the shader.</summary>
    public sealed record Joined(CelModel Model, string[] Pieces, Front[] Of);
    /// <summary>Paint: numbers of the kind and the width in thousands, and the paints of the slots. Width: in meters.</summary>
    public readonly record struct Front(Vector4 Paint, float Width);

    public static bool Is(string piece) => Catalog.Kind(piece) == "shop";

    /// <summary>What a model was made of, in the order of its triangles.</summary>
    public sealed record Source(SolidVertex[] Corners, int[] Index, Edge[] Edges, float[] Sizes, float[] Glass)
    {
        /// <summary>What throws the shadows, and the sizes of that: everything but the letters, see Letter.</summary>
        public int[] Casters { get; init; } = [];
        public float[] CasterSizes { get; init; } = [];
    }

    /// <summary>Alphas: of its three colors, which are no color but tell the shader what it is. The corners of a triangle can have different ones, see NightPaint.</summary>
    readonly record struct Spot(int X, int Y, int Z, ulong Normal, int Alphas = 0);
    /// <summary>A triangle without its colors, or an edge. Nth: another one at the same place.</summary>
    readonly record struct Shape(Spot A, Spot B, Spot C, int Size, bool Glass, int Move, int Nth);
    /// <summary>Colors: of each piece that has it, or null. First: the piece whose triangle or edge it is, and its number there.</summary>
    sealed record Shared((Color Light, Color Mid, Color Shade)?[] Colors, int First, int At);

    /// <summary>In short steps, see Beside.</summary>
    public static IEnumerable<Joined?> Make(ToGraphics? graphics, Palette palette, IEnumerable<CelModel> models)
    {
        var numbers = new Dictionary<(Vector3, Vector3, Vector3), int>();
        var paints = palette.Paints;
        for (int i = 0; i < paints.Length; i += 3) numbers.TryAdd((Rgb(paints[i]), Rgb(paints[i + 1]), Rgb(paints[i + 2])), i / 3);
        foreach (var some in models.GroupBy(m => Crates.Contains(m.Name.Split('_')[1])).OrderBy(g => g.Key))
            foreach (var step in new Making(some.OrderBy(m => m.Name, StringComparer.Ordinal).ToArray(), numbers).Steps(graphics)) yield return step;

        static Vector3 Rgb(Vector4 c) => new(c.X, c.Y, c.Z);
    }

    sealed class Making
    {
        readonly CelModel[] _models;
        readonly Dictionary<(Vector3, Vector3, Vector3), int> _numbers;
        readonly string[] _kinds;
        readonly float[] _widths;
        readonly (int Kind, int Width)[] _of;

        public Making(CelModel[] models, Dictionary<(Vector3, Vector3, Vector3), int> numbers)
        {
            (_models, _numbers) = (models, numbers);
            var names = Array.ConvertAll(models, m => m.Name.Split('_'));
            (_kinds, _widths) = (names.Select(n => n[1]).Distinct().ToArray(), names.Select(n => int.Parse(n[2]) / 10f).Distinct().Order().ToArray());
            if (_kinds.Length > Kinds || _widths.Length > Widths) throw new InvalidDataException($"shop fronts have {_kinds.Length} kinds and {_widths.Length} widths, and Cel.fx knows {Kinds} and {Widths}");
            _of = Array.ConvertAll(names, n => (Array.IndexOf(_kinds, n[1]), Array.IndexOf(_widths, int.Parse(n[2]) / 10f)));
        }

        static int Round(float x) => (int)MathF.Floor(x * 10000 + .37f);
        Spot At(int model, Vector3 p, ulong normal, int move, int alphas = 0) => new(Round(p.X - Moves[move] * _widths[_of[model].Width]), Round(p.Y), Round(p.Z), normal, alphas);

        /// <summary>Finds what the models have in common. shape: of a triangle or an edge of a model, when it moves with the width in one of the ways.</summary>
        IEnumerable<object?> Find(Dictionary<Shape, Shared> all, Func<int, int> count, Func<int, int, int, Shape> shape, Func<int, int, (Color, Color, Color)> color)
        {
            var has = new Dictionary<Shape, int>();
            var shapes = new Shape[_models.Length][];
            for (int m = 0; m < _models.Length; m++)
            {
                shapes[m] = new Shape[count(m) * Moves.Length];
                for (int i = 0; i < shapes[m].Length; i++)
                {
                    var s = shape(m, i / Moves.Length, i % Moves.Length);
                    int pieces;
                    while (has.TryGetValue(s, out pieces) && (pieces >> m & 1) != 0) s = s with { Nth = s.Nth + 1 };
                    has[s] = pieces | 1 << m;
                    shapes[m][i] = s;
                }
                yield return null;
            }
            for (int m = 0; m < _models.Length; m++)
            {
                for (int i = 0; i < shapes[m].Length; i += Moves.Length)
                {
                    int best = i;
                    for (int k = i + 1; k < i + Moves.Length; k++) if (BitOperations.PopCount((uint)has[shapes[m][k]]) > BitOperations.PopCount((uint)has[shapes[m][best]])) best = k;
                    if (!all.TryGetValue(shapes[m][best], out var shared)) all[shapes[m][best]] = shared = new(new (Color, Color, Color)?[_models.Length], m, i / Moves.Length);
                    shared.Colors[m] = color(m, i / Moves.Length);
                }
                yield return null;
            }
        }

        /// <summary>The colors of the kinds at one width, or null when one of them doesn't have it.</summary>
        (Color, Color, Color)[]? Row(Shared s, int width)
        {
            var row = new (Color, Color, Color)[_kinds.Length];
            for (int m = 0; m < _of.Length; m++)
                if (_of[m].Width == width)
                    if (s.Colors[m] is { } c) row[_of[m].Kind] = c; else return null;
            return row;
        }

        /// <summary>Whose it is, as few times as possible: for which kind and width (-1: all), and its color or its slot.</summary>
        IEnumerable<(int Kind, int Width, (Color, Color, Color) Color, int Slot)> Whose(Shared s, List<string> slots)
        {
            // all kinds together, at all widths or at some
            var rows = Enumerable.Range(0, _widths.Length).Select(w => Row(s, w)).ToArray();
            bool same = Array.TrueForAll(rows, r => r != null && r.SequenceEqual(rows[0]!));
            for (int w = 0; w < (same ? 1 : rows.Length); w++)
            {
                if (rows[w] is not { } row) continue;
                int width = same ? -1 : w, slot = slots.IndexOf(Told(row));
                if (slot >= 0 || Array.TrueForAll(row, c => c == row[0])) yield return (-1, width, row[0], slot + 1);
                else for (int k = 0; k < _kinds.Length; k++) yield return (k, width, row[k], 0);
            }
            // and what only some kinds have
            for (int k = 0; k < _kinds.Length; k++)
            {
                var own = Enumerable.Range(0, _of.Length).Where(m => _of[m].Kind == k && s.Colors[m] != null && rows[_of[m].Width] == null).ToArray();
                if (own.Length == _widths.Length && Array.TrueForAll(own, m => s.Colors[m] == s.Colors[own[0]])) yield return (k, -1, s.Colors[own[0]]!.Value, 0);
                else foreach (int m in own) yield return (k, _of[m].Width, s.Colors[m]!.Value, 0);
            }
        }

        static string Told((Color, Color, Color)[] row) => string.Join(' ', row);
        int? Number((Color Light, Color Mid, Color Shade) c) => _numbers.TryGetValue((c.Light.ToVector3(), c.Mid.ToVector3(), c.Shade.ToVector3()), out int n) ? n : null;

        public IEnumerable<Joined?> Steps(ToGraphics? graphics)
        {
            var from = Array.ConvertAll(_models, m => m.Source!);
            static (Color, Color, Color) Plain(in SolidVertex v) => (new(v.Light, 255), new(v.Mid, 255), new(v.Shade, 255));
            Dictionary<Shape, Shared> faces = new(), lines = new(), solids = new();
            Shape Face(int m, int t, int move, bool looks)
            {
                var s = from[m];
                Spot Of(int k) => s.Corners[s.Index[t * 3 + k]] is var c ? At(m, c.Position, c.Normal.PackedValue, move, looks ? c.Light.A | c.Mid.A << 8 | c.Shade.A << 16 : 0) : default;
                return new(Of(0), Of(1), Of(2), Round((t < s.Sizes.Length ? s.Sizes[t] : s.Glass[t - s.Sizes.Length]) / 10), t >= s.Sizes.Length, move, 0);
            }
            foreach (var _ in Find(faces, m => from[m].Index.Length / 3, (m, t, move) => Face(m, t, move, true), (m, t) => Plain(from[m].Corners[from[m].Index[t * 3]]))) yield return null;
            // shadows have no colors, so there more of it is the same
            foreach (var _ in Find(solids, m => from[m].Sizes.Length, (m, t, move) => Face(m, t, move, false), (_, _) => default)) yield return null;
            foreach (var _ in Find(lines, m => from[m].Edges.Length, (m, e, move) =>
            {
                ref var l = ref from[m].Edges[e];
                static ulong Way(Vector3 n) => new Microsoft.Xna.Framework.Graphics.PackedVector.NormalizedShort4(new Vector4(n, 0)).PackedValue;
                return new(At(m, l.A, Way(l.N0), move), At(m, l.B, Way(l.N1), move), new(Round(l.Always), Round(l.Width), Round(l.Lift), 0), Round(l.Size / 10), false, move, 0);
            }, (_, _) => default)) yield return null;

            // the colors that take the most triangles become paints of the copy, as each of the three slots saves as many copies of a triangle as there are kinds
            var slots = faces.Values.SelectMany(s => Enumerable.Range(0, _widths.Length).Select(w => Row(s, w)))
                .Where(r => r != null && !Array.TrueForAll(r, c => c == r[0]) && Array.TrueForAll(r, c => Number(c) != null)).Select(r => Told(r!))
                .GroupBy(r => r).OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.Ordinal).Take(3).Select(g => g.Key).ToList();
            var painted = new Vector4[_kinds.Length];
            foreach (var s in faces.Values)
                for (int w = 0; w < _widths.Length; w++)
                    if (Row(s, w) is { } row && slots.IndexOf(Told(row)) is >= 0 and var slot)
                        for (int k = 0; k < row.Length; k++)
                        {
                            float number = Number(row[k])!.Value + 1;
                            if (slot == 0) painted[k].X = number; else if (slot == 1) painted[k].Y = number; else painted[k].Z = number;
                        }
            yield return null;

            Vector3 Put(int model, Vector3 p, int move, int kind, int width) =>
                new(p.X - Moves[move] * _widths[_of[model].Width], p.Y, p.Z + High * (kind + 1 + (Kinds + 1) * (width + 1 + (Widths + 1) * move)));
            var corners = new List<SolidVertex>();
            var index = new List<int>();
            var known = new Dictionary<(Vector3, ulong, uint, uint, uint), int>();
            float[][] sizes = [[], []];
            List<int> casters = new();
            List<float> casterSizes = new();
            void Add(List<int> to, Shape shape, Shared face, int kind, int width, (Color, Color, Color) color, int slot)
            {
                for (int k = 0; k < 3; k++)
                {
                    var v = from[face.First].Corners[from[face.First].Index[face.At * 3 + k]];
                    v.Position = Put(face.First, v.Position, shape.Move, kind, width);
                    (v.Light, v.Mid, v.Shade) = (new(color.Item1, v.Light.A), new(color.Item2, slot > 0 ? slot : v.Mid.A), new(color.Item3, v.Shade.A));
                    var key = (v.Position, v.Normal.PackedValue, v.Light.PackedValue, v.Mid.PackedValue, v.Shade.PackedValue);
                    if (!known.TryGetValue(key, out int at))
                    {
                        known[key] = at = corners.Count;
                        corners.Add(v);
                    }
                    to.Add(at);
                }
            }
            for (int glass = 0; glass < 2; glass++)
            {
                var own = new List<float>();
                float Size(Shape s, Shared f) => s.Glass ? from[f.First].Glass[f.At - from[f.First].Sizes.Length] : from[f.First].Sizes[f.At];
                foreach (var (shape, face) in faces.Where(f => f.Key.Glass == (glass == 1)).OrderByDescending(f => Size(f.Key, f.Value)))
                {
                    foreach (var (kind, width, color, slot) in Whose(face, slots))
                    {
                        own.Add(Size(shape, face));
                        Add(index, shape, face, kind, width, color, slot);
                    }
                }
                sizes[glass] = own.ToArray();
                yield return null;
            }
            foreach (var (shape, solid) in solids.OrderByDescending(f => from[f.Value.First].Sizes[f.Value.At]))
                foreach (var (kind, width, _, _) in Whose(solid, []))
                {
                    if (kind >= 0 && from[solid.First].Sizes[solid.At] < Letter) continue;
                    casterSizes.Add(from[solid.First].Sizes[solid.At]);
                    Add(casters, shape, solid, kind, width, Plain(from[solid.First].Corners[from[solid.First].Index[solid.At * 3]]), 0);
                }
            yield return null;
            var edges = new List<Edge>();
            foreach (var (shape, line) in lines.OrderByDescending(l => from[l.Value.First].Edges[l.Value.At].Size))
                foreach (var (kind, width, _, _) in Whose(line, []))
                {
                    var e = from[line.First].Edges[line.At];
                    edges.Add(e with { A = Put(line.First, e.A, shape.Move, kind, width), B = Put(line.First, e.B, shape.Move, kind, width) });
                }
            yield return null;
            CelModel model = null!;
            foreach (var step in CelModel.Joined(graphics, "fronts_" + string.Join('_', _kinds), new(corners.ToArray(), index.ToArray(), edges.ToArray(), sizes[0], sizes[1]) { Casters = casters.ToArray(), CasterSizes = casterSizes.ToArray() }))
                if (step == null) yield return null; else model = step;
            yield return new(model, Array.ConvertAll(_models, m => m.Name),
                Array.ConvertAll(_of, o => new Front(painted[o.Kind] + new Vector4(1000 * (o.Kind + 1 + (Kinds + 1) * (o.Width + 1)), 0, 0, 0), _widths[o.Width])));
        }
    }
}
