using System.Numerics;
using CarPhysics;
using Xunit;
using Xunit.Abstractions;

/// <summary>
/// On level ground and over curbs the car drives as it did when flat_drives.txt was recorded, before there were slopes.
/// After a wanted change of the handling, record it again: RECORD=1 dotnet test --filter FlatDriveTests.
/// </summary>
public class FlatDriveTests(ITestOutputHelper output)
{
    /// <summary>With curbs: a sidewalk 14 cm high from x = 30 to 60, and beyond 90 on the left side only.</summary>
    sealed class Street(bool curbs) : IWorld
    {
        public Vector2 PushOut(Vector2 c, float r) => Vector2.Zero;
        public (float, Surface) GroundAt(Vector2 p) => curbs && (p.X is > 30 and < 60 || p.X > 90 && p.Y > 0) ? (.14f, Surface.Sidewalk) : (0, Surface.Road);
    }

    static readonly Dictionary<string, (bool Curbs, float Seconds, Func<float, DriverInput> Keys)> Drives = new()
    {
        ["launch"] = (false, 6, _ => new(1, 0)),
        ["full_speed"] = (false, 30, _ => new(1, 0)),
        ["brake"] = (false, 7, t => new(t < 4 ? 1 : t < 5.8f ? -1 : 0, 0)),
        ["corner"] = (false, 9, t => new(t < 3 ? 1 : .3f, t is > 3 and < 5 ? 1 : t is > 6 and < 7.5f ? -1 : 0)),
        ["slide"] = (false, 9, t => new(t < 5 ? 1 : 0, t is > 5 and < 6 ? 1 : 0)),
        ["brake_in_corner"] = (false, 7, t => new(t < 4 ? 1 : -1, t is > 4 and < 5 ? -.7f : 0)),
        ["coast"] = (false, 12, t => new(t < 2 ? 1 : 0, 0)),
        ["reverse"] = (false, 6, t => new(t < 4 ? -1 : 1, t is > 1 and < 2 ? .5f : 0)),
        ["curb_slow"] = (true, 12, _ => new(.35f, 0)),
        ["curb_fast"] = (true, 8, _ => new(1, 0)),
        ["curb_turning"] = (true, 8, t => new(t < 3 ? 1 : .4f, t > 2.6f ? .5f : 0)),
        ["curb_braking"] = (true, 6, t => new(t < 3 ? 1 : -1, 0)),
    };

    [Fact]
    public void Level_ground_and_curbs_drive_as_recorded() => Recording.Check("flat_drives.txt", Drives.ToDictionary(d => d.Key, d =>
    {
        var car = new Car(CarValues.Parse(Recording.Read("cars", "kei.txt")), new Street(d.Value.Curbs), Handling.Parse(Recording.Read("handling.txt")));
        car.Place(new(0, .3f), 0);
        return (car, d.Value.Seconds, d.Value.Keys);
    }), output);
}
