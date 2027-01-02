using System.Collections.Concurrent;
using System.Numerics;
using CarPhysics;
using CityCli.Tests;
using CityCelTest;
using CityGen;
using Xunit;
using Xunit.Abstractions;

/// <summary>The driving camera in tunnels and beside steep slopes: a player's car stood across a tunnel, and the eye jumped onto the mountain.</summary>
public class CameraEyeTests(ITestOutputHelper output)
{
    static readonly Lazy<(Region Region, World World, CarValues[] Cars)> Real = new(() =>
    {
        CityFiles.FindRoot();
        var (playground, country) = (new Playground(Playground.InCity), new Countryside(Countryside.InCity));
        var region = CityFiles.Read(CityFiles.CityTexts(), playground, country);
        // the shortest and the tallest car
        return (region, new World(region, playground, country), new[] { "kei", "van" }.Select(n => CarValues.Parse(File.ReadAllText(Path.Combine(CityFiles.Root, "cars", n + ".txt")))).ToArray());
    });
    const float Aspect = 16 / 9f, Frame = 1 / 60f;

    readonly record struct View(Vector3 Car, float Heading, Vector3 Eye, Vector3 Target, float Lens, float Moved);

    /// <summary>What the game shows for a car that stands on the road there. turn: its heading from the road's. swing: of the arrow keys. All of it counts from the road's place at s.</summary>
    static (View View, World Near, Vector2 Origin) Look(Freeway f, double s, double off, float turn, float swing, CarValues car, Vector2? from = null)
    {
        var (x, y) = f.Line.At(s, off);
        var origin = from ?? new((float)Math.Round(x), (float)Math.Round(y));
        var near = (World)Real.Value.World.From(origin);
        var (z, climbs) = f.Over!.At(s);
        float heading = (float)(f.Line.Degrees(s) * Math.PI / 180) + turn, yaw = heading + swing, slope = (float)climbs * MathF.Cos(turn + swing);
        Vector2 at = new((float)(x - origin.X), (float)(y - origin.Y)), back = new(-MathF.Cos(yaw), -MathF.Sin(yaw));
        var (eye, moved) = near.Eye(at, (float)z, heading, back, car.CameraDistance, car.CameraHeight, slope);
        var stands = new Vector3(at, (float)z);
        var (target, lens) = CameraAim.At(eye, new(at - back * (car.CameraDistance / 2), (float)z + car.CameraHeight * .46f + slope * car.CameraDistance / 2), moved, stands, heading, car.Length, car.Width, car.RoofHeight, Aspect);
        return (new(stands, heading, eye, target, lens, moved), near, origin);
    }

    /// <summary>How far a car can stand from the middle of a tunnel, turned like this.</summary>
    static double Room(Freeway f, double s, float turn, CarValues car) => f.RailAt(s) - .1 - (Math.Abs(MathF.Sin(turn)) * car.Length + Math.Abs(MathF.Cos(turn)) * car.Width) / 2;

    static IEnumerable<(Freeway Road, double S, int Way)> Mouths => Real.Value.Region.Freeways.SelectMany(f => f.Over!.Portals.Select(p => (f, p.S, p.Ahead ? 1 : -1)));

    /// <summary>How far a point is out of the shell that LandMesh draws, or into the wall around the mouth. Less than 0 is inside.</summary>
    static double Out(Freeway f, double s0, int way, Vector3 p, Vector2 origin)
    {
        Assert.True(f.Line.Locate((double)p.X + origin.X, (double)p.Y + origin.Y, out double s, out double off));
        double deep = (s - s0) * way, inside = f.RailAt(s) + .05 - Math.Abs(off), z = p.Z - f.Z(s);
        if (deep < -LandWays.PortalBefore) return -1;
        double ceiling = inside < 1.6 ? 3.6 + Math.Max(inside, 0) * 1.125 : Math.Min(5.4 + (inside - 1.6) * .5, 6.4);
        return Math.Max(Math.Max(-inside, z - ceiling), -z);
    }

