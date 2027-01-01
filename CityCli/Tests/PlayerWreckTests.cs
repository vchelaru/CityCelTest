using CarPhysics;
using CityCelTest;
using Damage;
using Effects;
using Xunit;
using Flat = System.Numerics.Vector2;
using Flat3 = System.Numerics.Vector3;
using Quaternion = System.Numerics.Quaternion;

namespace CityCli.Tests;

/// <summary>A player's car that is out, as in an event: the last state of a car of the traffic, on every car to drive. See CityWrecks.</summary>
public class PlayerWreckTests
{
    static readonly Palette Colors;
    static readonly float WreckedAt;
    static PlayerWreckTests()
    {
        CityFiles.FindRoot();
        Colors = new(CityFiles.Materials);
        WreckedAt = Traffic.TrafficSettings.Parse(File.ReadAllText(Path.Combine(CityFiles.Root, "traffic.txt"))).WreckedAt / 3.6f;
    }

    public static TheoryData<string> Cars => [.. CityFiles.Cars(CityFiles.Root).Select(f => Path.GetFileNameWithoutExtension(f))];

    /// <summary>All puffs of a second of its fire, over their whole life, as the car sees them from its middle on the ground.</summary>
    static List<(PuffKind Kind, bool Burns, Flat3 At, float Radius)> Puffs(CarEffects effects, WreckFire.Shape shape, Quaternion turn, Flat wind, Flat3 velocity = default)
    {
        var at = new Flat3(12, 0, 2);
        effects.Puffs.Clear();
        effects.Puffs.Wind = wind;
        (float due, int side) = (0, 0);
        for (int i = 0; i < 120; i++) WreckFire.Burn(effects, CarEffects.Wrecks + 1, shape, at, turn, turn, velocity, ref due, ref side);
        var copies = new PuffCopy[2048];
        var seen = new List<(PuffKind, bool, Flat3, float)>();
        for (float t = 0; t < 4; t += .05f)
            foreach (var c in copies.AsSpan(0, effects.Puffs.Write(copies, effects.Time + t, new(0, 0, 99))))
                seen.Add(((PuffKind)c.Info.X, .9f - .75f * (c.Place.Z - c.Place.W - c.Info.Y) + .5f > .16f, Flat3.Transform(new Flat3(c.Place.X, c.Place.Y, c.Place.Z) - at, Quaternion.Conjugate(turn)), c.Place.W));
        return seen;
    }

    static readonly Flat3[] Ways = [.. from up in Enumerable.Range(-30, 61) from around in Enumerable.Range(0, 24) let a = up * MathF.PI / 60 let b = around * MathF.PI / 12 select new Flat3(MathF.Cos(a) * MathF.Cos(b), MathF.Cos(a) * MathF.Sin(b), MathF.Sin(a))];

