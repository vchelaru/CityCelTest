using CityCelTest;

namespace CityCli.Commands;

static class MapCommand
{
    public static (string, int) Run(string[] argv)
    {
        var args = new Arguments("map", argv, 0, 1, "out", "plan", "land", "lanes?", "heights?", "signs?");
        if (args.Get("signs") != null) return (Signs(args), 0);
        City.Open(args.Get("plan"), args.Get("land"));
        var region = City.Build();
        var hub = args.Positional.FirstOrDefault();
        if (hub != null && !region.Plan.Hubs.Exists(h => h.Name == hub)) throw args.Wrong($"there is no hub '{hub}'. Hubs: {string.Join(", ", region.Plan.Hubs.Select(h => h.Name))}");
        if (args.Get("lanes") != null && (hub == null || region.Plan.Hubs.First(h => h.Name == hub).Roads.Count == 0)) throw args.Wrong("--lanes needs a hub with roads");
        if (args.Get("heights") != null && (hub == null || region.Plan.Land?.Town(hub) == null)) throw args.Wrong("--heights needs a hub that has a town line in land.txt");
        if (args.Get("heights") != null && args.Get("lanes") != null) throw args.Wrong("--heights and --lanes are two pictures: ask for one at a time");
        var path = Path.GetFullPath(args.Get("out") ?? Path.Combine(CityFiles.Root, "out", hub == null ? "map.png" : args.Get("heights") != null ? $"map_{hub}_heights.png" : $"map_{hub}.png"));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        CityGame.Take(new CityGame.MapOrder(hub, path, args.Get("lanes") != null, args.Get("heights") != null, CityGame.Play(region)));
        return (path, 0);
    }

    /// <summary>The sheet of all signs with numbers, and beside it the file that says what each number is meant to be.</summary>
    static string Signs(Arguments args)
    {
        if (args.Positional.Count > 0 || args.Get("lanes") != null || args.Get("heights") != null || args.Get("plan") != null || args.Get("land") != null) throw args.Wrong("--signs stands alone, or with --out");
        var path = Path.GetFullPath(args.Get("out") ?? Path.Combine(CityFiles.Root, "out", "signs.png"));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var kinds = MapSigns.Kinds;
        var (pixels, wide, high) = MapSigns.Sheet(kinds, 32);
        Png.Save(path, pixels.Select(p => new Microsoft.Xna.Framework.Color(p.X, p.Y, p.Z)).ToArray(), wide, high);
        var key = Path.ChangeExtension(path, ".txt");
        File.WriteAllLines(key, kinds.Select((k, i) => $"{i + 1} {k}"));
        return $"{path}\n{key}";
    }
}
