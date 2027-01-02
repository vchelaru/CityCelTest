using CityCelTest;
using CityCli;
using Microsoft.Xna.Framework.Input;

/// <summary>Pictures of every kind of piece of the interface, for the page of the style guide: each screen once, reached with the real keys where a key opens it.</summary>
static class UiGuideRun
{
    public static string Play(string folder)
    {
        City.Open();
        var game = CityGame.Take(new CityRuns([new("", "", 0, 0, 0, Map: true)], "out", null, size: new(1280, 720)) { Traffic = true });
        game.ShowMap(false);
        game.Runs = new CityRuns(Array.Empty<string>());
        game.Name("Alex");
        var (story, lines) = (game.Story, new List<string>());
        var down = (List<Keys>)typeof(Keyboard).GetField("_keys", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!.GetValue(null)!;
        Directory.CreateDirectory(folder);
        void Frames(int count) { for (int i = 0; i < count; i++) game.RunOneFrame(); }
        bool Until(Func<bool> there, double most = 40) { for (var since = System.Diagnostics.Stopwatch.StartNew(); !there() && since.Elapsed.TotalSeconds < most;) game.RunOneFrame(); return there(); }
        void Press(Keys key) { down.Add(key); game.RunOneFrame(); down.Remove(key); game.RunOneFrame(); }
        void Push(Buttons button) { game.HandPad = new(default, default, 0, 0, [button]); game.RunOneFrame(); game.HandPad = default; game.RunOneFrame(); }
        void See(string what)
        {
            Frames(15);
            lines.Add($"{what}: {(game.Pause.Open ? game.Pause.Words : game.StoryView.Seen)}");
            Capture.Save(game.GraphicsDevice, Path.Combine(folder, $"{what}.png"));
        }
        void Try(string what, Action go)
        {
            try { go(); } catch (Exception e) { lines.Add($"{what}: FAILED {e.GetType().Name} {e.Message}"); }
            for (int i = 0; i < 4 && game.Pause.Open; i++) { Press(Keys.Escape); Frames(5); }
        }
        void Stand(System.Numerics.Vector2 at) { game.Put(at, 0, "test"); Until(() => game.Cover == 0 && !game.Jumps); Frames(60); }
        void Shop(string opens, string what)
        {
            Stand(story.Book.Spots.First(p => p.Opens == opens).Place);
            Until(() => game.StoryView.Seen.Contains("hint"), 20);
            See(what + "_circle");
            Press(Keys.Enter);
            Frames(90);
            See(what);
            Press(Keys.Escape);
            Frames(60);
        }

        if (folder.EndsWith("more"))
        {
            game.Load(GameState.Parse("state guide\nhour 13:00\nmode free\nmoney 12300\n")[0]);
            Until(() => !game.StateComes);
            Frames(60);
            Try("cars", () => { Press(Keys.G); Frames(40); See("cars"); Press(Keys.Escape); Frames(10); });
            foreach (var (row, name) in new[] { (3, "esc_race"), (4, "esc_host"), (5, "esc_join") })
                Try(name, () =>
                {
                    Press(Keys.Escape); Frames(5);
                    for (int i = 0; i < row; i++) Press(Keys.Down);
                    Press(Keys.Enter); Frames(40); See(name);
                });
            Try("loading", () => { game.BeginLoading(); Frames(3); See("loading"); Until(() => game.RingShows == null, 120); });
            return string.Join('\n', lines);
        }
        game.Load(GameState.Parse("state guide\nhour 13:00\nmode story\nmoney 12300\nfinished opening birthday\n")[0]);
        Until(() => !game.StateComes);
        Frames(60);
        See("roam");
        Try("quests", () => { Press(Keys.J); See("quests"); Press(Keys.J); });
        Try("cars", () => { Press(Keys.G); Frames(30); See("cars"); Press(Keys.Escape); Frames(10); });
        Try("haze", () => { Press(Keys.V); See("haze"); Press(Keys.V); });
        Try("clouds", () => { Press(Keys.K); See("clouds"); Press(Keys.K); });
        Try("map", () => { Press(Keys.M); Frames(30); See("map"); Press(Keys.M); });
        Try("notice", () =>
        {
            typeof(CityGame).GetMethod("Notify", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.Invoke(game, ["Mika is here", null, 5f]);
            See("notice");
        });
        Try("esc", () =>
        {
            Press(Keys.Escape); See("esc");
            foreach (var (row, name) in new[] { (2, "esc_stories"), (4, "esc_host"), (5, "esc_join") })
            {
                for (int i = 0; i < row; i++) Press(Keys.Down);
                Press(Keys.Enter); Frames(20); See(name);
                Press(Keys.Escape); Frames(5);
                if (!game.Pause.Open) Press(Keys.Escape);
                for (int i = 0; i < row; i++) Press(Keys.Up);
            }
        });
        Try("note", () => { game.Pause.AskNote(3, _ => { }); See("mark_note"); });
        Try("name", () => { game.Pause.AskName(() => { }); See("name"); });
        Try("name_pad", () => { Push(Buttons.DPadDown); Frames(5); game.Pause.AskName(() => { }); See("name_pad"); Push(Buttons.B); Press(Keys.Down); });
        foreach (var (opens, what) in new[] { ("mod_shop", "mods"), ("paint_shop", "paint"), ("gas_station", "gas"), ("repair_shop", "repair") })
            Try(what, () => Shop(opens, what));
        Try("talk", () =>
        {
            game.PlayQuest(story.Book.Played.Find(q => q.Quest.Name == "birthday")!, "morning");
            int said = 0;
            for (var since = System.Diagnostics.Stopwatch.StartNew(); said < 3 && since.Elapsed.TotalSeconds < 60; game.RunOneFrame())
                if (game.StoryView.Talks) { game.StoryView.Finish(); See($"talk_{++said}"); Press(Keys.Enter); }
            story.Leave();
            Frames(30);
            game.PlayQuest(story.Book.Played.Find(q => q.Quest.Name == "birthday")!, "at_farm");
            for (var since = System.Diagnostics.Stopwatch.StartNew(); said < 5 && since.Elapsed.TotalSeconds < 60; game.RunOneFrame())
                if (game.StoryView.Talks) { game.StoryView.Finish(); See($"talk_{++said}"); Press(Keys.Enter); }
            Frames(120);
            See("drive");
            Press(Keys.J); See("quests_running"); Press(Keys.J);
            story.Leave();
            Frames(30);
        });
        Try("title", () => { game.ToTitle(); Frames(120); See("title"); });
        return string.Join('\n', lines);
    }
}
