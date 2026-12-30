using CarPhysics;
using CityCelTest;
using Microsoft.Xna.Framework;
using Xunit;
using Flat = System.Numerics.Vector2;

namespace CityCli.Tests;

public class ShadeTests
{
    static readonly CarValues Kei = CarValues.Parse(File.ReadAllText(Path.Combine(Folder.Real, "cars", "kei.txt")));
    static Batch Of(string model, bool casts = true, params Vector4[] places) => new(new CelModel(null, Path.Combine(Folder.Real, "Content", "Models", "City", model + ".mesh"), Folder.Materials), places, casts);

    static float Lit(Batch[] batches, Flat at, Vector3 sun, Flat origin = default)
    {
        var car = new CarState(at - origin, 0, 0, 0, 0, 0, 1, 0, 0, 0, default, 0, Origin: origin);
        return new Shade(batches).Lit(car, Kei, sun);
    }

    [Fact]
    public void A_house_shades_the_car_behind_it_and_not_in_front()
    {
        var house = Of("crate", true, new Vector4(1000, 500, 0, 0));
        var sun = Vector3.Normalize(new(0, -1, .1f));
        // a crate is .7 m high, so with a low sun it stands in the way of a car on lower ground
        house.Places[0].Place.Z = 1.5f;
        house.Centers[0].Z += 1.5f;
        foreach (var origin in new Flat[] { default, new(960, 480) })
        {
            float behind = Lit(new[] { house }, new(1000, 502), sun, origin);
            Assert.InRange(behind, .1f, .8f);                         // narrower than the car, so some of it stays in the sun
            Assert.Equal(1, Lit(new[] { house }, new(1000, 498), sun, origin));
        }
        Assert.Equal(1, Lit(new[] { Of("crate", false, new Vector4(1000, 500, 1.5f, 0)) }, new(1000, 502), sun));       // casts no drawn shadow
    }
}
