using System.Globalization;
using System.Numerics;
using CarPhysics;
using Xunit;
using Xunit.Abstractions;
using Drive = (CarPhysics.Car Car, float Seconds, System.Func<float, CarPhysics.DriverInput> Keys);

/// <summary>Drives whose course is kept in a file, to notice a change of the handling that nobody wanted.</summary>
static class Recording
{
    // room for other processors, which round differently
    static readonly float[] Room = { .03f, .03f, .003f, .01f, .002f, .001f, .001f, .03f, .03f };

    public static string Read(params string[] file) => File.ReadAllText(Path.Combine(file.Prepend(AppContext.BaseDirectory).ToArray()));

    /// <summary>Ten times a second: position from a point, heading, speed, height, pitch, roll, load of the front left and rear right tire.</summary>
    static List<float[]> Rows(Drive drive, Vector2 from = default)
    {
        var (car, seconds, keys) = drive;
        var rows = new List<float[]>();
        for (int i = 1; i <= seconds * 120; i++)
        {
            car.Advance(keys(i / 120f), Car.Step);
            var s = car.Latest;
            var at = s.Origin - from + s.Position;
            if (i % 12 == 0) rows.Add(new[] { at.X, at.Y, s.Heading, s.Speed, s.Height, s.Pitch, s.Roll, car.Contacts[0].Load, car.Contacts[3].Load });
        }
        return rows;
    }

    /// <summary>Compares with the file, or writes it when RECORD is set.</summary>
    public static void Check(string file, Dictionary<string, Drive> drives, ITestOutputHelper output)
    {
        if (Environment.GetEnvironmentVariable("RECORD") is { Length: > 0 })
        {
            var d = new DirectoryInfo(AppContext.BaseDirectory);
            while (!File.Exists(Path.Combine(d!.FullName, "Tests.csproj"))) d = d.Parent;
            File.WriteAllLines(Path.Combine(d.FullName, file), drives.SelectMany(n => Rows(n.Value).Select(r => n.Key + " " + string.Join(' ', r.Select(v => v.ToString("R", CultureInfo.InvariantCulture))))));
            return;
        }
        var recorded = Read(file).Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(l => l.Trim().Split(' ')).GroupBy(w => w[0])
            .ToDictionary(g => g.Key, g => g.Select(w => Array.ConvertAll(w[1..], v => float.Parse(v, CultureInfo.InvariantCulture))).ToList());
        Assert.Equal(drives.Keys.Order(), recorded.Keys.Order());
        foreach (var (name, rows) in recorded) Compare(name, rows, Rows(drives[name]), output, Room);
    }

    /// <summary>
    /// Is a drive that begins around a point far away the same as here? Where the numbers round differently a wheel meets an edge a step sooner or
    /// later. This room is as much as the same drives differ between places in the city.
    /// </summary>
    public static void Same(string name, Drive here, Drive there, Vector2 at, ITestOutputHelper output) =>
        Compare(name, Rows(here), Rows(there, at), output, Car.Near(at) == at ? new float[9] : new[] { .2f, .2f, .005f, .15f, .03f, .015f, .005f, .9f, .9f });

    static void Compare(string name, List<float[]> rows, List<float[]> now, ITestOutputHelper output, float[] room)
    {
        Assert.Equal(rows.Count, now.Count);
        var most = new float[Room.Length];
        for (int i = 0; i < rows.Count; i++)
            for (int k = 0; k < Room.Length; k++) most[k] = Math.Max(most[k], MathF.Abs(now[i][k] - rows[i][k]));
        output.WriteLine($"{name}: largest difference in x, y, heading, speed, height, pitch, roll and two loads: {string.Join(", ", most)}");
        for (int k = 0; k < Room.Length; k++) Assert.True(most[k] <= room[k], $"{name}: value {k} is off by {most[k]}");
    }
}
