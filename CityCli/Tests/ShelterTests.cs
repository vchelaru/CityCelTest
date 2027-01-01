using CarPhysics;
using CityCelTest;
using Effects;
using Xunit;
using Xunit.Abstractions;
using Flat = System.Numerics.Vector2;
using Flat3 = System.Numerics.Vector3;

namespace CityCli.Tests;

/// <summary>The one answer to what the wind is at a place among houses (Shelter), and that the car, loose things, smoke and the rain all have it.</summary>
public class ShelterTests(ITestOutputHelper output)
{
    /// <summary>A lane of 4.4 m along y, a kilometer long, between two rows of houses that end at y 60.3, counted from origin. Nothing stops a car.</summary>
    sealed class Lane(Flat origin = default) : IWorld
    {
        static readonly (float X0, float X1, float Y0, float Y1)[] Houses = [(-12, -2.2f, -1000, 60.3f), (2.2f, 12, -1000, 60.3f)];
        public Flat PushOut(Flat c, float r) => default;
        public (float, Surface) GroundAt(Flat p) => (0, Surface.Road);
        public float Sight(Flat from, Flat to)
        {
            float best = 1;
            var (a, d) = (from + origin, to - from);
            foreach (var h in Houses)
            {
                float t0 = 0, t1 = best;
                if (Slab(a.X, d.X, h.X0, h.X1, ref t0, ref t1) && Slab(a.Y, d.Y, h.Y0, h.Y1, ref t0, ref t1)) best = t0;
            }
            return best;

            static bool Slab(float p, float v, float lo, float hi, ref float t0, ref float t1)
            {
                if (MathF.Abs(v) < 1e-6f) return p > lo && p < hi;
                float a = (lo - p) / v, b = (hi - p) / v;
                if (a > b) (a, b) = (b, a);
                (t0, t1) = (Math.Max(t0, a), Math.Min(t1, b));
                return t0 < t1;
            }
        }
    }

    /// <summary>No house anywhere, and no word about it: as every made-up ground of the other tests.</summary>
    sealed class Bare : IWorld
    {
        public Flat PushOut(Flat c, float r) => default;
        public (float, Surface) GroundAt(Flat p) => (0, Surface.Road);
    }

    static readonly Handling Rules = Handling.Parse(File.ReadAllText(Path.Combine(Folder.Real, "handling.txt")));
    static readonly CarValues Kei = CarValues.Parse(File.ReadAllText(Path.Combine(Folder.Real, "cars", "kei.txt")));
    static readonly Flat Across = new(25, 0), AlongIt = new(0, 25);

    static Flat At(IWorld world, Flat p, Flat wind, Flat origin = default) => new Shelter().At(world, origin, p, wind).Wind;

    [Fact]
    public void In_the_open_the_wind_is_what_it_was_to_the_last_bit()
    {
        foreach (var wind in new Flat[] { new(3.4f, 1.3f), new(-60, 80), Across, new(0, -.001f) })
            foreach (var p in new Flat[] { default, new(7.3f, -911.9f), new(1e5f, 3e5f) })
                foreach (var origin in new Flat[] { default, new(20480, -4096) })
                {
                    var lee = new Shelter().At(new Bare(), origin, p, wind);
                    Assert.Equal(wind, lee.Wind);                // no rounding: the same number
                    Assert.Equal(wind * .5f, lee.Along);         // and what the rain's lee got from RainRoofs.Along there
                }
        Assert.Equal(Across, At(new Lane(), new(0, 200), Across));           // far from the houses too
    }

    [Fact]
    public void Between_houses_there_is_less_of_it_and_most_along_the_lane()
    {
        var lane = new Lane();
        var (across, along, slanted) = (At(lane, default, Across), At(lane, default, AlongIt), At(lane, default, new(18, 18)));
        output.WriteLine($"in the lane, of 25 m/s: across {across.Length():0.0}, along {along.Length():0.0}, slanted {slanted.Length():0.0} toward {slanted / slanted.Length()}");
        Assert.InRange(across.Length(), 0, 25 * .2f);
        Assert.InRange(along.Length(), 25 * Shelter.Share, 25 * .8f);
        Assert.True(along.Length() > 2 * across.Length());
        Assert.True(MathF.Abs(slanted.Y) > 2 * MathF.Abs(slanted.X), "a slanting wind is turned into the lane");
        // behind the houses, in their lee, and before them
        Assert.InRange(At(lane, new(14, 0), Across).Length(), 0, 25 * .35f);
        Assert.True(At(lane, new(-14, 0), Across).Length() > 2 * At(lane, new(14, 0), Across).Length());
        Assert.Equal(25, At(lane, new(40, 0), Across).Length());
        // never more than in the open, and nothing inside a house
        for (float x = -30; x < 30; x += 1.7f)
            for (float y = 40; y < 90; y += 2.3f)
                Assert.InRange(At(lane, new(x, y), new(18, 18)).Length(), 0, 25.5f);
        Assert.Equal(0, At(lane, new(7, 0), Across).Length(), 3);
    }