    /// <summary>The share of the picture that the car's box reaches to: 1 is the edge.</summary>
    static float Fills(View v, CarValues car)
    {
        var way = Vector3.Normalize(v.Target - v.Eye);
        var right = Vector3.Normalize(Vector3.Cross(way, Vector3.UnitZ));
        var up = Vector3.Cross(right, way);
        var (sin, cos) = MathF.SinCos(v.Heading);
        float worst = 0;
        foreach (float a in new[] { -.5f, .5f })
            foreach (float b in new[] { -.5f, .5f })
                foreach (float h in new[] { 0, car.RoofHeight })
                {
                    var p = v.Car + new Vector3(cos * a * car.Length - sin * b * car.Width, sin * a * car.Length + cos * b * car.Width, h) - v.Eye;
                    float deep = Vector3.Dot(p, way);
                    if (deep < .1f) return 99;
                    worst = Math.Max(worst, Math.Max(MathF.Abs(Vector3.Dot(p, right)), MathF.Abs(Vector3.Dot(p, up)) * Aspect) / deep / v.Lens);
                }
        return worst;
    }

    [Fact]
    public void InEveryTunnelTheEyeStaysInsideAndSeesTheWholeCar()
    {
        var wrong = new ConcurrentBag<string>();
        double most = -9; float full = 0; int n = 0;
        Assert.True(Mouths.Count() >= 8);
        foreach (var (f, s0, way) in Mouths)
            Parallel.ForEach(new double[] { -10, -6, -4, -2.5, -2, -1, 0, 1, 3, 6, 12, 150 }, deep =>
            {
                foreach (var car in Real.Value.Cars)
                    for (int t = 0; t < 24; t++)
                        foreach (double side in new[] { -1, -.5, 0, .5, 1 })
                            for (int k = 0; k < 24; k++)
                            {
                                float turn = t * MathF.Tau / 24, swing = k * MathF.Tau / 24;
                                double s = s0 + way * deep, off = side * Room(f, s, turn, car);
                                var (v, _, origin) = Look(f, s, off, turn, swing, car);
                                string where = $"{f.Plan.Name} mouth {s0:0}, {deep} m in, {off:0.0} m aside, turned {t * 15}, looking {k * 15}, camera {car.CameraHeight}";
                                // the eye with the plane before it, and the way from it to the car's roof
                                double o = Out(f, s0, way, v.Eye, origin) + .3;
                                for (int i = 1; i <= 10; i++) o = Math.Max(o, Out(f, s0, way, Vector3.Lerp(v.Eye, v.Car + new Vector3(0, 0, 1.2f), i / 10f), origin));
                                lock (output) most = Math.Max(most, o);
                                if (o > 0) wrong.Add($"{o:0.00} m out: {where}");
                                if (k % 3 != 0) continue;                             // on its way between two arrow keys
                                float fills = Fills(v, car);
                                // where nothing is in the way the picture is as it always was
                                if (fills > (v.Moved > 1 ? 1 : 1.17f)) wrong.Add($"the car reaches to {fills:0.00} of the picture: {where}");
                                lock (output) { full = Math.Max(full, fills); n++; }
                            }
            });
        output.WriteLine($"{n} views, closest to the shell {most:0.00}, car fills up to {full:0.00}");
        Assert.True(wrong.IsEmpty, $"{wrong.Count}\n" + string.Join("\n", wrong.OrderDescending().Take(12)));
    }

    /// <summary>The largest change from one frame to the next, of what the eye does beyond moving with the car.</summary>
    static (float Up, float Aside, float Lens, string At) Jerk(IEnumerable<(View View, string At)> drive)
    {
        (float Up, float Aside, float Lens, string At) worst = (0, 0, 0, "");
        View? last = null;
        foreach (var (v, at) in drive)
        {
            if (last is { } l)
            {
                var d = v.Eye - v.Car - (l.Eye - l.Car);
                float up = MathF.Abs(d.Z), aside = new Vector2(d.X, d.Y).Length();
                worst = (Math.Max(worst.Up, up), Math.Max(worst.Aside, aside), Math.Max(worst.Lens, MathF.Abs(v.Lens - l.Lens)), up > worst.Up || aside > worst.Aside ? $"{at} up {up:0.00} aside {aside:0.00}" : worst.At);
            }
            last = v;
        }
        return worst;
    }

