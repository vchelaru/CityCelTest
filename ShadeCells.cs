using System.Buffers;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using CityGen;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CityCelTest;

/// <summary>
/// What stands still throws its shadows in the far shadow maps as one mesh for each square of the world, a cell, in place of one draw for each model: a town has 60 to 80 models there
/// with a few copies each. The same triangles in the same places, so the picture stays. No colors, and corners of 8 bytes.
/// A cell is made when a map needs it, beside the game, and one a frame goes to the card. Until all cells of a map are there, that map is drawn copy by copy as before.
/// Cells that no map has needed for the longest time go when Most bytes are in use. What ever moves (Batch.Moved), bends or folds stays with the copies.
/// Before culling, Plan says which maps take their still things from cells, and sets Batch.ShadowMaps of those batches so that culling leaves their copies out of these maps.
/// </summary>
sealed class ShadeCells : IDisposable
{
    /// <summary>For comparisons: every map copy by copy.</summary>
    internal static bool Off;
    /// <summary>The first map with cells, and how wide a cell is for each map from there on, in meters. As large as a map's texels allow: fewer draws, but more triangles beside the view.</summary>
    internal const int First = FarMaps.First;
    internal static readonly float[] Sizes = [64, 128];
    /// <summary>Meters between two places that a corner can have. A cell reaches 32767 of them from its middle to each side.</summary>
    internal const float Step = 1 / 128f;
    /// <summary>Bytes on the card for all cells together.</summary>
    internal static long Most = (long.TryParse(Environment.GetEnvironmentVariable("CITY_CELLS_MB"), out long mb) ? mb : 16) << 20;      // the variable: for counts without the limit
    /// <summary>A model wider than this has no place in a cell.</summary>
    const float Widest = 90;
    const int Wait = 120;                    // frames until a cell that found no room is tried again

    [StructLayout(LayoutKind.Sequential)]
    internal struct Corner
    {
        public short X, Y, Z, W;
        public static readonly VertexDeclaration Look = new(new VertexElement(0, VertexElementFormat.NormalizedShort4, VertexElementUsage.Position, 0));
    }

    internal sealed class Cell
    {
        public int Level, X, Y;
        /// <summary>Of the copies that stand in it now, and of those that its mesh was made of.</summary>
        public ulong Mark, Made;
        public int Copies;
        /// <summary>Around its copies, from its middle on the ground at 0, until the mesh is there; then around the mesh.</summary>
        public Vector3 Min, Max;
        public float Ground;
        public VertexBuffer? Corners;
        public IndexBuffer? Index;
        public int Triangles, Seen, Refused = -Wait;
        public (int Corner, int First, int Triangles)[] Parts = [];
        /// <summary>Which of the batches have a copy in it, a bit each.</summary>
        public ulong[] Has = [];
        public long Bytes;
        public bool Ready => Corners != null && Made == Mark;
    }

    /// <summary>A copy of a model for a cell. X, Y: where it stands in the world.</summary>
    internal readonly record struct Piece(CelModel Model, Copy Copy, double X, double Y);

    internal sealed class Mesh
    {
        public Corner[] Corners = [];
        public ushort[] Index = [];
        /// <summary>A draw each, as a number of a corner has 16 bits: where its corners and its triangles begin, and how many triangles.</summary>
        public readonly List<(int Corner, int First, int Triangles)> Parts = new();
        public int Count, Triangles, Version;
        public Vector3 Min, Max;
        public float Ground;
        public ulong Mark;
        /// <summary>It reaches out of the cell, and so does every cell with a copy of it.</summary>
        public CelModel? Unfit;
        public long Bytes => Count * 8L + Triangles * 6L;

        public void GiveBack()
        {
            if (Corners.Length > 0) ArrayPool<Corner>.Shared.Return(Corners);
            if (Index.Length > 0) ArrayPool<ushort>.Shared.Return(Index);
            (Corners, Index) = ([], []);
        }
    }

    /// <summary>What stands in each cell: found beside the game whenever the batches change.</summary>
    internal sealed class Found
    {
        public readonly Dictionary<long, (ulong Mark, int Copies, Vector3 Min, Vector3 Max, int Level, int X, int Y, ulong[] Has)> Cells = new();
        public int Version;
    }

