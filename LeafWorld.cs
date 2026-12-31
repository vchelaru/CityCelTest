using CarPhysics;
using CityGen;
using Effects;
using Microsoft.Xna.Framework;
using Flat = System.Numerics.Vector2;
using Flat3 = System.Numerics.Vector3;

namespace CityCelTest;

/// <summary>The trees and the ground around the car, for Leaves. It takes the trees that are drawn, so what falls has their colors.</summary>
sealed class LeafWorld(Around around, Palette palette) : ILeafWorld
{
    /// <summary>What Near counts from.</summary>
    public Flat Origin;
    public required World Near;
    readonly (Batch Batch, BitKind Falls, uint Light, uint Shade, (double X, double Y)[] Trunks)[] _trees = around.Batches.Where(b => b.Trees && !b.Small && b.Full == 0).Select(b => (b, LeafSorts.Of(b.Model.Name)))
        .Where(t => t.Item2 != null).Select(t => (t.b, t.Item2!.Value.Falls, Lit(palette, t.Item2.Value.Material), Shaded(palette, t.Item2.Value.Material), Catalog.Kind(t.b.Model.Name) is "woods" or "cedars" ? Catalog.Trunks(t.b.Model.Name).ToArray() : [(0, 0)])).ToArray();
    readonly (Batch Batch, BitKind Falls, uint Light, uint Shade, (double X, double Y)[] Trunks)[] _bushes = around.Batches.Where(b => b.Model.Name == LeafSorts.Bush)
        .Select(b => (b, BitKind.Leaf, Lit(palette, "leaf"), Shaded(palette, "leaf"), new[] { (0d, 0d) })).ToArray();
    readonly LooseGround _ground = new(around.Regions.Select(r => r.Built).ToArray());
    readonly (uint Light, uint Shade) _wood = (Lit(palette, "trunk"), Shaded(palette, "trunk"));

    static uint Lit(Palette p, string material) => p[material].Light.PackedValue;
    static uint Shaded(Palette p, string material) => p[material].Mid.PackedValue;

    public GroundPoint GroundAt(Flat p, float below) => Near.GroundAt(p, below);
    public bool IsSolid(Flat3 p) => Near.PushOut(new(p.X, p.Y), .05f, p.Z) != Flat.Zero;

    public void Crowns(Flat at, float reach, List<Crown> into) => Find(_trees, .66f, .28f, at, reach, into);
    public void Bushes(Flat at, float reach, List<Crown> into) => Find(_bushes, .45f, .4f, at, reach, into);

    /// <summary>middle, half: of a crown, as shares of the height of its model.</summary>
    void Find((Batch, BitKind, uint, uint, (double X, double Y)[])[] all, float middle, float half, Flat at, float reach, List<Crown> into)
    {
        foreach (var (b, falls, light, shade, trunks) in all)
        {
            var shift = new Flat(b.From.X - Origin.X, b.From.Y - Origin.Y);
            bool Far(Vector3 center, float radius) => Flat.Distance(new Flat(center.X, center.Y) + shift, at) > reach + radius;
            if (b.Groups.Length == 0) { Take(0, b.Count); continue; }
            foreach (var block in b.Blocks)
            {
                if (Far(block.Center, block.Radius)) continue;
                for (int g = block.Start; g < block.Start + block.Count; g++)
                    if (!Far(b.Groups[g].Center, b.Groups[g].Radius)) Take(b.Groups[g].Start, b.Groups[g].Count);
            }

            void Take(int from, int count)
            {
                var box = b.Model.Box;
                float high = box.Max.Z, wide = trunks.Length > 1 ? 1.8f : (box.Max.X - box.Min.X) / 2;
                for (int i = from; i < from + count; i++)
                {
                    ref readonly var c = ref b.Places[i];
                    int burnt = b.Trees ? (int)c.Lean / 4 : 0;
                    var (sin, cos) = MathF.SinCos(c.Place.W);
                    int sizes = (int)c.Paint.W;
                    for (int k = 0; k < trunks.Length; k++)
                    {
                        // as Grown and Stand in Cel.fx
                        int size = sizes >> 4 * k & 15;
                        if (sizes != 0 && size == 0 || (burnt >> 3 * k & 7) > 0) continue;        // a burnt one has no leaves
                        float grown = sizes == 0 ? 1 : .4f + .27f * ((size - 1) / 3);
                        var foot = new Flat((float)(trunks[k].X * cos - trunks[k].Y * sin), (float)(trunks[k].X * sin + trunks[k].Y * cos));
                        var p = new Flat(c.Place.X, c.Place.Y) + shift + foot;
                        if (Flat.Distance(p, at) > reach) continue;
                        into.Add(new(new(p, c.Place.Z + foot.X * c.Paint.Y + foot.Y * c.Paint.Z + high * grown * middle), wide * MathF.Min(grown, 1.2f), high * grown * half, falls, light, shade, _wood.Light, _wood.Shade));
                    }
                }
            }
        }
    }

    public Loose LooseAt(Flat p) => LooseAt(p, false);
    /// <summary>What a tire stirs up. A little darker than the ground, or it would hardly show over it.</summary>
    public Loose UnderTire(Flat p) => LooseAt(p, true);

    Loose LooseAt(Flat p, bool tire)
    {
        var (dust, material, paper) = _ground.At(Near, p, Origin, tire);
        if (tire && dust > 0 && palette[material].Mid is var mid) return new(dust, mid.PackedValue, new Color(mid.ToVector3() * .78f).PackedValue, paper);
        return dust == 0 ? new(0, 0, 0, paper) : new(dust, Lit(palette, material), Shaded(palette, material), paper);
    }
}
