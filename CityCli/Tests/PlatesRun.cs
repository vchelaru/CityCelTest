using CityCelTest;
using CityCli;
using Microsoft.Xna.Framework.Input;

/// <summary>
/// The plates at the top in the game that the tests share: a notice, a long one that is broken, and that it is gone after its time. With a folder, in the real city: pictures of them and of
/// the goal and the wrap-up of a quest.
/// </summary>
static class PlatesRun
{
    public static string Play(string? folder)
    {
        City.Open();
        var game = CityGame.Take(new CityRuns([new("", "", 0, 0, 0)], "out", null, size: new(1280, 720)) { Traffic = folder != null });
        game.Runs = new CityRuns(Array.Empty<string>());
        var lines = new List<string>();
        void Frames(int count) { for (int i = 0; i < count; i++) game.RunOneFrame(); }
        bool Until(Func<bool> there, double most = 40) { for (var since = System.Diagnostics.Stopwatch.StartNew(); !there() && since.Elapsed.TotalSeconds < most;) game.RunOneFrame(); return there(); }
        void See(string what)
        {
            if (folder == null) return;
            Directory.CreateDirectory(folder);
            Frames(15);
            Capture.Save(game.GraphicsDevice, Path.Combine(folder, $"{what}.png"));
        }
        if (folder != null)
        {
            game.Name("Alex");
            game.Load(GameState.Parse("state guide\nhour 13:00\nmode story\nmoney 12300\nfinished opening birthday\n")[0]);
            Until(() => !game.StateComes);
            Frames(60);
        }
        Until(() => game.Cover == 0 && !game.Jumps);
        Frames(5);
        game.Notify("Mika is here", null, 5);
        Frames(3);
        lines.Add($"notice: {game.NoticePlate}");
        See("notice");
        game.Notify("Mika is here, with another version of the game. Some things may look different", null, 5);
        Frames(3);
        lines.Add($"long: {game.NoticePlate}");
        See("notice_long");
        game.Notify("Go!", null, 0);
        Frames(3);
        lines.Add($"after its time: {game.NoticePlate}");
        if (folder == null) return string.Join('\n', lines);

        var story = game.Story;
        var down = (List<Keys>)typeof(Keyboard).GetField("_keys", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!.GetValue(null)!;
        void Press(Keys key) { down.Add(key); game.RunOneFrame(); down.Remove(key); game.RunOneFrame(); }
        game.PlayQuest(story.Book.Played.Find(q => q.Quest.Name == "birthday")!, "at_farm");
        for (var since = System.Diagnostics.Stopwatch.StartNew(); since.Elapsed.TotalSeconds < 8; game.RunOneFrame())
            if (game.StoryView.Talks) { game.StoryView.Finish(); Press(Keys.Enter); }
        game.Notify("Mika has left", null, 5);
        See("goal");
        story.Leave();
        Frames(30);
        game.StoryView.WrapUp("Grandma's birthday", 2550, 300, 14550);
        See("wrapup");
        return string.Join('\n', lines);
    }
}
