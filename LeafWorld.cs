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
    readonly Dictionary<(int, int), float[]> _kinds = new();
    readonly List<Spot> _villages = new();
    readonly (uint Light, uint Shade) _wood = (Lit(palette, "trunk"), Shaded(palette, "trunk"));

    static uint Lit(Palette p, string material) => p[material].Light.PackedValue;
    static uint Shaded(Palette p, string material) => p[material].Mid.PackedValue;

    public GroundPoint GroundAt(Flat p, float below) => Near.GroundAt(p, below);
    public bool IsSolid(Flat3 p) => Near.PushOut(new(p.X, p.Y), .05f, p.Z) != Flat.Zero;

    public void Crowns(Flat at, float reach, List<Crown> into)
    {
        foreach (var (b, falls, light, shade, trunks) in _trees)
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
                    var (sin, cos) = MathF.SinCos(c.Place.W);
                    int sizes = (int)c.Paint.W;
                    for (int k = 0; k < trunks.Length; k++)
                    {
                        // as Grown and Stand in Cel.fx
                        int size = sizes >> 4 * k & 15;
                        if (sizes != 0 && size == 0) continue;
                        float grown = sizes == 0 ? 1 : .4f + .27f * ((size - 1) / 3);
                        var foot = new Flat((float)(trunks[k].X * cos - trunks[k].Y * sin), (float)(trunks[k].X * sin + trunks[k].Y * cos));
                        var p = new Flat(c.Place.X, c.Place.Y) + shift + foot;
                        if (Flat.Distance(p, at) > reach) continue;
                        into.Add(new(new(p, c.Place.Z + foot.X * c.Paint.Y + foot.Y * c.Paint.Z + high * grown * .66f), wide * MathF.Min(grown, 1.2f), high * grown * .28f, falls, light, shade, _wood.Light, _wood.Shade));
                    }
                }
            }
        }
    }

    public Loose LooseAt(Flat p)
    {
        double x = (double)p.X + Origin.X, y = (double)p.Y + Origin.Y;
        foreach (var (_, built, _) in around.Regions)
        {
            var region = built.Region;
            if (region.Hubs.Find(h => h.Bounds.Contains(x, y)) is { } hub)
            {
                if (BuiltRegion.Is(hub, built.Country?.At)) return Of((.6f, "dirt"));                         // fields and tracks all over
                foreach (var m in hub.Marks) if (LeafSorts.OnMark(m.Kind) is { } ground && m.Plot.Contains(x, y)) return Of(ground);
                return new(0, 0, 0, !BuiltRegion.Is(hub, built.Playground?.At) && Near.GroundAt(p).Surface != Surface.Grass);
            }
            if (!region.Land.Bounds.Contains(x, y) && !(built.Tiles?.Look.Ground.Bounds.Contains(x, y) ?? false)) continue;
            bool road = Near.GroundAt(p).Surface == Surface.Road;
            if (built.Tiles is not { } tiles) return Of(road ? (.35f, "dirt") : default);
            if (road) return Of(LeafSorts.OnLand([], "", true));
            var kinds = Kinds(tiles.Look, x, y);
            return Of(LeafSorts.OnLand(kinds, kinds[LandLook.Farm] > 0 ? tiles.Look.Field(x, y, _villages).Crop : "", false));
        }
        return default;

        Loose Of((float Dust, string? Material) g) => g.Dust == 0 ? default : new(g.Dust, Lit(palette, g.Material!), palette[g.Material!].Mid.PackedValue, false);
    }

    /// <summary>The kinds of ground in the middle of a square of 16 m. Few are ever asked for, so they are kept.</summary>
    float[] Kinds(LandLook look, double x, double y)
    {
        var at = ((int)Math.Floor(x / LandLook.Rough), (int)Math.Floor(y / LandLook.Rough));
        if (_kinds.TryGetValue(at, out var kinds)) return kinds;
        kinds = new float[LandLook.Values];
        foreach (var _ in look.Lie((at.Item1 + .5) * LandLook.Rough, (at.Item2 + .5) * LandLook.Rough, 1, 1, 1, kinds)) { }
        return _kinds[at] = kinds;
    }
}
