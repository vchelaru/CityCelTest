using CityCelTest;
using CityCli;
using Microsoft.Xna.Framework.Input;

/// <summary>Pictures of the money on the screen, for the user to judge: free roam, what came in and how it counts over, the offer, a line with an amount, Esc and the title screen.</summary>
static class MoneyRun
{
    public static string Play(string folder)
    {
        if (Environment.GetEnvironmentVariable("CITY_TAG_TURN") is { } turn) PriceTag.Turn = StoryView.SealTurn = float.Parse(turn, System.Globalization.CultureInfo.InvariantCulture);
        City.Open();
        var game = CityGame.Take(new CityRuns([new("", "", 0, 0, 0, Map: true)], "out", null, size: new(1280, 720)) { Traffic = true });
        game.ShowMap(false);
        game.Runs = new CityRuns(Array.Empty<string>());
        game.Name("Alex");
        var (story, lines) = (game.Story, new List<string>());
        var shop = story.Book.Spots.First(s => s.Plays != null);
        var job = story.Book.Played.Find(q => q.Quest.Name == shop.Plays)!;
        var down = (List<Keys>)typeof(Keyboard).GetField("_keys", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!.GetValue(null)!;
        Directory.CreateDirectory(folder);
        void Frames(int count) { for (int i = 0; i < count; i++) game.RunOneFrame(); }
        void Until(Func<bool> there, string what)
        {
            for (var since = System.Diagnostics.Stopwatch.StartNew(); !there(); game.RunOneFrame()) if (since.Elapsed.TotalSeconds > 120) throw new InvalidOperationException($"never came: {what}; {string.Join('\n', lines)}");
        }
        void Press(Keys key) { down.Add(key); game.RunOneFrame(); down.Remove(key); game.RunOneFrame(); }
        void See(string what)
        {
            Frames(15);
            lines.Add($"{what}: {(game.Pause.Open ? game.Pause.Words : game.StoryView.Seen)}; shows {game.Dashboard.MoneyShown}, has {game.Purse.Money}");
            Capture.Save(game.GraphicsDevice, Path.Combine(folder, $"{what}.png"));
        }
        void Count(string what, long yen)
        {
            var earn = typeof(CityGame).GetMethod("Earn", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
            var kept = new List<(double At, Microsoft.Xna.Framework.Color[] Pixels)>();
            earn.Invoke(game, [yen]);
            var since = System.Diagnostics.Stopwatch.StartNew();
            while (since.Elapsed.TotalSeconds < 2 * PriceTag.Moves + PriceTag.Waits + PriceTag.Counts + .3)
            {
                game.RunOneFrame();
                double at = since.Elapsed.TotalSeconds;
                if (kept.Count == 0 || at - kept[^1].At >= .05) kept.Add((at, Capture.Pixels(game.GraphicsDevice)));
            }
            var (w, h) = (game.GraphicsDevice.PresentationParameters.BackBufferWidth, game.GraphicsDevice.PresentationParameters.BackBufferHeight);
            for (int i = 0; i < kept.Count; i++)
                Png.Save(Path.Combine(folder, FormattableString.Invariant($"{what}_{i:000}_{kept[i].At:0.00}.png")), Array.ConvertAll(kept[i].Pixels, c => new Microsoft.Xna.Framework.Color(c, 255)), w, h);
            lines.Add($"{what}: {kept.Count} pictures; shows {game.Dashboard.MoneyShown}, has {game.Purse.Money}");
        }
        void Stand(System.Numerics.Vector2 at) { game.Put(at, 0, "test"); Until(() => game.Cover == 0 && !game.Jumps, "the car"); Frames(60); }

        story.Remember(job.Opens!.After);
        game.Purse.Pay(game.Purse.Money);
        game.Purse.Earn(12300);
        game.At(13);
        Stand(shop.Place + new System.Numerics.Vector2(0, 40));
        See("free roam");
        Count("count", 1500);
        Stand(shop.Place);
        Until(() => game.StoryView.Seen.Contains("hint"), "the hint");
        Press(Keys.Enter);
        Until(() => game.Pause.Open, "the offer");
        See("offer");
        Press(Keys.Enter);
        for (var since = System.Diagnostics.Stopwatch.StartNew(); story.Doing is not { Drives: true } && since.Elapsed.TotalSeconds < 60; game.RunOneFrame())
            if (game.StoryView.Talks) { game.StoryView.Finish(); Press(Keys.Enter); }
        Frames(30);
        See("quest");
        Count("quest count", 5080);
        Press(Keys.Escape);
        See("esc");
        Press(Keys.Escape);
        story.Leave();
        Frames(30);
        game.PlayQuest(story.Book.Played.Find(q => q.Quest.Name == "tofu")!, "at_tofu_shop");
        for (var since = System.Diagnostics.Stopwatch.StartNew(); !game.StoryView.Seen.Contains('¥') && since.Elapsed.TotalSeconds < 60; game.RunOneFrame())
            if (game.StoryView.Talks) { game.StoryView.Finish(); Frames(3); if (!game.StoryView.Seen.Contains('¥')) Press(Keys.Enter); }
        See("line");
        // a line that wraps, with amounts in its second and third rows, written straight into the box
        var view = game.StoryView;
        var box = typeof(StoryView).GetField("_talk", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(view)!;
        var text = (Gum.GueDeriving.TextRuntime)box.GetType().GetProperty("Text")!.GetValue(box)!;
        typeof(StoryView).GetMethod("Write", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.Invoke(view, [text, "The store pays for every crate that comes in whole, and the tofu has to be cold: ¥2,000 for the trip and ¥400 for each 100 m, so about ¥5,080 today. 豆腐を届けてね。"]);
        text.MaxLettersToShow = null;
        See("long line");
        story.Leave();
        Frames(30);
        game.At(22);
        Stand(shop.Place + new System.Numerics.Vector2(0, 40));
        See("night");
        Count("night count", 1500);
        game.ToTitle();
        Frames(120);
        See("title");
        return string.Join('\n', lines);
    }
}
