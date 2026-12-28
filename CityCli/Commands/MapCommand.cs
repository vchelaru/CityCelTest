using CityCelTest;

namespace CityCli.Commands;

static class MapCommand
{
    public static (string, int) Run(string[] argv)
    {
        var args = new Arguments("map", argv, 0, 1, "out");
        City.Open();
        var region = City.Build();
        var hub = args.Positional.FirstOrDefault();
        if (hub != null && !region.Plan.Hubs.Exists(h => h.Name == hub)) throw args.Wrong($"there is no hub '{hub}'. Hubs: {string.Join(", ", region.Plan.Hubs.Select(h => h.Name))}");
        var path = Path.GetFullPath(args.Get("out") ?? Path.Combine(CityFiles.Root, "out", hub == null ? "map.png" : $"map_{hub}.png"));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        CityGame.Take(new CityGame.MapOrder(hub, path));
        return (path, 0);
    }
}
