using System.Numerics;
using CarPhysics;
using CityGen;

namespace CityCelTest;

/// <summary>Places where a car can stand in a lane, for putting it on the road. Traffic keeps left. No graphics.</summary>
public static class LaneSpots
{
    /// <summary>The closest one to a point: in the middle of a lane, along it, on the road with the whole car, clear of crossings and of everything solid. Without a world, something may stand there.</summary>
    public static (Vector2 Position, float Heading) Nearest(Region region, World? world, CarValues car, Vector2 to)
    {
        return First(Around(region, car.Length, to).Last()!, world, car);
    }

    /// <summary>All places in lanes of the region, and how far each is from a point. Start: of a place that is no town. In short steps, see Beside.</summary>
    internal static IEnumerable<((Vector2 Position, float Heading) Spot, bool Start, float Far)[]?> Around(Region region, float length, Vector2 to)
    {
        var all = new List<((Vector2 Position, float Heading) Spot, bool Start, float Far)>();
        // finding them takes a hundred times longer than looking through them, and they stay where they are
        var kept = _found.GetOrCreateValue(region);
        (Vector2 Position, float Heading)[]? found;
        lock (kept) kept.TryGetValue(length, out found);
        foreach (var s in found ?? Streets(region, length).Concat(Freeways(region)))
        {
            all.Add((s, false, Vector2.DistanceSquared(s.Position, to)));
            if (all.Count % (found == null ? 1000 : 50000) == 0) yield return null;
        }
        if (found == null) lock (kept) kept[length] = all.ConvertAll(s => s.Spot).ToArray();
        yield return [.. all, .. Starts(region, to)];
    }

    /// <summary>The closest of them that is free, as Nearest says.</summary>
    internal static (Vector2 Position, float Heading) First(((Vector2 Position, float Heading) Spot, bool Start, float Far)[] all, World? world, CarValues car)
    {
        bool Fits(((Vector2 Position, float Heading) Spot, bool Start, float Far) s) => s.Start || world == null || Free(world, car, s.Spot.Position, s.Spot.Heading);
        // only the closest are worth sorting, unless something stands on all of them
        float near = MathF.Pow(MathF.Sqrt(all.Min(s => s.Far)) + 60, 2);
        foreach (var s in all.Where(s => s.Far <= near).OrderBy(s => s.Far)) if (Fits(s)) return s.Spot;
        return all.Where(s => s.Far > near).OrderBy(s => s.Far).First(Fits).Spot;
    }

    /// <summary>A place that is no town is as near as its land, and it says itself where on it the car goes.</summary>
    static IEnumerable<((Vector2 Position, float Heading) Spot, bool Start, float Far)> Starts(Region region, Vector2 to)
    {
        foreach (var hub in region.Hubs)
            if (hub.Start is { } s)
                yield return ((new((float)s.X, (float)s.Y), (float)s.Heading), true, Vector2.DistanceSquared(to, Vector2.Clamp(to, new((float)hub.Bounds.X0, (float)hub.Bounds.Y0), new((float)hub.Bounds.X1, (float)hub.Bounds.Y1))));
    }

    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Region, Dictionary<float, (Vector2 Position, float Heading)[]>> _found = new();

    static IEnumerable<(Vector2 Position, float Heading)> Streets(Region region, float length)
    {
        foreach (var hub in region.Plan.Hubs)
        {
            var crossings = new Crossings(hub);
            foreach (var road in hub.Roads)
            {
                var crossing = hub.Roads.Where(o => road.Course == null && o.Course == null && o.Vertical != road.Vertical && road.C >= o.A - 1 && road.C <= o.B + 1).Select(o => (U: o.C, o.Half))
                    .Concat(crossings[road].Where(c => road.Course != null || c.Other.Course != null).Select(c => (c.U, c.Half))).ToList();
                // a main road has two lanes each way, as wide as those of a freeway where it begins
                var lanes = road.Class switch { "avenue" => new[] { 1.9, 5.3, 8.7 }, "main" => new[] { FreewayShape.Lane(0, 0), FreewayShape.Lane(1, 0) }, "street" => new[] { 1.7 }, "quiet" or "old" => new[] { 1.25 }, _ => new[] { 0.0 } };
                for (double u = road.A + length / 2; u <= road.B - length / 2; u++)
                {
                    if (crossing.Exists(o => Math.Abs(o.U - u) < o.Half + 4.6 + length / 2)) continue;                // with its zebra and stop line
                    foreach (int way in new[] { 1, -1 })
                        foreach (var lane in lanes)
                        {
                            var (x, y) = road.At(u, road.Vertical ? -way * lane : way * lane);
                            yield return (new((float)(x + hub.X), (float)(y + hub.Y)), road.Course == null ? MathF.Atan2(road.Vertical ? way : 0, road.Vertical ? 0 : way) : road.Way(u) is var (wx, wy) ? MathF.Atan2((float)wy * way, (float)wx * way) : 0);
                        }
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
                        var (x, y) = f.Line.At(s, way * f.Lane(lane, s));
                        yield return (new((float)x, (float)y), MathF.Atan2((float)d.Y * way, (float)d.X * way));
                    }
            }
    }

    static bool Free(World world, CarValues car, Vector2 at, float heading) => Taken(world, car, at, heading) == null;

    /// <summary>Kept free on every side of a car that stands.</summary>
    internal const float Room = .2f;
    /// <summary>What Taken says when something solid is there.</summary>
    internal const string Solid = "has something solid in it";

    /// <summary>Why a car can't stand here, as what comes after "the place", or null when it can.</summary>
    internal static string? Taken(World world, CarValues car, Vector2 at, float heading)
    {
        Vector2 ahead = new(MathF.Cos(heading), MathF.Sin(heading)), left = new(-ahead.Y, ahead.X);
        float radius = car.Width / 2 + Room, reach = car.Length / 2 - car.Width / 2;
        float over = world.StreetAt(at) + 1;                                       // on a bridge and in a tunnel, not below or above
        for (int i = -4; i <= 4; i++) if (world.PushOut(at + ahead * (reach * i / 4), radius, over) != Vector2.Zero) return Solid;
        foreach (int i in new[] { -1, 0, 1 })
            foreach (int k in new[] { -1, 1 })
                if (world.GroundAt(at + ahead * (car.Length / 2 * i) + left * (car.Width / 2 * k), over).Surface != Surface.Road) return "is not all on the road";
        return null;
    }
}
