using System.Numerics;
using System.Runtime.CompilerServices;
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

    /// <summary>A model with everything, the pieces it is for, and what the copies of each piece tell the shader. Far: the same of their far models, for the same copies.</summary>
    public sealed record Joined(CelModel Model, string[] Pieces, Front[] Of, CelModel? Far = null);
    /// <summary>Paint: numbers of the kind and the width in thousands, and the paints of the slots. Width: in meters.</summary>
    public readonly record struct Front(Vector4 Paint, float Width);

    public static bool Is(string piece) => Catalog.Kind(piece) == "shop";
    /// <summary>The name of a piece without the far_ of its far model.</summary>
    internal static string Near(string name) => name.StartsWith("far_") ? name[4..] : name;

    /// <summary>What a model was made of, in the order of its triangles.</summary>
    public sealed record Source(SolidVertex[] Corners, int[] Index, Edge[] Edges, float[] Sizes, float[] Glass)
    {
        /// <summary>What throws the shadows, and the sizes of that: everything but the letters, see Letter.</summary>
        public int[] Casters { get; init; } = [];
        public float[] CasterSizes { get; init; } = [];
    }

    /// <summary>What a triangle or an edge is but for its colors, as a number of 128 bits, which no two different ones share.</summary>
    readonly record struct Shape(ulong A, ulong B)
    {
        public Shape With(ulong n)
        {
            ulong a = (A ^ n) * 0x9E3779B97F4A7C15, b = (BitOperations.RotateLeft(B, 23) + n) * 0xC2B2AE3D27D4EB4F;
            return new(a ^ a >> 29, b ^ b >> 32);
        }
        public Shape With(int a, int b) => With((uint)a | (ulong)(uint)b << 32);
        public override int GetHashCode() => (int)(A ^ B >> 32);
    }
    /// <summary>Colors: of each piece that has it, see Making.ColorOf, or -1. First: the piece whose triangle or edge it is, and its number there. Move: see Moves.</summary>
    sealed record Shared(int[] Colors, int First, int At, int Move);

    /// <summary>In short steps, see Beside. fars: the far model of each, where all have one.</summary>
    public static IEnumerable<Joined?> Make(ToGraphics? graphics, Palette palette, IEnumerable<CelModel> models, Func<CelModel, CelModel?>? fars = null)
    {
        var numbers = new Dictionary<(Vector3, Vector3, Vector3), int>();
        var paints = palette.Paints;
        for (int i = 0; i < paints.Length; i += 3) numbers.TryAdd((Rgb(paints[i]), Rgb(paints[i + 1]), Rgb(paints[i + 2])), i / 3);
        foreach (var some in models.GroupBy(m => Crates.Contains(m.Name.Split('_')[1])).OrderBy(g => g.Key))
        {
            var near = some.OrderBy(m => m.Name, StringComparer.Ordinal).ToArray();
            Joined joined = null!;
            foreach (var step in new Making(near, numbers).Steps(graphics, null)) if (step == null) yield return null; else joined = step;
            // the far models are folded by the same numbers, and take the paints that the copies have for the near ones
            if (fars != null && Array.ConvertAll(near, m => fars(m)) is var far && Array.TrueForAll(far, m => m != null))
                foreach (var step in new Making(far!, numbers).Steps(graphics, joined.Of)) if (step == null) yield return null; else joined = joined with { Far = step.Model };
            yield return joined;
        }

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
            var names = Array.ConvertAll(models, m => Near(m.Name).Split('_'));
            (_kinds, _widths) = (names.Select(n => n[1]).Distinct().ToArray(), names.Select(n => int.Parse(n[2]) / 10f).Distinct().Order().ToArray());
            if (_kinds.Length > Kinds || _widths.Length > Widths) throw new InvalidDataException($"shop fronts have {_kinds.Length} kinds and {_widths.Length} widths, and Cel.fx knows {Kinds} and {Widths}");
            _of = Array.ConvertAll(names, n => (Array.IndexOf(_kinds, n[1]), Array.IndexOf(_widths, int.Parse(n[2]) / 10f)));
        }

        static int Round(float x) => (int)MathF.Floor(x * 10000 + .37f);
        Shape At(Shape all, int model, Vector3 p, ulong normal, int move, int alphas = 0) => all.With(Round(p.X - Moves[move] * _widths[_of[model].Width]), Round(p.Y)).With(Round(p.Z), alphas).With(normal);

        readonly Dictionary<(uint, uint, uint), int> _known = new();
        readonly List<(Color Light, Color Mid, Color Shade)> _colors = new();
        /// <summary>The number of the colors of a corner.</summary>
        int ColorOf(in SolidVertex v)
        {
            const uint rgb = 0xFFFFFF;
            var key = (v.Light.PackedValue & rgb, v.Mid.PackedValue & rgb, v.Shade.PackedValue & rgb);
            if (_known.TryGetValue(key, out int n)) return n;
            _colors.Add((new(v.Light, 255), new(v.Mid, 255), new(v.Shade, 255)));
            return _known[key] = _colors.Count - 1;
        }

        /// <summary>Finds what the models have in common. shape: of a triangle or an edge of a model, when it moves with the width in one of the ways.</summary>
        IEnumerable<object?> Find(List<Shared> all, Func<int, int> count, Func<int, int, int, Shape> shape, Func<int, int, int> color)
        {
            var has = new Dictionary<Shape, int>();
            var known = new Dictionary<Shape, Shared>();
            var shapes = new Shape[_models.Length][];
            for (int m = 0; m < _models.Length; m++)
            {
                Look(m);
                yield return null;
            }
            for (int m = 0; m < _models.Length; m++)
            {
                Take(m);
                yield return null;
            }

            [MethodImpl(MethodImplOptions.AggressiveOptimization)]
            void Look(int m)
            {
                shapes[m] = new Shape[count(m) * Moves.Length];
                for (int i = 0; i < shapes[m].Length; i++)
                {
                    var s = shape(m, i / Moves.Length, i % Moves.Length);
                    while (true)
                    {
                        ref int pieces = ref CollectionsMarshal.GetValueRefOrAddDefault(has, s, out _);
                        if ((pieces >> m & 1) == 0) { pieces |= 1 << m; break; }
                        s = s.With(1);                                   // another one at the same place
                    }
                    shapes[m][i] = s;
                }
            }

            [MethodImpl(MethodImplOptions.AggressiveOptimization)]
            void Take(int m)
            {
                for (int i = 0; i < shapes[m].Length; i += Moves.Length)
                {
                    int best = i, most = 0;
                    for (int k = i; k < i + Moves.Length; k++) if (BitOperations.PopCount((uint)has[shapes[m][k]]) is var pieces && pieces > most) (best, most) = (k, pieces);
                    ref var shared = ref CollectionsMarshal.GetValueRefOrAddDefault(known, shapes[m][best], out _);
                    if (shared == null)
                    {
                        all.Add(shared = new(new int[_models.Length], m, i / Moves.Length, best - i));
                        Array.Fill(shared.Colors, -1);
                    }
                    shared.Colors[m] = color(m, i / Moves.Length);
                }
            }
        }

        /// <summary>The colors of the kinds at one width as one number, 7 bits for each. 0: one of them doesn't have it, or isn't there at this width.</summary>
        ulong Row(Shared s, int width)
        {
            ulong row = 0;
            int count = 0;
            for (int m = 0; m < _of.Length; m++)
                if (_of[m].Width == width)
                    if (s.Colors[m] >= 0) { row |= (ulong)(s.Colors[m] + 1) << 7 * _of[m].Kind; count++; } else return 0;
            return count == _kinds.Length ? row : 0;
        }
        static int InRow(ulong row, int kind) => (int)(row >> 7 * kind & 127) - 1;
        bool OneColor(ulong row)
        {
            for (int k = 1; k < _kinds.Length; k++) if (InRow(row, k) != InRow(row, 0)) return false;
            return true;
        }

        /// <summary>Whose it is, as few times as possible: for which kind and width (-1: all), and its color or its slot.</summary>
        IEnumerable<(int Kind, int Width, int Color, int Slot)> Whose(Shared s, ulong[] slots)
        {
            // all kinds together, at all widths or at some
            ulong first = Row(s, 0);
            bool same = first != 0;
            for (int w = 1; w < _widths.Length; w++) same &= Row(s, w) == first;
            for (int w = 0; w < (same ? 1 : _widths.Length); w++)
            {
                ulong row = Row(s, w);
                if (row == 0) continue;
                int width = same ? -1 : w, slot = Array.IndexOf(slots, row);
                if (slot >= 0 || OneColor(row)) yield return (-1, width, InRow(row, 0), slot + 1);
                else for (int k = 0; k < _kinds.Length; k++) yield return (k, width, InRow(row, k), 0);
            }
            if (same) yield break;
            // and what only some kinds have
            for (int k = 0; k < _kinds.Length; k++)
            {
                int color = -1, count = 0;
                bool one = true;
                for (int m = 0; m < _of.Length; m++)
                    if (_of[m].Kind == k && s.Colors[m] >= 0 && Row(s, _of[m].Width) == 0)
                    {
                        one &= count++ == 0 || s.Colors[m] == color;
                        color = s.Colors[m];
                    }
                if (one && count == _widths.Length) yield return (k, -1, color, 0);
                else for (int m = 0; m < _of.Length; m++) if (_of[m].Kind == k && s.Colors[m] >= 0 && Row(s, _of[m].Width) == 0) yield return (k, _of[m].Width, s.Colors[m], 0);
            }
        }

        /// <summary>The paint of a copy that has these colors, from 1 on, or 0.</summary>
        int Paint(int color) => _colors[color] is var (light, mid, shade) && _numbers.TryGetValue((light.ToVector3(), mid.ToVector3(), shade.ToVector3()), out int n) ? n + 1 : 0;

        /// <summary>given: the copies have these paints already, so only what fits them is painted by the copy.</summary>
        public IEnumerable<Joined?> Steps(ToGraphics? graphics, Front[]? given)
        {
            var from = Array.ConvertAll(_models, m => m.Source!);
            List<Shared> faces = new(), lines = new(), solids = new();
            Shape Face(int m, int t, int move, bool looks)
            {
                var s = from[m];
                var all = new Shape(1, 2).With(Round((t < s.Sizes.Length ? s.Sizes[t] : s.Glass[t - s.Sizes.Length]) / 10), t < s.Sizes.Length ? move : move + Moves.Length);
                for (int k = 0; k < 3; k++)
                {
                    ref var c = ref s.Corners[s.Index[t * 3 + k]];
                    // the alphas are no color, but tell the shader what it is. The corners of a triangle can have different ones, see NightPaint
                    all = At(all, m, c.Position, c.Normal.PackedValue, move, looks ? c.Light.A | c.Mid.A << 8 | c.Shade.A << 16 : 0);
                }
                return all;
            }
            foreach (var _ in Find(faces, m => from[m].Index.Length / 3, (m, t, move) => Face(m, t, move, true), (m, t) => ColorOf(from[m].Corners[from[m].Index[t * 3]]))) yield return null;
            if (_colors.Count > 126) throw new InvalidDataException($"shop fronts have {_colors.Count} colors, and Row has room for 126");
            // shadows have no colors, so there more of it is the same
            foreach (var _ in Find(solids, m => from[m].Sizes.Length, (m, t, move) => Face(m, t, move, false), (_, _) => 0)) yield return null;
            foreach (var _ in Find(lines, m => from[m].Edges.Length, (m, e, move) =>
            {
                ref var l = ref from[m].Edges[e];
                static ulong Way(Vector3 n) => new Microsoft.Xna.Framework.Graphics.PackedVector.NormalizedShort4(new Vector4(n, 0)).PackedValue;
                return At(At(new Shape(1, 2).With(Round(l.Size / 10), move).With(Round(l.Always), Round(l.Width)).With(Round(l.Lift), 0), m, l.A, Way(l.N0), move), m, l.B, Way(l.N1), move);
            }, (_, _) => 0)) yield return null;

            // the colors that take the most triangles become paints of the copy, as each of the three slots saves as many copies of a triangle as there are kinds
            var rows = new Dictionary<ulong, int>();
            foreach (var s in faces)
                for (int w = 0; w < _widths.Length; w++)
                    if (Row(s, w) is > 0 and var row && !OneColor(row)) CollectionsMarshal.GetValueRefOrAddDefault(rows, row, out _)++;
            var slots = rows.Where(r => Enumerable.Range(0, _kinds.Length).All(k => Paint(InRow(r.Key, k)) > 0)).OrderByDescending(r => r.Value).ThenBy(r => r.Key).Take(3).Select(r => r.Key).ToArray();
            if (given != null)
            {
                float Given(int slot, int kind) => given[Array.FindIndex(_of, o => o.Kind == kind)].Paint is var p ? slot == 0 ? p.X % 1000 : slot == 1 ? p.Y : p.Z : 0;
                slots = Array.ConvertAll(new[] { 0, 1, 2 }, slot => rows.Keys.Where(r => Enumerable.Range(0, _kinds.Length).All(k => Given(slot, k) > 0 && Paint(InRow(r, k)) == (int)Given(slot, k))).DefaultIfEmpty(ulong.MaxValue).First());
            }
            // a slot can be empty: the near fronts of a town with few kinds fill fewer than three, and the far ones may have nothing in a paint of theirs
            float Painted(int slot, int kind) => slot < slots.Length && slots[slot] != ulong.MaxValue ? Paint(InRow(slots[slot], kind)) : 0;
            yield return null;

            Vector3 Put(int model, Vector3 p, int move, int kind, int width) =>
                new(p.X - Moves[move] * _widths[_of[model].Width], p.Y, p.Z + High * (kind + 1 + (Kinds + 1) * (width + 1 + (Widths + 1) * move)));
            var corners = new List<SolidVertex>();
            var index = new List<int>();
            var known = new Dictionary<(Vector3, ulong, uint, uint, uint), int>();
            float[][] sizes = [[], []];
            List<int> casters = new();
            List<float> casterSizes = new();
            void Add(List<int> to, Shared face, int kind, int width, int color, int slot)
            {
                var (light, mid, shade) = _colors[color];
                for (int k = 0; k < 3; k++)
                {
                    var v = from[face.First].Corners[from[face.First].Index[face.At * 3 + k]];
                    v.Position = Put(face.First, v.Position, face.Move, kind, width);
                    (v.Light, v.Mid, v.Shade) = (new(light, v.Light.A), new(mid, slot > 0 ? slot : v.Mid.A), new(shade, v.Shade.A));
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
                float Size(Shared f) => glass == 1 ? from[f.First].Glass[f.At - from[f.First].Sizes.Length] : from[f.First].Sizes[f.At];
                foreach (var face in faces.Where(f => f.At >= from[f.First].Sizes.Length == (glass == 1)).OrderByDescending(Size))
                    foreach (var (kind, width, color, slot) in Whose(face, slots))
                    {
                        own.Add(Size(face));
                        Add(index, face, kind, width, color, slot);
                    }
                sizes[glass] = own.ToArray();
                yield return null;
            }
            foreach (var solid in solids.OrderByDescending(f => from[f.First].Sizes[f.At]))
                foreach (var (kind, width, _, _) in Whose(solid, []))
                {
                    if (kind >= 0 && from[solid.First].Sizes[solid.At] < Letter) continue;
                    casterSizes.Add(from[solid.First].Sizes[solid.At]);
                    Add(casters, solid, kind, width, 0, 0);
                }
            yield return null;
            var edges = new List<Edge>();
            foreach (var line in lines.OrderByDescending(l => from[l.First].Edges[l.At].Size))
                foreach (var (kind, width, _, _) in Whose(line, []))
                {
                    var e = from[line.First].Edges[line.At];
                    edges.Add(e with { A = Put(line.First, e.A, line.Move, kind, width), B = Put(line.First, e.B, line.Move, kind, width) });
                }
            yield return null;
            CelModel model = null!;
            foreach (var step in CelModel.Joined(graphics, (given == null ? "fronts_" : "far_fronts_") + string.Join('_', _kinds), new(corners.ToArray(), index.ToArray(), edges.ToArray(), sizes[0], sizes[1]) { Casters = casters.ToArray(), CasterSizes = casterSizes.ToArray() }))
                if (step == null) yield return null; else model = step;
            yield return new(model, Array.ConvertAll(_models, m => m.Name),
                Array.ConvertAll(_of, o => new Front(new(1000 * (o.Kind + 1 + (Kinds + 1) * (o.Width + 1)) + Painted(0, o.Kind), Painted(1, o.Kind), Painted(2, o.Kind), 0), _widths[o.Width])));
        }
    }
}
