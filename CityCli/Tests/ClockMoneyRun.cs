using CityCelTest;
using CityCli;
using Microsoft.Xna.Framework.Input;

/// <summary>
/// The clock and the money at the top right, in the real city: what shows while money comes in, and where the plates are with and without the clock.
/// With a folder: pictures at noon and at night, of the corner in every frame of a gain (gain_times.txt: the second of each), with the goal of a quest and a notice, under Esc and while somebody talks, and with little and with much money (has_5, has_999999999).
/// </summary>
static class ClockMoneyRun
{
    public static string Play(string? folder)
    {
        City.Open();
        var game = CityGame.Take(new CityRuns([new("", "", 0, 0, 0)], "out", null, size: new(1280, 720)) { Traffic = folder != null });
        game.Runs = new CityRuns(Array.Empty<string>());
        game.Name("Alex");
        if (folder != null) Directory.CreateDirectory(folder);
        var lines = new List<string>();
        var down = (List<Keys>)typeof(Keyboard).GetField("_keys", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!.GetValue(null)!;
        void Frames(int count) { for (int i = 0; i < count; i++) game.RunOneFrame(); }
        bool Until(Func<bool> there, double most = 40) { for (var since = System.Diagnostics.Stopwatch.StartNew(); !there() && since.Elapsed.TotalSeconds < most;) game.RunOneFrame(); return there(); }
        void Press(Keys key) { down.Add(key); game.RunOneFrame(); down.Remove(key); game.RunOneFrame(); }
        void See(string what) { if (folder != null) Capture.Save(game.GraphicsDevice, Path.Combine(folder, $"{what}.png")); }
        void Say(string what) => lines.Add($"{what}: {game.Dashboard.MoneyShown} | {game.Dashboard.CornerShown}");
        foreach (var (hour, name) in folder == null ? [("13:00", "day")] : new[] { ("22:40", "night"), ("13:00", "day") })
        {
            game.Load(GameState.Parse($"state guide\nhour {hour}\nmode story\nmoney 12300\n{(folder == null ? "" : "finished opening birthday\n")}")[0]);
            Until(() => !game.StateComes);
            Until(() => game.Cover == 0 && !game.Jumps);
            Frames(folder == null ? 5 : 60);
            See(name);
        }
        Say("drive");
        game.Purse.Earn(2550);                                              // the purse itself tells the plate
        // the six steps, by the game's own clock: the plate opens, the line appears, stands, is counted over, goes, and the plate closes
        string before = "";
        bool Line() => game.Dashboard.MoneyShown.Contains('+');
        int High() => int.Parse(System.Text.RegularExpressions.Regex.Match(game.Dashboard.CornerShown, @"; \d+x(\d+) at").Groups[1].Value);
        int small = High();
        var clock = System.Diagnostics.Stopwatch.StartNew();
        // with a folder every frame of the corner is kept and written afterwards, so that the pictures don't slow down what they show
        const int Wide = 420, Tall = 260;
        var kept = new List<(Microsoft.Xna.Framework.Color[] Corner, double At)>();
        void Frame()
        {
            game.RunOneFrame();
            if (folder == null || kept.Count >= 900) return;
            var all = Capture.Pixels(game.GraphicsDevice);
            var corner = new Microsoft.Xna.Framework.Color[Wide * Tall];
            for (int y = 0; y < Tall; y++)
                for (int x = 0; x < Wide; x++) corner[y * Wide + x] = new(all[y * 1280 + 1280 - Wide + x], 255);
            kept.Add((corner, clock.Elapsed.TotalSeconds));
        }
        Frame();
        Frame();
        Say("opens");
        while (!Line() && clock.Elapsed.TotalSeconds < 5) { before = game.Dashboard.CornerShown; Frame(); }
        lines.Add($"open: {before}");                                       // the frame before the line shows
        Say("paid");
        double appeared = clock.Elapsed.TotalSeconds;
        int least = High();
        string all = game.Dashboard.MoneyShown;
        while (game.Dashboard.MoneyShown == all && clock.Elapsed.TotalSeconds < 10) { Frame(); least = Math.Min(least, High()); }
        lines.Add(FormattableString.Invariant($"stood: {clock.Elapsed.TotalSeconds - appeared:0.0}"));
        Say("counts");
        double counts = clock.Elapsed.TotalSeconds;
        while (Line() && clock.Elapsed.TotalSeconds < 15) { Frame(); if (Line()) least = Math.Min(least, High()); }
        lines.Add(FormattableString.Invariant($"counted: {clock.Elapsed.TotalSeconds - counts:0.0}, least {least}"));
        Say("gone");
        double gone = clock.Elapsed.TotalSeconds;
        while (High() != small && clock.Elapsed.TotalSeconds < 20) Frame();
        lines.Add(FormattableString.Invariant($"closed: {clock.Elapsed.TotalSeconds - gone:0.00}"));
        for (int i = 0; i < 30; i++) Frame();
        Say("later");
        // the clock's plate is its own: it stays as it is at every time and with any money, and only the money's grows
        foreach (var (hour, yen) in new[] { ("9:59", 5L), ("13:00", 5L), ("20:08", 999_999_999L) })
        {
            game.Day.Set(Daylight.Day.Clock(hour)!.Value);
            game.Purse.Be(yen);
            Frames(3);
            Say("has");
            See($"has_{yen}");
        }
        game.Day.Set(Daylight.Day.Clock("13:00")!.Value);                  // as it was, for the pictures that follow
        game.Purse.Be(14850);
        Frames(3);
        for (int i = 0; i < kept.Count; i++) Png.Save(Path.Combine(folder!, $"gain_{i:000}.png"), kept[i].Corner, Wide, Tall);
        if (folder != null) File.WriteAllLines(Path.Combine(folder, "gain_times.txt"), kept.Select(k => FormattableString.Invariant($"{k.At:0.000}")));
        if (folder == null) return string.Join('\n', lines);

        Press(Keys.Escape);
        Frames(20);
        See("esc");
        Press(Keys.Escape);
        Frames(10);
        Press(Keys.V);
        Frames(20);
        See("haze");
        Press(Keys.V);
        Frames(5);
        var story = game.Story;
        game.Put(story.Book.Spots.First(p => p.Opens == "gas_station").Place, 0, "test");
        Until(() => game.Cover == 0 && !game.Jumps);
        Until(() => game.StoryView.Seen.Contains("hint"), 20);
        Press(Keys.Enter);
        Frames(90);
        See("shop");
        Press(Keys.Escape);
        Frames(60);
        game.PlayQuest(story.Book.Played.Find(q => q.Quest.Name == "birthday")!, "morning");
        for (var since = System.Diagnostics.Stopwatch.StartNew(); since.Elapsed.TotalSeconds < 30 && !game.StoryView.Talks;) game.RunOneFrame();
        game.StoryView.Finish();
        Frames(20);
        Say("talk");
        See("talk");
        story.Leave();
        Frames(30);
        game.PlayQuest(story.Book.Played.Find(q => q.Quest.Name == "birthday")!, "at_farm");
        for (var since = System.Diagnostics.Stopwatch.StartNew(); since.Elapsed.TotalSeconds < 8; game.RunOneFrame())
            if (game.StoryView.Talks) { game.StoryView.Finish(); Press(Keys.Enter); }
        game.Notify("Mika is here", null, 5);
        Frames(20);
        See("whole");
        story.Leave();
        Frames(30);
        return string.Join('\n', lines);
    }
}
