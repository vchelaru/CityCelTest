using CarPhysics;
using CityCelTest;
using Damage;
using Effects;
using Microsoft.Xna.Framework;
using Xunit;
using Flat = System.Numerics.Vector2;
using Flat3 = System.Numerics.Vector3;
using Quaternion = System.Numerics.Quaternion;

namespace CityCli.Tests;

/// <summary>A car of the traffic in its last state: it burns, wheels are off, and the traffic is told.</summary>
public class WreckedTrafficTests
{
    static readonly Palette Colors;
    static WreckedTrafficTests() { CityFiles.FindRoot(); Colors = new(CityFiles.Materials); }

    sealed class Level : IWorld
    {
        public Flat PushOut(Flat c, float r) => default;
        public (float, Surface) GroundAt(Flat point) => (0, Surface.Road);
    }

    sealed class Stand
    {
        public readonly Movables Things;
        public readonly Scene Scene;
        public readonly HitCars Hit;
        public readonly CarEffects Effects = new(EffectSettings.Parse(File.ReadAllText(Path.Combine(CityFiles.Root, "effects.txt"))));
        public readonly List<Movables.Thrown> Thrown = [];
        public readonly List<bool> Told = [];
        public readonly int Car = CityCelTest.Things.Parts.Count();

        public Stand(string kind)
        {
            Things = new([.. CityCelTest.Things.Parts, new(kind, new(12, 0), 0, 0)], CityCelTest.Things.Kinds);
            Scene = new(_ => { }, Colors, new(0, 0, 1, 1), [], Things);
            var settings = Traffic.TrafficSettings.Parse(File.ReadAllText(Path.Combine(CityFiles.Root, "traffic.txt")));
            Hit = new(_ => { }, Things, Scene, new(_ => { }, Things, Scene)) { Dropped = Thrown.Add, Wrecks = () => (settings.WreckedAt, 1.3f), Wrecked = (i, on) => { Assert.Equal(Car, i); Told.Add(on); } };
            Step(new(0, 30, .5f), default);
        }

        Hitter _hitter = new() { Solid = CityCelTest.Things.Kinds["car"].Solid, Turn = Quaternion.Identity, Mass = 700, Inertia = 1.2f };
        void Step(Flat3 at, Flat3 velocity) { (_hitter.At, _hitter.Velocity) = (at, velocity); Things.Step(1 / 120f, new Level(), default, ref _hitter); }

        /// <summary>From the right, beside the front wheel.</summary>
        public void Bash(int times)
        {
            for (int i = 0; i < times; i++) Things.Hurt!(Car, new(new(.9f, -.74f, .5f), new(0, 1, 0), 14, 1.4f, .75f));
            Hit.Follow(true);
        }

        /// <summary>A car drives into it from the west at so many km/h, and brakes.</summary>
        public void Ram(float speed)
        {
            var at = Things.Place(Car, default).At;
            Step(new(at.X - 6, at.Y, .5f), new(speed / 3.6f, 0, 0));
            for (int i = 0; i < 960; i++)
            {
                if (Things.Step(1 / 120f, new Level(), default, ref _hitter) || Things.IsAwake(Car)) _hitter.Velocity *= .985f;
                _hitter.At += _hitter.Velocity / 120;
                Hit.Follow(true);
            }
        }

        public int Flames()
        {
            int was = Effects.Puffs.Fires!.Made;
            for (int i = 0; i < 240; i++) Hit.Burn(Effects);
            return Effects.Puffs.Fires.Made - was;
        }

        public List<Vector4> Light()
        {
            var fires = new List<Vector4>();
            Hit.Shine(fires, default, Effects);
            return fires;
        }

        /// <summary>Which are still on the car, with a cap or without.</summary>
        public bool[] Wheels() => [.. Enumerable.Range(0, 4).Select(i =>
        {
            var copy = Hit.Wheel(Car, i, new(i + 1, 0, 0), Quaternion.Identity, Quaternion.Identity, default);
            return copy.Place.Z > -1000 || Scene.BareWheels!.Places.Any(c => c.Place.Z > -1000 && c.Place.X == i + 1);
        })];
    }

    [Fact]
    public void Hard_hits_make_a_wreck_that_burns_shines_and_has_lost_the_wheel_on_that_side()
    {
        var s = new Stand("carbody");
        s.Bash(1);
        Assert.Empty(s.Told);
        Assert.Equal((0, 0), (s.Flames(), s.Light().Count));
        Assert.Equal([true, true, true, true], s.Wheels());
        s.Bash(4);
        Assert.Equal([true], s.Told);
        Assert.True(s.Flames() > 10);
        var light = Assert.Single(s.Light());
        Assert.True(light.X > 12.5f && light.W is > .8f and < 1.2f, $"{light}");
        Assert.Equal([true, false, true, true], s.Wheels());
        float wide = 2 * s.Things.Kind(s.Car).WheelRadius;
        Assert.Single(s.Thrown, t => Math.Abs(t.Size.X - wide) < .06f && Math.Max(t.Size.Y, t.Size.Z) > wide - .06f && Math.Min(t.Size.Y, t.Size.Z) > .1f);
        s.Hit.Forget(s.Car);                                                 // R, H, or it left the world
        Assert.Equal([true, false], s.Told);
        Assert.Equal((0, 0), (s.Flames(), s.Light().Count));
        Assert.Equal([true, true, true, true], s.Wheels());
    }

