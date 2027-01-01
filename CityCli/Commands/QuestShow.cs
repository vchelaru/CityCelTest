using CarPhysics;
using CityCelTest;
using Stories;
using Traffic;

namespace CityCli.Commands;

/// <summary>
/// Plays a quest of quests/ in a hidden game, and the quests that begin at its end, and saves a picture of each line, of each drive, and of each failure with the drive that begins again after it.
/// All of them are on one sheet too, each with its number, its point and its row in the spreadsheet.
/// </summary>
static class QuestShow
{
    const float Speed = 40 / 3.6f;
    const int Columns = 4;
    /// <summary>The game of the run before, in a game that stays open, while it is still in the same city.</summary>
    internal static CityGame? _game;
    static readonly float[] OnTheWay = [.02f, .35f, .7f];                       // shares of a drive, and of a move of the camera

    /// <summary>from: the point that it begins at, or null for its first row. only: it ends where that point does.</summary>
    public static string Run(CityGen.Region region, string name, string folder, Microsoft.Xna.Framework.Point size, string? from = null, bool only = false)
    {
        Directory.CreateDirectory(folder);
        bool again = OpenGame.Same && _game != null && _game.AsNew();        // in a game that stays open: the one of the run before, in the same city
        var game = _game!;
        if (!again)
        {
            Blender.Export(City.ToExport(region));
            game = CityGame.Take(new CityRuns([new CityRuns.Shot("", "", 0, 0, 0, Map: true)], "out", null, size: size) { Traffic = true });
            game.ShowMap(false);
            game.Runs = new CityRuns(Array.Empty<string>());
        }
        _game = OpenGame.Serves ? game : null;
        var (story, taken, cells, pan, panned, failed) = (game.Story, new List<string>(), new List<Microsoft.Xna.Framework.Color[]>(), 0, 1f, 0);
        var playing = story.Book.Played.Find(q => q.Quest.Name == name)!;
        string? fails = null;                                                   // the failure that shows now
        if (again && from == null) game.ToStart();                              // where a new game has the car
        int jumped = game.Jumped;
        game.PlayQuest(playing, from);
        for (var since = System.Diagnostics.Stopwatch.StartNew(); story.Passes; game.RunOneFrame())
            if (since.Elapsed.TotalMinutes > 3) throw new CliError($"{name} stopped in the rows above {from}");
        if (again && from != null && game.Jumped == jumped)                     // no row above put the car anywhere: it stands where the run before left it
        {
            game.ToStart();
            for (int i = 0; i < 30; i++) game.RunOneFrame();
        }
        for (var since = System.Diagnostics.Stopwatch.StartNew(); story.Playing is { } now; game.RunOneFrame())
        {
            if (story.Passes) continue;
            if (only && (now != playing || now.Rows[story.Row].Point != from)) break;
            if (now != playing)
            {
                (playing, failed) = (now, 0);
                since.Restart();
                taken.Add($"the quest {now.Quest.Name} begins");
            }
            if (since.Elapsed.TotalMinutes > 3) throw new CliError($"{now.Quest.Name} stopped at {Where()}");
            if (game.Pause.Open)
            {
                Picture("asks the name");
                game.Pause.Answer("Alex");
            }
            else if (game.Panned < 1)
            {
                pan = game.Panned < panned ? 0 : pan;
                panned = game.Panned;
                if (pan < OnTheWay.Length && panned >= OnTheWay[pan]) Picture($"the camera moves, {OnTheWay[pan++] * 100:0} % of the way");
            }
            else if (story.Doing!.Drives)
            {
                if (game.Jumps || game.Cover > 0 || game.Darkens) continue;
                if (fails is { } after)
                {
                    fails = null;
                    Picture($"the drive begins again after {after}");
                }
                if (failed < story.Watched)
                {
                    fails = $"the failure of row {now.Lines[Enumerable.Range(0, story.Row).Where(r => now.Rows[r].Action is QuestWatch).ElementAt(failed)]}";
                    story.FailNow(failed++);
                }
                else
                {
                    Drive();
                    failed = 0;
                }
            }
            else if (game.StoryView.Talks)
            {
                game.StoryView.Finish();
                Picture($"{(fails == null ? "" : $"{fails}, made to happen: ")}{story.Speaker}{(story.Mood == "" ? "" : $" ({story.Mood})")}: {story.Text}");
                game.StoryView.Press();
            }
        }
        bool ended = story.Playing == null;
        story.Leave();                                                          // after one point alone: the tests share a game, and what a quest hides would stay hidden
        for (int i = 0; i < 3 || game.Darkens || game.Cover > 0; i++) game.RunOneFrame();
        if (ended) Picture("after it");
        string sheet = Path.Combine(folder, $"{name}_sheet.png");
        var all = new Sheet(sheet, Columns, cells.Count);
        for (int i = 0; i < cells.Count; i++) all.Add(game.GraphicsDevice, i, cells[i]);
        taken.Add($"{sheet}  all {cells.Count} pictures, each with its number, point and row");
        return string.Join('\n', taken);

        string Where() => story.Playing is { } q ? $"{q.Rows[story.Row].Point}, row {q.Lines[story.Row]}" : "the end";

        // The file is what the player sees. On the sheet it has its number and where it is in the table.
        void Picture(string what)
        {
            for (int i = 0; i < 12; i++) game.RunOneFrame();                    // the picture is that of the frame before, and rain shows only after some
            string file = Path.Combine(folder, $"{name}_{cells.Count + 1:00}.png");
            Capture.Save(game.GraphicsDevice, file);
            string where = Where(), dark = game.Dark >= 1 ? ", the scene is dark" : "";
            game.Caption = $"{cells.Count + 1:00} {story.Playing?.Quest.Name ?? name}: {where}{(fails != null ? ", FAILS" : what.StartsWith("the drive begins again") ? ", AGAIN" : "")}{(dark == "" ? "" : ", DARK")}";
            for (int i = 0; i < 2; i++) game.RunOneFrame();
            cells.Add(Capture.Pixels(game.GraphicsDevice));
            game.Caption = null;
            taken.Add($"{file}  {where}: {what}{dark}");
        }

        void Drive()
        {
            var (quest, goal) = (story.Current!, story.Active(story.Current!)!.Place);
            var driver = new Driver(new RoadMap(game.Region), game.Cars, goal, Speed, game.CarNow);
            for (int i = 0; i < 120; i++) game.RunOneFrame();
            float all = 0, driven = 0, hardest = 0;
            int next = 0;
            while (story.Doing is { Drives: true })
            {
                game.Drive(driver.Next(game.CarNow), (float)Car.Step);
                driven += (float)Car.Step;
                all = Math.Max(all, driver.Left);
                if (next < OnTheWay.Length && all > 0 && 1 - driver.Left / all >= OnTheWay[next]) { next++; Picture(FormattableString.Invariant($"driving, {driven:0} s on the way")); }
                if (driver.Lost || driven > 400) throw new CliError($"{quest.Title}: the way to {goal} ends at {game.Car.InWorld}: {(driver.Lost ? "no road leads there" : driver.Why)}");
                story.Drive(game.Car.InWorld, game.Car.Speed);
                game.StepQuest((float)Car.Step);
                hardest = Math.Max(hardest, game.DamagePercent);
            }
            taken.Add(FormattableString.Invariant($"arrived after {driven:0} s at 40 km/h, damage {hardest:0} %"));
        }
    }
}
