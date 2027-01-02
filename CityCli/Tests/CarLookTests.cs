using CarPhysics;
using CityCelTest;
using Damage;
using Microsoft.Xna.Framework;
using Xunit;
using Flat3 = System.Numerics.Vector3;

namespace CityCli.Tests;

/// <summary>What the models of the cars must have, so that their outlines, their damage and their lights work. See art/kit.py and art/cars.py.</summary>
public class CarLookTests
{
    static readonly (string Name, BentCar Car)[] All = Cars().ToArray();
    static IEnumerable<(string, BentCar)> Cars()
    {
        CityFiles.FindRoot();
        var palette = new Palette(CityFiles.Materials);
        foreach (string file in CityFiles.Cars())
        {
            var values = CarValues.Parse(File.ReadAllText(Path.Combine(CityFiles.Root, file)));
            yield return (values.Body, new BentCar(CityFiles.Model(values.Body), values, palette));
        }
        foreach (var kind in Traffic.CarKind.All) if (kind.Model != "carbody") yield return (kind.Model, new BentCar(CityFiles.Model(kind.Model), kind, palette));
    }

    static readonly Dictionary<string, CelModel> Models = All.Select(c => c.Name).Distinct().ToDictionary(n => n, n => new CelModel(null, CityFiles.Model(n), Folder.Materials));

    [Fact]
    public void Cars_the_plane_and_nothing_else_have_the_two_widths_of_line_of_a_car()
    {
        foreach (string file in Directory.GetFiles(CityFiles.Models, "*.mesh"))
        {
            string name = Path.GetFileNameWithoutExtension(file);
            var widths = new MeshFile(file, Folder.Materials).Edges.Select(e => e.Width).ToHashSet();
            bool car = name.Contains("body") || name.StartsWith("wheel") || name.StartsWith("load") || name.StartsWith("bar_") || name.StartsWith("plane_") || name is "bar" or "car" or "taxi" or "truck";
            Assert.True(car ? widths.SetEquals([0f]) : !widths.Contains(0), $"{name}: {string.Join(", ", widths)}");
        }
    }

    /// <summary>Every lamp and pane is a piece of its own, or damage breaks two at once or none. The taxi's sign on the roof is one too.</summary>
    [Fact]
    public void Damage_finds_every_lamp_and_pane()
    {
        string Found(BentCar c) => $"{c.Body.Lamps.Length} lamps, {c.Body.Panes.Length} panes";
        Assert.Equal("""
            carbody 6 lamps, 6 panes
            carbody_boxtruck 14 lamps, 3 panes
            carbody_offroad 8 lamps, 6 panes
            carbody_oldhatch 8 lamps, 6 panes
            carbody_sports 8 lamps, 6 panes
            carbody_storm 12 lamps, 6 panes
            carbody_super 4 lamps, 6 panes
            carbody_van 6 lamps, 4 panes
            taxibody 7 lamps, 6 panes
            truckbody 4 lamps, 4 panes
            """, string.Join("\n", All.OrderBy(c => c.Name, StringComparer.Ordinal).Select(c => $"{c.Name} {Found(c.Car)}")));
    }

    [Fact]
    public void Headlights_tail_lights_and_plates_shine_at_night()
    {
        foreach (var (name, model) in Models)
        {
            // as in NightPaint
            string Sides(byte kind) => string.Join(" ", new[] { -1, 0, 1 }.Where(s => model.Corners.Any(c => c.Shade.A == kind && (s == 0 ? MathF.Abs(c.Position.Y) < .45f : c.Position.Y * s > .45f))));
            Assert.Equal((name, "-1 1", "-1 1"), (name, Sides(200).Replace("0 ", ""), Sides(208).Replace("0 ", "")));
            if (name != "truckbody") Assert.Contains(model.Corners, c => c.Shade.A == 210);                    // its plate is yellow and stays dark
        }
    }

