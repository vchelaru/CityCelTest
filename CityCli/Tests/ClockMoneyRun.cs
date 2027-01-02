using CityCelTest;
using CityCli;
using Microsoft.Xna.Framework.Input;

/// <summary>
/// For the proposal of the clock and the money at the top right: pictures of each arrangement (Dashboard.Corner, 0 is as it was) in the real city, at noon and at night,
/// alone, with the goal of a quest and a notice, and while money comes in. which: the numbers to draw, such as "134"; none is all.
/// </summary>
static class ClockMoneyRun
{
    public static string Play(string folder, string? which)
    {
        City.Open();
        var game = CityGame.Take(new CityRuns([new("", "", 0, 0, 0)], "out", null, size: new(1280, 720)) { Traffic = true });
        game.Runs = new CityRuns(Array.Empty<string>());
        game.Name("Alex");
        Directory.CreateDirectory(folder);
        var lines = new List<string>();
        var down = (List<Keys>)typeof(Keyboard).GetField("_keys", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!.GetValue(null)!;
        void Frames(int count) { for (int i = 0; i < count; i++) game.RunOneFrame(); }
        bool Until(Func<bool> there, double most = 40) { for (var since = System.Diagnostics.Stopwatch.StartNew(); !there() && since.Elapsed.TotalSeconds < most;) game.RunOneFrame(); return there(); }
        void Press(Keys key) { down.Add(key); game.RunOneFrame(); down.Remove(key); game.RunOneFrame(); }
        void See(string what) => Capture.Save(game.GraphicsDevice, Path.Combine(folder, $"{what}.png"));
        void State(string hour)
        {
            game.Load(GameState.Parse($"state guide\nhour {hour}\nmode story\nmoney 12300\nfinished opening birthday\n")[0]);
            Until(() => !game.StateComes);
            Until(() => game.Cover == 0 && !game.Jumps);
            Frames(60);
        }
        var story = game.Story;
        foreach (char c in which ?? "01234")
        {
            int n = c - '0';
            Dashboard.Corner = n;
            foreach (var (hour, name) in new[] { ("22:40", "night"), ("13:00", "day") })
            {
                State(hour);
                game.Dashboard.Again();
                Frames(20);
                See($"{n}_{name}");
            }
            lines.Add($"{n}: {game.Dashboard.MoneyShown}");
            // money comes in: a picture every third frame, for two and a half seconds
            game.Purse.Earn(2550); game.Dashboard.Gain(2550);
            for (int i = 0; i < 50; i++) { Frames(3); See($"{n}_gain_{i:00}"); }
            // the goal of a quest and a notice, with a gain showing
            game.PlayQuest(story.Book.Played.Find(q => q.Quest.Name == "birthday")!, "at_farm");
            for (var since = System.Diagnostics.Stopwatch.StartNew(); since.Elapsed.TotalSeconds < 8; game.RunOneFrame())
                if (game.StoryView.Talks) { game.StoryView.Finish(); Press(Keys.Enter); }
            game.Dashboard.Again();
            game.Notify("Mika is here", null, 5);
            Frames(20);
            See($"{n}_whole");
            game.Purse.Earn(2550); game.Dashboard.Gain(2550);
            Frames(20);
            See($"{n}_whole_gain");
            story.Leave();
            Frames(30);
        }
        return string.Join('\n', lines);
    }
}
