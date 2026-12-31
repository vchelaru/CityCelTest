using System.Numerics;
using CarPhysics;
using CityCelTest;
using Xunit;
using Xunit.Abstractions;

/// <summary>Vending machines that cars hit and that the wind takes. How they look afterwards: CityCli/Tests/VendingMachineTests.cs.</summary>
public class VendingTests(ITestOutputHelper output)
{
    static readonly CarValues Kei = CarValues.Parse(Recording.Read("cars", "kei.txt"));
    static readonly Handling Rules = Handling.Parse(Recording.Read("handling.txt"));

    sealed class Level : IWorld
    {
        public Vector2 PushOut(Vector2 center, float radius) => default;
        public (float, Surface) GroundAt(Vector2 point) => (0, Surface.Road);
    }

    /// <summary>The small car comes with this speed, off the middle of the machine by so much, and brakes after the hit. How often the machine turned over, how far its top was from upright at the end, how far it went, and what the hits did.</summary>
    static (float Turns, float Up, float Far, float[] Hits) Hit(float kmh, float off = .2f, float degrees = -90, MovableKind? kind = null)
    {
        var things = new Movables([new("vending_red", new(0, 0), 0, degrees * MathF.PI / 180)], kind == null ? Things.Kinds : new Dictionary<string, MovableKind> { ["vending_red"] = kind });
        List<float> hits = [];
        things.Broken = (_, change) => hits.Add(change.Length());
        var car = new Car(Kei, new Level(), Rules);
        car.Place(new(-300, off), 0);
        while (car.Latest.Speed < kmh / 3.6f) car.Advance(new(1, 0), Car.Step);
        float ran = car.Latest.Position.X + 300;
        car.Place(new(-ran - 4, off), 0);
        while (car.Latest.Speed < kmh / 3.6f) car.Advance(new(1, 0), Car.Step);
        car.Things = things;
        float turned = 0;
        for (int i = 0; i < 120 * 8; i++)
        {
            car.Advance(new(things.IsAwake(0) || hits.Count > 0 ? car.Latest.Speed > .3f ? -1 : 0 : .3f, 0), Car.Step);
            var spin = things.Motion(0).Spin with { Z = 0 };
            turned += spin.Length() * (float)Car.Step;
        }
        var (at, turn) = things.Place(0, default);
        return (turned / MathF.Tau, Vector3.Transform(Vector3.UnitZ, turn).Z, new Vector2(at.X, at.Y).Length(), [.. hits]);
    }

    [Fact]
    public void Sweep()
    {
        Vector3[] R(float z) => [new(-.525f, 0, z), new(.525f, 0, z), new(.525f, .72f, z), new(-.525f, .72f, z)];
        foreach (float mass in new[] { 190f, 200, 210 }) foreach (float com in new[] { .85f, .9f }) foreach (float grip in new[] { .75f, .8f }) foreach (float lift in new[] { .5f, .6f }) foreach (float bounce in new[] { .45f, .5f })
        {
            var kind = new MovableKind("vending_red", mass, Solid.Between(R(0), R(1.88f), new(0, .36f, com))) { Grip = grip, Bounce = bounce, Lift = lift, Breaks = true };
            string line = "";
            foreach (float degrees in new[] { -90f, 0, 90 }) { line += " |"; foreach (float kmh in new[] { 6f, 12, 20, 30, 40, 50, 60, 75, 90 }) line += $" {Hit(kmh, .2f, degrees, kind).Turns:0.0}"; }
            output.WriteLine($"m{mass} com{com} grip{grip} lift{lift} b{bounce}:{line}");
        }
    }
}