    [Fact]
    public void TheEyeDoesNotJumpInTunnels()
    {
        var all = new ConcurrentBag<(float Up, float Aside, float Lens, string At)>();
        Parallel.ForEach(Mouths.SelectMany(m => Real.Value.Cars.Select(c => (m.Road, m.S, m.Way, Car: c))), m =>
        {
            var (f, s0, way, car) = m;
            string name = $"{f.Plan.Name} mouth {s0:0}, camera {car.CameraHeight}";
            // through the mouth at 120 km/h, straight and in a slide, looking to every side
            const float fast = 120 / 3.6f * Frame;
            foreach (float turn in new[] { 0, .5f, -.5f, MathF.PI })
                foreach (float swing in new[] { 0, MathF.PI / 2, -MathF.PI / 2, MathF.PI })
                    foreach (double side in new[] { -.9, 0, .9 })
                        all.Add(Jerk(Enumerable.Range(0, (int)(45 / fast)).Select(i =>
                        {
                            double s = s0 + way * (i * fast - 25);
                            return (Look(f, s, side * Room(f, s0, turn, car), turn, swing, car).View, $"through {name}, side {side}, turned {turn:0.0}, looking {swing:0.0}, {i * fast - 25:0.0} m in,");
                        })));
            // turning on the spot, 120 degrees per second
            foreach (double deep in new[] { -6, -3, -1, 3, 60.0 })
                foreach (double side in new[] { -1, 0, 1.0 })
                    all.Add(Jerk(Enumerable.Range(0, 180).Select(i =>
                    {
                        float turn = i * MathF.Tau / 180;
                        double s = s0 + way * deep;
                        return (Look(f, s, side * Room(f, s, MathF.PI / 2, car), turn, 0, car).View, $"turning at {name}, side {side}, {deep} m in, turned {i * 2},");
                    })));
        });
        Smooth(all);
    }

    void Smooth(IReadOnlyCollection<(float Up, float Aside, float Lens, string At)> all)
    {
        foreach (var w in new[] { all.MaxBy(w => w.Up), all.MaxBy(w => w.Aside), all.MaxBy(w => w.Lens) }) output.WriteLine(w.ToString());
        // at 120 km/h the car itself moves .56 m per frame
        Assert.All(all, w => Assert.True(w.Up < .45f && w.Aside < .85f && w.Lens < .3f, w.ToString()));
    }

    /// <summary>Beside the roads over the land, in cuts, on slopes and on bridges.</summary>
    [Fact]
    public void TheEyeDoesNotClimbTheSlopeBesideARoad()
    {
        var wrong = new ConcurrentBag<string>();
        var all = new ConcurrentBag<(float Up, float Aside, float Lens, string At)>();
        int steep = 0;
        Parallel.ForEach(Real.Value.Region.Freeways.SelectMany(f => Enumerable.Range(1, (int)(f.Line.Length / 150) - 1).Select(i => (Road: f, S: i * 150.0))), at =>
        {
            var (f, s) = at;
            if (f.Over!.Kind(s) == "tunnel") return;
            foreach (var car in Real.Value.Cars)
                foreach (int side in new[] { -1, 1 })
                {
                    string where = $"{f.Plan.Name} at {s:0}, side {side}, camera {car.CameraHeight}";
                    double off = side * (f.HalfAt(s) - 1.2);
                    var (_, near, origin) = Look(f, s, off, 0, 0, car);
                    var (hx, hy) = f.Line.At(s, side * (f.HalfAt(s) + 6));
                    if (near.GroundAt(new Vector2((float)(hx - origin.X), (float)(hy - origin.Y))).Height > f.Z(s) + 5) Interlocked.Increment(ref steep);
                    all.Add(Jerk(Enumerable.Range(0, 180).Select(i =>
                    {
                        float turn = i * MathF.Tau / 180;
                        var v = Look(f, s, off, turn, 0, car).View;
                        float up = v.Eye.Z - v.Car.Z, most = car.CameraHeight + 1.2f + 1.5f + (float)Math.Abs(f.Over.At(s).Slope) * car.CameraDistance;
                        if (up > most) wrong.Add($"{up:0.0} m up: {where}, turned {i * 2}");
                        for (int k = 1; k < 10; k++)
                        {
                            var p = Vector3.Lerp(v.Eye, v.Car + new Vector3(0, 0, 1.2f), k / 10f);
                            if (near.GroundAt(new Vector2(p.X, p.Y), p.Z + 1).Height is var g && g > p.Z) wrong.Add($"the ground is {g - p.Z:0.0} m above the way to the car: {where}, turned {i * 2}");
                        }
                        return (v, $"turning at {where}, turned {i * 2},");
                    })));
                }
        });
        output.WriteLine($"{steep} places under a steep slope");
        Assert.True(steep > 20, $"{steep}");
        Assert.True(wrong.IsEmpty, $"{wrong.Count}\n" + string.Join("\n", wrong.OrderDescending().Take(12)));
        Smooth(all);
    }

