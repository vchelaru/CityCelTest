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
        var palette = new Palette(CityFiles.Materials);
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

    static CarDamage After(BentCar bent, params Hit[] hits)
    {
        var car = new CarDamage(bent.Body);
        foreach (var h in hits) car.Take(h);
        return car;
    }

    static Hit Wall(BentCar bent, float speed) => new(new(bent.Body.Form.Length / 2, 0, .5f), -Flat3.UnitX, speed);
    static Hit Side(BentCar bent, float speed) => new(new(0, bent.Body.Form.Width / 2, .5f), -Flat3.UnitY, speed, 1.6f, .8f);

    /// <summary>kei to van are driven, the others are traffic.</summary>
    [Fact]
    public void The_harder_the_hit_the_more_falls_off_and_a_repair_brings_all_of_it_back()
    {
        foreach (var (name, bent) in All)
        {
            foreach (var hit in new Func<BentCar, float, Hit>[] { Wall, Side })
            {
                Assert.Empty(After(bent, hit(bent, 3)).Off);
                Assert.InRange(After(bent, hit(bent, 7)).Off.Count(p => !CarDamage.IsBox(p)), 0, 2);
                Assert.InRange(After(bent, hit(bent, 25)).Off.Count(p => !CarDamage.IsBox(p)), 1, 7);
            }
            var car = After(bent, Wall(bent, 20), Side(bent, 20), Wall(bent, 20));
            Assert.NotEmpty(car.Off);
            Assert.All(LostParts.Of(bent, car, [], null), p => Assert.True(p.Size.Length() > .05f, name));
            car.Repair(1);
            Assert.Empty(car.Off);
            car = new CarDamage(bent.Body) { Sheds = 0 };
            car.Take(Wall(bent, 20));
            Assert.DoesNotContain(car.Off, p => p >= 200);
        }
    }

    [Fact]
    public void A_hood_hangs_first_and_comes_off_at_a_later_hit()
    {
        foreach (var (name, bent) in All.Where(c => c.Car.Body.Has(Part.Hood)))
        {
            var car = After(bent, Wall(bent, 16.7f));
            Assert.True(car.Open && !car.Off.Contains((int)Part.Hood), name);
            for (int i = 0; i < 2; i++) car.Take(Wall(bent, 16.7f));
            Assert.True(car.Off.Contains((int)Part.Hood), name);
        }
    }

    /// <summary>The numbers of cars/ and the models say the same, and a pipe that was hit still blows from its end.</summary>
    [Fact]
    public void Each_tailpipe_of_a_car_ends_where_its_file_says_and_stays_its_end_when_it_is_bent()
    {
        foreach (string file in CityFiles.Cars())
        {
            var values = CarValues.Parse(File.ReadAllText(Path.Combine(CityFiles.Root, file)));
            foreach (var (name, bent) in All.Where(c => c.Name.Split(' ')[0] == Path.GetFileNameWithoutExtension(file)))
            {
                var b = bent.Body;
                // the corners around the end of each pipe
                var rings = Enumerable.Range(0, b.Triangles).Where(t => b.StuffOf[t] == Stuff.Metal).SelectMany(t => new[] { t * 3, t * 3 + 1, t * 3 + 2 }.Select(c => (Piece: b.Piece[t], Corner: b.Corners[c])))
                    .Where(c => MathF.Abs(b.Rest[c.Corner].X + values.ExhaustBack) < .01f && b.Rest[c.Corner].Z < .5f).Distinct().GroupBy(c => c.Piece, c => c.Corner).OrderByDescending(g => g.Average(i => b.Rest[i].Y)).ToArray();
                Assert.Equal((name, rings.Length), (name, values.ExhaustRight.Length));

                void Check(CarDamage car, float close)
                {
                    foreach (var (pipe, ring) in bent.Outlets(car).Zip(rings))
                    {
                        Flat3 low = new(9), high = new(-9);
                        foreach (int i in ring) (low, high) = (Flat3.Min(low, car.Now[i]), Flat3.Max(high, car.Now[i]));
                        Assert.True(Flat3.Distance((low + high) / 2, pipe.At) < close, $"{name}: {pipe.At}, but the pipe ends at {(low + high) / 2}");
                    }
                }
                var car = new CarDamage(b);
                Check(car, .01f);
                foreach (var (pipe, i) in bent.Outlets(car).Select((p, i) => (p, i)))
                    Assert.True(Flat3.Distance(pipe.At, values.Exhaust(i)) < .01f && pipe.Way.X < -.99f, $"{name}: {pipe}");

                for (int h = 0; h < 5; h++) car.Take(new(new(-values.Length / 2, h % 2 == 0 ? -.5f : .3f, .5f), Flat3.UnitX, 9, 1.4f, .75f));
                Check(car, b.Has(Part.Pipe) ? .02f : .04f);                // the off-road car's bends with the body instead of hanging
                foreach (var (pipe, i) in bent.Outlets(car).Select((p, i) => (p, i)))
                {
                    Assert.True(Flat3.Distance(pipe.At, values.Exhaust(i)) > .05f, $"{name}: {pipe} did not move");
                    if (b.Has(Part.Pipe)) Assert.True(pipe.Way.Z < -.1f, $"{name}: {pipe} does not hang");
                }
            }
        }
    }

    /// <summary>What the rain hits of a bent car takes far longer than its shape. Nobody waits for that to see the damage.</summary>
    [Theory, InlineData("super"), InlineData("kei")]
    public void The_bent_car_is_ready_a_few_steps_after_the_hit(string name)
    {
        var bent = All.First(c => c.Name == name).Car;
        var hit = new Hit(new(bent.Body.Form.Length / 2, 0, .5f), -Flat3.UnitX, 9);
        Assert.InRange(CityGame.Bend(name, bent, new(bent.Body), [hit]).TakeWhile(look => look == null).Count(), 1, 5);
    }

    /// <summary>Of a bent car only some triangles are tried, and the rain still hits every side of it as often.</summary>
    [Fact]
    public void Some_of_the_triangles_get_as_much_rain_on_each_side_as_all()
    {
        var model = new CelModel(null, CityFiles.Model("carbody_super"), new Palette(CityFiles.Materials));
        int[] Sides(float each, out int count)
        {
            var skin = RainSkin.Of(model, each).Last()!;
            count = skin.Count;
            var random = new Random(1);
            var sides = new int[5];
            for (int i = 0; i < 20000; i++)
            {
                var faces = skin.Place(random.NextSingle(), random.NextSingle(), random.NextSingle()).Faces;
                sides[faces.Z > .7f ? 0 : faces.X > .5f ? 1 : faces.X < -.5f ? 2 : faces.Y > 0 ? 3 : 4]++;
            }
            return sides;
        }
        var (all, some) = (Sides(0, out int many), Sides(.02f, out int few));
        Assert.True(few < many * .7f, $"{few} of {many}");
        Assert.All(all.Zip(some), s => Assert.InRange(s.Second - s.First, -800, 800));
    }
}
