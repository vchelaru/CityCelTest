using System.Text.RegularExpressions;
using CarPhysics;
using CityCelTest;
using Damage;
using Stories;
using Xunit;
using Flat3 = System.Numerics.Vector3;

namespace CityCli.Tests;

/// <summary>What a car carries on a delivery.</summary>
public class PackageTests
{
    static readonly (string Name, BentCar Bare, BentCar Car)[] All = Cars().ToArray();
    static IEnumerable<(string, BentCar, BentCar)> Cars()
    {
        CityFiles.FindRoot();
        foreach (string file in CityFiles.Cars())
        {
            var values = CarValues.Parse(File.ReadAllText(CityFiles.Root + "/" + file));
            BentCar Made(LoadSize size, string? load) => new(CityFiles.Model(CityFiles.Body(values, size)), values, Folder.Materials, true, load == null ? [] : [load]);
            foreach (var size in Enum.GetValues<LoadSize>()) if (CityFiles.Load(values, size) is { } load) yield return (load, Made(size, null), Made(size, CityFiles.Model(load)));
        }
    }

    /// <summary>Its yellow knobs are no lamps, its white side is not the paint, and no strap is a mirror.</summary>
    [Fact]
    public void A_package_changes_nothing_else_about_the_car()
    {
        Assert.Equal(19, All.Length);
        foreach (var (name, bare, car) in All)
        {
            Assert.True(bare.PaintColor() == car.PaintColor(), name);
            Assert.True((bare.Body.Lamps.Length, bare.Body.Panes.Length) == (car.Body.Lamps.Length, car.Body.Panes.Length), name);
            Assert.True(bare.Body.PartOf.Append(Part.Load).ToHashSet().SetEquals(car.Body.PartOf), name);
            Assert.True(bare.Body.TrimOf.ToHashSet().SetEquals(car.Body.TrimOf), name);
        }
    }

    /// <summary>Nor does a ram bar, and it bends with the front and never falls off.</summary>
    [Fact]
    public void A_ram_bar_changes_nothing_else_about_the_car_and_bends_with_its_front()
    {
        foreach (string file in CityFiles.Cars())
        {
            var values = CarValues.Parse(File.ReadAllText(CityFiles.Root + "/" + file));
            BentCar Made(params string[] on) => new(CityFiles.Model(values.Body), values, Folder.Materials, true, on);
            var (bare, car) = (Made(), Made(CityFiles.On(values, new(null, true))));
            Assert.True(bare.PaintColor() == car.PaintColor(), file);
            Assert.True((bare.Body.Lamps.Length, bare.Body.Panes.Length) == (car.Body.Lamps.Length, car.Body.Panes.Length), file);
            Assert.True(bare.Body.TrimOf.ToHashSet().SetEquals(car.Body.TrimOf), file);
            var bar = Enumerable.Range(0, car.Body.Rest.Length).Where(i => car.Body.PartOf[i] == Part.Load).ToArray();
            Assert.True(bar.Min(i => car.Body.Rest[i].Z) > .1f, file);                                           // over the ground
            Assert.True(bar.Min(i => car.Body.Rest[i].X) > values.AxlesAhead + values.Wheelbase / 2 + new System.Numerics.Vector2(values.WheelRadius, values.TireWidth / 2).Length(), file);       // and ahead of the wheels, however they turn
            CarDamage damage = new(car.Body);
            damage.Take(new(new(car.Body.Form.Length / 2, 0, .5f), -Flat3.UnitX, 25));
            Assert.True(bar.Average(i => car.Body.Rest[i].X - damage.Now[i].X) > .03f, file);
            Assert.DoesNotContain((int)Part.Load, damage.Off);
        }
    }

    /// <summary>The wardrobe goes through the tail of the van, so nothing of the body is there.</summary>
    [Fact]
    public void The_van_is_open_behind_for_a_large_one()
    {
        var body = All.Single(c => c.Name == "load_van_large").Bare.Body;
        Assert.DoesNotContain(body.Rest, p => p.X < -1.9f && MathF.Abs(p.Y) < .55f && p.Z is > .75f and < 1.85f);
    }

    [Fact]
    public void It_leans_with_the_dents_and_never_falls_off()
    {
        foreach (var (name, bare, car) in All)
        {
            var form = car.Body.Form;
            var hits = new Hit[] { new(new(form.Length / 2, 0, .5f), -Flat3.UnitX, 25), new(new(0, form.Width / 2, .5f), -Flat3.UnitY, 25, 1.6f, .8f) };
            CarDamage was = new(bare.Body), now = new(car.Body);
            foreach (var hit in hits) { was.Take(hit); now.Take(hit); }
            Assert.True(was.Condition == now.Condition && was.Off.SequenceEqual(now.Off), name);
            var fell = new Hit(new(0, 0, now.Now.Max(p => p.Z)), -Flat3.UnitZ, 12);
            for (int i = 0; i < 3; i++) now.Take(fell);
            var load = Enumerable.Range(0, car.Body.Rest.Length).Where(i => car.Body.PartOf[i] == Part.Load).ToArray();
            Assert.True(load.Max(i => Flat3.Distance(now.Now[i], car.Body.Rest[i])) > .03f, name);
            Assert.DoesNotContain((int)Part.Load, now.Off);
            Assert.DoesNotContain(Enumerable.Range(0, car.Body.Triangles), t => car.Body.PartOf[car.Body.Corners[t * 3]] == Part.Load && now.Gone(t));
        }
    }

    /// <summary>With the real keys. Another car has it too, a dented one keeps its dents, and the van has it inside.</summary>
    [Fact]
    public void It_is_on_the_car_from_the_talk_that_gives_it_to_the_one_that_takes_it()
    {
        using var f = new Folder();
        f.FillModels();
        f.Write("talks/errand.txt", """
            quest box: A box
            step carry: Bring it to the gate
              place Beta.Gate at 60
              carries medium
              starts thanks
            spot giver
              place Alpha.Side at 40
              starts gives
              if not box active and not box done
            talk gives
            A: Take this box, please.
            start box
            talk thanks
            B: A box!
            finish box
            """);
        var told = f.Draw("package");
        Assert.True(told.Code == 0, told.Text);
        var said = told.Text.Split('\n').Select(l => l.Split(": ", 2)).ToDictionary(l => l[0], l => l[1]);
        float High(string step) => float.Parse(Regex.Match(said[step], @"high ([\d.]+)").Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
        int Triangles(string step) => int.Parse(Regex.Match(said[step], @"triangles (\d+)").Groups[1].Value);
        int Condition(string step) => int.Parse(Regex.Match(said[step], @"condition (\d+)").Groups[1].Value);
        foreach (string with in new[] { "taken", "driving", "dented", "back_to_it" }) Assert.InRange(High(with), High("before") + .4f, High("before") + .55f);
        Assert.InRange(High("sports"), 1.5f, 2);
        Assert.Equal(High("van_empty"), High("van"));
        Assert.Equal(100, Condition("driving"));
        Assert.InRange(Condition("dented"), 1, 99);
        Assert.Equal(Condition("dented"), Condition("back_to_it"));
        Assert.Equal(Condition("dented"), Condition("handed_over"));
        Assert.InRange(High("handed_over"), High("before") - .1f, High("before") + .1f);
        Assert.InRange(Triangles("handed_over"), Triangles("before") + 1, Triangles("dented") - 500);          // bent, without the box
        Assert.Equal(Triangles("before"), Triangles("mended"));
    }
}
