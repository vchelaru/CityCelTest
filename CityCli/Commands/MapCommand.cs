using CityCelTest;

namespace CityCli.Commands;

static class MapCommand
{
    public static (string, int) Run(string[] argv)
    {
        var args = new Arguments("map", argv, 0, 1, "out", "plan", "land", "lanes?");
        City.Open(args.Get("plan"), args.Get("land"));
        var region = City.Build();
        var hub = args.Positional.FirstOrDefault();
        if (hub != null && !region.Plan.Hubs.Exists(h => h.Name == hub)) throw args.Wrong($"there is no hub '{hub}'. Hubs: {string.Join(", ", region.Plan.Hubs.Select(h => h.Name))}");
        if (args.Get("lanes") != null && (hub == null || region.Plan.Hubs.First(h => h.Name == hub).Roads.Count == 0)) throw args.Wrong("--lanes needs a hub with roads");
        var path = Path.GetFullPath(args.Get("out") ?? Path.Combine(CityFiles.Root, "out", hub == null ? "map.png" : $"map_{hub}.png"));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        CityGame.Take(new CityGame.MapOrder(hub, path, args.Get("lanes") != null));
        return (path, 0);
    }
}
