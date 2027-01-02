using System.Collections.Concurrent;
using System.Numerics;
using CarPhysics;
using CityCelTest;
using CityGen;
using Xunit;
using Xunit.Abstractions;

/// <summary>The driving camera beside buildings: a car stood with its tail at a shop, and the eye was behind the shop's wall.</summary>
public class CameraOrbitTests(ITestOutputHelper output)
{
    // one with straight streets and one with turned buildings
    static readonly Lazy<((World World, Plot[] Walls)[] Towns, CarValues[] Cars)> Real = new(() =>
    {
        CityFiles.FindRoot();
        Catalog.Use(BuildingType.Load(CityFiles.Buildings));
        return (new[] { "tiny_town", "bent_town" }.Select(n => RegionBuilder.Build(RegionPlan.Parse(File.ReadAllText(Path.Combine(CityFiles.Root, "Tests", n + ".txt"))))).Select(r =>
            (new World(r), r.All.SelectMany(l => l.Pieces).Where(p => Catalog.IsBuilding(p.Name)).SelectMany(p => Catalog.Hiding(p.Name).Select(p.ToPlot)).ToArray())).ToArray(),
            new[] { "kei", "van" }.Select(n => CarValues.Parse(File.ReadAllText(Path.Combine(CityFiles.Root, "cars", n + ".txt")))).ToArray());
    });
    const float Frame = 1 / 60f, Aspect = 16 / 9f;

    static Vector2 Way(float angle) => new(MathF.Cos(angle), MathF.Sin(angle));

    static (Vector3 Eye, Vector3 Target, float Lens, float Z) Look(World world, CameraOrbit orbit, Vector2 at, float heading, float swing, CarValues car, float seconds, Vector2 velocity = default)
    {
        var back = -Way(heading + swing);
        float aside = CameraSwing.AsideAt(swing);
        orbit.Turn(world, at, velocity, back, car, seconds, aside);
        float z = world.StreetAt(at);
        var (eye, moved) = world.Eye(at, z, heading, back, car.CameraDistance, car.CameraHeight, 0, orbit.Angle, orbit.Below, orbit.Late, aside);
        var (target, lens) = CameraAim.At(eye, new(at - back * (car.CameraDistance / 2), z + car.CameraHeight * .46f), moved, new(at, z), heading, car.Length, car.Width, car.RoofHeight, Aspect,
            aside, new(at + back * car.CameraDistance, z + car.CameraHeight));
        return (eye, target, lens, z);
    }

    static IEnumerable<Vector3> Corners(Vector2 at, float z, float heading, CarValues car)
    {
        Vector2 along = Way(heading) * (car.Length / 2), side = Way(heading + MathF.PI / 2) * (car.Width / 2);
        for (int i = 0; i < 8; i++) yield return new(at + along * (i % 2 * 2 - 1) + side * (i / 2 % 2 * 2 - 1), z + i / 4 * car.RoofHeight);
    }

    /// <summary>Where a car touches a building from outside: at each side of each, near both ends and in the middle.</summary>
    static IEnumerable<(Vector2 At, float Out)> Touching(Plot wall, float heading, CarValues car)
    {
        var b = wall.Box;
        foreach (var (x, y, nx, ny, half) in new[] { (b.X0, (b.Y0 + b.Y1) / 2, -1, 0, (b.Y1 - b.Y0) / 2), (b.X1, (b.Y0 + b.Y1) / 2, 1, 0, (b.Y1 - b.Y0) / 2), ((b.X0 + b.X1) / 2, b.Y0, 0, -1, (b.X1 - b.X0) / 2), ((b.X0 + b.X1) / 2, b.Y1, 0, 1, (b.X1 - b.X0) / 2) })
            foreach (double part in new[] { -.9, 0, .9 })
            {
                float turned = (float)Math.Atan2(nx * wall.Sin + ny * wall.Cos, nx * wall.Cos - ny * wall.Sin);
                double far = .03 + (Math.Abs(MathF.Cos(heading - turned)) * car.Length + Math.Abs(MathF.Sin(heading - turned)) * car.Width) / 2;
                var (px, py) = wall.ToLand(x + nx * far - ny * half * part, y + ny * far + nx * half * part);
                yield return (new((float)px, (float)py), turned);
            }
    }

