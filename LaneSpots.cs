using System.Numerics;
using CarPhysics;
using CityGen;

namespace CityCelTest;

/// <summary>Places where a car can stand in a lane, for putting it on the road. Traffic keeps left. No graphics.</summary>
public static class LaneSpots
{
    /// <summary>The closest one to a point: in the middle of a lane, along it, on the road with the whole car, clear of crossings and of everything solid.</summary>
    public static (Vector2 Position, float Heading) Nearest(Region region, World world, CarValues car, Vector2 to) =>
        Starts(region).Select(s => (Spot: s, Start: true)).Concat(Streets(region, car.Length).Concat(Freeways(region)).Select(s => (Spot: s, Start: false)))
            .OrderBy(s => Vector2.DistanceSquared(s.Spot.Position, to)).First(s => s.Start || Free(world, car, s.Spot.Position, s.Spot.Heading)).Spot;

    /// <summary>Where a place that is no town wants the car, whatever the ground is there.</summary>
    static IEnumerable<(Vector2 Position, float Heading)> Starts(Region region) =>
        region.Hubs.Select(h => h.Start).OfType<(double X, double Y, double Heading)>().Select(s => (new Vector2((float)s.X, (float)s.Y), (float)s.Heading));

    static IEnumerable<(Vector2 Position, float Heading)> Streets(Region region, float length)
    {
        foreach (var hub in region.Plan.Hubs)
            foreach (var road in hub.Roads)
            {
                var crossing = hub.Roads.Where(o => o.Vertical != road.Vertical && road.C >= o.A - 1 && road.C <= o.B + 1).ToList();
                // a main road has two lanes each way, as wide as those of a freeway where it begins
                var lanes = road.Class switch { "main" => new[] { FreewayShape.Lane(0, 0), FreewayShape.Lane(1, 0) }, "street" => new[] { 1.7 }, _ => new[] { 0.0 } };
                for (double u = road.A + length / 2; u <= road.B - length / 2; u++)
                {
                    if (crossing.Exists(o => Math.Abs(o.C - u) < o.Half + 4.6 + length / 2)) continue;                // with its zebra and stop line
                    foreach (int way in new[] { 1, -1 })
                        foreach (var lane in lanes)
                        {
                            var (x, y) = road.At(u, road.Vertical ? -way * lane : way * lane);
                            yield return (new((float)(x + hub.X), (float)(y + hub.Y)), MathF.Atan2(road.Vertical ? way : 0, road.Vertical ? 0 : way));
                        }
                }
            }
    }

    static IEnumerable<(Vector2 Position, float Heading)> Freeways(Region region)
    {
        foreach (var f in region.Freeways)
            for (double s = 0; s <= f.Line.Length; s++)
            {
                var d = f.Line.Way(s);
                foreach (int way in new[] { 1, -1 })
                    foreach (int lane in new[] { 0, 1 })
                    {
                        var (x, y) = f.Line.At(s, way * FreewayShape.Lane(lane, Math.Min(s, f.Line.Length - s)));
                        yield return (new((float)x, (float)y), MathF.Atan2((float)d.Y * way, (float)d.X * way));
                    }
            }
    }

    static bool Free(World world, CarValues car, Vector2 at, float heading)
    {
        const float room = .2f;                                                    // on every side
        Vector2 ahead = new(MathF.Cos(heading), MathF.Sin(heading)), left = new(-ahead.Y, ahead.X);
        float radius = car.Width / 2 + room, reach = car.Length / 2 - car.Width / 2;
        for (int i = -4; i <= 4; i++) if (world.PushOut(at + ahead * (reach * i / 4), radius) != Vector2.Zero) return false;
        foreach (int i in new[] { -1, 0, 1 })
            foreach (int k in new[] { -1, 1 })
                if (world.GroundAt(at + ahead * (car.Length / 2 * i) + left * (car.Width / 2 * k)).Surface != Surface.Road) return false;
        return true;
    }
}