    /// <summary>Some models have amber lamps at one end only, the fastest car has none, and the storm chaser has amber lights on its roof.</summary>
    [Fact]
    public void Every_car_to_drive_blinks_at_its_nose_and_at_its_tail_on_one_side_only()
    {
        foreach (string file in CityFiles.Cars())
        {
            var values = CarValues.Parse(File.ReadAllText(Path.Combine(CityFiles.Root, file)));
            var bent = All.First(c => c.Name == values.Body).Car;
            foreach (int side in new[] { 1, -1 })
            {
                var car = new CarDamage(bent.Body);
                var lit = bent.Signal(null, car, side)!.Corners.Select(c => c.Position).ToArray();
                Assert.All(lit, p => Assert.True(p.Y * side > .15f && MathF.Abs(p.X) > values.Length * .3f && p.Z < values.SideHeight + .2f, $"{file} {side}: {p}"));
                Assert.Contains(lit, p => p.X > 0);
                Assert.Contains(lit, p => p.X < 0);
                // one that is broken stays dark
                foreach (var lamp in bent.Body.Lamps) car.Lamps[lamp.Piece] = 1;
                Assert.Null(bent.Signal(null, car, side));
            }
        }
    }

    /// <summary>They shone on the road however bent the nose was. Each side by itself, and the tail lamps don't count.</summary>
    [Fact]
    public void A_headlamp_with_broken_glass_is_out_and_a_repair_brings_it_back()
    {
        foreach (var (name, bent) in All)
        {
            var b = bent.Body;
            var car = new CarDamage(b);
            Assert.True(bent.HeadlampsOut(car) == 0, name);
            void Break(Func<Flat3, bool> where)
            {
                foreach (var lamp in b.Lamps.Where(l => l.Triangles.All(t => where(b.Rest[b.Corners[t * 3]])))) car.Lamps[lamp.Piece] = 1;
            }
            Break(p => p.X < 0);
            Assert.True(bent.HeadlampsOut(car) == 0, name + ": the tail lamps");
            Break(p => p.X > 0 && p.Y > 0);
            Assert.True(bent.HeadlampsOut(car) == 1, name + ": left");
            Break(p => p.X > 0 && p.Y < 0);
            Assert.True(bent.HeadlampsOut(car) == 3, name + ": both");
            car.Repair(1);
            Assert.True(bent.HeadlampsOut(car) == 0, name + ": repaired");
            Break(p => p.X > 0 && p.Y < 0);
            Assert.True(bent.HeadlampsOut(car) == 2, name + ": right");
            car.Repair(1);
            car.MakeWreck(1, 1);
            Assert.True(bent.HeadlampsOut(car) == 3, name + ": a wreck");
        }
    }

    /// <summary>A real hit on one corner of the nose takes the lamp of that corner, and leaves the other one.</summary>
    [Theory]
    [InlineData(1, 1)]
    [InlineData(-1, 2)]
    public void A_hit_on_a_corner_of_the_nose_puts_out_the_headlamp_there(int side, int lampsOut)
    {
        foreach (string file in CityFiles.Cars())
        {
            var values = CarValues.Parse(File.ReadAllText(Path.Combine(CityFiles.Root, file)));
            var bent = All.First(c => c.Name == values.Body).Car;
            var car = new CarDamage(bent.Body);
            for (int i = 0; i < 6 && bent.HeadlampsOut(car) == 0; i++) car.Take(new(new(values.Length / 2, side * (values.Width / 2 - .3f), .6f), new(-1, 0, 0), 12, .3f));
            Assert.True(bent.HeadlampsOut(car) == lampsOut, $"{file}: {bent.HeadlampsOut(car)}");
        }
    }

    /// <summary>The driven car had no brake lamps on its own screen. Every car to drive has tail lamps that light up, and one that is broken stays dark.</summary>
    [Fact]
    public void Every_car_to_drive_has_brake_lamps_at_its_tail()
    {
        foreach (string file in CityFiles.Cars())
        {
            var values = CarValues.Parse(File.ReadAllText(Path.Combine(CityFiles.Root, file)));
            var bent = All.First(c => c.Name == values.Body).Car;
            var car = new CarDamage(bent.Body);
            var lit = bent.Brakes(null, car)!.Corners.Select(c => c.Position).ToArray();
            Assert.All(lit, p => Assert.True(p.X < -values.Length * .3f, $"{file}: {p}"));
            Assert.Contains(lit, p => p.Y > .15f);
            Assert.Contains(lit, p => p.Y < -.15f);
            foreach (var lamp in bent.Body.Lamps) car.Lamps[lamp.Piece] = 1;
            Assert.Null(bent.Brakes(null, car));
        }
    }

