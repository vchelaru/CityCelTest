using System.Numerics;
using CarPhysics;
using CityCelTest;
using CityGen;
using Xunit;
using Xunit.Abstractions;

/// <summary>The whole body is solid at any tilt: measured with the points of the body that is drawn, against ramps, walls and the ground.</summary>
public class SolidTests(ITestOutputHelper output)
{
    static readonly CarValues Kei = CarValues.Parse(Recording.Read("cars", "kei.txt"));
    static readonly Handling Rules = Handling.Parse(Recording.Read("handling.txt"));
    static readonly Playground Place = new(Vector2.Zero);
    static readonly World Ground = new(Place.AddTo(new Region { Plan = new RegionPlan(), Land = new Layout { Bounds = default } }), Place);
    static readonly Vector3[] Body = Points();

    static Vector3[] Points()
    {
        using var r = new BinaryReader(File.OpenRead(Path.Combine(AppContext.BaseDirectory, "carbody.mesh")));
        int count = r.ReadInt32();
        r.BaseStream.Position = 36;
        var points = new HashSet<Vector3>();
        for (int i = 0; i < count; i++) { points.Add(new(r.ReadSingle(), r.ReadSingle(), r.ReadSingle())); r.BaseStream.Position += 12; }
        points.RemoveWhere(p => MathF.Abs(p.Y) > Kei.Width / 2 + .01f);          // the mirrors
        return points.ToArray();
    }

    /// <summary>Meters that the deepest point of the body is inside something. low: of its lowest part, or of all above it.</summary>
    static (float Deep, Vector3 Point) Deepest(IWorld world, CarState s, bool low)
    {
        var on = Matrix4x4.CreateRotationX(s.Roll) * Matrix4x4.CreateRotationY(s.Pitch) * Matrix4x4.CreateRotationZ(s.Heading) * Matrix4x4.CreateTranslation(new(s.Position, s.Height));
        return Body.Where(p => p.Z < Low == low).Select(p => (world.Inside(Vector3.Transform(p, on)).Deep, p)).MaxBy(d => d.Deep);
    }

    // m: in the one step that a corner needs to stop, and what sticks out between the corners. The lowest part, up to the bumpers, has springs that bend in a hard landing
    const float Limit = .25f, Low = .6f, LowLimit = .5f;

    /// <summary>Off the side of each climb, both ways: between them the car tips against its neighbor, outside of them onto the ground.</summary>
    [Theory]
    [InlineData(16)]
    [InlineData(27)]
    [InlineData(38)]
    public void A_car_that_tips_off_a_ramp_stays_out_of_the_next_one(float middle)
    {
        var drives = from side in new[] { -1, 1 } from way in new[] { 1, -1 } from speed in new[] { 3f, 6, 9, 13 } from degrees in new[] { 5f, 15, 30, 60 }
                     where (Array.IndexOf([3f, 6, 9, 13], speed) + Array.IndexOf([5f, 15, 30, 60], degrees) + (side + way) / 2) % 2 == 0          // as on a chessboard
                     select (At: new Vector2(way > 0 ? -2 : 8, middle + side * 1.5f), Heading: (way > 0 ? 0 : MathF.PI) + degrees * MathF.PI / 180 * side * way, Height: 3f, Speed: speed);
        Check(drives, 15);
    }

    /// <summary>The same off the shapes of the south field and the north edge, straight and at an angle, slowly and fast.</summary>
    [Theory]
    [InlineData("ramps for one side", -30, -125, 0)]
    [InlineData("twisted ramp", 78, -125, 0)]
    [InlineData("high platform", -72, -168, 0)]
    [InlineData("steep climb", 18, -168, 0)]
    [InlineData("half-pipe", -66, -209, 25)]
    [InlineData("steep bank", 20, -237, 0)]
    [InlineData("stairs", -60, 62, 0)]
    [InlineData("wall", 40, 82, 0)]
    public void A_car_that_falls_off_any_shape_stays_out_of_it_and_of_the_ground(string shape, float x, float y, float heading)
    {
        output.WriteLine(shape);
        Check(from speed in new[] { 5f, 9, 15, 30 } from aside in new[] { -2f, 0, 2 } from degrees in new[] { -4f, 0, 4 }
              where (Array.IndexOf([5f, 9, 15, 30], speed) + (int)aside / 2 + (int)degrees / 4) % 2 == 0
              select (new Vector2(x, y + aside), (heading + degrees) * MathF.PI / 180, 0f, speed), 2);
    }

    void Check(IEnumerable<(Vector2 At, float Heading, float Height, float Speed)> drives, int least)
    {
        int tipped = 0;
        var worst = drives.AsParallel().AsOrdered().Select(d =>
        {
            var car = new Car(Kei, Ground, Rules);
            car.Place(d.At, d.Heading, d.Height);
            var (most, where) = (0f, "");
            bool leans = false;
            for (int i = 0; i < 120 * (d.Height > 0 ? 6 : 16); i++)
            {
                car.Advance(new(car.Latest.Speed < d.Speed ? 1 : 0, 0), Car.Step);
                var s = car.Latest;
                if (Math.Max(MathF.Abs(s.Pitch - s.Stands.X), MathF.Abs(s.Roll - s.Stands.Y)) < .4f) continue;     // on its wheels
                leans = true;
                foreach (bool low in new[] { false, true })
                {
                    var (deep, point) = Deepest(Ground, s, low);
                    deep /= low ? LowLimit : Limit;
                    if (deep > most) (most, where) = (deep, $"{deep:0.00} of the limit at {point:0.0}, step {i}: {s.Position:0.0}, height {s.Height:0.00}, pitch {s.Pitch:0.00}, roll {s.Roll:0.00}, from {d}");
                }
            }
            if (leans) Interlocked.Increment(ref tipped);
            return (most, where);
        }).OrderByDescending(w => w.most).ToList();
        output.WriteLine($"{tipped} tipped\n" + string.Join("\n", worst.Take(3).Select(w => w.where)));
        Assert.True(tipped >= least, $"only {tipped} tipped over");
        Assert.True(worst[0].most < 1, worst[0].where);
    }
}
