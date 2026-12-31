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
            Hit = new(_ => { }, Things, Scene, new(_ => { }, Things, Scene)) { Dropped = Thrown.Add, Wrecks = () => (settings.WreckedAt / 3.6f, 1.3f), Wrecked = (i, on) => { Assert.Equal(Car, i); Told.Add(on); } };
            Step(new(0, 30, .5f), default);
        }

        Hitter _hitter = new() { Solid = CityCelTest.Things.Kinds["car"].Solid, Turn = Quaternion.Identity, Mass = 700, Inertia = 1.2f };
        void Step(Flat3 at, Flat3 velocity) { (_hitter.At, _hitter.Velocity) = (at, velocity); Things.Step(1 / 120f, new Level(), default, ref _hitter); }

        /// <summary>From the right, beside the front wheel.</summary>
        public void Bash(int times)
        {
            for (int i = 0; i < times; i++) Things.Hurt!(Car, new(new(.9f, -.74f, .5f), new(0, 1, 0), 18, 1.4f, .75f));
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

        /// <summary>As that, but both drive toward each other, the other one with half of that speed.</summary>
        public void Meet(float speed, float mass)
        {
            float each = speed / 7.2f;
            bool met = false;
            var turn = Quaternion.CreateFromAxisAngle(Flat3.UnitZ, MathF.PI);
            _hitter.Mass = mass;
            Step(new(-12, 0, .5f), new(each, 0, 0));
            for (int i = 0; i < 960; i++)
            {
                met |= Things.IsAwake(Car);
                if (!met) Things.Drive(Car, default, new(12 - each * i / 120, 0, 0), turn, new(-each, 0, 0));
                if (Things.Step(1 / 120f, new Level(), default, ref _hitter) || Things.IsAwake(Car)) _hitter.Velocity *= .985f;
                _hitter.At += _hitter.Velocity / 120;
                Hit.Follow(true);
            }
        }

        /// <summary>All puffs of a second of fire, over their whole life, as the car sees them from its middle.</summary>
        public List<(PuffKind Kind, bool Burns, Flat3 At, float Radius)> Puffs(Quaternion turn, Flat wind, Flat3 velocity = default)
        {
            var at = new Flat3(12, 0, 2);
            Things.Drive(Car, default, at, turn, velocity);
            Effects.Puffs.Clear();
            Effects.Puffs.Wind = wind;
            for (int i = 0; i < 120; i++) Hit.Burn(Effects);
            var seen = new List<(PuffKind, bool, Flat3, float)>();
            for (float t = 0; t < 4; t += .05f) See(seen, t);
            return seen;
        }

        readonly PuffCopy[] _copies = new PuffCopy[2048];
        public void See(List<(PuffKind Kind, bool Burns, Flat3 At, float Radius)> seen, float after = 0)
        {
            var (at, turn) = Things.Leaning(Car, Effects.Origin, 1, Hit.Sag(Car));
            foreach (var c in _copies.AsSpan(0, Effects.Puffs.Write(_copies, Effects.Time + after, new(0, 0, 99))))
                seen.Add(((PuffKind)c.Info.X, .9f - .75f * (c.Place.Z - c.Place.W - c.Info.Y) + .5f > .16f, Flat3.Transform(new Flat3(c.Place.X, c.Place.Y, c.Place.Z) - at, Quaternion.Conjugate(turn)), c.Place.W));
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
        Assert.True(s.Flames() > 5);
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
    public void Only_a_very_hard_hit_makes_a_wreck_at_once_and_smaller_ones_add_up()
    {
        bool Meets(string kind, float speed, float mass)
        {
            var s = new Stand(kind);
            s.Meet(speed, mass);
            return s.Told.Count > 0;
        }
        foreach (var kind in Traffic.CarKind.All)
            foreach (float mass in new[] { 700, 1500 }) Assert.False(Meets(kind.Model, 150, mass), $"{kind.Model}, {mass} kg");
        Assert.False(Meets("carbody", 180, 1500));
        Assert.True(Meets("carbody", 215, 700));
        int Hits(float speed)
        {
            var s = new Stand("carbody");
            int n = 0;
            while (s.Told.Count == 0 && n < 30) { s.Ram(speed); n++; }
            return n;
        }
        Assert.Equal((6, 9, 15), (Hits(120), Hits(80), Hits(60)));
    }

    public static TheoryData<string> Kinds => [.. Traffic.CarKind.All.Select(k => k.Model)];

    /// <summary>Nothing may look as if somebody in there were hurt: no flame reaches into the cabin, and a car without a hood only smokes, outside.</summary>
    [Theory, MemberData(nameof(Kinds))]
    public void No_cabin_ever_burns(string name)
    {
        var kind = Traffic.CarKind.All.First(k => k.Model == name);
        var bent = new BentCar(CityFiles.Model(kind.Model), kind, Colors);
        var f = bent.Body.Form;
        Blow front = new(new(kind.Nose, 0, .5f), new(-1, 0, 0), 18, 1.4f, .75f), side = new(new(kind.Front, -kind.Half, .5f), new(0, 1, 0), 18, 1.4f, .75f), rear = new(new(kind.Tail, 0, .5f), new(1, 0, 0), 18, 1.4f, .75f),
            corner = new(new(kind.Nose, -kind.Half, .5f), Flat3.Normalize(new(-1, 1, 0)), 18, 1.4f, .75f);
        Quaternion Around(Flat3 axis, float degrees) => Quaternion.CreateFromAxisAngle(axis, degrees * MathF.PI / 180);
        Quaternion[] turns = [Quaternion.Identity, Around(Flat3.UnitX, 90), Around(Flat3.UnitX, -90), Around(Flat3.UnitX, 180), Around(Flat3.UnitX, 20), Around(Flat3.UnitY, 12), Around(Flat3.UnitY, 90), Around(Flat3.UnitY, -90)];
        Flat[] winds = [default, new(-12, 0), new(12, 0), new(0, 12), new(0, -12), new(-9, 9), new(-9, -9)];
        if (name.Contains("truck")) winds = [.. winds, new(9, 9), new(9, -9), .. Enumerable.Range(0, 8).Select(k => 3 * new Flat(MathF.Cos(k * MathF.PI / 4), MathF.Sin(k * MathF.PI / 4)))];
        float wreckedAt = Traffic.TrafficSettings.Parse(File.ReadAllText(Path.Combine(CityFiles.Root, "traffic.txt"))).WreckedAt / 3.6f;
        foreach (var blow in new[] { front, side, side with { At = new(kind.Front, kind.Half, .5f), Way = new(0, -1, 0) }, corner, rear })
        {
            var s = new Stand(name);
            var car = new CarDamage(bent.Body) { GivesUp = wreckedAt, Holds = 1.3f };
            for (int i = 0; i < 7; i++)
            {
                s.Things.Hurt!(s.Car, blow);
                car.Take(new(blow.At, blow.Way, blow.Speed, blow.Wide, blow.High));
            }
            s.Hit.Follow(true);
            Assert.Equal([true], s.Told);
            // the panes in front, whole and as they are now: the cabin is behind them
            var glass = Enumerable.Range(0, bent.Body.Corners.Length).Where(c => bent.Body.StuffOf[c / 3] == Stuff.Glass).Select(c => bent.Body.Corners[c]).Distinct().SelectMany(c => new[] { bent.Body.Rest[c], car.Now[c] }).ToArray();
            bool InCabin(Flat3 p) => MathF.Abs(p.Y) < f.Width / 2 && p.Z > .3f && p.Z < f.Roof && p.X > -.3f && glass.Any(g => g.Z >= p.Z && g.X > p.X);
            // the smoke of a truck comes out of the bent bodywork below the cab. A plane has to be between every whole ball and all of the cab as it is now: its panes, and the bodywork from their lower edge up
            var drawn = Enumerable.Range(0, bent.Body.Triangles).Where(t => !car.Gone(t)).ToArray();
            int[] Of(int t) => bent.Body.Corners[(t * 3)..(t * 3 + 3)];
            float sill = drawn.Where(t => bent.Body.StuffOf[t] == Stuff.Glass).SelectMany(Of).Min(i => car.Now[i].Z);
            var cab = drawn.SelectMany(Of).Distinct().Where(i => bent.Body.PartOf[i] == Part.Body && car.Now[i].Z >= sill).Select(i => car.Now[i]).ToArray();
            var reach = Array.ConvertAll(Ways, w => cab.Max(p => Flat3.Dot(p, w)));
            bool Clear(Flat3 at, float radius)
            {
                at.Z += car.Lies.Down;                                       // the body is drawn so much lower
                for (int i = 0; i < Ways.Length; i++) if (Flat3.Dot(at, Ways[i]) - radius >= reach[i]) return true;
                return false;
            }
            // every ball, how far it reaches back and to the sides counted, also when it is smoke by now
            void Outside(List<(PuffKind Kind, bool Burns, Flat3 At, float Radius)> puffs, string where)
            {
                foreach (var p in puffs)
                {
                    if (p.Kind != PuffKind.Fire) continue;
                    if (name.Contains("truck")) { Assert.True(Clear(p.At, p.Radius), $"{where}: {p}"); continue; }
                    foreach (var to in new Flat3[] { default, -Flat3.UnitX, Flat3.UnitY, -Flat3.UnitY, -Flat3.UnitZ, Flat3.UnitZ, new(-.7f, 0, -.7f), new(-.7f, 0, .7f) })
                        Assert.False(InCabin(p.At + to * p.Radius), $"{where}: {p}");
                    // smoke may be above the roof, but fire stays ahead of all panes
                    if (p.Burns) Assert.True(p.At.X - p.Radius > glass.Max(g => g.X), $"{where}: {p}");
                }
            }
            Assert.True(InCabin(new(.3f, 0, 1)) && !InCabin(new(f.Length / 2 + .1f, 0, 1)));
            foreach (var turn in turns)
                foreach (var wind in winds)
                {
                    var puffs = s.Puffs(turn, wind);
                    string where = $"{name}, hit {blow.Way}, turned {turn}, wind {wind}";
                    var flames = puffs.Where(p => p.Burns).ToArray();
                    if (!name.Contains("truck") && MathF.Abs(turn.Y) < .2f) Assert.True(flames.Length > 0, where);
                    if (name.Contains("truck")) Assert.True(flames.Length == 0 && puffs.Count > 0, where);
                    Outside(puffs, where);
                }
            Assert.DoesNotContain(s.Puffs(Quaternion.Identity, default, new(6, 0, 0)), p => p.Burns);
            // it burned for two seconds, and then something pushes it: what burns already must not end up in the cabin
            var driven = new Car(CarValues.Parse(File.ReadAllText(Path.Combine(CityFiles.Root, "cars", "kei.txt"))), new Level(), Handling.Parse(File.ReadAllText(Path.Combine(CityFiles.Root, "handling.txt"))));
            driven.Place(new(0, 60), 0);
            foreach (var (velocity, spin) in new[] { (new Flat3(9, 0, 0), 0f), (new(-9, 0, 0), 0), (new(0, 7, 0), 0), (new(3, 0, 0), 3) })
            {
                s.Effects.Puffs.Clear();
                var seen = new List<(PuffKind, bool, Flat3, float)>();
                for (int i = 0; i < 600; i++)
                {
                    float t = Math.Max(i / 120f - 2, 0);
                    s.Things.Drive(s.Car, default, new Flat3(12, 0, 0) + velocity * t, Around(Flat3.UnitZ, spin * t * 57), t > 0 ? velocity : default);
                    s.Effects.Step(driven);
                    s.Hit.Burn(s.Effects);
                    if (i % 6 == 0) s.See(seen);
                }
                Outside(seen, $"{name}, hit {blow.Way}, pushed {velocity}, spins {spin}");
            }
            s.Puffs(Quaternion.Identity, default);
            Assert.Equal(name.Contains("truck") ? 0 : 1, s.Light().Count);
            // and it begins there, not only because it is held back
            Assert.All(s.Light(), l => Assert.True(l.X - 12 > glass.Max(g => g.X), $"{name}, hit {blow.Way}: {l}"));
        }
    }

    /// <summary>All around in steps of 15 degrees, and up and down in steps of 3.</summary>
    static readonly Flat3[] Ways = [.. from up in Enumerable.Range(-30, 61) from around in Enumerable.Range(0, 24) let a = up * MathF.PI / 60 let b = around * MathF.PI / 12 select new Flat3(MathF.Cos(a) * MathF.Cos(b), MathF.Cos(a) * MathF.Sin(b), MathF.Sin(a))];

    /// <summary>Mark 91: the smoke of a crushed truck stood on the ground beside it. However a car is bent and lies, each new ball touches its bodywork as it is drawn, ahead of the middle.</summary>
    [Theory, MemberData(nameof(Kinds))]
    public void Smoke_and_fire_come_out_of_the_bent_bodywork(string name)
    {
        const float apart = .05f;                                            // m
        var kind = Traffic.CarKind.All.First(k => k.Model == name);
        var bent = new BentCar(CityFiles.Model(kind.Model), kind, Colors);
        var settings = Traffic.TrafficSettings.Parse(File.ReadAllText(Path.Combine(CityFiles.Root, "traffic.txt")));
        Blow At(float x, float y, Flat3 way, float speed) => new(new(x, y, .5f), Flat3.Normalize(way), speed, 1.4f, .75f);
        (string, Blow, int)[] hits =
        [
            ("front, hard", At(kind.Nose, 0, new(-1, 0, 0), 60), 1), ("front", At(kind.Nose, 0, new(-1, 0, 0), 16), 7), ("front, light", At(kind.Nose, 0, new(-1, 0, 0), 8), 40),
            ("right corner", At(kind.Nose, -.5f, new(-1, 0, 0), 16), 7), ("across the right corner", At(kind.Nose, -kind.Half, new(-1, 1, 0), 16), 7), ("across the left corner", At(kind.Nose, kind.Half, new(-1, -1, 0), 16), 7),
            ("right side", At(kind.Front, -kind.Half, new(0, 1, 0), 16), 7), ("left side", At(kind.Front, kind.Half, new(0, -1, 0), 16), 7), ("rear", At(kind.Tail, 0, new(1, 0, 0), 16), 7),
        ];
        Quaternion Around(Flat3 axis, float degrees) => Quaternion.CreateFromAxisAngle(axis, degrees * MathF.PI / 180);
        Quaternion[] turns = [Quaternion.Identity, Around(Flat3.UnitZ, 130), Around(Flat3.UnitX, 90), Around(Flat3.UnitX, -90), Around(Flat3.UnitX, 180), Around(Flat3.UnitY, 90), Around(Flat3.UnitY, -90)];
        foreach (var (what, blow, times) in hits)
        {
            var s = new Stand(name);
            var car = new CarDamage(bent.Body) { GivesUp = settings.WreckedAt / 3.6f, Holds = 1.3f };
            for (int i = 0; i < times; i++)
            {
                s.Things.Hurt!(s.Car, blow);
                car.Take(new(blow.At, blow.Way, blow.Speed, blow.Wide, blow.High));
            }
            s.Hit.Follow(true);
            Assert.True(s.Told is [true], $"{name}, {what}");
            foreach (var turn in turns)
                foreach (var wind in new Flat[] { new(0, 3), new(0, -3) })
                {
                    s.Things.Drive(s.Car, default, new(12, 0, 2), turn, default);
                    s.Effects.Puffs.Clear();
                    s.Effects.Puffs.Wind = wind;
                    for (int i = 0; i < 120; i++) s.Hit.Burn(s.Effects);
                    var seen = new List<(PuffKind Kind, bool Burns, Flat3 At, float Radius)>();
                    s.See(seen);
                    Assert.True(seen.Count >= 3);
                    foreach (var p in seen)
                    {
                        var at = p.At + new Flat3(0, 0, car.Lies.Down);           // the body is drawn so much lower
                        float gap = Near(car, at) - p.Radius;
                        Assert.True(gap < apart && at.X > 0, $"{name}, {what}, turned {turn}, wind {wind}: {gap:0.00} m from the bodywork, {p}");
                    }
                }
        }
    }

    /// <summary>From a place to the closest bodywork that is still there.</summary>
    static float Near(CarDamage car, Flat3 p)
    {
        float best = float.MaxValue;
        for (int t = 0; t < car.Body.Triangles; t++)
        {
            if (car.Gone(t)) continue;
            Flat3 a = car.Now[car.Body.Corners[t * 3]], b = car.Now[car.Body.Corners[t * 3 + 1]], c = car.Now[car.Body.Corners[t * 3 + 2]], n = Flat3.Cross(b - a, c - a);
            var on = p - n * (Flat3.Dot(p - a, n) / Math.Max(n.LengthSquared(), 1e-12f));
            bool inside = n.LengthSquared() > 1e-12f && Left(a, b) && Left(b, c) && Left(c, a);
            best = MathF.Min(best, inside ? Flat3.Distance(p, on) : MathF.Min(Side(a, b), MathF.Min(Side(b, c), Side(c, a))));
            bool Left(Flat3 u, Flat3 v) => Flat3.Dot(Flat3.Cross(v - u, on - u), n) >= 0;
            float Side(Flat3 u, Flat3 v) => Flat3.Distance(p, u + (v - u) * Math.Clamp(Flat3.Dot(p - u, v - u) / MathF.Max((v - u).LengthSquared(), 1e-12f), 0, 1));
        }
        return best;
    }

    [Fact]
    public void Every_car_of_the_traffic_loses_whole_wheels()
    {
        foreach (var kind in Traffic.CarKind.All)
        {
            var bent = new BentCar(CityFiles.Model(kind.Model), kind, Colors);
            var car = new CarDamage(bent.Body) { GivesUp = 30, Holds = 0 };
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
        Assert.Equal(0, Shine(After(20)));
        var broken = After(0);
        Assert.True(broken.Lamps.Values.Any(v => v >= 1) && Shine(broken) > 0, "the tail lamps are whole");
        Assert.DoesNotContain(bent.Draw(broken).Corners, c => c.Shade.A == 200);
    }

    /// <summary>A wildfire begins at a wreck that has burnt close to a tree for a while, and only once at each.</summary>
    [Fact]
    public void A_wreck_that_burns_beside_a_tree_for_a_while_sets_it_on_fire_once()
    {
        var s = new Stand("carbody");
        int lit = 0;
        bool tree = true;
        void Wait(float seconds) { for (int i = 0; i < seconds; i++) s.Hit.Light(1, 12, (at, light) => { if (light) lit++; Assert.InRange(at.X, 12.5f, 14); return tree; }); }
        s.Bash(1);
        Wait(60);
        Assert.Equal(0, lit);                                           // it is only bent
        s.Bash(4);
        Wait(11);
        Assert.Equal(0, lit);
        tree = false;                                                    // pushed away from there
        Wait(5);
        tree = true;
        Wait(11);
        Assert.Equal(0, lit);
        Wait(2);
        Assert.Equal(1, lit);
        Wait(100);
        Assert.Equal(1, lit);
    }
}
