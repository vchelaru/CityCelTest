using CityCli;
using CityCelTest;
using CityCli.Commands;

/// <summary>States of states.txt one after the other in one game, as "citycli state" goes to them, and then the first of them as a start with --state does.</summary>
static class StateRun
{
    public static string Play(string[] names)
    {
        City.Open();
        var game = CityGame.Take(new CityRuns([new("", "", 0, 0, 0, Map: true)], "out", null, size: new(1280, 720)) { Traffic = true });
        game.ShowMap(false);
        game.Runs = new CityRuns(Array.Empty<string>());
        string Now(GameState state)
        {
            string shows = StateCommand.Take(game, state, Path.Combine("out", $"{state.Name}.png"));
            return $"{shows[(shows.IndexOf(".png  ") + 6)..]}; {(game.InStoryMode ? "story" : game.JustDriving ? "free" : "none")}, {string.Join(' ', game.Story.Finished)}, hints {game.Dashboard.Hints}";
        }
        var lines = names.Select(n => $"{n}: {Now(GameState.Read(n))}").ToList();
        try
        {
            game.Runs = new CityRuns(["--state", names[0]]);
            game.BeginLoading();
            for (var since = System.Diagnostics.Stopwatch.StartNew(); (game.RingShows != null || game.StateComes) && since.Elapsed.TotalSeconds < 120;) game.RunOneFrame();
            for (int i = 0; i < 5; i++) game.RunOneFrame();
            lines.Add($"--state: {game.Pause.Words}; money {game.Dashboard.MoneyShown}");
        }
        finally
        {
            game.Runs = new CityRuns(Array.Empty<string>());
            game.AsNew();
        }
        lines.Add($"a new game after it: {(game.Pause.Open ? "A WINDOW" : "no window")}, {(game.InStoryMode ? "STORY MODE" : "no mode")}, {game.Story.Finished.Count()} finished");
        return string.Join('\n', lines);
    }
}