    /// <summary>Nothing may look as if somebody in there were hurt: the fire is outside, in front of the windshield, and a car without a hood only smokes, outside of its cab.</summary>
    [Theory, MemberData(nameof(Cars))]
    public void A_car_that_is_out_is_a_wreck_that_burns_in_front_of_its_windshield_or_only_smokes(string name)
    {
        var values = CarValues.Parse(File.ReadAllText(Path.Combine(CityFiles.Root, "cars", name + ".txt")));
        var bent = new BentCar(CityFiles.Model(CityFiles.Body(values, null)), values, Colors);
        var f = bent.Body.Form;
        // one that was never hit, and one that a wall bent before
        foreach (int before in new[] { 0, 2 })
        {
            var car = new CarDamage(bent.Body);
            for (int i = 0; i < before; i++) car.Take(new(new(f.Length / 2, 0, .5f), new(-1, 0, 0), 14));
            Assert.False(car.Wreck);
            int hits = car.Events.Count;
            car.MakeWreck(WreckedAt, 1.3f);
            Assert.True(car.Wreck && CarDamage.Breaks(car.Strain, WreckedAt), $"{name}: strain {car.Strain}");
            Assert.True(car.Events.Count > hits);
            hits = car.Events.Count;
            car.MakeWreck(WreckedAt, 1.3f);                                  // once is enough
            Assert.Equal(hits, car.Events.Count);
            // no lamp shines at night any more
            var (corners, _, _) = bent.Draw(car);
            var whole = bent.Draw(new CarDamage(bent.Body)).Corners;
            Assert.True(whole.Select(c => c.Shade.A).Distinct().Count() > corners.Select(c => c.Shade.A).Distinct().Count(), $"{name}: the lamps still shine");

            var shape = WreckFire.Shape.Of(car);
            bool hood = shape.Hooded;
            var measured = new CarDamage(bent.Body).Hood;
            Assert.True(hood == (name != "van"), $"{name}: its hood is {measured.Front - measured.Back} m long");
            var effects = new CarEffects(EffectSettings.Parse(File.ReadAllText(Path.Combine(CityFiles.Root, "effects.txt"))));
            var glass = Enumerable.Range(0, bent.Body.Corners.Length).Where(c => bent.Body.StuffOf[c / 3] == Stuff.Glass).Select(c => bent.Body.Corners[c]).Distinct().SelectMany(c => new[] { bent.Body.Rest[c], car.Now[c] }).ToArray();
            bool InCabin(Flat3 p) => MathF.Abs(p.Y) < f.Width / 2 && p.Z > .3f && p.Z < f.Roof && p.X > -.3f && glass.Any(g => g.Z >= p.Z && g.X > p.X);
            var drawn = Enumerable.Range(0, bent.Body.Triangles).Where(t => !car.Gone(t)).ToArray();
            int[] Of(int t) => bent.Body.Corners[(t * 3)..(t * 3 + 3)];
            float sill = drawn.Where(t => bent.Body.StuffOf[t] == Stuff.Glass).SelectMany(Of).Min(i => car.Now[i].Z);
            var cab = drawn.SelectMany(Of).Distinct().Where(i => bent.Body.PartOf[i] == Part.Body && car.Now[i].Z >= sill).Select(i => car.Now[i]).ToArray();
            var reach = Array.ConvertAll(Ways, w => cab.Max(p => Flat3.Dot(p, w)));
            bool Clear(Flat3 at, float radius)
            {
                for (int i = 0; i < Ways.Length; i++) if (Flat3.Dot(at, Ways[i]) - radius >= reach[i]) return true;
                return false;
            }
            Quaternion Around(Flat3 axis, float degrees) => Quaternion.CreateFromAxisAngle(axis, degrees * MathF.PI / 180);
            foreach (var turn in new[] { Quaternion.Identity, Around(Flat3.UnitX, 90), Around(Flat3.UnitX, 180), Around(Flat3.UnitY, 12), Around(Flat3.UnitY, 90) })
                foreach (var wind in new Flat[] { default, new(-12, 0), new(12, 0), new(0, 12), new(-9, -9) })
                {
                    var puffs = Puffs(effects, shape, turn, wind);
                    string where = $"{name}, {before} hits before, turned {turn}, wind {wind}, hood {shape.Hood}, whole {measured}, glass to {glass.Max(g => g.X)}, belt {f.Belt}, lowest glass {glass.Min(g => g.Z)}";
                    var flames = puffs.Where(p => p.Burns).ToArray();
                    Assert.True(puffs.Count > 0, where);
                    if (!hood) Assert.True(flames.Length == 0, where + ": a car without a hood burns");
                    else if (MathF.Abs(turn.Y) < .2f) Assert.True(flames.Length > 0, where + ": no fire");
                    foreach (var p in puffs)
                    {
                        if (p.Kind != PuffKind.Fire) continue;
                        if (!hood) { Assert.True(Clear(p.At, p.Radius), $"{where}: {p}"); continue; }
                        foreach (var to in new Flat3[] { default, -Flat3.UnitX, Flat3.UnitY, -Flat3.UnitY, -Flat3.UnitZ, Flat3.UnitZ, new(-.7f, 0, -.7f), new(-.7f, 0, .7f) })
                            Assert.False(InCabin(p.At + to * p.Radius), $"{where}: {p}");
                        if (p.Burns) Assert.True(p.At.X - p.Radius > glass.Max(g => g.X), $"{where}: {p}");
                    }
                }
            // while it moves it only smokes
            Assert.DoesNotContain(Puffs(effects, shape, Quaternion.Identity, default, new(6, 0, 0)), p => p.Burns);
        }
    }
}

/// <summary>The same in a game, where the model, the lamps and the fire meet: the own car, and that of another player as it is drawn here.</summary>
[Collection("pictures")]
public class PlayerWreckInGameTests
{
    static readonly Dictionary<string, string[]> Played = [];               // each car once, for all tests

    static string[] Lines(string car) => Played.TryGetValue(car, out var lines) ? lines : Played[car] = Play(car);

    static string[] Play(string car)
    {
        using var f = new Folder("hub Alpha A町 at 100,50\nroad Main main 0,0 -> 120,0", here: false);
        var (text, code) = f.Draw(Environment.GetEnvironmentVariable("PICTURES") is { Length: > 0 } pictures ? ["player-wreck", car, pictures] : ["player-wreck", car]);
        Assert.True(code == 0, text);
        return text.Split('\n');
    }

    static string Part(string line, string who) => System.Text.RegularExpressions.Regex.Match(line, who + @" ([^,]+(, lamps [^,]+, [^,]+)?)").Groups[1].Value;

    [Fact]
    public void The_own_car_that_is_out_is_a_burning_wreck_until_it_is_in_again_whatever_repairs_it()
    {
        var lines = Lines("kei");
        Assert.Equal(["whole", "a wreck, lamps dark, burns ahead of the windshield", "a wreck, lamps dark, burns ahead of the windshield", "whole"],
            [Part(lines[0], "own"), Part(lines[1], "own"), Part(lines[2], "own"), Part(lines[3], "own")]);
        Assert.EndsWith("condition 100", lines[3]);
    }

    [Fact]
    public void Another_players_car_that_is_out_is_a_burning_wreck_here_until_it_is_in_again()
    {
        var lines = Lines("kei");
        Assert.Equal(["whole", "a wreck, lamps dark, burns ahead of the windshield", "whole"], [Part(lines[0], "other"), Part(lines[1], "other"), Part(lines[3], "other")]);
    }

    /// <summary>The van has no hood that a fire has room on.</summary>
    [Fact]
    public void A_van_that_is_out_only_smokes()
    {
        var lines = Lines("van");
        Assert.Equal(("a wreck, lamps dark, only smokes", "a wreck, lamps dark, only smokes"), (Part(lines[1], "own"), Part(lines[1], "other")));
    }
}
