using CityGen;
using Effects;
using Microsoft.Xna.Framework;
using Flat = System.Numerics.Vector2;
using Flat3 = System.Numerics.Vector3;

namespace CityCelTest;

/// <summary>
/// Which trees can burn, and how far those of the wildfires have. A copy of a piece carries that for each of its trees, see Copy.Burnt, near and far away alike, so a burnt tree is drawn
/// with all others, stays burnt when its model changes, and costs nothing more.
/// </summary>
sealed class BurntTrees
{
    sealed class Piece { public int Levels; public readonly List<(Batch Batch, int Copy)> Copies = []; }

    readonly Dictionary<(int, int), Piece> _pieces = [];
    readonly List<Flat> _fires = [];                                    // where they began
    Batch[] _batches = [];

    /// <summary>By this number of the world every piece is told from the others.</summary>
    static (int, int) Key(Batch b, in Copy c) => ((int)Math.Round((b.From.X + (double)c.Place.X) * 4), (int)Math.Round((b.From.Y + (double)c.Place.Y) * 4));

    static bool Burns(Batch b) => b.Trees && (b.Small ? b.Model.Name == LeafSorts.Bush : b.Full > 0 || LeafSorts.Of(b.Model.Name) != null);

    /// <summary>Goes through the copies of a batch that may stand this close to a place in the world, and maybe some others.</summary>
    static IEnumerable<int> Close(Batch b, Flat at, float reach)
    {
        var p = at - b.From;
        bool Far(Vector3 center, float radius) => Flat.Distance(new(center.X, center.Y), p) > reach + radius;
        if (b.Groups.Length == 0 || b.Full > 0)
        {
            if (b.Full > 0 && p.Length() > LandTile.Size + reach) yield break;                    // a square of the land, counted from beside its middle
            for (int i = 0; i < b.Count; i++) if (!Far(new(b.Places[i].Place.X, b.Places[i].Place.Y, 0), 6)) yield return i;
            yield break;
        }
        foreach (var block in b.Blocks)
        {
            if (Far(block.Center, block.Radius)) continue;
            for (int g = block.Start; g < block.Start + block.Count; g++)
                if (!Far(b.Groups[g].Center, b.Groups[g].Radius)) for (int i = b.Groups[g].Start; i < b.Groups[g].Start + b.Groups[g].Count; i++) yield return i;
        }
    }

    /// <summary>All trees and bushes that are whole, whose trunks stand no farther than this from a place in the world. origin: what their own places count from.</summary>
    public static List<Fuel> Around(Batch[] batches, Flat at, float reach, Flat origin)
    {
        var found = new List<Fuel>();
        foreach (var b in batches)
        {
            if (b.Full > 0 || !Burns(b)) continue;
            string kind = Catalog.Kind(b.Model.Name);
            (double X, double Y)[] trunks = kind is "woods" or "cedars" ? Catalog.Trunks(b.Model.Name).ToArray() : [(0, 0)];
            var box = b.Model.Box;
            float wide = trunks.Length > 1 ? 1.8f : (box.Max.X - box.Min.X) / 2;
            foreach (int i in Close(b, at, reach))
            {
                var c = b.Places[i];
                var (x, y) = Key(b, c);
                var (sin, cos) = MathF.SinCos(c.Place.W);
                int sizes = (int)c.Paint.W;
                for (int k = 0; k < trunks.Length; k++)
                {
                    // as in LeafWorld
                    int size = sizes >> 4 * k & 15;
                    if (sizes != 0 && size == 0 || ((int)c.Lean / 4 >> 3 * k & 7) > 0) continue;
                    float grown = sizes == 0 ? 1 : .4f + .27f * ((size - 1) / 3);
                    var foot = new Flat((float)(trunks[k].X * cos - trunks[k].Y * sin), (float)(trunks[k].X * sin + trunks[k].Y * cos));
                    var p = new Flat(c.Place.X, c.Place.Y) + foot;
                    if (Flat.Distance(p + b.From, at) > reach) continue;
                    found.Add(new(x, y, k, new Flat3(p + (b.From - origin), c.Place.Z + foot.X * c.Paint.Y + foot.Y * c.Paint.Z), box.Max.Z * grown, wide * MathF.Min(grown, 1.2f)));
                }
            }
        }
        return found;
    }

    /// <summary>What is around the car has changed: the trees of the fires are among other copies.</summary>
    public void Show(Batch[] batches)
    {
        _batches = batches;
        foreach (var p in _pieces.Values) p.Copies.Clear();
        foreach (var at in _fires) Find(at);
        foreach (var p in _pieces.Values) Tell(p);
    }

    /// <summary>These burn from now on.</summary>
    public void Add(Wildfire fire)
    {
        var at = new Flat(fire.Start.X / 4f, fire.Start.Y / 4f);
        foreach (var b in fire.Trees!) _pieces.TryAdd((b.Fuel.X, b.Fuel.Y), new());
        _fires.Add(at);
        foreach (var b in fire.Trees) _pieces[(b.Fuel.X, b.Fuel.Y)].Copies.Clear();
        Find(at);
    }

    void Find(Flat at)
    {
        foreach (var b in _batches)
        {
            if (!Burns(b)) continue;
            foreach (int i in Close(b, at, Wildfire.Reach + 6))
                if (_pieces.TryGetValue(Key(b, b.Places[i]), out var p) && !p.Copies.Contains((b, i))) p.Copies.Add((b, i));
        }
    }

    public void Burn(in Fuel tree, int level)
    {
        var p = _pieces[(tree.X, tree.Y)];
        int levels = p.Levels & ~(7 << 3 * tree.Trunk) | level << 3 * tree.Trunk;
        if (levels == p.Levels) return;
        p.Levels = levels;
        Tell(p);
    }

    static void Tell(Piece p)
    {
        foreach (var (b, i) in p.Copies)
        {
            ref var c = ref b.Places[i];
            if (c.Lean == Copy.Burnt(p.Levels)) continue;
            c.Lean = Copy.Burnt(p.Levels);
            b.Changed++;
            b.Fixed?.SetData(i * Copy.Size, [c.By(new(b.From.X - b.FixedFrom.X, b.From.Y - b.FixedFrom.Y, 0))], 0, 1, Copy.Size);
        }
    }

    /// <summary>All of them are whole again.</summary>
    public void Clear()
    {
        foreach (var p in _pieces.Values) { p.Levels = 0; Tell(p); }
        _pieces.Clear();
        _fires.Clear();
    }
}
