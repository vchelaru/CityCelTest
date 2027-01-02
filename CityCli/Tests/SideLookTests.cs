using System.Numerics;
using CarPhysics;
using CityCelTest;
using CityGen;
using Xunit;
using Xunit.Abstractions;

/// <summary>Looking left or right beside a building: the camera climbed and looked down at the car, so that nobody saw what came along the cross road.</summary>
[Collection("pictures")]
public class SideLookTests(ITestOutputHelper output)
{
    static readonly Lazy<(World World, CarValues[] Cars)> Real = new(() =>
    {
        CityFiles.FindRoot();
        Catalog.Use(BuildingType.Load(CityFiles.Buildings));
        return (new World(RegionBuilder.Build(RegionPlan.Parse(File.ReadAllText(Path.Combine(CityFiles.Root, "Tests", "tiny_town.txt"))))),
            new[] { "kei", "van" }.Select(n => CarValues.Parse(File.ReadAllText(Path.Combine(CityFiles.Root, "cars", n + ".txt")))).ToArray());
    });
    const float Frame = 1 / 60f, Aspect = 16 / 9f, North = MathF.PI / 2;

    /// <summary>A second of holding a look, as CityGame does it each frame. Where the eye is, and where a place is in the picture: 1 is its edge.</summary>
    static (Vector3 Eye, Vector3 Way, Func<Vector3, float> Picture) Hold(Vector2 at, CarValues car, float keysRight, float stickRight, float stickUp)
    {
        var world = Real.Value.World;
        var (swing, orbit) = (new CameraSwing(), new CameraOrbit());
        float z = world.StreetAt(at), seconds = float.PositiveInfinity;
        (Vector3 Eye, Vector3 Target, float Lens) view = default;
        for (int i = 0; i < 60; i++, seconds = Frame)
        {
            var (right, ahead) = CameraSwing.Toward(keysRight, 0, stickRight, stickUp);
            swing.Turn(right, ahead, Frame);
            var back = -new Vector2(MathF.Cos(North + swing.Angle), MathF.Sin(North + swing.Angle));
            orbit.Turn(world, at, default, back, car, seconds, swing.Aside);
            var (eye, moved) = world.Eye(at, z, North, back, car.CameraDistance, car.CameraHeight, 0, orbit.Angle, orbit.Below, orbit.Late, swing.Aside);
            view = (eye, default, 0);
            (view.Target, view.Lens) = CameraAim.At(eye, new(at - back * (car.CameraDistance / 2), z + car.CameraHeight * .46f), moved, new(at, z), North, car.Length, car.Width, car.RoofHeight, Aspect,
                swing.Aside, new(at + back * car.CameraDistance, z + car.CameraHeight));
        }
        Vector3 way = Vector3.Normalize(view.Target - view.Eye), side = Vector3.Normalize(Vector3.Cross(way, Vector3.UnitZ)), up = Vector3.Cross(side, way);
        return (view.Eye, way, p => p - view.Eye is var d && Vector3.Dot(d, way) is > .1f and var deep ? Math.Max(MathF.Abs(Vector3.Dot(d, side)), MathF.Abs(Vector3.Dot(d, up)) * Aspect) / deep / view.Lens : 99);
    }

    /// <summary>On Naka before Yoko, from touching the houses on one side of the street to its middle and on to the houses on the other.</summary>
    static IEnumerable<Vector2> Beside(CarValues car)
    {
        var world = Real.Value.World;
        for (float x = 58; x < 72; x += .25f)
            if (world.Clear(new(x, 54), 9) is var clear && clear > car.Length / 2 + .05f && clear < 9) yield return new(x, 54);
    }

    [Theory]
    [InlineData("left arrow", -1, 0, 0)]
    [InlineData("right arrow", 1, 0, 0)]
    [InlineData("stick left", 0, -1, 0)]
    [InlineData("stick right", 0, 1, 0)]
    [InlineData("stick right and ahead", 0, .7f, .7f)]
    public void Beside_a_building_a_look_to_the_side_stays_level_and_shows_the_road(string name, float keysRight, float stickRight, float stickUp)
    {
        var world = Real.Value.World;
        int n = 0, close = 0;
        foreach (var car in Real.Value.Cars)
            foreach (var at in Beside(car))
            {
                var (eye, way, picture) = Hold(at, car, keysRight, stickRight, stickUp);
                float z = world.StreetAt(at), asked = North + MathF.Atan2(-(keysRight + stickRight), stickUp);
                Vector2 flat = new(eye.X, eye.Y), to = new(MathF.Cos(asked), MathF.Sin(asked));
                string where = $"{name}, {car.Length} m long at {at}: eye {eye - new Vector3(at, z)}, looks {way}";
                n++;
                if (Vector2.Distance(flat, at) < car.CameraDistance - .1f) close++;
                Assert.True(eye.Z - z <= car.CameraHeight + .01f, "the eye climbed: " + where);
                Assert.True(eye.Z - z >= Math.Min(car.CameraHeight, car.RoofHeight + .4f) - .01f, "the eye is in the car: " + where);
                Assert.True(world.Clear(flat, 1) >= .44f, "the eye is in the wall: " + where);
                Assert.True(world.Sees(flat, at), "a wall is between the eye and the car: " + where);
                // 9 degrees down, as with nothing in the way
                Assert.True(MathF.Asin(-way.Z) * 180 / MathF.PI is > 8 and < 10, "looks up or down: " + where);
                Assert.True(Vector2.Dot(Vector2.Normalize(new(way.X, way.Y)), to) > .999f, "looks elsewhere: " + where);
                // what comes along the cross road, from close by to far away, is well inside the picture
                foreach (float far in new[] { 8, 20, 60 })
                    Assert.True(picture(new(at + to * far, z + .7f)) < .6f, $"a car {far} m along the look is at {picture(new(at + to * far, z + .7f)):0.00} of the picture: " + where);
            }
        output.WriteLine($"{n} places, {close} with the eye closer");
        Assert.True(n > 40 && close > n / 4, $"{n} places, {close} with the eye closer");
    }

    /// <summary>The same in the game, with the real keys and the stick.</summary>
    [Fact]
    public void In_the_game_an_arrow_key_and_the_stick_look_level_along_the_road_beside_a_house()
    {
        using var f = new CityCli.Tests.Folder(CityCli.Tests.Folder.Plan[..CityCli.Tests.Folder.Plan.IndexOf("hub Beta")], here: false);
        var (text, code) = f.Draw("side-look");
        Assert.True(code == 0, text);
        output.WriteLine(text);
        Assert.Equal(["ahead: turned 0, 9 down, the eye 2.5 m high and 6 m away", "right arrow: turned -90, 9 down, the eye 2.5 m high and 1 m away", "left arrow: turned 90, 9 down, the eye 2.5 m high and 6 m away",
            "stick right: turned -90, 9 down, the eye 2.5 m high and 1 m away", "let go: turned 0, 9 down, the eye 2.5 m high and 6 m away"], text.Split('\n'));
    }

    [Fact]
    public void Ahead_and_behind_the_camera_still_shows_the_car_and_to_a_side_it_is_all_aside()
    {
        Assert.Equal(0, CameraSwing.AsideAt(0));
        Assert.Equal(0, CameraSwing.AsideAt(MathF.PI), 4);
        foreach (float angle in new[] { .25f, .5f, .75f, 1.25f, 1.5f, 1.75f }) Assert.Equal(1, CameraSwing.AsideAt(angle * MathF.PI), 4);
        Assert.InRange(CameraSwing.AsideAt(.3f), .2f, .8f);                 // and between them it goes over smoothly
    }
}