    readonly Dictionary<long, Cell> _cells = new();
    readonly List<Cell>[] _of = Array.ConvertAll(Sizes, _ => new List<Cell>());
    readonly List<Cell>[] _draw = Array.ConvertAll(new int[CelRenderer.CascadeCount], _ => new List<Cell>());
    readonly List<Batch> _fit = new(), _fits = new();
    readonly HashSet<CelModel> _never = new();
    readonly float[] _texel = new float[Sizes.Length];
    readonly Vector3[] _wide = new Vector3[5];
    readonly List<Vector4> _sides = new();
    readonly List<Piece> _pieces = new();
    Batch[]? _batches;
    Task<Found>? _finding;
    Task<Mesh>? _making;
    Cell? _made;
    int _version, _known = -1, _frame, _set = CelRenderer.CascadeCount;
    long _bytes;
    ulong[] _union = [];
    /// <summary>A map takes cells when they stand for so many times as many models as there are cells.</summary>
    const float Worth = 2;
    bool _again;

    /// <summary>Cells are still being made for what is in view.</summary>
    internal bool Busy => !Off && (_making != null || _finding != null || _known != _version || _frame - _missed < 4);
    int _missed;
    internal string Told => string.Join("; ", Enumerable.Range(0, Sizes.Length).Select(l => _cells.Values.Where(c => c.Level == l && c.Corners != null).ToArray() is var has ? FormattableString.Invariant($"{Sizes[l]} m: {has.Length} cells, {has.Sum(c => c.Triangles) / 1e6:0.00} M triangles, {has.Sum(c => c.Corners!.VertexCount) / 1e6:0.00} M corners, {has.Sum(c => c.Bytes) / 1048576.0:0.0} MB, {has.Sum(c => c.Parts.Length)} draws") : ""));
    /// <summary>Bytes on the card now, and how many cells have a mesh.</summary>
    internal (long Bytes, int Cells) Held => (_bytes, _cells.Values.Count(c => c.Corners != null));

    static long Key(int level, int x, int y) => (long)level << 56 ^ (long)(x & 0xfffffff) << 28 ^ (long)(y & 0xfffffff);

    /// <summary>Whether the copies of a batch can be part of cells: they stand still, upright as they are, and nothing in the shader moves or folds them.</summary>
    internal static bool Fits(Batch b) =>
        b.CastsShadow && !b.Moves && b.Moved == 0 && !b.Trees && !b.AtNight && b.Full == 0 && !b.Joined && b.Sources.Length == 1 && b.Model.Sections.Length == 0 && !b.Model.Car
        && b.Count > 0 && b.Count == b.Places.Length && !b.Sways && b.Radius < Widest && b.Places[0].Paint.X is > -.5f and < 999;

    /// <summary>For a picture without cells, such as the mirror: culling finds every copy for every map.</summary>
    public void Rest() => Set(CelRenderer.CascadeCount);

    void Set(int from)
    {
        if (from == _set) return;
        _set = from;
        foreach (var b in _fit) b.ShadowMaps = from;
    }

    /// <summary>
    /// Before culling, for the main picture. Returns the first map whose still things come from cells; CascadeCount: none. ends: the eye and the four far corners. old: the maps that are not drawn now.
    /// </summary>
    public int Plan(GraphicsDevice device, Batch[] batches, System.Numerics.Vector2 origin, in Matrix light, Vector4[] cascades, ReadOnlySpan<Vector3> ends, bool[] old, int maps)
    {
        _frame++;
        foreach (var list in _draw) list.Clear();
        Look(batches, cascades);
        Take(device);
        if (Off || _known != _version || maps != CelRenderer.CascadeCount)
        {
            Set(CelRenderer.CascadeCount);
            return _set;
        }
        // as culling does it for the maps that take turns
        FarMaps.Widen(ends, _wide);
        CelRenderer.Outline(_wide, light, _sides);
        int from = CelRenderer.CascadeCount;
        bool all = true;
        for (int c = maps - 1; c >= First; c--)
        {
            if (!old[c]) all &= Ready(c, origin, light, cascades);
            if (all) from = c;
        }
        for (int c = First; c < from; c++) _draw[c].Clear();
        Set(from);
        return from;
    }

