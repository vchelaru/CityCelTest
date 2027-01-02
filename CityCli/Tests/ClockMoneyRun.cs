using CityCelTest;
using CityCli;
using Microsoft.Xna.Framework.Input;

/// <summary>
/// The clock and the money at the top right, in the real city: what shows while money comes in, and where the plates are with and without the clock.
/// With a folder: pictures at noon and at night, of a gain every third frame, with the goal of a quest and a notice, under Esc and while somebody talks.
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
        game.Purse.Earn(2550);
        game.Dashboard.Gain(2550);
        Frames(2);
        Say("paid");
        if (folder == null) Until(() => !game.Dashboard.MoneyShown.Contains('+'), 10);     // the game's own clock counts it, two seconds
        else for (int i = 0; i < 50; i++) { Frames(3); See($"gain_{i:00}"); }
        Say("later");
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
