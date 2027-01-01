using CarPhysics;
using CityCelTest;
using Damage;
using Xunit;
using Xunit.Abstractions;
using Flat3 = System.Numerics.Vector3;
using Quaternion = System.Numerics.Quaternion;

namespace CityCli.Tests;

/// <summary>A wheel goes along with its arch when a hit moves that, however the car lies (issue 83). See Tests/WheelWellTests.cs for the same without a bend.</summary>
public sealed class WheelArchTests(ITestOutputHelper output)
{
    static readonly Palette Colors;
    static WheelArchTests() { CityFiles.FindRoot(); Colors = new(CityFiles.Materials); }

    /// <summary>On its wheels, on each side, on its roof, on its nose and on its tail: pitch and roll.</summary>
    static readonly (float Pitch, float Roll)[] Ways = [(0, 0), (.1f, 1.5f), (-.1f, -1.5f), (.05f, 3.1f), (1.4f, .1f), (-1.4f, .1f)];
    static Hit Flank(CarForm f, int side) => new(new(0, side * f.Width / 2, .6f), new(0, -side, 0), 9, 5, .9f);

    [Fact]
    public void The_wheels_of_every_car_to_drive_go_along_with_a_flank_that_is_pushed_in()
    {
        foreach (string file in CityFiles.Cars(CityFiles.Root).Select(f => Path.GetFileNameWithoutExtension(f)))
        {
            var v = CarValues.Parse(File.ReadAllText(Path.Combine(CityFiles.Root, "cars", file + ".txt")));
            var bent = new BentCar(CityFiles.Model(CityFiles.Body(v, null)), v, Colors);
            var car = new CarDamage(bent.Body);
            for (int i = 0; i < 3; i++) car.Take(Flank(bent.Body.Form, 1));
            Flat3[] arches = [car.Arch(0), car.Arch(1), car.Arch(2), car.Arch(3)];
            output.WriteLine($"{file}: {string.Join(' ', arches)}");
            Assert.True(arches[0].Y < -.12f && arches[2].Y < -.12f && MathF.Abs(arches[1].Y) < .03f, "the flank was not pushed in");
            foreach (var (pitch, roll) in Ways)
            {
                float held = pitch == 0 && roll == 0 ? 0 : 1;
                var s = new CarState(new(3, 4), .7f, 0, 0, 0, 0, 1, 1, pitch, roll, new(1), 0, Held: held);
                var body = s.Drawn(v);
                var copy = new Copy(new(3, 4, body.Height, .7f), new(0, 0, 0, body.Pitch), body.Roll);
                for (int i = 0; i < 4; i++)
                {
                    var at = s.Wheel(i, v, arches[i].Y).Center;
                    var away = WheelWatch.Drawn(copy, new Copy(new(at.X, at.Y, at.Z, 0))) - WheelWatch.Arch(Hubs.Of(v), arches, i, true);
                    Assert.True(MathF.Abs(away.Y) < .02f && MathF.Abs(away.X) < .05f, $"{file}, pitch {pitch}, roll {roll}, wheel {i}: {away} from its arch");
                }
            }
        }
    }

    /// <summary>And those of the cars of the traffic, also of a wreck that lies lower because wheels are off.</summary>
    [Fact]
    public void The_wheels_of_a_car_that_was_hit_go_along_too_and_the_recording_says_where_they_are()
    {
        var things = new Movables([.. Things.Parts, new(Traffic.CarKind.All[0].Model, new(12, 0), 0, 0)], Things.Kinds);
        int car = things.Count - 1;
        var kind = things.Kind(car);
        var scene = new Scene(_ => { }, Colors, new(0, 0, 1, 1), [], things);
        List<string> notes = [];
        var hit = new HitCars(_ => { }, things, scene, new(_ => { }, things, scene)) { Notes = notes.Add, Wrecks = () => (8, 1.3f) };
        // the right front wheel comes off, and the left flank is pushed in
        float half = kind.Solid.Corners.Max(c => c.Y);
        for (int i = 0; i < 3; i++) things.Hurt!(car, new(new(kind.Wheels[0].X, -half, .5f), new(0, 1, 0), 9, .8f, .75f));
        things.Hurt!(car, new(new(0, half, .5f), new(0, -1, 0), 7, 5, .75f));
        hit.Follow(true);
        foreach (var (pitch, roll) in Ways)
        {
            Show(Quaternion.Identity, 2);                                // between two ways to lie it stands
            notes.Clear();
            var turn = Quaternion.CreateFromAxisAngle(Flat3.UnitZ, .7f) * Quaternion.CreateFromAxisAngle(Flat3.UnitY, pitch) * Quaternion.CreateFromAxisAngle(Flat3.UnitX, roll);
            Show(turn, 40);
            foreach (string n in notes) output.WriteLine(n);
            if (roll == 0) Assert.Empty(notes);
            else Assert.Contains($"thing{car} why=lies", Assert.Single(notes));
            // no road below it to go down to: each wheel is as high in the body as on a whole car
            if (roll == 0) continue;
            Assert.Contains("fr=off", notes[0]);
            foreach (string n in new[] { "fl=", "rl=", "rr=" })
            {
                float[] at = [.. notes[0][(notes[0].IndexOf(n) + 3)..].Split(' ')[0].Split(',', '/').Select(x => float.Parse(x, System.Globalization.CultureInfo.InvariantCulture))];
                Assert.True(MathF.Abs(at[1] - at[4]) < .02f && MathF.Abs(at[2] - kind.WheelRadius) < .02f, notes[0]);
            }
        }

        void Show(Quaternion turn, int frames)
        {
            for (int frame = 0; frame < frames; frame++)
            {
                hit.Put(car, new(3, 4, 1), turn, default, default);
                for (int i = 0; i < 4; i++) hit.Wheel(car, i, new Flat3(3, 4, 1) + Flat3.Transform(kind.Wheels[i] with { Z = kind.WheelRadius }, turn), turn, Quaternion.Identity, default);
                hit.Follow(true);
            }
        }
    }

    [Fact]
    public void The_recording_says_once_that_a_wheel_is_beside_its_arch_and_once_how_a_car_lies()
    {
        var hubs = new Hubs(1, -1, .6f, .3f);
        Copy[] At(float aside) => [new(new(1, .6f + aside, .3f, 0)), new(new(1, -.6f, .3f, 0)), new(new(-1, .6f, .3f, 0)), new(new(-1, -.6f, .3f, 0))];
        var watch = new WheelWatch();
        Flat3[] arches = new Flat3[4];
        bool[] off = [false, true, false, false];
        Assert.Null(watch.Seen("own", 0, hubs, default, At(.1f), arches, off));
        Assert.Equal("wheels car=own0 why=beside up=1.00 beside=0.40 fl=1.00,1.00,0.30/1.00,0.60,0.30 fr=off rl=-1.00,0.60,0.30/-1.00,0.60,0.30 rr=-1.00,-0.60,0.30/-1.00,-0.60,0.30",
            watch.Seen("own", 0, hubs, default, At(.4f), arches, off));
        Assert.Null(watch.Seen("own", 0, hubs, default, At(.4f), arches, off));
        Assert.Null(watch.Seen("own", 0, hubs, default, At(0), arches, off));
        Assert.NotNull(watch.Seen("own", 0, hubs, default, At(.4f), arches, off));
    }
}
