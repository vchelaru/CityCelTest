using CityGen;
using Effects;

namespace CityCelTest;

/// <summary>What the wind finds where. Materials are those of materials.txt. No graphics.</summary>
public static class LeafSorts
{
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
    public static (float Dust, string Material) OnLand(ReadOnlySpan<float> kinds, string crop, bool road)
    {
        if (road) return (.35f, "dirt");                                     // from its dry verge
        if (kinds[1] > 0) return (1, "sand");
        for (int k = 0; k < LandLook.Farm; k++) if (kinds[k] > 0) return default;           // rock, woods, snow
        return kinds[LandLook.Farm] <= 0 ? default : LandLook.Golden(crop) ? (1, "dirt") : crop == "field" ? (.3f, "dirt") : default;        // rice stands in water
    }

    /// <summary>The same of a mark on the ground of a town. Null: it is neither a field nor sand.</summary>
    public static (float Dust, string Material)? OnMark(string kind) => kind switch
    {
        "field_wheat" or "field_soil" => (1, "dirt"),
        "field_green" => (.3f, "dirt"),
        "field_rice" => (0, "dirt"),
        "pave_sand" => (1, "sand"),
        _ => null,
    };
}