    /// <summary>Which batches have their copies in cells. When those change, or one of them moves after all, the cells are looked through again.</summary>
    void Look(Batch[] batches, Vector4[] cascades)
    {
        bool again = _again;
        _again = false;
        for (int l = 0; l < Sizes.Length; l++)
            if (MathF.Abs(cascades[First + l].W - _texel[l]) > _texel[l] * .002f)              // another lens or window: other triangles are smaller than a texel
            {
                (_texel[l], again) = (cascades[First + l].W, true);
                foreach (var cell in _of[l]) cell.Made = ~cell.Mark;
            }
        foreach (var b in _fit)
            if (b.Moved != 0)
            {
                _never.Add(b.Model);
                again = true;
            }
        if (batches != _batches || again)
        {
            _batches = batches;
            _fits.Clear();
            foreach (var b in batches) if (Fits(b) && !_never.Contains(b.Model) && (b.Far == null || !_never.Contains(b.Far))) _fits.Add(b);
            if (again || !_fits.SequenceEqual(_fit))
            {
                foreach (var b in _fit) b.ShadowMaps = CelRenderer.CascadeCount;
                _fit.Clear();
                _fit.AddRange(_fits);
                _set = CelRenderer.CascadeCount;
                _version++;
            }
        }
        if (_known != _version && _finding == null && !Off) _finding = Beside.Do(Find(_fit.ToArray(), _version));
    }

    /// <summary>Takes what was made beside the game: the list of what stands where, and at most one mesh.</summary>
    void Take(GraphicsDevice device)
    {
        if (_finding is { IsCompleted: true } finding)
        {
            _finding = null;
            var found = finding.GetAwaiter().GetResult();
            if (found.Version == _version) Know(found);
        }
        if (_making is not { IsCompleted: true } making) return;
        var (mesh, cell) = (making.GetAwaiter().GetResult(), _made!);
        (_making, _made) = (null, null);
        if (mesh.Unfit != null) _again = _never.Add(mesh.Unfit);                                         // Look takes its batch out
        else if (mesh.Version == _version && mesh.Mark == cell.Mark && _cells.ContainsValue(cell))
        {
            Drop(cell);
            if (mesh.Triangles == 0) (cell.Made, cell.Copies) = (cell.Mark, 0);                           // only what CasterVS leaves out
            else if (Room(mesh.Bytes)) Hand(device, cell, mesh);
            else cell.Refused = _frame;
        }
        mesh.GiveBack();
    }

    void Know(Found found)
    {
        _known = found.Version;
        foreach (var list in _of) list.Clear();
        foreach (var (key, cell) in _cells)
            if (!found.Cells.ContainsKey(key))
            {
                Drop(cell);
                _cells.Remove(key);
            }
        foreach (var (key, has) in found.Cells)
        {
            if (!_cells.TryGetValue(key, out var cell)) _cells[key] = cell = new() { Level = has.Level, X = has.X, Y = has.Y, Made = ~has.Mark };
            (cell.Mark, cell.Copies, cell.Has) = (has.Mark, has.Copies, has.Has);
            if (!cell.Ready) (cell.Min, cell.Max, cell.Ground) = (has.Min, has.Max, 0);
            _of[cell.Level].Add(cell);
        }
    }

    void Drop(Cell cell)
    {
        cell.Corners?.Dispose();
        cell.Index?.Dispose();
        _bytes -= cell.Bytes;
        (cell.Corners, cell.Index, cell.Bytes, cell.Triangles, cell.Parts) = (null, null, 0, 0, []);
    }

    /// <summary>Makes room for so many bytes by giving back the cells that no map needed for the longest time. False: all others are in use.</summary>
    bool Room(long bytes)
    {
        while (_bytes + bytes > Most)
        {
            Cell? oldest = null;
            foreach (var cell in _cells.Values) if (cell.Corners != null && cell.Seen < _frame - 2 && (oldest == null || cell.Seen < oldest.Seen)) oldest = cell;
            if (oldest == null) return false;
            Drop(oldest);
        }
        return true;
    }

    void Hand(GraphicsDevice device, Cell cell, Mesh mesh)
    {
        cell.Corners = new VertexBuffer(device, Corner.Look, mesh.Count, BufferUsage.WriteOnly) { Name = "cell" };
        cell.Corners.SetData(mesh.Corners, 0, mesh.Count);
        cell.Index = new IndexBuffer(device, IndexElementSize.SixteenBits, mesh.Triangles * 3, BufferUsage.WriteOnly);
        cell.Index.SetData(mesh.Index, 0, mesh.Triangles * 3);
        cell.Parts = mesh.Parts.ToArray();
        (cell.Triangles, cell.Bytes, cell.Made, cell.Ground) = (mesh.Triangles, mesh.Bytes, mesh.Mark, mesh.Ground);
        (cell.Min, cell.Max) = (mesh.Min + new Vector3(0, 0, mesh.Ground), mesh.Max + new Vector3(0, 0, mesh.Ground));
        _bytes += cell.Bytes;
    }

