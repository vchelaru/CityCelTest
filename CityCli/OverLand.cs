using CarPhysics;
using CityCelTest;
using CityGen;
using Microsoft.Xna.Framework;
using Flat = System.Numerics.Vector2;

namespace CityCli;

/// <summary>Where a camera goes, so that it is never in the land. Places are in the coordinates of the world, and heights count from the sea.</summary>
static class OverLand
{
    /// <summary>Behind a car that stands on the street at a place. way: where the car looks, 1 m long.</summary>
    public static (Vector3 Eye, Vector3 Target) Behind(World world, Flat at, Flat way, CarValues car)
    {
        float street = world.StreetAt(at);
        Flat eye = at - way * car.CameraDistance, target = at + way * (car.CameraDistance / 2);
        return (new(eye, world.EyeAt(eye, street + car.CameraHeight, street + car.RoofHeight)), new(target, street + car.CameraHeight * .46f));
    }

    /// <summary>The height that a view from above counts from: that of the road, or of the hill over its tunnel or beside it, where that is higher under the camera or under what it looks at.</summary>
    public static double Above(Region region, double road, Vector3 eye, Vector3 target)
    {
        if (region.Plan.Land == null) return road;
        var land = new LandGround(region);
        return Math.Max(road, Math.Max(land.At(eye.X, eye.Y).Z, land.At(target.X, target.Y).Z));
    }
}