    /// <summary>Who joins later is told all hits at once, and who saw it one after another. The host may also say that there are fewer.</summary>
    [Fact]
    public void Who_is_told_the_hits_later_sees_the_same_wreck()
    {
        Stand saw = new("taxibody"), late = new("taxibody");
        for (int i = 0; i < 5; i++) saw.Bash(1);
        late.Hit.Anew(late.Car);
        late.Bash(5);
        Assert.Equal([true], late.Told);
        Assert.Equal([true, false, true, true], late.Wheels());
        Assert.Equal((saw.Told.Count, saw.Hit.Sag(saw.Car)), (late.Told.Count, late.Hit.Sag(late.Car)));
        Assert.Equal(saw.Wheels(), late.Wheels());
        saw.Hit.Anew(saw.Car);
        saw.Bash(1);
        Assert.Equal([true, false], saw.Told);
        Assert.Equal(0, saw.Flames());
    }

    /// <summary>
    /// Nothing may look as if somebody in the car were hurt: no fire touches the windshield or gets behind it, and no smoke is where the cabin is, however the car lies,
    /// moves or is crushed, and wherever the wind blows. Cars without a hood only smoke.
    /// </summary>
    [Fact]
    public void No_fire_or_smoke_gets_into_a_cabin()
    {
        var values = CarValues.Parse(File.ReadAllText(Path.Combine(CityFiles.Root, "cars", "kei.txt")));
        var handling = Handling.Parse(File.ReadAllText(Path.Combine(CityFiles.Root, "handling.txt")));
        Quaternion Roll(float by) => Quaternion.CreateFromAxisAngle(Flat3.UnitX, by);
        Quaternion Pitch(float by) => Quaternion.CreateFromAxisAngle(Flat3.UnitY, by);
        (string, Quaternion Turn, float Up, Flat3 Velocity, float Spin)[] ways =
        [
            ("stands", Quaternion.Identity, 0, default, 0), ("rolls ahead", Quaternion.Identity, 0, new(9, 0, 0), 0), ("rolls back", Quaternion.Identity, 0, new(-9, 0, 0), 0),
            ("slides", Quaternion.Identity, 0, new(0, 7, 0), 0), ("spins", Quaternion.Identity, 0, new(3, 0, 0), 3), ("leans", Roll(.4f), .2f, default, 0),
            ("on its side", Roll(MathF.PI / 2), .75f, default, 0), ("on its other side", Roll(-MathF.PI / 2), .75f, default, 0), ("on its roof", Roll(MathF.PI), 1.5f, default, 0),
            ("nose up", Pitch(-.6f), .8f, default, 0), ("nose down", Pitch(.6f), .8f, default, 0),
        ];
        foreach (var kind in Traffic.CarKind.All)
        {
            var bent = new BentCar(CityFiles.Model(kind.Model), kind, Colors);
            var f = bent.Body.Form;
            bool hood = kind.Model is "carbody" or "taxibody";
            foreach (int hits in new[] { 4, 9 })
            {
                var s = new Stand(kind.Model);
                var car = new CarDamage(bent.Body);
                for (int i = 0; i < hits; i++)
                {
                    var at = new Flat3(f.Length / 2, i % 2 == 0 ? .35f : -.35f, .5f);
                    s.Things.Hurt!(s.Car, new(at, -Flat3.UnitX, 14, 1.4f, .75f));
                    car.Take(new(at, -Flat3.UnitX, 14, 1.4f, .75f));
                }
                s.Hit.Follow(true);
                Assert.Equal([true], s.Told);
                var glass = Enumerable.Range(0, bent.Body.Triangles).Where(t => bent.Body.StuffOf[t] == Stuff.Glass).SelectMany(t => bent.Body.Corners[(t * 3)..(t * 3 + 3)]).Select(i => car.Now[i]).ToArray();
                float front = glass.Max(g => g.X), back = glass.Min(g => g.X), low = glass.Min(g => g.Z);
                foreach (var (name, turn, up, velocity, spin) in ways)
                    foreach (var wind in new Flat[] { default, new(-7, 0), new(3, -6) })
                    {
                        s.Effects.Puffs.Clear();
                        var driven = new Car(values, new Level(), handling) { Wind = wind };
                        driven.Place(new(0, 60), 0);
                        var copies = new PuffCopy[s.Effects.Puffs.Capacity];
                        int hot = 0;
                        for (int i = 0; i < 480; i++)
                        {
                            float t = i / 120f;
                            s.Things.Drive(s.Car, default, new Flat3(12, 0, up) + velocity * t, Quaternion.CreateFromAxisAngle(Flat3.UnitZ, spin * t) * turn, velocity);
                            s.Effects.Step(driven);
                            s.Hit.Burn(s.Effects);
                            if (i % 24 != 0) continue;
                            var (at, now) = s.Things.Leaning(s.Car, s.Effects.Origin, 1, s.Hit.Sag(s.Car));
                            foreach (var c in copies[..s.Effects.Puffs.Write(copies, s.Effects.Time, new(0, 0, 90))])
                            {
                                if (c.Info.X != (float)PuffKind.Fire) continue;
                                var p = Flat3.Transform(new Flat3(c.Place.X, c.Place.Y, c.Place.Z) - at, Quaternion.Conjugate(now));
                                string where = $"{kind.Model}, {hits} hits, {name}, wind {wind}, {t:F1} s: {p} radius {c.Place.W:F2}, windshield {front:F2} DBG at {at} place {c.Place} info {c.Info} made {s.Effects.Puffs.Fires!.Made} due from {s.Things.FromCar(s.Car)}";
                                // the warmest place is below, see BallPS
                                bool burns = .9f - .75f * (c.Place.Z - c.Place.W - c.Info.Y) + .5f > .16f;
                                if (burns) hot++;
                                Assert.True(!burns || hood && p.X - c.Place.W > front, "fire: " + where);
                                var cabin = Flat3.Clamp(p, new(back, -f.Width / 2 + .02f, low), new(front - .02f, f.Width / 2 - .02f, f.Roof - .1f));
                                Assert.True(Flat3.Distance(p, cabin) > c.Place.W, "smoke: " + where);
                            }
                        }
                        Assert.Equal(hood, hot > 0);
                    }
            }
        }
    }

