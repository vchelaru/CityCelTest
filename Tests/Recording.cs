using System.Globalization;
using CarPhysics;
using Xunit;
using Xunit.Abstractions;

/// <summary>Drives whose course is kept in a file, to notice a change of the handling that nobody wanted.</summary>
static class Recording
{
    public static string Read(params string[] file) => File.ReadAllText(Path.Combine(file.Prepend(AppContext.BaseDirectory).ToArray()));

    /// <summary>Ten times a second: position, heading, speed, height, pitch, roll, load of the front left and rear right tire.</summary>
    static List<float[]> Drive((Car Car, float Seconds, Func<float, DriverInput> Keys) drive)
    {
        var (car, seconds, keys) = drive;
        var rows = new List<float[]>();
        for (int i = 1; i <= seconds * 120; i++)
        {
            car.Advance(keys(i / 120f), Car.Step);
            var s = car.Latest;
            if (i % 12 == 0) rows.Add(new[] { s.Position.X, s.Position.Y, s.Heading, s.Speed, s.Height, s.Pitch, s.Roll, car.Contacts[0].Load, car.Contacts[3].Load });
        }
        return rows;
    }

    /// <summary>Compares with the file, or writes it when RECORD is set.</summary>
    public static void Check(string file, Dictionary<string, (Car, float, Func<float, DriverInput>)> drives, ITestOutputHelper output)
    {
        if (Environment.GetEnvironmentVariable("RECORD") is { Length: > 0 })
        {
            var d = new DirectoryInfo(AppContext.BaseDirectory);
            while (!File.Exists(Path.Combine(d!.FullName, "Tests.csproj"))) d = d.Parent;
            File.WriteAllLines(Path.Combine(d.FullName, file), drives.SelectMany(n => Drive(n.Value).Select(r => n.Key + " " + string.Join(' ', r.Select(v => v.ToString("R", CultureInfo.InvariantCulture))))));
            return;
        }
        var recorded = Read(file).Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(l => l.Trim().Split(' ')).GroupBy(w => w[0])
            .ToDictionary(g => g.Key, g => g.Select(w => Array.ConvertAll(w[1..], v => float.Parse(v, CultureInfo.InvariantCulture))).ToList());
        Assert.Equal(drives.Keys.Order(), recorded.Keys.Order());
        // room for other processors, which round differently
        var room = new[] { .03f, .03f, .003f, .01f, .002f, .001f, .001f, .03f, .03f };
        foreach (var (name, rows) in recorded)
        {
            var now = Drive(drives[name]);
            Assert.Equal(rows.Count, now.Count);
            var most = new float[room.Length];
            for (int i = 0; i < rows.Count; i++)
                for (int k = 0; k < room.Length; k++) most[k] = Math.Max(most[k], MathF.Abs(now[i][k] - rows[i][k]));
            output.WriteLine($"{name}: largest difference in x, y, heading, speed, height, pitch, roll and two loads: {string.Join(", ", most)}");
            for (int k = 0; k < room.Length; k++) Assert.True(most[k] <= room[k], $"{name}: value {k} is off by {most[k]}");
        }
    }
}
