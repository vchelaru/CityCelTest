using CityGen;

namespace CityCelTest;

/// <summary>
/// The water of the land that can be seen, for the map that M opens. A town brings its own ground, which comes down to the land around it: what lies lower there is under that ground, also a lake or a river of land.txt.
/// The sea and canals of a plan are not part of this. No graphics.
/// </summary>
sealed class MapWater
{
    readonly LandGround? _ground;                                // null where a plan has no land
    /// <summary>What it was made from.</summary>
    public readonly Region Region;
    public readonly HillShade? Hills;
    /// <summary>As in HillShade.Water: below 0 in the sea or a lake that can be seen.</summary>
    public readonly float[] Shore;

    public MapWater(Region region, HillShade? hills)
    {
        (Region, Hills, _ground) = (region, hills, region.Plan.Land == null ? null : new(region));
        Shore = hills == null ? [] : [.. hills.Water];
        for (int i = 0; i < Shore.Length; i++)
            if (Shore[i] < 0 && Over(hills!.X0 + i % hills.Nx * hills.Step, hills.Y0 + i / hills.Nx * hills.Step, false) is { } over)
                Shore[i] = Math.Max(Shore[i], (float)over * .6f);         // at 0 is the new shore, and so much makes it no shallower than it is anywhere else
    }

    /// <summary>How far the ground lies over the water where a town changes it: below 0 the water is seen. Null: no town is near, or there is no water.</summary>
    double? Over(double x, double y, bool streams) =>
        _ground?.InTown(x, y, LandGround.Around) == true && _ground.Natural(x, y, streams) is { Bank: < 0 } at ? at.Z - at.Water : null;

    /// <summary>Whether the ground of a town lies over a river at this place on it.</summary>
    public bool Covers(Spot river) => _ground?.InTown(river.X, river.Y) == true || Over(river.X, river.Y, true) >= 0;
}
