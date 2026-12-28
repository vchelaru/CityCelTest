using System.Globalization;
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
    static string Read(params string[] file) => File.ReadAllText(Path.Combine(file.Prepend(AppContext.BaseDirectory).ToArray()));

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

    /// <summary>Ten times a second: position, heading, speed, height, pitch, roll, load of the front left and rear right tire.</summary>
    static List<float[]> Drive(string name)
    {
        var (curbs, seconds, keys) = Drives[name];
        var car = new Car(CarValues.Parse(Read("cars", "kei.txt")), new Street(curbs), Handling.Parse(Read("handling.txt")));
        car.Place(new(0, .3f), 0);
        var rows = new List<float[]>();
        for (int i = 1; i <= seconds * 120; i++)
        {
            car.Advance(keys(i / 120f), Car.Step);
            var s = car.Latest;
            if (i % 12 == 0) rows.Add(new[] { s.Position.X, s.Position.Y, s.Heading, s.Speed, s.Height, s.Pitch, s.Roll, car.Contacts[0].Load, car.Contacts[3].Load });
        }
        return rows;
    }

    [Fact]
    public void Level_ground_and_curbs_drive_as_recorded()
    {
        if (Environment.GetEnvironmentVariable("RECORD") is { Length: > 0 })
        {
            var d = new DirectoryInfo(AppContext.BaseDirectory);
            while (!File.Exists(Path.Combine(d!.FullName, "Tests.csproj"))) d = d.Parent;
            File.WriteAllLines(Path.Combine(d.FullName, "flat_drives.txt"), Drives.Keys.SelectMany(n => Drive(n).Select(r => n + " " + string.Join(' ', r.Select(v => v.ToString("R", CultureInfo.InvariantCulture))))));
            return;
        }
        var recorded = Read("flat_drives.txt").Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(l => l.Trim().Split(' ')).GroupBy(w => w[0])
            .ToDictionary(g => g.Key, g => g.Select(w => Array.ConvertAll(w[1..], v => float.Parse(v, CultureInfo.InvariantCulture))).ToList());
        Assert.Equal(Drives.Keys.Order(), recorded.Keys.Order());
        // room for other processors, which round differently
        var room = new[] { .03f, .03f, .003f, .01f, .002f, .001f, .001f, .03f, .03f };
        foreach (var (name, rows) in recorded)
        {
            var now = Drive(name);
            Assert.Equal(rows.Count, now.Count);
            var most = new float[room.Length];
            for (int i = 0; i < rows.Count; i++)
                for (int k = 0; k < room.Length; k++) most[k] = Math.Max(most[k], MathF.Abs(now[i][k] - rows[i][k]));
            output.WriteLine($"{name}: largest difference in x, y, heading, speed, height, pitch, roll and two loads: {string.Join(", ", most)}");
            for (int k = 0; k < room.Length; k++) Assert.True(most[k] <= room[k], $"{name}: value {k} is off by {most[k]}");
        }
    }
}
