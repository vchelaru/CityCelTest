using System.Numerics;
using CarPhysics;
using Xunit;
using Xunit.Abstractions;

/// <summary>How the body leans, dives and squats on its springs, with the values in the car's file. The picture shows this and nothing else.</summary>
public class TiltTests(ITestOutputHelper output)
{
    static readonly string Text = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "cars", "kei.txt"));
    static readonly Handling World = Handling.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "handling.txt")));

    /// <summary>A sidewalk under the left wheels, from x = 20 on.</summary>
    sealed class Curb : IWorld
    {
        public Vector2 PushOut(Vector2 c, float r) => Vector2.Zero;
        public (float, Surface) GroundAt(Vector2 p) => p.X > 20 && p.Y > 0 ? (.14f, Surface.Sidewalk) : (0, Surface.Road);
    }

    sealed class Level : IWorld
    {
        public Vector2 PushOut(Vector2 c, float r) => Vector2.Zero;
        public (float, Surface) GroundAt(Vector2 p) => (0, Surface.Road);
    }

    /// <summary>Speeds up to 60 km/h (not for gas), then holds one input. One state for each 1/120 s.</summary>
    static List<CarState> Drive(string move)
    {
        var car = new Car(CarValues.Parse(Text), new Level(), World);
        car.Place(Vector2.Zero, 0);
        while (move != "gas" && car.State.Speed * 3.6f < 60) car.Advance(new(1, 0), 1 / 120.0);
        var input = move switch { "gas" => new DriverInput(1, 0), "brake" => new(-1, 0), "left" => new(.3f, 1), _ => new(.3f, -1) };
        var states = new List<CarState>();
        for (int i = 0; i < 156; i++)
        {
            car.Advance(input, 1 / 120.0);
            states.Add(car.State);
        }
        return states;
    }

    /// <summary>The tilt a move should bring, in degrees: nose down on the brakes, up on the gas, and out of the turn.</summary>
    static List<float> Tilt(string move) => Drive(move).Select(s => 57.29578f * move switch { "gas" => -s.Pitch, "brake" => s.Pitch, "left" => s.Roll, _ => -s.Roll }).ToList();

    [Theory]
    [InlineData("left", 6, 7.5f)]
    [InlineData("right", 6, 7.5f)]
    [InlineData("brake", 2, 3)]
    [InlineData("gas", 1.2f, 2)]
    public void It_tilts_the_right_way_and_as_far_as_wanted(string move, float least, float most) => Assert.InRange(Tilt(move)[^1], least, most);

    [Theory]
    [InlineData("left", .4f, .65f)]
    [InlineData("brake", .22f, .45f)]
    [InlineData("gas", .22f, .45f)]
    public void It_builds_up_without_a_snap_and_hardly_swings_past(string move, float least, float most)
    {
        var tilt = Tilt(move);
        float rise = tilt.FindIndex(t => t >= tilt[^1] * .9f) / 120f;
        output.WriteLine($"{move}: {rise:0.00} s to 90 percent, ends at {tilt[^1]:0.0}, highest {tilt.Max():0.0} degrees");
        Assert.InRange(rise, least, most);
        Assert.InRange(tilt.Max() / tilt[^1], 1, 1.12f);
    }

    [Theory]
    [InlineData("left")]
    [InlineData("right")]
    public void All_wheels_stay_on_the_road_in_a_hard_corner(string move) => Assert.All(Drive(move), s => Assert.True(s.Wheels.Length() < .002f, $"{s.Wheels}"));

    [Fact]
    public void The_body_stays_out_of_the_road_with_the_value_in_the_file()
    {
        using var r = new BinaryReader(File.OpenRead(Path.Combine(AppContext.BaseDirectory, "carbody.mesh")));
        int count = r.ReadInt32();
        r.BaseStream.Position = 36;
        var points = new List<Vector3>();
        for (int i = 0; i < count; i++) { points.Add(new(r.ReadSingle(), r.ReadSingle(), r.ReadSingle())); r.BaseStream.Position += 20; }
        points.RemoveAll(p => p.Z > .4f);

        var world = new Curb();
        var values = CarValues.Parse(Text);
        float road = 1, curb = 1, lean = 0, dive = 0;
        foreach (float steer in new[] { 1f, -1, .5f, -.5f })
            foreach (float gas in new[] { 1f, 0, -1 })
                foreach (float from in new[] { 1f, 2, 4 })
                {
                    var car = new Car(values, world, World);
                    car.Place(new(0, -steer), 0);
                    for (float t = 0; t < from + 1.5f; t += 1 / 60f)
                    {
                        car.Advance(t < from ? new(1, 0) : new(gas, steer), 1 / 60.0);
                        var s = car.State;
                        (lean, dive) = (Math.Max(lean, Math.Abs(s.Roll)), Math.Max(dive, Math.Abs(s.Pitch)));
                        var (sin, cos) = MathF.SinCos(s.Heading);
                        foreach (var p in points)
                        {
                            float up = p.Z - p.X * MathF.Sin(s.Pitch) + p.Y * MathF.Sin(s.Roll) + s.Height;
                            var at = s.Position + new Vector2(p.X * cos - p.Y * sin, p.X * sin + p.Y * cos);
                            float ground = world.GroundAt(at).Item1;
                            if (ground == 0) road = Math.Min(road, up);
                            else curb = Math.Min(curb, up - ground);
                        }
                    }
                }
        output.WriteLine($"lowest {road:0.000} m above the road, {curb:0.000} above a curb; at most {lean * 57.3f:0.0} degrees of lean and {dive * 57.3f:0.0} of dive");
        // braking or turning hard into a curb, the floor under the nose is over it a moment before the wheels climb
        Assert.True(road > .05f && curb > -.04f, $"{road} {curb}");
    }
}
