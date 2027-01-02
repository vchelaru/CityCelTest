using CityCelTest;
using CityCli;
using Microsoft.Xna.Framework.Input;
using Stories;
using Flat = System.Numerics.Vector2;

/// <summary>
/// The tip of a delivery in time, in the game with the real keys: the offer with its line, the goal plate with the bar and the time that is left, a delivery in time, which pays
/// two green lines, and a late one, which pays one and says nothing about it. "tip [folder] [pay]" works in any folder with a spot that plays a quest with a row tip.
/// With a folder: pictures, and the corner in every frame of the pay in time (paid_000.png ..., paid_times.txt: the second of each). With a pay, as "¥2,460": the delivery in time
/// is the one whose offer says so, and others are declined until it comes.
/// The time of the drive goes by as the game counts it, without driving it: StepQuest, as a run of talk does.
/// </summary>
static class TipRun
{
    static string F(FormattableString s) => FormattableString.Invariant(s);

    public static string Play(string? folder, string? wanted = null)
    {
        City.Open();
        var game = CityGame.Take(new CityRuns([new("", "", 0, 0, 0, Map: true)], "out", null, size: new(1280, 720)) { Traffic = true });
        game.ShowMap(false);
        game.Runs = new CityRuns(Array.Empty<string>());
        game.Name("Alex");
        if (folder != null) Directory.CreateDirectory(folder);
        var lines = new List<string>();
        var job = game.Story.Book.Played.First(q => q.Rows.Any(r => r.Action is QuestActions.Tip));
        var shop = game.Story.Book.Spots.First(s => s.Plays == job.Quest.Name);
        game.Load(GameState.Parse(F($"state tip\nat {shop.Place.X},{shop.Place.Y}\nhour 13:00\nmoney 12300\n{(job.Opens!.After.Length > 0 ? $"finished {string.Join(' ', job.Opens.After)}" : "")}"))[0]);
        var story = game.Story;
        var down = (List<Keys>)typeof(Keyboard).GetField("_keys", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!.GetValue(null)!;
        void Frames(int count) { for (int i = 0; i < count; i++) game.RunOneFrame(); }
        void Until(Func<bool> there, string what)
        {
            for (var since = System.Diagnostics.Stopwatch.StartNew(); !there(); game.RunOneFrame()) if (since.Elapsed.TotalSeconds > 120) throw new InvalidOperationException($"never came: {what}: {game.StoryView.Seen}, {game.Dashboard.MoneyShown}\n{string.Join('\n', lines)}");
        }
        void Press(Keys key) { down.Add(key); game.RunOneFrame(); down.Remove(key); game.RunOneFrame(); }
        void See(string what) { if (folder != null) { Frames(12); Capture.Save(game.GraphicsDevice, Path.Combine(folder, $"{what}.png")); } }
        void Stand(Flat at) { game.Put(at, 0, "test"); Until(() => game.Cover == 0 && !game.Jumps, "the car"); Frames(60); }
        void Wait(float seconds) { for (float left = seconds; left > 0; left -= 1 / 15f) game.StepQuest(Math.Min(left, 1 / 15f)); Frames(3); }
        string Goal() => F($"{game.StoryView.Seen}, plate {game.StoryView.GoalHigh:0} high");
        // a car in the paint that the job asks for
        string file = File.ReadAllText(Path.Combine(CityFiles.Root, "quests", job.Quest.Name + ".csv"));
        if (PaintPlan.Parse(File.ReadAllText(Path.Combine(CityFiles.Root, "paint.txt")), CityFiles.Colors()).Looks.FirstOrDefault(l => file.Contains($"the car isn't {l.Name}:")) is { } look)
        {
            game.Wear(look.Name);
            game.Purse.Be(12300);
            game.Dashboard.Gain(0);
        }
        if (wanted != null) typeof(CityGame).GetField("_certain", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.SetValue(game, false);      // a state always deals the first customer

        // with a folder every frame of the corner is kept and written afterwards, so that the pictures don't slow down what they show
        const int Wide = 420, Tall = 260;
        var kept = new List<(Microsoft.Xna.Framework.Color[] Corner, double At)>();
        var clock = System.Diagnostics.Stopwatch.StartNew();
        void Frame()
        {
            game.RunOneFrame();
            if (folder == null || kept.Count >= 900 || kept.Count > 0 && clock.Elapsed.TotalSeconds - kept[^1].At < 1 / 25.0) return;
            var all = Capture.Pixels(game.GraphicsDevice);
            var corner = new Microsoft.Xna.Framework.Color[Wide * Tall];
            for (int y = 0; y < Tall; y++)
                for (int x = 0; x < Wide; x++) corner[y * Wide + x] = new(all[y * 1280 + 1280 - Wide + x], 255);
            kept.Add((corner, clock.Elapsed.TotalSeconds));
        }
        int High() => int.Parse(System.Text.RegularExpressions.Regex.Match(game.Dashboard.CornerShown, @"; \d+x(\d+) at").Groups[1].Value);

        Until(() => !game.StateComes, "the job");
        Stand(shop.Place);
        foreach (string when in new[] { "in time", "late" })
        {
            Until(() => game.StoryView.Seen.Contains("hint"), "the hint");
            Press(Keys.Enter);
            Until(() => game.Pause.Open, "the offer");
            for (int tries = 0; when == "in time" && wanted != null && !game.Pause.Words.Contains($"| {wanted} |") && tries < 60; tries++)
            {
                Press(Keys.Escape);
                Stand(shop.Place + new Flat(40, 0));
                Stand(shop.Place);
                Until(() => game.StoryView.Seen.Contains("hint"), "the hint");
                Press(Keys.Enter);
                Until(() => game.Pause.Open, "the offer");
            }
            lines.Add($"{when}, the offer: {game.Pause.Words}");
            if (when == "in time") See("offer");
            Press(Keys.Enter);
            for (var since = System.Diagnostics.Stopwatch.StartNew(); !(story.Doing is { Drives: true } && game.WayOfQuest() != null) && since.Elapsed.TotalSeconds < 120; game.RunOneFrame())
                if (game.StoryView.Talks) { game.StoryView.Finish(); Press(Keys.Enter); }
            Frames(5);
            var tip = story.Tipped!.Value;
            lines.Add($"{when}, the drive begins: {Goal()}");
            Wait(4 - (tip.Within - tip.Left));
            lines.Add($"{when}, after 4 s: {Goal()}");
            if (when == "in time") See("drive_start");
            Wait(tip.Within * 2 / 3f - 4);
            lines.Add($"{when}, a third is left: {Goal()}, seams {Panels.Seams()}, white {game.StoryView.TipBar}");
            if (when == "in time") See("drive_third");
            if (when == "late")
            {
                Wait(tip.Within / 3f - 2);
                lines.Add($"{when}, 2 s are left: {Goal()}");
                Wait(3);
                lines.Add($"{when}, the time is over: {Goal()}");
                See("drive_late");
            }
            long before = game.Purse.Money;
            int small = High();
            Stand(story.DrivesTo!.Place);
            Until(() => game.StoryView.Talks, "the customer");
            game.StoryView.Finish();
            lines.Add($"{when}, the customer: {game.StoryView.Seen}");
            if (when == "in time") See("customer");
            Press(Keys.Enter);
            Until(() => story.Playing == null, "the end");
            lines.Add($"{when}: paid {game.Purse.Money - before}");
            if (when == "in time") kept.Clear();
            for (var since = System.Diagnostics.Stopwatch.StartNew(); !game.Dashboard.MoneyShown.Contains('+') && since.Elapsed.TotalSeconds < 5;) Frame();
            lines.Add($"{when}, the pay: {game.Dashboard.MoneyShown}, plate {High()} high, {High() - small} more");
            if (when == "late") See("paid_late");
            string all = game.Dashboard.MoneyShown;
            for (var since = System.Diagnostics.Stopwatch.StartNew(); game.Dashboard.MoneyShown == all && since.Elapsed.TotalSeconds < 5;) Frame();
            lines.Add($"{when}, it counts: {game.Dashboard.MoneyShown}");
            for (var since = System.Diagnostics.Stopwatch.StartNew(); (game.Dashboard.MoneyShown.Contains('+') || High() != small) && since.Elapsed.TotalSeconds < 5;) Frame();
            for (int i = 0; i < 20; i++) Frame();
            lines.Add($"{when}, counted: {game.Dashboard.MoneyShown}, has {game.Purse.Money}, plate {High()} high");
            if (when == "in time" && folder != null)
            {
                for (int i = 0; i < kept.Count; i++) Png.Save(Path.Combine(folder, $"paid_{i:000}.png"), kept[i].Corner, Wide, Tall);
                File.WriteAllLines(Path.Combine(folder, "paid_times.txt"), kept.Select(k => F($"{k.At:0.000}")));
            }
            Stand(shop.Place + new Flat(40, 0));
            Stand(shop.Place);
        }
        return string.Join('\n', lines);
    }
}