    [Theory]
    [InlineData(-1, 10, false, true)]           // the brake pedal while it rolls ahead
    [InlineData(1, 10, false, false)]
    [InlineData(0, 10, false, false)]
    [InlineData(-1, 0, false, false)]           // it stands, and is about to drive backward
    [InlineData(-1, -5, false, false)]          // backward: no lamp for that
    [InlineData(1, -5, false, true)]            // the way ahead is asked for while it rolls backward
    [InlineData(0, 10, true, true)]             // the hand brake
    [InlineData(0, 0, true, false)]
    public void The_brake_lamps_are_on_while_the_pedal_works_against_the_way_the_car_rolls(float throttle, float speed, bool stop, bool lit) =>
        Assert.Equal(lit, CityGame.Braking(new(throttle, 0, Stop: stop), speed));

    /// <summary>The numbers in Blink.cs are written by hand.</summary>
    [Fact]
    public void The_lit_part_of_a_blinker_lies_on_its_lamp()
    {
        var blinkers = Blink.Models(null!, Folder.Materials).ToArray();
        for (int kind = 0; kind < Traffic.CarKind.All.Length; kind++)
        {
            var (name, bent) = All.First(c => c.Name == Traffic.CarKind.All[kind].Model);
            var b = bent.Body;
            foreach (int side in new[] { 1, -1 })
                foreach (var corner in blinkers[Blink.Of(kind, side)].Corners)
                {
                    var p = corner.Position.ToNumerics();
                    if (corner.Normal.ToVector4().W > .9f) continue;                                          // the one inside the car
                    var on = b.Lamps.Any(l =>
                    {
                        var at = l.Triangles.SelectMany(t => new[] { b.Rest[b.Corners[t * 3]], b.Rest[b.Corners[t * 3 + 1]], b.Rest[b.Corners[t * 3 + 2]] }).ToArray();
                        Flat3 low = at.Aggregate(Flat3.Min), high = at.Aggregate(Flat3.Max);
                        return p.Y > low.Y - .003f && p.Y < high.Y + .003f && p.Z > low.Z - .003f && p.Z < high.Z + .003f && (p.X > 0 ? p.X - high.X : low.X - p.X) is > -.03f and < .008f;
                    });
                    Assert.True(on, $"{name}: {p}");
                }
        }
    }

    /// <summary>The vents of the sports car: one half would stay in the air when the hood opens.</summary>
    [Fact]
    public void What_stands_on_the_hood_moves_with_it_as_a_whole()
    {
        var b = All.First(c => c.Name == "carbody_sports").Car.Body;
        var pieces = Enumerable.Range(0, b.Triangles).GroupBy(t => b.Piece[t]).Where(g => !b.Large.Contains(g.Key) && g.SelectMany(t => Enumerable.Range(t * 3, 3)).All(k => b.Rest[b.Corners[k]] is { X: > 1.2f and < 1.6f, Z: > .6f } p && MathF.Abs(p.Y) < .25f)).ToArray();
        Assert.Equal(3, pieces.Length);
        foreach (var piece in pieces) Assert.All(piece, t => Assert.Equal(Part.Hood, b.PartOf[b.Corners[t * 3]]));
    }