    static float Headroom(World world, Vector2 at)
    {
        var near = new List<(Plot, float)>();
        world.Around(at, World.NearEaves, near);
        return world.Headroom(at, near);
    }

    static bool Stands(World world, Vector2 at, float heading, CarValues car)
    {
        var c = Corners(at, 0, heading, car).Take(4).Select(p => new Vector2(p.X, p.Y)).ToArray();
        return world.Clear(at, 1) > .5f && new[] { (0, 1), (1, 3), (3, 2), (2, 0) }.All(e => world.Sees(c[e.Item1], c[e.Item2])) && c.All(p => world.Clear(p, 1) > 0);
    }

    [Fact]
    public void A_car_at_any_wall_is_seen_and_the_eye_is_outside()
    {
        var wrong = new ConcurrentBag<string>();
        int n = 0, close = 0;
        foreach (var (world, walls) in Real.Value.Towns)
            Parallel.ForEach(walls.Where((_, i) => i % 3 == 0), wall =>
            {
                foreach (var car in Real.Value.Cars)
                    for (int t = 0; t < 24; t++)
                    {
                        float heading = t * MathF.Tau / 24 + .02f;
                        foreach (var (at, _) in Touching(wall, heading, car))
                        {
                            if (!Stands(world, at, heading, car)) continue;
                            foreach (float swing in new[] { 0, MathF.PI / 2, MathF.PI, -MathF.PI / 2 })
                            {
                                var (eye, target, lens, z) = Look(world, new(), at, heading, swing, car, float.PositiveInfinity);
                                string where = $"at {at}, turned {t * 15}, looking {swing:0.0}, camera {car.CameraHeight}: eye {eye - new Vector3(at, z)}";
                                Vector2 flat = new(eye.X, eye.Y);
                                float aside = CameraSwing.AsideAt(swing);          // to a side the eye comes closer and looks along the road, see SideLookTests
                                Interlocked.Increment(ref n);
                                if (Vector2.Distance(flat, at) < .79f && aside == 0) { Interlocked.Increment(ref close); wrong.Add("too close " + where); }
                                if (world.Clear(flat, 1) < .44f) wrong.Add("in the wall " + where);
                                if (world.Clear(flat, 3) < 1.6f && eye.Z - z > Headroom(world, flat) + .01f) wrong.Add("in the eaves " + where);
                                if (!world.Sees(flat, at)) wrong.Add("hidden " + where);
                                var way = Vector3.Normalize(target - eye);
                                var right = Vector3.Normalize(Vector3.Cross(way, Vector3.UnitZ));
                                var up = Vector3.Cross(right, way);
                                float fills = Corners(at, z, heading, car).Max(p => (p - eye) is var d && Vector3.Dot(d, way) is > .1f and var deep ? Math.Max(MathF.Abs(Vector3.Dot(d, right)), MathF.Abs(Vector3.Dot(d, up)) * Aspect) / deep / lens : 99);
                                // where nothing is in the way the picture is as it always was
                                if (fills > 1.17f && aside == 0) wrong.Add($"reaches to {fills:0.00} of the picture " + where);
                            }
                        }
                    }
            });
        output.WriteLine($"{n} views, {close} close, {wrong.Count} wrong");
        foreach (var g in wrong.GroupBy(w => w.Split(" at ")[0].Split(" to ")[0])) output.WriteLine($"{g.Count()} {g.Key}: {g.First()}");
        Assert.True(n > 5000, $"{n}");
        Assert.True(wrong.IsEmpty, $"{wrong.Count} of {n}\n" + string.Join("\n", wrong.Order().Take(12)));
    }

    /// <summary>The most that the eye moves in a frame, beyond moving with the car.</summary>
    static (float Most, string At, int In) Jerk(World world, CarValues car, string name, IEnumerable<(Vector2 At, float Heading)> drive)
    {
        var orbit = new CameraOrbit();
        (float, string) worst = (0, "");
        int inside = 0;
        var before = Vector2.Zero;
        Vector3? last = null;
        float seconds = float.PositiveInfinity;
        foreach (var (at, heading) in drive)
        {
            var look = Look(world, orbit, at, heading, 0, car, seconds, (at - before) / seconds);
            before = at;
            var now = look.Eye - new Vector3(at, look.Z);
            if (world.Clear(new(look.Eye.X, look.Eye.Y), 1) <= 0) inside++;
            seconds = Frame;
            if (last is { } l && Vector3.Distance(now, l) is var d && d > worst.Item1) worst = (d, $"{d:0.00} m {name} at {at}, heading {heading:0.00}, eye {l} to {now}, around {orbit.Angle:0.00}");
            last = now;
        }
        return (worst.Item1, worst.Item2, inside);
    }

