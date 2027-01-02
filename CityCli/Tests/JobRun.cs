using CityCelTest;
using CityCli;
using Microsoft.Xna.Framework.Input;
using Stories;
using Flat = System.Numerics.Vector2;

/// <summary>
/// A job in the game that the tests share, as a player meets it: the circle of the first spot that plays a quest, Enter or A, the load, the drive, the pay on the screen and in the purse, the repair shop on the way,
/// a car that is too damaged, and the closed shop. It works in any folder with such a job. A line for every step.
/// </summary>
static class JobRun
{
    static string F(FormattableString s) => FormattableString.Invariant(s);

    /// <summary>
    /// From the last line of the quest aunt to the first job, with the real keys: Enter at the bed, Enter, and the player wakes in the same circle. Then a game that kept aunt as finished.
    /// For the real city. folder: for pictures, or none.
    /// </summary>
    public static string First(string? folder)
    {
        City.Open();
        var game = CityGame.Take(new CityRuns([new("", "", 0, 0, 0, Map: true)], "out", null, size: new(1280, 720)) { Traffic = true });
        game.ShowMap(false);
        game.Runs = new CityRuns(Array.Empty<string>());
        game.Name("Alex");
        var lines = new List<string>();
        var down = (List<Keys>)typeof(Keyboard).GetField("_keys", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!.GetValue(null)!;
        void Frames(int count) { for (int i = 0; i < count; i++) game.RunOneFrame(); }
        void Until(Func<bool> there, string what)
        {
            for (var since = System.Diagnostics.Stopwatch.StartNew(); !there(); game.RunOneFrame()) if (since.Elapsed.TotalSeconds > 120) throw new InvalidOperationException($"never came: {what}: sleeps {game.Sleeps}, darkens {game.Darkens}, dark {game.Dark}, cover {game.Cover}, jumps {game.Jumps}, {game.StoryView.Seen}, {game.Day.Hour:0.0}, after\n{string.Join('\n', lines)}");
        }
        void Press(Keys key) { down.Add(key); game.RunOneFrame(); down.Remove(key); game.RunOneFrame(); }
        void See(string what)
        {
            Frames(3);
            lines.Add($"{what}: {(game.SleepMenu.Open ? game.SleepMenu.Seen : game.StoryView.Seen)}; {Dashboard.Clock(game.Day.Hour)}, {game.Story.Playing?.Quest.Name ?? "no quest"}");
            if (folder == null) return;
            Directory.CreateDirectory(folder);
            Frames(12);
            CityCelTest.Capture.Save(game.GraphicsDevice, Path.Combine(folder, $"first_{lines.Count:00}.png"));
        }
        void Night()
        {
            Press(Keys.Enter);
            See("Enter");
            Press(Keys.Enter);
            var night = System.Diagnostics.Stopwatch.StartNew();
            Until(() => !game.Sleeps && !game.Darkens && game.Cover == 0, "the morning");
            Frames(60);
            lines.Add(F($"the night took {night.Elapsed.TotalSeconds:0} s"));
            See("awake");
            if (!game.Pause.Open && game.Story.Playing != null)                 // it opens without asking: her first line, then all of them, and the goal
            {
                Until(() => game.StoryView.Talks, "the first line");
                game.StoryView.Finish();
                See("the first line");
                for (var since = System.Diagnostics.Stopwatch.StartNew(); game.Story.Doing is not { Drives: true } && since.Elapsed.TotalSeconds < 60; game.RunOneFrame())
                    if (game.StoryView.Talks) { game.StoryView.Finish(); Press(Keys.Enter); }
                Frames(30);
                See("the goal");
            }
            if (!game.Pause.Open) return;
            lines.Add($"asks: {game.Pause.Words}");
            Press(Keys.Enter);
            Frames(30);
            See("accepted");
            Press(Keys.Escape);
            lines.Add($"Esc: {string.Join(" | ", game.Pause.Said)}");
            See("Esc");
            Press(Keys.Escape);
        }
        var aunt = game.Story.Book.Played.Find(q => q.Quest.Name == "aunt")!;
        game.PlayQuest(aunt, Stories.Story.Points(aunt).Last());
        for (var since = System.Diagnostics.Stopwatch.StartNew(); game.Story.Playing != null && since.Elapsed.TotalSeconds < 60; game.RunOneFrame())
            if (game.StoryView.Talks) { game.StoryView.Finish(); Press(Keys.Enter); }
        Frames(90);
        See("after aunt");
        Night();
        game.Story.Leave();
        Frames(60);
        See("left: in the circle that was slept at");
        // Story Mode of the title screen with a game that is past aunt: at home with no money, and its own purse
        game.AsNew();
        game.Name("Alex");
        game.FreeMode();
        long free = game.Purse.Money;
        game.Story.Remember(["opening", "birthday", "aunt", "repair", "tofu"]);
        var story = typeof(CityGame).GetField("_justDriving", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
        story.SetValue(game, false);                                        // as if the file had them: a new story would read none
        game.AsNew();
        game.Name("Alex");
        game.Story.Remember(["opening", "birthday", "aunt", "repair", "tofu"]);
        game.At(13);
        game.StoryMode();
        Until(() => game.Cover == 0 && !game.Jumps, "home");
        Frames(90);
        See($"Story Mode, purse {game.Purse.Money}, free {free}");
        void Dent()
        {
            while (game.DamagePercent < 40)                                      // from 40 on somebody may ask at once, and the game waits
            {
                float was = game.Condition;
                game.Struck(new(new(1.5f, .3f, .6f), new(-1, 0, 0), 7, 9, 9));
                Until(() => game.Condition != was, "the damage");
            }
        }
        void Rows(string what)
        {
            for (var since = System.Diagnostics.Stopwatch.StartNew(); game.Story.Playing != null && since.Elapsed.TotalSeconds < 120; game.RunOneFrame())
                if (game.BillMenu.Open) { See($"{what}: {game.BillMenu.Seen}"); Press(Keys.Enter); See($"{what}: {game.BillMenu.Seen}"); Press(Keys.Escape); }
                else if (game.StoryView.Talks) { game.StoryView.Finish(); See($"{what}, damage {game.DamagePercent}"); Press(Keys.Enter); }
                else if (game.Story.DrivesTo is { } to) { Frames(30); See($"{what}, the drive"); game.Put(to.Place, 0, "test"); Frames(60); }
            See($"{what}, over");
            lines.Add($"{what} is over: damage {game.DamagePercent}, money {game.Purse.Money}");
        }
        Dent();
        Press(Keys.F);
        lines.Add($"F in Story Mode: damage {game.DamagePercent}, hints {game.Dashboard.Hints}");
        Until(() => game.Pause.Open, "Aunt Mari");
        See("Aunt Mari asks");
        lines.Add(game.Pause.Words);
        Press(Keys.Enter);
        Rows("she pays");
        game.Put(game.Car.InWorld + new Flat(60, 0), 0, "test");
        Frames(60);
        game.Purse.Earn(100000);
        Dent();
        game.Put(game.Story.Book.Spots.Single(s => s.Opens == StoryBook.Bed).Place, 0, "test");
        Until(() => game.Pause.Open, "Aunt Mari again");
        lines.Add(game.Pause.Words);
        Press(Keys.Enter);
        Rows("she sends");
        game.FreeMode();
        Dent();
        Press(Keys.F);
        lines.Add($"F in Free Mode: damage {game.DamagePercent}, money {game.Purse.Money}");
        story.SetValue(game, false);
        // the owner's game: aunt is in the file of the settings, and the car comes to the bed in the evening
        game.AsNew();
        game.Name("Alex");
        game.Story.Remember(["opening", "birthday", "aunt"]);
        game.At(20);
        game.Put(game.Story.Book.Spots.Single(s => s.Opens == StoryBook.Bed).Place, 0, "test");
        Until(() => game.Cover == 0 && !game.Jumps, "the car");
        Until(() => game.StoryView.Seen.Contains("hint"), "the bed");
        See("a kept game, evening");
        Night();
        game.Story.Leave();
        return string.Join('\n', lines);
    }

    /// <summary>folder: for pictures, or none.</summary>
    public static string Play(string? folder)
    {
        City.Open();
        var game = CityGame.Take(new CityRuns([new("", "", 0, 0, 0, Map: true)], "out", null, size: new(1280, 720)) { Traffic = true });
        game.ShowMap(false);
        game.Runs = new CityRuns(Array.Empty<string>());
        var lines = new List<string>();
        var shop = game.Story.Book.Spots.First(s => s.Plays != null);
        var job = game.Story.Book.Played.Find(q => q.Quest.Name == shop.Plays)!;
        game.Load(GameState.Parse(F($"state job\nat {shop.Place.X},{shop.Place.Y}\nhour 13:00\nmoney 0\n{(job.Opens!.After.Length > 0 ? $"finished {string.Join(' ', job.Opens.After)}" : "")}"))[0]);
        var story = game.Story;
        var down = (List<Keys>)typeof(Keyboard).GetField("_keys", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!.GetValue(null)!;
        void Frames(int count) { for (int i = 0; i < count; i++) game.RunOneFrame(); }
        void Until(Func<bool> there, string what)
        {
            for (var since = System.Diagnostics.Stopwatch.StartNew(); !there(); game.RunOneFrame()) if (since.Elapsed.TotalSeconds > 120) throw new InvalidOperationException($"never came: {what}: sleeps {game.Sleeps}, darkens {game.Darkens}, dark {game.Dark}, cover {game.Cover}, jumps {game.Jumps}, {game.StoryView.Seen}, {game.Day.Hour:0.0}, after\n{string.Join('\n', lines)}");
        }
        void Press(Keys key) { down.Add(key); game.RunOneFrame(); down.Remove(key); game.RunOneFrame(); }
        void Push(Buttons button) { game.HandPad = new(default, default, 0, 0, [button]); game.RunOneFrame(); game.HandPad = default; game.RunOneFrame(); }
        void See(string what)
        {
            Frames(3);
            lines.Add($"{what}: {(game.BillMenu.Open ? game.BillMenu.Seen : game.Pause.Open ? game.Pause.Words : game.StoryView.Seen)}; shows {game.Dashboard.MoneyShown}, has {game.Purse.Money}{(story.Carries is { } load ? $", carries {load}" : "")}");
            if (folder == null) return;
            Directory.CreateDirectory(folder);
            Frames(12);
            CityCelTest.Capture.Save(game.GraphicsDevice, Path.Combine(folder, $"{lines.Count:00}_{what.Replace(' ', '_').Replace(':', '_')}.png"));
        }
        void Stand(Flat at) { game.Put(at, 0, "test"); Until(() => game.Cover == 0 && !game.Jumps, "the car"); Frames(60); }
        void Hint()                                                             // the land of another town comes first
        {
            var (since, waits) = (System.Diagnostics.Stopwatch.StartNew(), 0);
            Until(() => { waits++; return game.StoryView.Seen.Contains("hint"); }, "the hint");
            if (waits > 1) lines.Add(F($"the hint came after {waits} more frames, {since.ElapsedMilliseconds} ms, speed {game.Car.Speed:0.00}, all there {game.AllThere}"));
        }
        void Say(Action go) { Until(() => game.StoryView.Talks, "a line"); game.StoryView.Finish(); go(); }

        Until(() => !game.StateComes, "the job");
        Stand(shop.Place);
        Hint();
        See("open");
        foreach (bool pad in new[] { false, true })
        {
            string with = pad ? "A" : "Enter";
            void Go() { if (pad) Push(Buttons.A); else Press(Keys.Enter); }
            Hint();
            var since = System.Diagnostics.Stopwatch.StartNew();
            Go();
            Until(() => game.Pause.Open, "the offer");
            lines.Add(F($"the offer took {since.ElapsedMilliseconds} ms"));
            See($"{with} the offer");
            lines.Add(game.Pause.Words);
            Go();
            Until(() => game.StoryView.Talks, "the load");
            game.StoryView.Finish();
            See($"{with} the load");
            Go();
            Until(() => story.Doing is { Drives: true } && game.WayOfQuest() != null, "the drive");
            Frames(5);
            See($"{with} the drive");
            if (!pad && story.Book.Spots.Find(s => s.Opens == "repair_shop") is { } repair)
            {
                Stand(repair.Place);
                Hint();
                Go();
                See("the repair shop on the way");
                Press(Keys.Escape);
                Frames(3);
            }
            long before = game.Purse.Money;
            Stand(story.DrivesTo!.Place);
            Until(() => game.StoryView.Talks, "the customer");
            game.StoryView.Finish();
            See($"{with} the customer");
            Go();
            Until(() => story.Playing == null, "the end");
            See($"{with} paid");
            lines.Add($"{with}: paid {game.Purse.Money - before}");
            Until(() => !game.Dashboard.GainComes, "the gain");
            lines.Add($"{with} the wrap-up: {game.StoryView.Over ?? "none"}; shows {game.Dashboard.MoneyShown}");
            Stand(shop.Place);
        }
        void Again() { Stand(shop.Place + new Flat(40, 0)); Stand(shop.Place); Hint(); }
        void Damage()
        {
            while (game.DamagePercent < 45)
            {
                float was = game.Condition;
                game.Struck(new(new(1.5f, .3f, .6f), new(-1, 0, 0), 7, 9, 9));
                Until(() => game.Condition != was, "the damage");
            }
            Frames(3);
        }
        Damage();
        Hint();
        Press(Keys.Enter);
        Until(() => game.StoryView.Talks, "the refusal");
        game.StoryView.Finish();
        See("dented without money");
        Press(Keys.Enter);
        Frames(30);
        lines.Add($"offered again in the same circle: {game.StoryView.Seen}");
        lines.Add($"after it: {(story.Playing == null ? "no quest" : "THE QUEST PLAYS")}");
        game.Purse.Earn(1000000);
        Again();
        Press(Keys.Enter);
        Until(() => game.StoryView.Talks, "the refusal");
        game.StoryView.Finish();
        See("dented with money");
        Press(Keys.Enter);
        game.Repair();
        Again();
        game.At(shop.Hours!.Value.To + .5);
        See("closing");
        Press(Keys.Enter);
        game.StoryView.Finish();
        See("closing: Enter");
        Press(Keys.Enter);
        Again();
        game.At(shop.ClosedUntil + .5);
        See("closed");
        Press(Keys.Enter);
        See("closed: Enter");
        foreach (bool open in new[] { false, true })
        {
            game.At(open ? 13 : shop.ClosedUntil + .5);
            Press(Keys.M);
            Frames(20);
            See(open ? "map while open" : "map while closed");
            Press(Keys.M);
        }
        return string.Join('\n', lines);
    }
}