    /// <summary>In a tunnel an arrow key still turns the picture to its side.</summary>
    [Fact]
    public void InATunnelAnArrowKeyTurnsThePicture()
    {
        foreach (var (f, s0, way) in Mouths)
            foreach (var car in Real.Value.Cars)
                foreach (double side in new[] { -.9, 0, .9 })
                    foreach (int left in new[] { -1, 1 })
                    {
                        var v = Look(f, s0 + way * 60, side * Room(f, s0 + way * 60, 0, car), 0, left * MathF.PI / 2, car).View;
                        var to = v.Target - v.Eye;
                        float turned = left * MathF.IEEERemainder(MathF.Atan2(to.Y, to.X) - v.Heading, MathF.Tau) * 180 / MathF.PI;
                        output.WriteLine($"{f.Plan.Name} {side} {left} {car.CameraHeight}: {turned:0}");
                        Assert.InRange(turned, 25, 100);
                    }
    }

    /// <summary>A flight among the towers of Shinto and two over mountains, at the heights and speeds of a recording in which the camera jumped by up to 4.4 m in a frame, and the same with turns and while looking to a side.</summary>
    [Theory]
    [InlineData("towers", 1600, 2142, 67, 590, 2227, 84, 66)]
    [InlineData("low over the roofs", 1600, 2142, 20, 590, 2227, 20, 50)]
    [InlineData("mountains", 4424, 4596, 286, 4145, 4694, 317, 35)]
    [InlineData("along the slope", 4424, 4596, 0, 4145, 4694, 0, 40)]                        // 0: 8 m over the ground
    public void The_camera_behind_the_plane_never_jumps(string name, float x0, float y0, float z0, float x1, float y1, float z1, float speed)
    {
        const float distance = 13.5f, up = 3.4f;
        Vector2 origin = new((x0 + x1) / 2, (y0 + y1) / 2), from = new Vector2(x0, y0) - origin, to = new Vector2(x1, y1) - origin;
        var near = (World)Real.Value.World.From(origin);
        int frames = (int)(Vector2.Distance(from, to) / speed / Frame);
        foreach (float wave in new[] { 0, 25f })
            foreach (float swing in new[] { 0, MathF.PI / 2, -MathF.PI / 2, MathF.PI })
            {
                var camera = new PlaneCamera();
                float most = 0, low = 99;
                string held = "";
                Vector3? was = null, old = null;
                var way = Vector2.Normalize(to - from);
                float last = float.NaN;
                Vector2 before = from;
                for (int i = 1; i < frames; i++)
                {
                    float t = (float)i / frames;
                    var at = Vector2.Lerp(from, to, t) + new Vector2(-way.Y, way.X) * (wave * MathF.Sin(i * Frame * 1.2f));
                    // over the ground ahead as a player would fly it
                    float z = z0 > 0 ? z0 + (z1 - z0) * t : Enumerable.Range(-8, 17).Average(k => near.GroundAt(at + way * k * 8, 9999).Height) + 8;
                    if (float.IsNaN(last)) last = z;
                    var v = new Vector3((at - before) / Frame, (z - last) / Frame);
                    float yaw = MathF.Atan2(v.Y, v.X) + swing, slope = Math.Clamp(v.Z / Math.Max(new Vector2(v.X, v.Y).Length(), 5), -.5f, .5f) * MathF.Cos(swing);
                    (before, last) = (at, z);
                    Vector2 back = new(-MathF.Cos(yaw), -MathF.Sin(yaw));
                    camera.Turn(near, at, z, v, back, distance, up, slope, was == null ? float.PositiveInfinity : Frame);
                    var eye = camera.Eye(at, z, back, distance, up, slope).Eye;
                    var seen = eye - new Vector3(at, z);
                    if (was is { } w)
                    {
                        // what its own turning and climbing move the eye by is no jump
                        float own = Vector3.Distance(new(back * distance, -slope * distance), old!.Value);
                        if (Vector3.Distance(seen, w) - own is var step && step > most) (most, held) = (step, $"{camera.Held} at {at + origin} {z:F0}");
                    }
                    (was, old) = (seen, new(back * distance, -slope * distance));
                    low = Math.Min(low, eye.Z - near.GroundAt(new(eye.X, eye.Y), eye.Z + 3).Height);
                }
                output.WriteLine($"{name}, wave {wave}, looking {swing:F1}: most {most * 100:F0} cm, {held} share {camera.Share:F2}; {low:F1} m over the ground");
                Assert.InRange(most, 0, .25f);
                Assert.InRange(low, .3f, 999);
            }
    }
}
