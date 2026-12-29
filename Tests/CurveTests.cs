using System.Numerics;
using CarPhysics;
using CityCelTest;
using CityGen;
using Xunit;
using Xunit.Abstractions;

/// <summary>
/// The curved shapes of the playground are made of short pieces. The car drives over them as over the exact curve, which is a formula here,
/// and not as over stairs.
/// </summary>
public class CurveTests(ITestOutputHelper output)
{
    static readonly CarValues Kei = CarValues.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "cars", "kei.txt")));
    static readonly Handling Rules = Handling.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "handling.txt")));
    static readonly Playground Place = new(Vector2.Zero);
    static readonly World Ground = new(Place.AddTo(new Region { Plan = new RegionPlan(), Land = new Layout { Bounds = default } }), Place);

    /// <summary>The playground with one shape as its formula, which is null beside it.</summary>
    sealed class Exact(IWorld ground, Func<Vector2, float?> high) : IWorld
    {
        public Vector2 PushOut(Vector2 c, float r) => ground.PushOut(c, r);
        public Vector2 PushOut(Vector2 c, float r, float height) => ground.PushOut(c, r, height);
        public (float, Surface) GroundAt(Vector2 p) => ground.GroundAt(p);
        public GroundPoint GroundAt(Vector2 p, float below)
        {
            if (high(p) is not { } z || z > below) return ground.GroundAt(p, below);
            const float e = .005f;
            float Slope(Vector2 by) => ((high(p + by) ?? z) - (high(p - by) ?? z)) / ((high(p + by) != null ? e : 0) + (high(p - by) != null ? e : 0));
            return new(z, Surface.Road, new(Slope(new(e, 0)), Slope(new(0, e))));
        }
    }

    /// <summary>One turn of a road that climbs, in pieces like the ones of the playground, on level ground.</summary>
    sealed class Spiral : IWorld
    {
        const float Inner = 7.5f, Outer = 14.5f, Top = 6.8f;
        readonly Terrain _terrain = new();
        public Spiral()
        {
            const int parts = 144;
            Vector3 At(float r, int i) => new(r * MathF.Cos(i * MathF.Tau / parts), r * MathF.Sin(i * MathF.Tau / parts), Climbed((float)i / parts));
            for (int i = 0; i < parts; i++) _terrain.Surface(At(Outer, i), At(Outer, i + 1), At(Inner, i + 1), At(Inner, i));
        }
        static float Climbed(float part) => Top * part * part * (3 - 2 * part);
        public static float? High(Vector2 p) =>
            p.Length() is < Inner or > Outer ? null : Climbed((MathF.Atan2(p.Y, p.X) + MathF.Tau) % MathF.Tau / MathF.Tau);
        public Vector2 PushOut(Vector2 c, float r) => Vector2.Zero;
        public (float, Surface) GroundAt(Vector2 p) => (0, Surface.Road);
        public GroundPoint GroundAt(Vector2 p, float below) => _terrain.Under(p, below) is { } t ? new(t.Height, Surface.Road, t.Slope) : new(0, Surface.Road);
    }

    static Func<Vector2, float?> Bank(Vector2 middle, float radius, float width, float degrees) => p =>
    {
        var d = p - middle;
        float off = d.Length() - (radius - width / 2), i = (MathF.Atan2(d.Y, d.X) * 180 / MathF.PI + 90) / 2.5f;
        if (off < 0 || off > width || i < 0 || i > 72) return null;
        float ease = Math.Min(Math.Min(i, 72 - i) / 18, 1);
        return off * MathF.Tan(degrees * MathF.PI / 180) * ease * ease * (3 - 2 * ease);
    };
    static Func<Vector2, float?> Wave(Vector2 foot, float width, float length, Func<float, float> high) =>
        p => p.X < foot.X || p.X > foot.X + length || MathF.Abs(p.Y - foot.Y) > width / 2 ? null : high(p.X - foot.X);

    static readonly Dictionary<string, Func<Vector2, float?>> Shapes = new()
    {
        ["bank"] = Bank(new(120, 30), 30, 10, 18),
        ["steep bank"] = Bank(new(130, -220), 17, 10, 35),
        ["half-pipe"] = p => p.X is < -50 or > 20 || MathF.Abs(p.Y + 203) is var y && y > 4 + 7 * MathF.Sin(65 * MathF.PI / 180) ? null
            : y < 4 ? 0 : 7 - MathF.Sqrt(49 - (y - 4) * (y - 4)),
        ["wall"] = Wave(new(140, 82), 14, 8 * MathF.Sin(65 * MathF.PI / 180), x => 8 - MathF.Sqrt(64 - x * x)),
        ["rollers"] = Wave(new(40, -108), 8, 48, x => .35f * (1 - MathF.Cos(x / 8 * MathF.Tau))),
        ["crest"] = Wave(new(40, -125), 8, 36, x => 1 - MathF.Cos(x / 36 * MathF.Tau)),
        ["twist"] = p => p.X is < 108 or > 120 || MathF.Abs(p.Y + 125) > 2.5f ? null
            : (p.X - 108) * (p.X - 108) / 144 * float.Lerp(.3f, 3, (p.Y + 127.5f) / 5),
        ["spiral"] = Spiral.High,
    };

    readonly record struct Ride(int Steps, float Worst, float Bumps, float Tilts, float Kicks, float Speed);

    /// <summary>
    /// Drives toward the points one after the other at a speed, while on the shape. Worst: the largest load of a wheel. Bumps: how much the loads change from step to step,
    /// per second. It ends a second after the car left the shape: one that is too fast misses a point, and comes back over the wall behind it. Tilts: the same of the ground's pitch, in degrees. Kicks: the same of the body's speed up and down.
    /// </summary>
    static Ride Drive(IWorld world, Func<Vector2, float?> shape, float speed, Vector2[] way)
    {
        var car = new Car(Kei, world, Rules);
        var first = way[1] - way[0];
        car.Place(way[0], MathF.Atan2(first.Y, first.X), world.GroundAt(way[0], 4).Height);
        int next = 1, steps = 0, beside = 0;
        float worst = 0, bumps = 0, tilts = 0, kicks = 0;
        float[] loads = new float[4];
        var (stands, rising) = (car.Latest.Stands, 0f);
        for (int i = 0; i < 120 * 30 && next < way.Length && beside < 120; i++)
        {
            var s = car.Latest;
            var to = way[next] - s.Position;
            float off = MathF.IEEERemainder(MathF.Atan2(to.Y, to.X) - s.Heading, MathF.Tau);
            car.Advance(new(Math.Clamp((speed - s.Speed) * 2, -1, 1), Math.Clamp(off * 3, -1, 1), true), Car.Step);
            if (Vector2.Distance(way[next], car.Latest.Position) < 2.5f) next++;
            if (i >= 60 && shape(car.Latest.Position) != null)                       // it has settled where it was placed
            {
                steps++;
                for (int k = 0; k < 4; k++)
                {
                    worst = Math.Max(worst, car.Contacts[k].Load);
                    bumps += MathF.Abs(car.Contacts[k].Load - loads[k]);
                }
                tilts += MathF.Abs(car.Latest.Stands.X - stands.X) * 57.3f;
                kicks += MathF.Abs(car.Motion.Rising - rising);
            }
            beside = steps == 0 || shape(car.Latest.Position) != null ? 0 : beside + 1;
            for (int k = 0; k < 4; k++) loads[k] = car.Contacts[k].Load;
            (stands, rising) = (car.Latest.Stands, car.Motion.Rising);
        }
        float seconds = Math.Max(steps, 1) / 120f;
        return new(steps, worst, bumps / seconds, tilts / seconds, kicks / seconds, car.Latest.Speed);
    }

    static Vector2[] Around(Vector2 middle, float radius) =>
        Enumerable.Range(-2, 41).Select(i => (-90 + i * 5) * MathF.PI / 180).Select(a => middle + radius * new Vector2(MathF.Cos(a), MathF.Sin(a))).ToArray();
    static Vector2[] Turn(float radius) => Enumerable.Range(3, 62).Select(i => i * 5 * MathF.PI / 180).Select(a => radius * new Vector2(MathF.Cos(a), MathF.Sin(a))).ToArray();
    static Vector2[] Line(float x0, float y0, float x1, float y1) => new Vector2[] { new(x0, y0), new(x1, y1) };

    static readonly (string Shape, string Name, Vector2[] Way)[] Ways =
    {
        ("bank", "around, low", Around(new(120, 30), 28)),
        ("bank", "around, high", Around(new(120, 30), 33)),
        ("bank", "across", Line(128, 22, 142, 10)),
        ("steep bank", "around, low", Around(new(130, -220), 14)),
        ("steep bank", "around, high", Around(new(130, -220), 19.5f)),
        ("steep bank", "backward around", Around(new(130, -220), 17).Reverse().ToArray()),
        ("steep bank", "across where it rises", Line(131, -228, 141, -238)),
        ("half-pipe", "along the side", Line(-46, -211, 15, -211)),
        ("half-pipe", "up the side", Line(-20, -203, -14, -212)),
        ("half-pipe", "from side to side", new Vector2[] { new(-45, -203), new(-35, -210), new(-15, -196), new(0, -210), new(15, -203) }),
        ("wall", "up", Line(125, 82, 146.5f, 82)),
        ("wall", "along", Line(143, 77, 143, 87)),
        ("rollers", "along", Line(30, -108, 86, -108)),
        ("rollers", "slanted", Line(30, -105.5f, 86, -110)),
        ("crest", "along", Line(30, -125, 74, -125)),
        ("twist", "along", Line(100, -125, 119, -125)),
        ("spiral", "up, inside", Turn(10)),
        ("spiral", "up, outside", Turn(12.5f)),
    };

    /// <summary>As the pieces are flat along the road, a little more than the curve itself is allowed.</summary>
    [Theory]
    [InlineData("bank")]
    [InlineData("steep bank")]
    [InlineData("half-pipe")]
    [InlineData("wall")]
    [InlineData("rollers")]
    [InlineData("crest")]
    [InlineData("twist")]
    [InlineData("spiral")]
    public void A_curve_drives_as_the_curve_itself_and_not_as_stairs(string shape)
    {
        IWorld world = shape == "spiral" ? new Spiral() : Ground;
        var high = Shapes[shape];
        var rough = new List<string>();
        var tight = new[] { "from side to side", "up, inside", "up, outside" };             // faster than 9 m/s, no tire holds the car there and it falls off
        foreach (var (_, name, way) in Ways.Where(w => w.Shape == shape))
            foreach (float speed in new[] { 3f, 6, 9, 15 }.Where(v => v <= (tight.Contains(name) ? 9 : 15)))
            {
                Ride there = Drive(world, high, speed, way), exact = Drive(new Exact(world, high), high, speed, way);
                string line = $"{name}, {speed} m/s: steps {there.Steps}/{exact.Steps}, worst {there.Worst:0.00}/{exact.Worst:0.00}, bumps {there.Bumps:0.0}/{exact.Bumps:0.0}, tilts {there.Tilts:0.0}/{exact.Tilts:0.0}, kicks {there.Kicks:0.0}/{exact.Kicks:0.0}, speed {there.Speed:0.0}/{exact.Speed:0.0}";
                output.WriteLine(line);
                Assert.True(exact.Steps > 25, line);
                if (there.Worst > exact.Worst * 1.5f + .3f || there.Tilts > exact.Tilts * 1.4f + 2 || there.Kicks > exact.Kicks * 1.2f + .3f) rough.Add(line);
            }
        Assert.True(rough.Count == 0, "piece/curve: " + string.Join("; ", rough));
    }
}