    [Fact]
    public void The_outline_of_a_bent_car_has_no_gaps()
    {
        foreach (var (name, bent) in All)
        {
            var b = bent.Body;
            var car = new CarDamage(b);
            car.Take(new(new(b.Form.Length / 2, .3f, .5f), new(-1, 0, 0), 11, .2f));
            var drawn = bent.Draw(car).Edges.Select(e => (e.A, e.B)).ToHashSet();
            // the roof: smooth, and seen against the sky
            foreach (var eye in new Flat3[] { new(-6, 0, 2.6f), new(-5, 4, 3), new(5, 4, 3), new(0, 7, 2) })
                foreach (var e in b.Edges)
                {
                    if (e.Right < 0 || b.StuffOf[e.Left] != Stuff.Paint || b.StuffOf[e.Right] != Stuff.Paint || b.Rest[e.A].Z < b.Form.Roof - .12f) continue;
                    Flat3 n0 = car.Faces[e.Left], n1 = car.Faces[e.Right], to = eye - car.Now[e.A];
                    if (Flat3.Dot(n0, n1) > .9999f || Flat3.Dot(n0, to) * Flat3.Dot(n1, to) >= 0) continue;
                    int far = Enumerable.Range(e.Right * 3, 3).Select(k => b.Corners[k]).First(k => k != e.A && k != e.B);
                    if (Flat3.Dot(car.Now[far] - car.Now[e.A], n0) > 1e-4f) continue;                       // a dent
                    Assert.True(drawn.Contains((car.Now[e.A], car.Now[e.B])), $"{name} from {eye}: {car.Now[e.A]} to {car.Now[e.B]}");
                }
        }
    }

    /// <summary>Letters and stripes are flat, but the cuts leave slivers in them whose faces look anywhere. Lines along those were black specks on the letters.</summary>
    [Fact]
    public void What_is_painted_on_a_car_gets_no_lines_from_being_cut()
    {
        int painted = 0;
        foreach (var (name, bent) in All)
        {
            var b = bent.Body;
            var car = new CarDamage(b);
            car.Take(new(new(b.Form.Length / 2, 0, .5f), new(-1, 0, 0), 14));
            var drawn = bent.Draw(car).Edges.Select(e => (e.A, e.B)).ToHashSet();
            var cuts = b.Edges.Where(e => e.Line < 0 && e.Right >= 0 && b.Lift[e.Left] > 0 && !car.Touched(e.A) && !car.Touched(e.B)).ToArray();
            painted += cuts.Length;
            int lines = cuts.Count(e => drawn.Contains((car.Now[e.A], car.Now[e.B])));
            Assert.True(lines == 0, $"{name}: {lines} of {cuts.Length} cuts have a line");
        }
        Assert.True(painted > 1000);
    }

    /// <summary>A lamp has sides, by which it stands out. Shards laid out along one of them would be slivers.</summary>
    [Fact]
    public void Shards_of_a_broken_lamp_cover_part_of_its_front()
    {
        foreach (var (name, bent) in All)
        {
            var b = bent.Body;
            var car = new CarDamage(b);
            foreach (float y in new[] { -.5f, .5f }) car.Take(new(new(b.Form.Length / 2, y, .6f), new(-1, 0, 0), 14, .2f));
            var broken = b.Lamps.Where(l => car.Lamps.GetValueOrDefault(l.Piece) >= 1 && l.Triangles.All(t => b.Rest[b.Corners[t * 3]].X > .5f)).ToArray();
            Assert.True(broken.Length > 1, name);
            foreach (var (piece, triangles) in broken)
            {
                float front = triangles.Where(t => b.FaceNormals[t].X > .5f).Sum(t => Area(t, new(0, 0), new(1, 0), new(0, 1)));
                float shards = car.Marks.Where(m => b.Piece[m.Triangle] == piece && m.Tone == Tone.Own && b.FaceNormals[m.Triangle].X > .5f).Sum(m => Area(m.Triangle, m.A, m.B, m.C));
                Assert.True(shards / front is > .15f and < .6f, $"{name}: {shards / front}");
            }

            // a and so on: how far along the first and the second side of the triangle
            float Area(int t, System.Numerics.Vector2 p, System.Numerics.Vector2 q, System.Numerics.Vector2 r)
            {
                Flat3 o = b.Rest[b.Corners[t * 3]], u = b.Rest[b.Corners[t * 3 + 1]] - o, v = b.Rest[b.Corners[t * 3 + 2]] - o;
                Flat3 At(System.Numerics.Vector2 w) => o + u * w.X + v * w.Y;
                return Flat3.Cross(At(q) - At(p), At(r) - At(p)).Length() / 2;
            }
        }
    }
}
