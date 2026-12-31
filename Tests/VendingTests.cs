using System.Numerics;
using CarPhysics;
using CityCelTest;
using CityGen;
using Xunit;
using Xunit.Abstractions;

/// <summary>Vending machines that cars hit and that the wind takes. How they look afterwards and their cans: CityCli/Tests/VendingMachineTests.cs.</summary>
public class VendingTests(ITestOutputHelper output)
{
    static readonly (int Hub, Standing Machine)[] InTowns = TinyTown.Region.Hubs.SelectMany((_, i) => WorldArea.Of(new(TinyTown.Region), i).Parked.Where(p => p.Kind.StartsWith("vending", StringComparison.Ordinal)).Select(p => (i, p))).ToArray();

    sealed class Level : IWorld
    {
        public Vector2 PushOut(Vector2 center, float radius) => default;
        public (float, Surface) GroundAt(Vector2 point) => (0, Surface.Road);
    }

    /// <summary>The small car comes with this speed, a little off the middle of the machine, and brakes after the hit. How often the machine turned over in 8 seconds, how far its top is from upright then, and what each hit did to its speed.</summary>
    static (float Turns, float Up, float[] Hits) Hit(float kmh, float degrees)
    {
        var things = new Movables([new("vending_red", default, 0, degrees * MathF.PI / 180)], Things.Kinds);
        List<float> hits = [];
        things.Broken = (_, change) => hits.Add(change.Length());
        var car = new Car(TinyTown.Read("kei"), new Level(), TinyTown.Rules);
        car.Place(new(-300, .2f), 0);
        while (car.Latest.Speed < kmh / 3.6f) car.Advance(new(1, 0), Car.Step);
        float ran = car.Latest.InWorld.X + 300;
        car.Place(new(-ran - 4, .2f), 0);
        while (car.Latest.Speed < kmh / 3.6f) car.Advance(new(1, 0), Car.Step);
        car.Things = things;
        float turned = 0;
        for (int i = 0; i < 120 * 8; i++)
        {
            car.Advance(new(hits.Count == 0 ? .3f : car.Latest.Speed > .3f ? -1 : 0, 0), Car.Step);
            turned += (things.Motion(0).Spin with { Z = 0 }).Length() * (float)Car.Step;
        }
        return (turned / MathF.Tau, Vector3.Transform(Vector3.UnitZ, things.Place(0, default).Turn).Z, [.. hits]);
    }

    /// <summary>degrees: its front toward the car, its side, and its back.</summary>
    [Theory]
    [InlineData(-90), InlineData(0), InlineData(90)]
    public void A_slow_hit_tips_it_over_and_a_fast_one_makes_it_tumble(float degrees)
    {
        foreach (float kmh in new[] { 8f, 15, 45, 60, 75, 90 })
        {
            var (turns, up, hits) = Hit(kmh, degrees);
            output.WriteLine($"{kmh} km/h: {turns:0.00} turns, up {up:0.00}, hits {string.Join(" ", hits.Select(h => h.ToString("0.0")))}");
            if (kmh < 20) Assert.InRange(turns, .15f, .5f);
            else if (kmh >= 60) Assert.True(turns > 1.2f, $"{kmh} km/h: {turns}");
            Assert.NotEmpty(hits);
        }
    }

    [Fact]
    public void Each_hit_is_told_once_and_lying_there_is_none()
    {
        var things = new Movables([new("vending_red", default, 1.5f, 0)], Things.Kinds);
        List<float> hits = [];
        things.Broken = (_, change) => hits.Add(change.Length());
        var hitter = new Hitter { Solid = Things.Kinds["crate"].Solid, At = new(0, .3f, 1.8f), Turn = Quaternion.Identity, Mass = 1, Inertia = 1 };
        things.Step((float)Car.Step, new Level(), default, ref hitter);
        for (int i = 0; i < 120 * 10; i++) things.Step((float)Car.Step, new Level(), default);
        output.WriteLine(string.Join(" ", hits));
        Assert.Equal(0, things.Awake);
        Assert.InRange(hits.Max(), 4.5f, 8);                             // it falls 1.5 m: 5.4 m/s, and jumps up again a little
        Assert.InRange(hits.Count, 1, 6);
    }