    [Fact]
    public void Beside_walls_the_eye_does_not_jump()
    {
        var all = new ConcurrentBag<(string Kind, float Most, string At, int In)>();
        foreach (var (world, walls) in Real.Value.Towns)
            Parallel.ForEach(walls.Where((_, i) => i % 20 == 0), wall =>
            {
                foreach (var car in Real.Value.Cars)
                {
                    foreach (var (middle, facing) in Touching(wall, 0, car))
                    {
                        Vector2 away = Way(facing), along = Way(facing + MathF.PI / 2);
                        float side = car.Width / 2 + .3f, tail = car.Length / 2 + .05f;
                        var foot = middle - away * world.Clear(middle, 9);
                        if (!Stands(world, foot + away * tail, facing, car) || !Stands(world, foot + away * (tail + 6), facing, car)) continue;
                        // the stretch of a drive around its middle on which the car hits nothing
                        IEnumerable<(Vector2, float)> Free(IEnumerable<(Vector2 At, float Heading)> drive)
                        {
                            var all = drive.ToArray();
                            int half = all.Length / 2;
                            var before = all.Take(half).Reverse().TakeWhile(d => Stands(world, d.At, d.Heading, car)).Reverse();
                            return before.Concat(all.Skip(half).TakeWhile(d => Stands(world, d.At, d.Heading, car)));
                        }
                        void Add(string kind, IEnumerable<(Vector2, float)> drive) { var (m, at, inside) = Jerk(world, car, kind, drive); all.Add((kind, m, at, inside)); }
                        // 40 km/h along it and past its corners, swaying a little
                        Add("along", Free(Enumerable.Range(-130, 260).Select(i => (foot + away * (side + .3f) + along * (i * 11 * Frame), facing + MathF.PI / 2 + .1f * MathF.Sin(i * .05f)))));
                        // from its tail at the wall away, and back to it
                        Add("away", Enumerable.Range(0, 240).Select(i => (foot + away * (tail + 3 - 3 * MathF.Cos(i * MathF.Tau / 240)), facing + .05f)));
                        // turning on the spot, 120 degrees per second
                        Add("turning", Enumerable.Range(0, 180).Select(i => (foot + away * (car.Length / 2 + .2f), facing + i * MathF.Tau / 180)));
                    }
                }
            });
        foreach (var g in all.GroupBy(a => a.Kind)) output.WriteLine($"{g.Key}: {g.Count()} drives, over .5 m {g.Count(a => a.Most > .5f)}, in a wall in {g.Count(a => a.In > 0)}, at most {g.Max(a => a.In)} frames, worst {g.MaxBy(a => a.Most).At}");
        Assert.True(all.Count > 200, $"{all.Count}");
        // it was up to 6 m at every corner
        Assert.True(all.All(a => a.Most < .9f), string.Join("\n", all.Where(a => a.Most >= .9f).Take(12).Select(a => a.At)));
        // only a spin on the spot takes it through the corner of a wall, for a tenth of a second
        Assert.All(all, a => Assert.True(a.In <= (a.Kind == "turning" ? 7 : 2), $"{a.In} frames in a wall, {a.Kind}, {a.At}"));
    }

