using CityCelTest;
using Daylight;

namespace CityCli.Commands;

static class ShotCommand
{
    public static (string, int) Run(string[] argv)
    {
        var args = new Arguments("shot", argv, 1, 1000, "hour", "dir", "plan", "land", "sharpness", "msaa", "draws?", "kinds");
        DrawList.Rows(args);
        // one spot written without quotes
        var spots = args.Positional.Count > 1 && args.Positional.All(p => !p.Contains(' ')) ? new List<string> { string.Join(' ', args.Positional) } : args.Positional;
        string? hour = args.Get("hour");
        double? time = hour == null ? null : Day.Clock(hour) ?? throw args.Wrong($"--hour needs a time such as 17:45, not '{hour}'");
        City.Open(args.Get("plan"), args.Get("land"));
        var region = City.Build();
        var shots = spots.Select(s => Spot.Read(s, region) with { Name = FileName(s, hour), Label = string.Join(' ', Words(s)) }).ToArray();
        var folder = Path.GetFullPath(args.Get("dir") ?? Path.Combine(CityFiles.Root, "out", "shots"));
        var missing = City.ToExport(region);
        Blender.Export(missing);
        var built = CityGame.Play(region);           // once: it puts its places into the region
        CityGame.Take(new CityRuns(shots, folder, time)
        {
            Built = built,
            Super = args.Get("sharpness") is { } sharp ? float.Parse(sharp, System.Globalization.CultureInfo.InvariantCulture) : null,
            Samples = args.Get("msaa") is { } msaa ? int.Parse(msaa) : null,
        });
        string draws = args.Get("draws") == null ? "" : "\n" + DrawList.Of(built, folder, time, shots);
        return ((missing.Length > 0 ? $"exported first: {string.Join(", ", missing)}\n" : "") + string.Join("\n", shots.Select(s => Path.Combine(folder, s.Name + ".png"))) + draws, 0);
    }

    static string[] Words(string spot) => spot.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
    static string FileName(string spot, string? hour) => string.Join('_', Words(spot).Where(w => w is not ("at" or "from"))) + (hour == null ? "" : "_" + hour.Replace(":", ""));
}
