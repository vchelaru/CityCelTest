using System.Numerics;
using CityGen;

namespace CityCelTest;

/// <summary>
/// How large the circle of a spot is painted: as its radius says, but on a road no further than to where the lots begin (Road.Front), so that it never reaches into what stands beside the street.
/// A spot beside the roadway, on a lot or a square, keeps its radius. Only the paint: a car is there as far from the spot as before. No graphics.
/// </summary>
public static class SpotFit
{
    public static float Radius(Region? region, Stories.Spot spot) => region == null ? spot.Radius : Radius(region.Plan.Hubs, spot.Place, spot.Radius);

    public static float Radius(IEnumerable<Plan> towns, Vector2 place, float radius)
    {
        double fits = -1;
        foreach (var town in towns)
            foreach (var r in town.Roads)
                // counted from the town, so that nothing is lost far from 0,0. At a crossing the wider road counts
                if (r.Locate(place.X - town.X, place.Y - town.Y, out _, out double off) && Math.Abs(off) < r.Half) fits = Math.Max(fits, r.Front - Math.Abs(off));
        return fits < 0 ? radius : Math.Min(radius, (float)fits);
    }
}
