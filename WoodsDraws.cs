using Microsoft.Xna.Framework.Graphics;

namespace CityCelTest;

/// <summary>
/// The trees of all squares far away (Batch.Full, see LandWoods) in two draws for each of their models, the round ones and the plain ones, where every square had two of its own:
/// the copies that are shown lie one square after the other in one list. It is put together again only when another tree is shown, so while the eye moves, and never while it stands.
/// The same copies with the same models, so the same picture.
/// </summary>
sealed class WoodsDraws
{
    /// <summary>For comparing, with WOODS=apart before any run or citycli: every square draws its own trees, from its own buffer, as before.</summary>
    internal static bool Apart = Environment.GetEnvironmentVariable("WOODS") == "apart";

    /// <summary>The copies of one model: first the round ones of all squares, then the plain ones.</summary>
    internal struct Kind
    {
        public Batch First;
        public int Start, Round, Plain;
    }

    internal readonly List<Kind> Kinds = new(8);
    /// <summary>The copies of all kinds, counted from the origin of Fit. So many of them count.</summary>
    internal Copy[] Copies = new Copy[4096];
    internal int Count;
    /// <summary>How often the list was put together.</summary>
    internal int Made;
    readonly List<(Batch Batch, int Shown, int Round, int Changed)> _had = new(64);
    System.Numerics.Vector2 _origin;
    DynamicVertexBuffer? _buffer;
    bool _sent;

    /// <summary>By name: each part of the land around the car has made its own models of these trees, all alike (LandWoods.Model), and the first square's are drawn for all.</summary>
    internal static bool Same(Batch a, Batch b) => a.Model.Name == b.Model.Name && a.Tinted == b.Tinted && a.GlintStrength == b.GlintStrength;

    /// <summary>After culling. True: the list is another one than in the picture before.</summary>
    internal bool Fit(Batch[] batches, System.Numerics.Vector2 origin)
    {
        int n = 0;
        bool same = origin == _origin;
        foreach (var b in batches)
        {
            if (b.Full == 0 || b.Shown == 0) continue;
            same = same && n < _had.Count && _had[n] == (b, b.Shown, b.Round, b.Changed);
            n++;
        }
        if (same && n == _had.Count) return false;
        _had.Clear();
        Kinds.Clear();
        (_origin, Count) = (origin, 0);
        foreach (var b in batches)
        {
            if (b.Full == 0 || b.Shown == 0) continue;
            _had.Add((b, b.Shown, b.Round, b.Changed));
            int k = 0;
            while (k < Kinds.Count && !Same(Kinds[k].First, b)) k++;
            if (k == Kinds.Count) Kinds.Add(new() { First = b });
            var kind = Kinds[k];
            (kind.Round, kind.Plain) = (kind.Round + b.Round, kind.Plain + b.Shown - b.Round);
            Kinds[k] = kind;
            Count += b.Shown;
        }
        if (Copies.Length < Count) Copies = new Copy[Math.Max(Count, Copies.Length * 2)];
        Span<int> round = stackalloc int[Kinds.Count], plain = stackalloc int[Kinds.Count];
        for (int k = 0, at = 0; k < Kinds.Count; at += Kinds[k].Round + Kinds[k].Plain, k++)
        {
            var kind = Kinds[k];
            kind.Start = at;
            Kinds[k] = kind;
            (round[k], plain[k]) = (at, at + kind.Round);
        }
        foreach (var (b, shown, rounds, _) in _had)
        {
            int k = 0;
            while (!Same(Kinds[k].First, b)) k++;
            float east = b.From.X - origin.X, north = b.From.Y - origin.Y;
            Put(b.Places.AsSpan(0, rounds), Copies.AsSpan(round[k], rounds), east, north);
            Put(b.Places.AsSpan(rounds, shown - rounds), Copies.AsSpan(plain[k], shown - rounds), east, north);
            (round[k], plain[k]) = (round[k] + rounds, plain[k] + shown - rounds);
        }
        Made++;
        _sent = false;
        return true;
    }

    static void Put(ReadOnlySpan<Copy> from, Span<Copy> to, float east, float north)
    {
        from.CopyTo(to);
        foreach (ref var c in to) (c.Place.X, c.Place.Y) = (c.Place.X + east, c.Place.Y + north);
    }

    /// <summary>The kind whose draws come with this batch: the first of its kind. Null: another one draws its trees.</summary>
    internal Kind? With(Batch b)
    {
        foreach (var k in Kinds) if (k.First == b) return k;
        return null;
    }

    /// <summary>The list on the graphics card.</summary>
    internal VertexBuffer Buffer(GraphicsDevice device, VertexDeclaration places)
    {
        if (_buffer == null || _buffer.VertexCount < Count)
        {
            _buffer?.Dispose();
            _buffer = new DynamicVertexBuffer(device, places, VulkanSpike.Some(Copies.Length), BufferUsage.WriteOnly);
            _sent = false;
        }
        if (!_sent && Count > 0) _buffer.SetData(Copies, 0, Count, SetDataOptions.Discard);
        _sent = true;
        return _buffer;
    }

    internal void Dispose() => _buffer?.Dispose();
}