    /// <summary>Whether every cell that can throw a shadow into map c has its mesh. Those are in _draw then. One that is missing is asked for.</summary>
    bool Ready(int c, System.Numerics.Vector2 origin, in Matrix light, Vector4[] cascades)
    {
        int level = c - First;
        float size = Sizes[level];
        bool all = true;
        if (_union.Length != (_fit.Count + 63) / 64) _union = new ulong[(_fit.Count + 63) / 64];
        Array.Clear(_union);
        int needed = 0;
        Span<Vector3> box = stackalloc Vector3[8];
        foreach (var cell in _of[level])
        {
            if (cell.Copies == 0) continue;
            var middle = new Vector3((float)((cell.X + .5) * size - origin.X), (float)((cell.Y + .5) * size - origin.Y), 0);
            for (int i = 0; i < 8; i++) box[i] = Vector3.Transform(middle + new Vector3((i & 1) == 0 ? cell.Min.X : cell.Max.X, (i & 2) == 0 ? cell.Min.Y : cell.Max.Y, (i & 4) == 0 ? cell.Min.Z : cell.Max.Z), light);
            if (!CelRenderer.Casts(box, cascades, c, _sides, FarMaps.Moves)) continue;
            needed++;
            for (int i = 0; i < _union.Length; i++) _union[i] |= cell.Has[i];
            _draw[c].Add(cell);
        }
        // so many draws they stand for, at the most. Where little stands, the copies need fewer
        int models = 0;
        foreach (ulong bits in _union) models += System.Numerics.BitOperations.PopCount(bits);
        if (models < needed * Worth)
        {
            _draw[c].Clear();
            return false;
        }
        for (int n = _draw[c].Count - 1; n >= 0; n--)
        {
            var cell = _draw[c][n];
            cell.Seen = _frame;
            if (cell.Ready) continue;
            _draw[c].RemoveAt(n);
            all = false;
            if (_making == null && _frame - cell.Refused >= Wait) Ask(cell);
        }
        if (!all) _missed = _frame;
        return all;
    }

    void Ask(Cell cell)
    {
        float size = Sizes[cell.Level];
        _pieces.Clear();
        ulong mark = 0;
        float ground = float.MaxValue;
        foreach (var b in _fit)
        {
            var model = b.Caster(First + cell.Level).Model;
            double x0 = cell.X * (double)size - b.From.X, y0 = cell.Y * (double)size - b.From.Y;
            if (b.Groups.Length == 0) Pick(0, b.Count);
            else
                foreach (ref readonly var block in b.Blocks.AsSpan())
                {
                    if (Beside(block.Center, block.Radius)) continue;
                    for (int g = block.Start; g < block.Start + block.Count; g++)
                    {
                        ref readonly var group = ref b.Groups[g];
                        if (!Beside(group.Center, group.Radius)) Pick(group.Start, group.Start + group.Count);
                    }
                }

            bool Beside(Vector3 center, float radius) => center.X + radius < x0 || center.X - radius > x0 + size || center.Y + radius < y0 || center.Y - radius > y0 + size;
            void Pick(int from, int to)
            {
                for (int i = from; i < to; i++)
                {
                    ref readonly var copy = ref b.Places[i];
                    if (copy.Place.Z < Gone || In(copy.Place.X + (double)b.From.X, size) != cell.X || In(copy.Place.Y + (double)b.From.Y, size) != cell.Y) continue;
                    _pieces.Add(new(model, copy, copy.Place.X + (double)b.From.X, copy.Place.Y + (double)b.From.Y));
                    mark += Mark(model, copy, b.From);
                    ground = Math.Min(ground, copy.Place.Z);
                }
            }
        }
        if (mark != cell.Mark) return;                       // the list is older than the batches: Look finds out
        _made = cell;
        _making = CityGen.Beside.Do(Make(_pieces.ToArray(), (cell.X + .5) * size, (cell.Y + .5) * size, MathF.Floor(ground / 16) * 16, _texel[cell.Level], mark, _version));
    }

