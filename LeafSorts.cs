using System.Numerics;
using CarPhysics;
using CityGen;
using Effects;

namespace CityCelTest;

/// <summary>What the wind finds where. Materials are those of materials.txt. No graphics.</summary>
public static class LeafSorts
{
    /// <summary>The model of the bushes. They are not solid, so a car drives through them.</summary>
    public const string Bush = "shrub";

    /// <summary>What falls from a piece, and the material of it. Null: nothing.</summary>
    public static (BitKind Falls, string Material)? Of(string piece) => Catalog.Kind(piece) switch
    {
        "crown" when piece.Split('_')[1] is var sort => (sort == "cherry" ? BitKind.Petal : BitKind.Leaf, sort + "_top"),
        "tree" or "grove" or "woods" => (BitKind.Leaf, "leaf"),
        "bamboo" => (BitKind.Leaf, "bamboo"),
        "cedars" => (BitKind.Needle, "cedar"),
        _ => null,
    };

    /// <summary>How much dust the ground of the open land gives, 0 to 1. kinds: the values of LandLook there. crop: what grows if it is a field.</summary>
    public static (float Dust, string Material) OnLand(ReadOnlySpan<float> kinds, string crop)
    {
        if (kinds[1] > 0) return (1, "sand");
        for (int k = 0; k < LandLook.Farm; k++) if (kinds[k] > 0) return default;           // rock, woods, snow
        return kinds[LandLook.Farm] <= 0 ? default : LandLook.Golden(crop) ? (1, "dirt") : crop == "field" ? (.3f, "dirt") : default;        // rice stands in water
    }

    /// <summary>Steeper ground is a rock face or the side of a cut, and nothing loose stays on it.</summary>
    const float Steep = .45f;
    /// <summary>Whether anything loose can lie there. Nothing does on a paved road, wherever it is.</summary>
    public static bool Holds(in GroundPoint g) => g.Surface != Surface.Road && g.Slope.Length() < Steep;

    /// <summary>The same of a mark on the ground of a town. Null: it is neither a field, sand nor paved.</summary>
    public static (float Dust, string Material)? OnMark(string kind) => kind switch
    {
        "field_wheat" or "field_soil" => (1, "dirt"),
        "field_green" => (.3f, "dirt"),
        "field_rice" => (0, "dirt"),
        "pave_sand" => (1, "sand"),
        "pave_sidewalk" or "pave_stone" or "pave_concrete" or "pave_asphalt" or "walk" => (0, ""),
        _ => null,
    };
}

/// <summary>Where the wind finds dust and paper, in these regions. No graphics.</summary>
public sealed class LooseGround(IReadOnlyList<BuiltRegion> regions)
{
    readonly Dictionary<(int, int), float[]> _kinds = new();
    readonly List<Spot> _villages = new();

    /// <summary>How much dust a place gives, 0 to 1, the material of it, and whether paper lies there. near counts from origin, and p too.</summary>
    /// <param name="tire">What a tire stirs up right there. The wind takes dust from all over Yatsuda, also where there is grass between its fields.</param>
    public (float Dust, string Material, bool Paper) At(IWorld near, Vector2 p, Vector2 origin, bool tire = false)
    {
        double x = (double)p.X + origin.X, y = (double)p.Y + origin.Y;
        var g = near.GroundAt(p, float.MaxValue);
        for (int r = 0; r < regions.Count; r++)
        {
            var built = regions[r];
            var region = built.Region;
            Layout? hub = null;
            foreach (var h in region.Hubs) if (h.Bounds.Contains(x, y)) { hub = h; break; }
            if (hub != null)
            {
                if (tire && built.Country is { } country && BuiltRegion.Is(hub, country.At)) return LeafSorts.Holds(g) && country.Dusty(new((float)(x - country.At.X), (float)(y - country.At.Y))) ? (1, "dirt", false) : default;
                if (BuiltRegion.Is(hub, built.Country?.At)) return LeafSorts.Holds(g) ? (.6f, "dirt", false) : default;       // fields and dirt tracks all over
                bool paper = !BuiltRegion.Is(hub, built.Playground?.At) && g.Surface != Surface.Grass;
                (float Dust, string Material) ground = default;
                if (g.Surface == Surface.Grass && LeafSorts.Holds(g))
                    foreach (var m in hub.Marks)
                        if (LeafSorts.OnMark(m.Kind) is { } on && m.Plot.Contains(x, y))
                        {
                            ground = on;
                            if (on.Material == "") break;                                                                      // what is paved lies over a field
                        }
                return (ground.Dust, ground.Material, paper);
            }
            if (!region.Land.Bounds.Contains(x, y) && !(built.Tiles?.Look.Ground.Bounds.Contains(x, y) ?? false)) continue;
            if (built.Tiles is not { } tiles || !LeafSorts.Holds(g)) return default;
            if (tire && g.Slope == default) return default;                                                     // the sea or a river, see LandTile: land is never as level
            var kinds = Kinds(tiles.Look, x, y);
            var (dust, material) = LeafSorts.OnLand(kinds, kinds[LandLook.Farm] > 0 ? tiles.Look.Field(x, y, _villages).Crop : "");
            return (dust, material, false);
        }
        return default;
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