    [Fact]
    public void One_in_a_town_is_a_wall_until_a_car_hits_it_and_is_back_after_a_restart()
    {
        Assert.NotEmpty(InTowns);
        int tried = 0;
        foreach (var (_, s) in InTowns)
        {
            var back = new Vector2(-MathF.Sin(s.Heading), MathF.Cos(s.Heading));
            var middle = new Vector2((float)s.X, (float)s.Y) + back * .36f;
            Assert.NotEqual(default, TinyTown.Ground.PushOut(middle, .3f, s.Height));
            bool Free(float d) => TinyTown.Ground.PushOut(middle - back * d, .9f, s.Height + .3f) == default && MathF.Abs(TinyTown.Ground.GroundAt(middle - back * d, s.Height + 1).Height - s.Height) < .3f;
            if (!Enumerable.Range(4, 14).All(d => Free(d / 2f))) continue;
            tried++;
            var things = new Movables([], Things.Kinds);
            var car = new Car(TinyTown.Read("offroad"), TinyTown.Ground, TinyTown.Rules) { Things = things };
            car.Place(middle - back * 7, MathF.Atan2(back.Y, back.X), s.Height);
            for (int i = 0; i < 300; i++) car.Advance(new(things.PushedCount == 0 ? 1 : 0, 0), Car.Step);
            Assert.Contains(s, Enumerable.Range(0, things.PushedCount).Select(things.Stood));       // often two stand side by side
            Assert.Contains(s.Key, things.Gone!);
            things.Reset();
            Assert.Equal(0, things.PushedCount);
            Assert.NotEqual(default, car.World.PushOut(middle, .3f, s.Height));
        }
        output.WriteLine($"{tried} of {InTowns.Length}");
        Assert.True(tried > 0);
    }

    /// <summary>In 10 seconds.</summary>
    static float Blown(string kind, float wind)
    {
        var things = new Movables([new(kind, default, 0, 0)], Things.Kinds) { Wind = new(0, wind), Air = TinyTown.Rules.WindThings };
        for (int i = 0; i < 1200; i++) things.Step((float)Car.Step, new Level(), default);
        return things.Place(0, default).At is var p ? new Vector2(p.X, p.Y).Length() : 0;
    }

    [Fact]
    public void A_storm_tips_a_machine_over_and_a_can_goes_in_much_less()
    {
        foreach (float wind in new[] { 5f, 8, 10, 12, 15, 25, 35, 40, 45, 60, 90 }) output.WriteLine($"{wind} m/s: can {Blown("can", wind):0.0} m, machine {Blown("vending_red", wind):0.0} m");
        Assert.Equal(0, Blown("vending_red", 30));
        Assert.True(Blown("vending_red", 45) > .7f);                       // over, and flat on the ground it holds better
        Assert.True(Blown("vending_red", 90) > 20);
        Assert.Equal(0, Blown("can", 4));
        Assert.True(Blown("can", 15) > 10);
    }

    /// <summary>Those that stand in a town, too.</summary>
    [Fact]
    public void A_storm_takes_a_machine_from_its_place_in_a_town()
    {
        var s = InTowns[0].Machine;
        var things = new Movables([], Things.Kinds) { Wind = new(60, 0), Air = TinyTown.Rules.WindThings };
        var origin = Car.Near(new((float)s.X, (float)s.Y));
        var near = TinyTown.Ground.From(origin);
        var hitter = new Hitter { Solid = Things.Kinds["crate"].Solid, At = new((float)(s.X - origin.X), (float)(s.Y - origin.Y), s.Height + 30), Turn = Quaternion.Identity, Mass = 1, Inertia = 1 };
        for (int i = 0; i < 240; i++) things.Step((float)Car.Step, near, origin, ref hitter);
        Assert.Contains(Enumerable.Range(0, things.PushedCount), k => things.Stood(k).Kind.StartsWith("vending", StringComparison.Ordinal));
    }
}