    const float Gone = -1000;                // lower than this: a copy that isn't there, see SceneRegion.Below
    static int In(double at, float size) => (int)Math.Floor(at / size);

    /// <summary>What a cell's mesh depends on, of one copy. The sum of all of them is the same in any order.</summary>
    static ulong Mark(CelModel model, in Copy copy, System.Numerics.Vector2 from)
    {
        var hash = new HashCode();
        hash.Add(RuntimeHelpers.GetHashCode(model));
        hash.Add(Math.Round((copy.Place.X + (double)from.X) * 64));
        hash.Add(Math.Round((copy.Place.Y + (double)from.Y) * 64));
        hash.Add(copy.Place.Z);
        hash.Add(copy.Place.W);
        hash.Add(copy.Paint.Z);
        hash.Add(copy.Paint.W);
        hash.Add(copy.Lean);
        int low = hash.ToHashCode();
        return (ulong)(uint)low * 0x9E3779B97F4A7C15 + 1;
    }

    /// <summary>What stands in which cell, for every size. In steps, see Beside.</summary>
    internal static IEnumerable<Found?> Find(Batch[] fit, int version)
    {
        var found = new Found { Version = version };
        int done = 0;
        for (int number = 0; number < fit.Length; number++)
            for (int l = 0; l < Sizes.Length; l++)
            {
                var b = fit[number];
                var model = b.Caster(First + l).Model;
                float size = Sizes[l];
                for (int i = 0; i < b.Places.Length; i++)
                {
                    if (++done % 4096 == 0) yield return null;
                    var copy = b.Places[i];
                    if (copy.Place.Z < Gone) continue;
                    double x = copy.Place.X + (double)b.From.X, y = copy.Place.Y + (double)b.From.Y;
                    int cx = In(x, size), cy = In(y, size);
                    ref var cell = ref CollectionsMarshal.GetValueRefOrAddDefault(found.Cells, Key(l, cx, cy), out bool had);
                    var middle = b.Centers[i] + new Vector3((float)(b.From.X - (cx + .5) * size), (float)(b.From.Y - (cy + .5) * size), 0);
                    var room = new Vector3(b.RadiusOf(i));
                    cell = (cell.Mark + Mark(model, copy, b.From), cell.Copies + 1, had ? Vector3.Min(cell.Min, middle - room) : middle - room, had ? Vector3.Max(cell.Max, middle + room) : middle + room, l, cx, cy, cell.Has ?? new ulong[(fit.Length + 63) / 64]);
                    cell.Has[number / 64] |= 1ul << number % 64;
                }
            }
        yield return found;
    }

