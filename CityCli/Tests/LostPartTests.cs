using CarPhysics;
using CityCelTest;
using Damage;
using Xunit;
using Flat3 = System.Numerics.Vector3;

namespace CityCli.Tests;

/// <summary>What falls off a damaged car, for every car of the game.</summary>
public class LostPartTests
{
    static IEnumerable<(string Name, BentCar Car)> Cars()
    {
        CityFiles.FindRoot();
        var palette = new Palette(Path.Combine(CityFiles.Models, "palette.txt"));
        foreach (string file in Directory.GetFiles(Path.Combine(CityFiles.Root, "cars"), "*.txt").Order())
        {
            var values = CarValues.Parse(File.ReadAllText(file));
            foreach (bool web in new[] { false, true })
                yield return ($"{Path.GetFileNameWithoutExtension(file)}{(web ? " in a browser" : "")}", new BentCar(CityFiles.Model(values.Body), values, palette, web));
        }
        foreach (var kind in Traffic.CarKind.All) yield return (kind.Model, new BentCar(CityFiles.Model(kind.Model), kind, palette));
    }

    static readonly (string Name, BentCar Car)[] All = Cars().ToArray();
    static readonly Part[] CanFall = [Part.FrontBumper, Part.RearBumper, Part.LeftMirror, Part.RightMirror];

    static Part[] Has(CarBody b) => Enumerable.Range(0, b.Triangles).Select(t => b.PartOf[b.Corners[t * 3]]).Distinct().Order().ToArray();

    [Fact]
    public void Hard_hits_all_around_tear_off_every_part_that_the_car_has()
    {
        var random = new Random(1);
        List<(string, CarDamage)> hit = [];
        foreach (var (name, bent) in All)
        {
            var b = bent.Body;
            var car = new CarDamage(b);
            HashSet<int> before = [];
            for (int h = 0; h < 16; h++)
            {
                var (sin, cos) = MathF.SinCos(h * 2.4f);
                car.Take(new(new(cos * b.Form.Length / 2, sin * b.Form.Width / 2, .5f), new(-cos, -sin, 0), 12 + random.NextSingle() * 18, h % 2 == 0 ? .2f : 9));
                foreach (var part in LostParts.Of(bent, car, before, null)) Assert.True(part.Size.Length() > .05f, name);
                before = [.. car.Off];
            }
            Assert.Equal((name, string.Join(", ", Has(b).Intersect(CanFall))), (name, string.Join(", ", CanFall.Where(p => before.Contains((int)p)))));
            hit.Add((name, car));
        }
        foreach (var (name, car) in hit)
            foreach (var part in Enum.GetValues<Part>().Except(Has(car.Body))) Assert.Equal((name, part, 0), (name, part, car.Loose[(int)part]));
    }

    [Fact]
    public void Every_car_has_both_mirrors_and_bumpers_but_the_truck_none_behind()
    {
        foreach (var (name, bent) in All)
            Assert.Equal((name, string.Join(", ", CanFall.Where(p => name != "truckbody" || p != Part.RearBumper))), (name, string.Join(", ", Has(bent.Body).Intersect(CanFall))));
    }
}
