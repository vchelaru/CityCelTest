namespace CityCelTest;

/// <summary>What a player chose, kept on this computer: a line for each, such as "sharpness 0.5" and "name Alex". Without a file it holds until the game ends.</summary>
public static class KeptSettings
{
    public static string? Read(string? file, string what) => Lines(file).Find(l => l.StartsWith(what + " "))?[(what.Length + 1)..];

    public static void Write(string? file, string what, string value)
    {
        if (file == null) return;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllLines(file, Lines(file).Where(l => !l.StartsWith(what + " ")).Append($"{what} {value}"));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    static List<string> Lines(string? file)
    {
        try { return file != null && File.Exists(file) ? [.. File.ReadAllLines(file)] : []; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return []; }
    }
}

/// <summary>Things that belong to a car, in a line of KeptSettings: "mods cars/kei.txt ram_bar; cars/van.txt ram_bar". Also what belongs to a quest: "played tofu_job 12; pizza_job 3".</summary>
public static class CarsKept
{
    public static IEnumerable<(string Car, string What)> Pairs(string? file, string what) =>
        (KeptSettings.Read(file, what) ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(p => p.Split(' ', 2)).Where(p => p.Length == 2).Select(p => (p[0], p[1])).Distinct();

    public static void Write(string? file, string what, IEnumerable<(string Car, string What)> all) => KeptSettings.Write(file, what, string.Join("; ", all.Select(a => $"{a.Car} {a.What}")));
}