    /// <summary>
    /// The mesh of a cell: of each copy the triangles that CasterVS would draw for a texel of this size, where it puts them, counted from the cell's middle at the height ground.
    /// Corners in the same place are one. In steps, see Beside.
    /// </summary>
    internal static IEnumerable<Mesh?> Make(Piece[] pieces, double x, double y, float ground, float texel, ulong mark, int version)
    {
        var mesh = new Mesh { Mark = mark, Version = version, Ground = ground, Min = new(float.MaxValue), Max = new(float.MinValue) };
        int most = 0, room = 0;
        foreach (var p in pieces)
        {
            var (corners, _, triangles, _) = p.Model.Casting(texel);
            (most, room) = (Math.Max(most, corners.Length), room + triangles * 3);
        }
        if (room == 0)
        {
            yield return mesh;
            yield break;
        }
        mesh.Index = ArrayPool<ushort>.Shared.Rent(room);
        var index = mesh.Index;
        mesh.Corners = ArrayPool<Corner>.Shared.Rent(room);
        int[] slot = ArrayPool<int>.Shared.Rent(most), stamp = ArrayPool<int>.Shared.Rent(most), same = [];
        Array.Clear(stamp, 0, most);
        CelModel? last = null;
        int n = 0, at = 0, copyNumber = 0, work = 0, part = 0, first = 0;
        const int numbers = ushort.MaxValue + 1;
        try
        {
            foreach (var p in pieces)
            {
                var (corners, triangles, count, leftOut) = p.Model.Casting(texel);
                if (p.Model != last) (last, same) = (p.Model, Same(corners, leftOut));
                copyNumber++;
                if (corners.Length > numbers) mesh.Unfit = p.Model;
                else if (n - part + corners.Length > numbers)
                {
                    mesh.Parts.Add((part, first, (at - first) / 3));
                    (part, first) = (n, at);
                }
                if (mesh.Unfit != null) break;
                var turn = p.Copy.Turn;
                var by = new Vector3((float)(p.X - x), (float)(p.Y - y), p.Copy.Place.Z - ground);
                // as Lower in Cel.fx: where the roof begins on a building that is lower than its model, and how much lower it is
                float both = Math.Max(-p.Copy.Paint.Z, 0), top = MathF.Floor(both / 1000), roof = top * .1f - .06f, less = (both - top * 1000) * .1f;
                for (int t = 0; t < count * 3; t += 3)
                {
                    int a = same[triangles[t]], b = same[triangles[t + 1]], c = same[triangles[t + 2]];
                    if (leftOut[a] || leftOut[b] || leftOut[c] || a == b || b == c || a == c) continue;
                    for (int k = 0; k < 3; k++)
                    {
                        int corner = same[triangles[t + k]];
                        if (stamp[corner] != copyNumber)
                        {
                            var v = corners[corner];
                            if (less > 0 && v.Z > roof - less) v = v.Z > roof ? v with { Z = v.Z - less } : Vector3.Zero;          // as Lowered there
                            v = Vector3.Transform(v, turn) + by;
                            var steps = v / Step;
                            if (MathF.Abs(steps.X) > short.MaxValue || MathF.Abs(steps.Y) > short.MaxValue || MathF.Abs(steps.Z) > short.MaxValue)
                            {
                                mesh.Unfit = p.Model;
                                break;
                            }
                            (mesh.Min, mesh.Max) = (Vector3.Min(mesh.Min, v), Vector3.Max(mesh.Max, v));
                            mesh.Corners[n] = new() { X = (short)MathF.Round(steps.X), Y = (short)MathF.Round(steps.Y), Z = (short)MathF.Round(steps.Z), W = short.MaxValue };
                            (stamp[corner], slot[corner]) = (copyNumber, n++);
                        }
                        index[at++] = (ushort)(slot[corner] - part);
                    }
                    if (mesh.Unfit != null) break;
                }
                if (mesh.Unfit != null) break;
                if ((work += count) > 20000)
                {
                    work = 0;
                    yield return null;
                }
            }
            mesh.Parts.Add((part, first, (at - first) / 3));
            (mesh.Count, mesh.Triangles) = (n, at / 3);
        }
        finally
        {
            ArrayPool<int>.Shared.Return(slot);
            ArrayPool<int>.Shared.Return(stamp);
        }
        yield return mesh;
    }

    /// <summary>For each corner the first one in the same place, as CelModel.ByPlace.</summary>
    static int[] Same(Vector3[] corners, bool[] leftOut)
    {
        var first = new Dictionary<(Vector3, bool), int>(corners.Length);
        var of = new int[corners.Length];
        for (int i = 0; i < corners.Length; i++) of[i] = first.TryAdd((corners[i], leftOut[i]), i) ? i : first[(corners[i], leftOut[i])];
        return of;
    }

    /// <summary>Draws the cells of map c, after the pass of the caster's own technique was set. Returns how many draws, and adds the triangles.</summary>
    public int Draw(GraphicsDevice device, EffectPass pass, EffectParameter at, int c, System.Numerics.Vector2 origin, ref int triangles)
    {
        var cells = _draw[c];
        if (cells.Count == 0) return 0;
        float size = Sizes[c - First];
        int draws = 0;
        foreach (var cell in cells)
        {
            at.SetValue(new Vector4((float)((cell.X + .5) * size - origin.X), (float)((cell.Y + .5) * size - origin.Y), cell.Ground, Step * short.MaxValue));
            pass.Apply();
            device.Indices = cell.Index;
            foreach (var part in cell.Parts)
            {
                device.SetVertexBuffer(cell.Corners, part.Corner);
                device.DrawIndexedPrimitives(PrimitiveType.TriangleList, 0, part.First, part.Triangles);
                draws++;
                CelRenderer.Tally?.Add("shadow " + c, "cells", part.Triangles, 1);
            }
            triangles += cell.Triangles;
        }
        return draws;
    }

    public void Dispose()
    {
        foreach (var cell in _cells.Values) Drop(cell);
        _cells.Clear();
        foreach (var b in _fit) b.ShadowMaps = CelRenderer.CascadeCount;
        _fit.Clear();
    }
}
