using CityCelTest;

namespace CityCli.Commands;

static class MapCommand
{
    public static (string, int) Run(string[] argv)
    {
        var args = new Arguments("map", argv, 0, 1, "out", "plan", "land", "lanes?", "heights?");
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
}