    /// <summary>With the tail straight at a wall: turned only where eaves keep the eye low, and soon behind the car again when it drives away.</summary>
    [Fact]
    public void Driving_away_from_a_wall_the_view_turns_straight_back()
    {
        var (world, _) = Real.Value.Towns[0];
        var seen = new HashSet<string>();
        foreach (var piece in RegionBuilder.Build(RegionPlan.Parse(File.ReadAllText(Path.Combine(CityFiles.Root, "Tests", "tiny_town.txt")))).All.SelectMany(l => l.Pieces).Where(p => Catalog.IsBuilding(p.Name)))
            foreach (var car in Real.Value.Cars)
            {
                var wall = piece.ToPlot(Catalog.Hiding(piece.Name)[0]);
                double eaves = Catalog.Eaves(piece.Name);
                foreach (var (at, facing) in Touching(wall, 0, car).Where((_, i) => i % 3 == 1))
                {
                    var away = Way(facing);
                    var start = at - away * (world.Clear(at, 9) - car.Length / 2 - .03f);
                    if (!Enumerable.Range(0, 10).All(i => Stands(world, start + away * i, facing, car)) || !seen.Add($"{Catalog.Kind(piece.Name)} {car.CameraHeight}")) continue;
                    var orbit = new CameraOrbit();
                    Look(world, orbit, start, facing, 0, car, float.PositiveInfinity);
                    float first = orbit.Angle, before = first, back = -1;
                    for (int i = 1; i <= 180; i++)
                    {
                        // 3 m/s2
                        float t = i * Frame;
                        Look(world, orbit, start + away * (1.5f * t * t), facing, 0, car, Frame, away * (3 * t));
                        Assert.True(MathF.Abs(orbit.Angle) <= MathF.Abs(before) + .001f || MathF.Abs(orbit.Angle) < .035f, $"{piece.Name}: turns on from {before} to {orbit.Angle} after {t:0.00} s");
                        Assert.True(orbit.Angle * MathF.Sign(first) > -.035f, $"{piece.Name}: swings across to {orbit.Angle}");
                        before = orbit.Angle;
                        if (back < 0 && MathF.Abs(before) < .09f) back = t;
                    }
                    output.WriteLine($"{piece.Name}, eaves {eaves}, camera {car.CameraHeight}: turned {first * 180 / MathF.PI:0}, behind the car after {back:0.00} s");
                    Assert.InRange(MathF.Abs(first) * 180 / MathF.PI, 0, eaves > 4.5 ? 0 : 60);
                    Assert.InRange(back, 0, 1.5f);
                }
            }
        Assert.True(seen.Count >= 6, string.Join(", ", seen));
    }

    /// <summary>What a building says of its eaves is so in its model. Lower ones than those of a small house are signs and the like.</summary>
    [Fact]
    public void No_eaves_are_lower_than_a_building_says()
    {
        CityFiles.FindRoot();
        Catalog.Use(BuildingType.Load(CityFiles.Buildings));
        var palette = new Palette(CityFiles.Materials);
        var low = new List<string>();
        int n = 0;
        foreach (var file in Directory.GetFiles(Path.Combine(CityFiles.Root, "Content", "Models", "City"), "*.mesh"))
        {
            var name = Path.GetFileNameWithoutExtension(file);
            if (!Catalog.IsBuilding(name) || Catalog.Eaves(name) <= Catalog.LowEaves) continue;
            n++;
            var model = new CelModel(null, file, palette);
            var walls = Catalog.Hiding(name);
            foreach (var b in walls)
                foreach (double d in new[] { .45, .8, 1.2, 1.6 })
                    for (int i = 0; i <= 12; i++)
                        foreach (var (x, y) in new[] { (b.X0 + (b.X1 - b.X0) * i / 12, b.Y0 - d), (b.X0 + (b.X1 - b.X0) * i / 12, b.Y1 + d), (b.X0 - d, b.Y0 + (b.Y1 - b.Y0) * i / 12), (b.X1 + d, b.Y0 + (b.Y1 - b.Y0) * i / 12) })
                        {
                            if (walls.Any(q => q.Contains(x, y))) continue;
                            float z = 1.2f + model.Hit(new((float)x + .003f, (float)y + .003f, 1.2f), Microsoft.Xna.Framework.Vector3.UnitZ, 0, model.Triangles * 3);
                            if (z < Catalog.Eaves(name) - .15) low.Add($"{name}: {z:0.0} m at {x:0.0} {y:0.0}, not {Catalog.Eaves(name)}");
                        }
        }
        output.WriteLine($"{n} models");
        Assert.True(n > 15);
        Assert.True(low.Count == 0, string.Join("\n", low.DistinctBy(l => l.Split(':')[0])));
    }
}
