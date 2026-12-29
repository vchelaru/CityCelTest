using System.Numerics;
using CarPhysics;
using CityCelTest;
using CityGen;
using Effects;
using Xunit;
using Xunit.Abstractions;

/// <summary>The car on the real shapes of the playground, through the same World as in the game.</summary>
public class PlaygroundTests(ITestOutputHelper output)
{
    static readonly CarValues Kei = CarValues.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "cars", "kei.txt")));
    static readonly Handling Rules = Handling.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "handling.txt")));
    static readonly Playground Place = new(Vector2.Zero);
    static readonly World Ground = new(Place.AddTo(new Region { Plan = new RegionPlan(), Land = new Layout { Bounds = default } }), Place);

    static Car At(float x, float y, float degrees)
    {
        var car = new Car(Kei, Ground, Rules);
        car.Place(new(x, y), degrees * MathF.PI / 180);
        return car;
    }

    static List<CarState> Run(Car car, float seconds, Func<CarState, DriverInput> keys)
    {
        var states = new List<CarState>();
        for (int i = 0; i < seconds * 120; i++)
        {
            car.Advance(keys(car.Latest), Car.Step);
            states.Add(car.Latest);
        }
        return states;
    }

    static DriverInput Hold(CarState s, float speed) => new(Math.Clamp((speed - s.Speed) * 2, -1, 1), 0);

    /// <summary>The same world, that notices when something stops the car.</summary>
    sealed class Free : IWorld
    {
        public bool Touched;
        public (float, Surface) GroundAt(Vector2 p) => Ground.GroundAt(p);
        public GroundPoint GroundAt(Vector2 p, float below) => Ground.GroundAt(p, below);
        public Vector2 PushOut(Vector2 c, float r) => Ground.PushOut(c, r);
        public Vector2 PushOut(Vector2 c, float r, float height)
        {
            var push = Ground.PushOut(c, r, height);
            Touched |= push != Vector2.Zero;
            return push;
        }
    }

    /// <summary>After a wanted change, record them again: RECORD=1 dotnet test --filter Ramps_jumps.</summary>
    [Fact]
    public void Ramps_jumps_hills_and_banks_drive_as_recorded()
    {
        var world = new Free();
        Recording.Check("playground_drives.txt", Drives(world), output);
        Assert.False(world.Touched);
    }

    /// <summary>Exactly the same, except at the last place, where the origin moves on during the drive and the numbers round differently from there.</summary>
    [Theory]
    [InlineData(10_240, -7_168)]
    [InlineData(102_400, 71_680)]
    [InlineData(-102_400, 102_400)]
    [InlineData(2_020, 2_047)]
    public void They_are_the_same_far_from_the_middle_of_the_world(float x, float y)
    {
        var at = new Vector2(x, y);
        var place = new Playground(at);
        var there = Drives(new World(place.AddTo(new Region { Plan = new RegionPlan(), Land = new Layout { Bounds = default } }), place), at);
        foreach (var (name, here) in Drives(Ground)) Recording.Same(name, here, there[name], at, output);
    }

    static Dictionary<string, (Car, float, Func<float, DriverInput>)> Drives(IWorld world, Vector2 at = default)
    {
        (Car, float, Func<float, DriverInput>) Drive(float x, float y, float degrees, float seconds, Func<float, DriverInput> keys)
        {
            var car = new Car(Kei, world, Rules);
            car.Place(new(x, y), degrees * MathF.PI / 180, origin: at);
            return (car, seconds, keys);
        }
        return new()
        {
            ["jump"] = Drive(-60, 0, 0, 11, _ => new(1, 0)),
            ["jump_slow"] = Drive(-20, 0, 0, 9, _ => new(.6f, 0)),
            ["small_jump"] = Drive(-60, -16, 0, 9, _ => new(1, 0)),
            ["climb_8"] = Drive(-45, 16, 0, 9, _ => new(1, 0)),
            ["climb_14"] = Drive(-30, 27, 0, 10, _ => new(.6f, 0)),
            ["climb_20"] = Drive(-30, 38, 0, 10, _ => new(.7f, 0)),
            ["park_on_climb"] = Drive(-26, 38, 0, 9, t => new(t < 1.7f ? 1 : 0, 0)),
            ["bridge"] = Drive(-68, -45, 0, 12, _ => new(.6f, 0)),
            ["hill"] = Drive(75, -50, 0, 9, _ => new(.7f, 0)),
            ["hill_side"] = Drive(80, -60, 0, 9, _ => new(.6f, .1f)),
            ["bank"] = Drive(100, 0, 0, 6, t => t < 3 ? new(1, 0) : new(.5f, .27f)),
        };
    }

    [Fact]
    public void The_jump_from_the_start_ends_on_its_landing()
    {
        var car = At(Playground.Start.Position.X, Playground.Start.Position.Y, 0);
        var air = new List<Vector2>();
        car.Stepped = c => { if (c.Latest.Position.X > 25 && c.Contacts.ToArray().All(w => !w.Touches)) air.Add(c.Latest.Position); };
        var all = Run(car, 11, _ => new(1, 0));
        float down = air.Where(p => p.X < 50).Max(p => p.X);
        output.WriteLine($"in the air from {air[0].X:0.0} to {down:0.0}");
        Assert.InRange(air[0].X, 27, 30);
        Assert.InRange(down, 38, 52);                                          // on the top or the way down
        Assert.True(all.First(s => s.Position.X > down).Height > 1);
        Assert.Equal(0, all[^1].Height, .03f);
        Assert.All(all, s => Assert.True(MathF.Abs(s.Pitch) < .6f && MathF.Abs(s.Roll) < .1f));
    }

    [Theory]
    [InlineData(16)]
    [InlineData(27)]
    [InlineData(38)]
    public void Every_climb_goes_up_and_down_again(float y)
    {
        var all = Run(At(-30, y, 0), 18, s => Hold(s, 5));
        Assert.InRange(all.Max(s => s.Height), 2.95f, 3.1f);
        Assert.Equal(0, all[^1].Height, .02f);
        Assert.True(all[^1].Position.X > 20);
    }

    [Fact]
    public void The_bridge_carries_the_car_and_lets_it_through_below()
    {
        var over = Run(At(-68, -45, 0), 14, s => Hold(s, 8));
        Assert.InRange(over.Max(s => s.Height), 4.5f, 4.75f);
        Assert.Contains(over, s => MathF.Abs(s.Position.X + 25.8f) < 1 && s.Height > 4.5f);
        var under = Run(At(-25.8f, -70, 90), 7, s => Hold(s, 8));
        Assert.All(under, s => Assert.InRange(s.Height, -.05f, .05f));
        Assert.True(under[^1].Position.Y > -30);
    }

    [Theory]
    [InlineData(-45, -60, 90)]           // below the solid part of the bridge
    [InlineData(-3, 10, 90)]             // the first climb, from the side
    [InlineData(35, 0, 180)]             // the high end of the jump
    public void It_does_not_drive_into_the_side_of_a_ramp(float x, float y, float degrees)
    {
        var all = Run(At(x, y, degrees), 5, _ => new(.5f, 0));
        Assert.All(all, s => Assert.InRange(s.Height, -.1f, .15f));
        Assert.True(MathF.Abs(all[^1].Speed) < 1.5f || Vector2.Distance(all[0].Position, all[^1].Position) < 12);
    }

    [Fact]
    public void Railings_keep_it_on_the_bridge()
    {
        var car = new Car(Kei, Ground, Rules);
        car.Place(new(-32, -45), .5f, 4.6f);
        var all = Run(car, 2.8f, _ => new(1, 0));
        Assert.All(all, s => Assert.True(s.Height > 4 && s.Position.Y < -40.5f - Kei.Width / 2 + .1f, $"{s.Position} {s.Height}"));
    }

    [Fact]
    public void No_drive_over_edges_and_ramps_breaks_the_car()
    {
        var dice = new Random(5);
        float worst = 0, fastest = 0, high = 0;
        string highest = "";
        var stuck = new List<string>();
        for (int run = 0; run < 150; run++)
        {
            // on top of whatever is there, and not across its edge
            var at = new Vector2(dice.Next(-65, 150), dice.Next(-85, 85));
            float top = Ground.GroundAt(at, 100).Height;
            if (Enumerable.Range(0, 16).Any(i => MathF.Abs(Ground.GroundAt(at + 1.8f * new Vector2(MathF.Cos(i * MathF.Tau / 16), MathF.Sin(i * MathF.Tau / 16)), 100).Height - top) > .8f)) continue;
            var car = new Car(Kei, Ground, Rules);
            car.Place(at, dice.Next(360), top);
            var input = new DriverInput(1, 0);
            for (int i = 0; i < 120 * 15; i++)
            {
                if (i % 100 == 0) input = new(dice.NextSingle() < .8f ? 1 : -1, dice.NextSingle() < .4f ? dice.NextSingle() * 2 - 1 : 0);
                car.Advance(input, Car.Step);
                var s = car.Latest;
                string Where() => $"run {run}, {i / 120f:0.00} s, at {s.Position}, height {s.Height:0.00}, speed {s.Speed:0.0}, pitch {s.Pitch:0.00}, roll {s.Roll:0.00}";
                if (!float.IsFinite(s.Height + s.Pitch + s.Roll + s.Speed)) Assert.Fail(Where());
                if (s.Height is <= -1 or >= 12 || s.Speed >= 45) { stuck.Add(Where()); break; }
                if (s.Height > high) (high, highest) = (s.Height, Where());
                worst = Math.Max(worst, MathF.Max(MathF.Abs(s.Pitch), MathF.Abs(s.Roll)));
                fastest = Math.Max(fastest, s.Speed);
            }
            // whatever happened, it can drive away on its wheels
            for (int i = 0; i < 120 * 8; i++) car.Advance(new(i / 240 % 2 == 0 ? 1 : -1, .3f), Car.Step);
            if (MathF.Abs(car.Latest.Roll) > .7f || MathF.Abs(car.Latest.Pitch) > .7f) stuck.Add($"run {run}: {car.Latest.Position}");
        }
        output.WriteLine($"largest tilt {worst * 57.3f:0} degrees, fastest {fastest * 3.6f:0} km/h, highest: {highest}, stuck: {string.Join("; ", stuck)}");
        Assert.Empty(stuck);
    }

    /// <summary>
    /// Along both edges of every ramp, up and down, half on it and half beside it, drifting outward or inward. The side of a ramp is smooth: it may
    /// push the car sideways, but nothing on it stops the car or spins it around.
    /// </summary>
    [Theory]
    [InlineData("jump", 0, 4, 18, 34, false)]
    [InlineData("landing", 0, 5.5f, 36, 73, true)]
    [InlineData("small jump", -16, 3.5f, -10, -4, false)]
    [InlineData("climb 8", 16, 4, -20, 32, true)]
    [InlineData("climb 14", 27, 4, -20, 14, true)]
    [InlineData("climb 20", 38, 4, -20, 7, true)]
    [InlineData("overpass", -45, 4.5f, -60, 12, true)]
    public void Nothing_stops_a_car_along_the_edge_of_a_ramp(string ramp, float middle, float half, float from, float to, bool both)
    {
        float slowed = 0, spun = 0;
        string slow = "", spin = "";
        float[] beyonds = [-.6f, -.3f, 0, .15f, .3f, .5f, .8f], angles = [-6, -2, 0, 2, 6], runs = [6, 14, 30];
        // every second one, as on a chessboard: any two of the values still come together
        var drives = from back in both ? new[] { false, true } : [false] from side in new[] { 1, -1 }
                     from b in Enumerable.Range(0, beyonds.Length) from d in Enumerable.Range(0, angles.Length) from r in Enumerable.Range(0, runs.Length)
                     where (b + d + r + (back ? 1 : 0) + (side > 0 ? 1 : 0)) % 2 == 0
                     select (back, side, beyonds[b], angles[d], runs[r]);
        foreach (var worst in drives.AsParallel().AsOrdered().Select(d => Along(d.back, d.side, d.Item3, d.Item4, d.Item5)))
        {
            if (worst.Slowed > slowed) (slowed, slow) = (worst.Slowed, worst.Slow);
            if (worst.Spun > spun) (spun, spin) = (worst.Spun, worst.Spin);
        }
        output.WriteLine($"{ramp}: at most {slowed:0.00} m/s slower in a step: {slow}\nand {spun:0.00} radians per second faster turning: {spin}");
        Assert.True(slowed < 1.5f && spun < 1.5f, $"{slowed} {slow}\n{spun} {spin}");

        (float Slowed, string Slow, float Spun, string Spin) Along(bool back, int side, float beyond, float degrees, float run)
        {
            var most = (Slowed: 0f, Slow: "", Spun: 0f, Spin: "");
            float way = back ? -1 : 1, heading = degrees * MathF.PI / 180 + (back ? MathF.PI : 0), foot = back ? to : from;
            // straight at the edge where the ramp begins, from this far away
            var start = new Vector2(foot - way * run, middle + side * (half + beyond)) - new Vector2(0, MathF.Tan(degrees * MathF.PI / 180) * way * run);
            var car = new Car(Kei, Ground, Rules);
            car.Place(start, heading);
            if (car.Latest.Height > .01f || car.Blocked()) return most;                    // something else stands there
            for (int i = 0; i < 120 * 7; i++)
            {
                var before = car.Motion;
                car.Advance(new(1, 0), Car.Step);
                var s = car.Latest;
                if ((s.Position.X - from) * (to - s.Position.X) < 0) continue;                 // before or past it
                if (ramp == "overpass" && s.Height > .6f) continue;                          // where its railing begins, which has an end to run into
                if (MathF.Abs(MathF.Abs(s.Position.Y - middle) - half) > 1.5f) continue;     // off to somewhere else
                float loss = (before.Velocity.X - car.Motion.Velocity.X) * MathF.Sign(before.Velocity.X), gain = MathF.Abs(car.Motion.Turning) - MathF.Abs(before.Turning);
                string Where() => $"side {side}, {beyond} beyond, {degrees} degrees, run-up {run}, back {back}, step {i}, at {s.Position}, height {s.Height:0.00}, roll {s.Roll:0.00}, {before} to {car.Motion}";
                if (loss > most.Slowed) (most.Slowed, most.Slow) = (loss, Where());
                if (gain > most.Spun) (most.Spun, most.Spin) = (gain, Where());
            }
            return most;
        }
    }

    /// <summary>Hitting ramps from the side tips the car. Its wheels are drawn on it then, and don't stay behind upright.</summary>
    [Fact]
    public void Wheels_stay_on_a_car_that_tips_over()
    {
        int tipped = 0;
        for (int run = 0; run < 60; run++)
        {
            float degrees = 60 + run;
            var car = At(-20 + run % 10 * 6, -14, degrees);
            for (int i = 0; i < 120 * 6; i++)
            {
                car.Advance(new(1, 0), Car.Step);
                var s = car.Latest;
                var drawn = s.Drawn(Kei);
                var body = Matrix4x4.CreateRotationX(drawn.Roll) * Matrix4x4.CreateRotationY(drawn.Pitch) * Matrix4x4.CreateRotationZ(s.Heading);
                float tilt = Math.Max(MathF.Abs(s.Pitch - s.Stands.X), MathF.Abs(s.Roll - s.Stands.Y));
                for (int w = 0; w < 4; w++)
                {
                    var (center, heading, pitch, roll) = s.Wheel(w, Kei);
                    var onCar = Vector3.Transform(center - new Vector3(s.Position, drawn.Height), Matrix4x4.Transpose(body));       // as seen from the car
                    if (tilt < .5f) continue;
                    string where = $"run {run}, {i / 120f:0.00} s, wheel {w}, pitch {s.Pitch:0.00}, roll {s.Roll:0.00}";
                    tipped++;
                    Assert.Equal((w & 1) == 0 ? Kei.Track / 2 : -Kei.Track / 2, onCar.Y, .01);
                    Assert.InRange(onCar.Z - Kei.WheelRadius, -Kei.WheelDrop - .01f, CarState.WheelRoom + .01f);
                    var axle = Vector3.TransformNormal(Vector3.UnitY, Matrix4x4.CreateRotationX(roll) * Matrix4x4.CreateRotationY(pitch) * Matrix4x4.CreateRotationZ(heading));
                    Assert.True(Vector3.Dot(axle, Vector3.TransformNormal(Vector3.UnitY, body)) > .999f, "points elsewhere: " + where);
                }
            }
        }
        output.WriteLine($"{tipped} wheels on a tipped car");
        Assert.True(tipped > 100);
    }

    /// <summary>Off the side of ramps, so that the car rolls over in the air and lands on its side. Its springs move a wheel up and down on the car, and nothing moves it along or across the car in one step.</summary>
    [Fact]
    public void Wheels_do_not_jump_on_a_car_that_falls_off_a_ramp()
    {
        float most = 0, tilted = 0;
        string worst = "";
        foreach (var (x, y) in new[] { (-60f, 0f), (-40, -16), (-45, 16), (-30, 27), (-30, 38), (30, 0) })
            for (int degrees = -16; degrees <= 16; degrees += 2)
            {
                var car = At(x, y, degrees);
                var last = new Vector3[4];
                for (int i = 0; i < 120 * 8; i++)
                {
                    car.Advance(new(1, 0), Car.Step);
                    var s = car.Latest;
                    tilted = Math.Max(tilted, MathF.Abs(s.Roll));
                    var drawn = s.Drawn(Kei);
                    var body = Matrix4x4.CreateRotationX(drawn.Roll) * Matrix4x4.CreateRotationY(drawn.Pitch) * Matrix4x4.CreateRotationZ(s.Heading);
                    for (int w = 0; w < 4; w++)
                    {
                        var onCar = Vector3.Transform(s.Wheel(w, Kei).Center - new Vector3(s.Position, drawn.Height), Matrix4x4.Transpose(body));
                        float moved = i == 0 ? 0 : new Vector2(onCar.X - last[w].X, onCar.Y - last[w].Y).Length();
                        if (moved > most) (most, worst) = (moved, $"from {x},{y} at {degrees} degrees, step {i}, wheel {w}, height {s.Height:0.00}, pitch {s.Pitch:0.00}, roll {s.Roll:0.00}, {last[w]} to {onCar}");
                        last[w] = onCar;
                    }
                }
            }
        output.WriteLine($"at most {most:0.000} m in a step, {worst}; largest roll {tilted:0.00}");
        Assert.True(tilted > 1, "none tipped");
        Assert.True(most < .08f, $"{most:0.000} m, {worst}");
    }

    [Fact]
    public void Tire_marks_lie_on_a_slope()
    {
        var marks = new Marks(64);
        var slope = new Vector2(.3f, .2f);
        for (int i = 0; i < 60; i++)
        {
            var p = new Vector2(i * .1f, 0);
            marks.Add(0, new(p, Vector2.Dot(p, slope), Surface.Road, Vector2.UnitX, 1, 5, 0, slope), .13f, .8f, i / 120f);
        }
        // and the tip where the wheel lifts off
        marks.Add(0, new(new(6, 0), 1.8f, Surface.Road, Vector2.UnitX, 0, 0, 0, slope), .13f, 0, .5f);
        Assert.True(marks.Laid > 10);
        for (int i = 0; i < marks.Laid * 4; i++)
        {
            var v = marks.Vertices[i].Position;
            Assert.Equal(v.X * slope.X + v.Y * slope.Y, v.Z, .002f);
        }
    }
}