    [Fact]
    public void A_parked_car_never_becomes_a_wreck()
    {
        var s = new Stand("car");
        s.Bash(9);
        Assert.Empty(s.Told);
        Assert.Equal(0, s.Flames());
        Assert.Equal([true, true, true, true], s.Wheels());
    }

    /// <summary>What traffic.txt says about wrecked_at.</summary>
    [Fact]
    public void One_hit_at_high_speed_or_some_in_town_make_a_wreck()
    {
        int Hits(float speed)
        {
            var s = new Stand("carbody");
            int n = 0;
            while (s.Told.Count == 0 && n < 30) { s.Ram(speed); n++; }
            return n;
        }
        Assert.Equal((1, 2, 4), (Hits(120), Hits(80), Hits(60)));
    }

    [Fact]
    public void Every_car_of_the_traffic_loses_whole_wheels()
    {
        foreach (var kind in Traffic.CarKind.All)
        {
            var bent = new BentCar(CityFiles.Model(kind.Model), kind, Colors);
            var car = new CarDamage(bent.Body) { GivesUp = 50, Holds = 0 };
            car.Take(new(new(bent.Body.Form.Length / 2, 0, .5f), -Flat3.UnitX, 40));
            var wheels = LostParts.Of(bent, car, [.. car.Off.Where(p => p < CarDamage.Wheel)], null);
            Assert.Equal((kind.Model, 4), (kind.Model, wheels.Length));
            Assert.All(wheels, w => Assert.InRange(w.Size.X, 1.9f * kind.Radius, 2.1f * kind.Radius));
        }
    }

    /// <summary>What NightPaint marks as a lamp shines at night. A broken one is dark, with its scratches, and so are all of a wreck.</summary>
    [Fact]
    public void No_broken_lamp_shines_and_none_of_a_wreck()
    {
        var kind = Traffic.CarKind.All.First(k => k.Model == "carbody");
        var bent = new BentCar(CityFiles.Model(kind.Model), kind, Colors);
        int Shine(CarDamage car) => bent.Draw(car).Corners.Count(c => c.Shade.A is 200 or 208);
        CarDamage After(float givesUp)
        {
            var car = new CarDamage(bent.Body) { GivesUp = givesUp };
            for (int i = 0; i < 4; i++) car.Take(new(new(bent.Body.Form.Length / 2, i % 2 == 0 ? .4f : -.4f, .5f), -Flat3.UnitX, 14, 1.4f, .75f));
            return car;
        }
        Assert.True(Shine(new(bent.Body)) > 0);
        Assert.Equal(0, Shine(After(50)));
        var broken = After(0);
        Assert.True(broken.Lamps.Values.Any(v => v >= 1) && Shine(broken) > 0, "the tail lamps are whole");
        Assert.DoesNotContain(bent.Draw(broken).Corners, c => c.Shade.A == 200);
    }
}
