using CityCelTest;

namespace CityCli.Commands;

/// <summary>Pictures of models put into the city by a file, see Stage.</summary>
static class StageCommand
{
    public static (string, int) Run(string[] argv)
    {
        var args = new Arguments("stage", argv, 1, 1, "dir", "hour");
        City.Open();
        var stage = Stage.Read(args.Positional[0]);
        var folder = Path.GetFullPath(args.Get("dir") ?? Path.Combine(CityFiles.Root, "out", "stage"));
        CityGame.Take(new CityRuns(stage.Shots, folder, args.Get("hour") is { } h ? Daylight.Day.Clock(h) : null, size: stage.Size));
        return (string.Join("\n", stage.Shots.Select(s => Path.Combine(folder, s.Name + ".png"))), 0);
    }
}