    [Fact]
    public void It_follows_from_the_place_alone_and_changes_evenly()
    {
        var lane = new Lane();
        var asked = new Shelter();
        var random = new Random(1);
        for (int i = 0; i < 3000; i++) asked.At(lane, default, new(random.NextSingle() * 400 - 200, random.NextSingle() * 400 - 200), Across);
        float step = 0;
        var was = asked.At(lane, default, new(0, 40), Across).Wind;
        for (float y = 40; y < 100; y += .25f)
        {
            var p = new Flat(0, y);
            var now = asked.At(lane, default, p, Across).Wind;
            Assert.Equal(At(lane, p, Across), now);                                                  // whatever was asked before
            var origin = new Flat(20480, -4096);
            Assert.InRange(Flat.Distance(now, At(new Lane(origin), p - origin, Across, origin)), 0, .05f);   // and wherever it is counted from
            (step, was) = (Math.Max(step, Flat.Distance(now, was)), now);
        }
        output.WriteLine($"out of the lane's end: at most {step:0.00} m/s more in 0.25 m");
        Assert.InRange(step, 0, 25 * .07f);                      // 100 km/h are 0.25 m in a step of the car: the whole change takes 4 m, so no jerk at a corner
        Assert.True(asked.Found < 3000 * 4 + 2000);
    }

    /// <summary>The kei car comes up the lane at 60 km/h, and then the wind blows from the left for 100 m, without a hand on the wheel: how many meters it is pushed aside.</summary>
    static float Pushed(IWorld world, float wind)
    {
        var car = new Car(Kei, world, Rules);
        car.Place(new(0, -900), MathF.PI / 2);
        for (int i = 0; i < 120 * 60 && car.Latest.Speed * 3.6f < 60; i++) car.Advance(new(1, 0), Car.Step);
        car.Wind = new(wind, 0);
        var from = car.Latest.InWorld;
        while (car.Latest.InWorld.Y - from.Y < 100) car.Advance(new(.5f, 0), Car.Step);
        return car.Latest.InWorld.X - from.X;
    }

    [Fact]
    public void The_car_is_pushed_less_between_houses_and_as_ever_in_the_open()
    {
        foreach (float wind in new[] { 10f, 25 })
        {
            float open = Pushed(new Bare(), wind), lane = Pushed(new Lane(), wind);
            output.WriteLine($"{wind} m/s from the side over 100 m at 60 km/h: {open:0.00} m aside in the open, {lane:0.000} m in the lane");
            Assert.True(open > .1f, $"{open}");
            Assert.InRange(lane, 0, open * .2f);
        }
        // the car has the same wind as anything else at its place
        var car = new Car(Kei, new Lane(), Rules) { Wind = Across };
        car.Place(new(.7f, 12.2f), 1);
        Assert.Equal(At(new Lane(), new(.7f, 12.2f), Across), car.WindHere);
        Assert.Equal(At(new Lane(), new(9, 70), Across), car.WindAt(new(9, 70)));
    }

    /// <summary>A bench before a shop in a storm from the west, after three seconds: how far it went.</summary>
    static float Carried(IWorld world, Shelter? shelter, float wind = 45)
    {
        CityFiles.FindRoot();
        var things = new Movables([new Placed("shopbench", default, 0, 0)], Things.Kinds);
        (things.Wind, things.Shelter, things.Air) = (new(wind, 0), shelter, Rules.WindThings);
        for (int i = 0; i < 360; i++) things.Step((float)Car.Step, world, default);
        return things.Place(0, default).At.X;
    }

    [Fact]
    public void A_loose_thing_in_a_lane_stays_where_the_same_storm_carries_it_off_in_the_open()
    {
        float open = Carried(new Bare(), new Shelter()), lane = Carried(new Lane(), new Shelter()), before = Carried(new Lane(), null);
        output.WriteLine($"a bench in 45 m/s: {open:0.0} m in the open, {lane:0.00} m in the lane");
        Assert.True(open > 2, $"{open}");
        Assert.Equal(open, before);                              // without the check, and in the open: as before
        Assert.Equal(open, Carried(new Bare(), null));
        Assert.InRange(lane, -.01f, .01f);
    }

    [Fact]
    public void Smoke_and_the_rain_have_the_wind_of_the_car_at_their_place()
    {
        CityFiles.FindRoot();
        var settings = EffectSettings.Parse(File.ReadAllText(Path.Combine(CityFiles.Root, "effects.txt")));
        Flat Drift(IWorld world, Flat3 at)
        {
            Flat Seen(Flat wind)
            {
                var effects = new CarEffects(settings);
                var car = new Car(Kei, world, Rules) { Wind = wind };
                car.Place(default, 0);
                effects.Step(car);
                effects.Puffs.Others!.Add(at, default, PuffKind.Smoke, 1, .3f, effects.Time);
                var copies = new PuffCopy[effects.Puffs.Capacity];
                return copies[..effects.Puffs.Write(copies, effects.Time + .6f, new(0, 0, 50))].Select(c => new Flat(c.Place.X, c.Place.Y)).Single();
            }
            return Seen(Across) - Seen(default);
        }
        var lane = new Lane();
        Flat open = Drift(new Bare(), default), here = Drift(lane, default), beyond = Drift(lane, new(0, 200, 0));
        output.WriteLine($"smoke after 0.6 s in 25 m/s: {open.X:0.00} m in the open, {here.X:0.00} m in the lane");
        Assert.True(open.X > 2);
        Assert.Equal(open.X, beyond.X, 3);                       // each puff asks at its own place, not at the car's
        Assert.Equal(open.X * At(lane, default, Across).X / 25, here.X, 2);
        // the rain in the lee has what is left along the street, which is all that blows where the houses keep everything else off
        var lee = new Shelter().At(lane, default, new(7, 59), new(18, 18));
        Assert.Equal(lee.Along * Shelter.Share, (lee with { Bare = 0 }).Wind);
        Assert.Equal(Shelter.Share, CloudPlan.Parse(File.ReadAllText(Path.Combine(Folder.Real, "clouds.txt"))).Rain.LeeWind);
    }
}
