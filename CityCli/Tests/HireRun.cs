using CityCelTest;
using CityCli;
using Microsoft.Xna.Framework.Input;
using Stories;
using Flat = System.Numerics.Vector2;

/// <summary>
/// A second job that the first one leads to, in the game that the tests share, with the real keys: ten deliveries and a hint that is said once, a shop on the map from then on,
/// a hiring that sends the car to be painted, a refusal in the wrong paint and the job in the right one. It works in any folder with two spots that play a quest, the second one after a quest that waits at its place.
/// A car that has the paint already skips the hiring: JobTests shows that without a game.
/// A line for every step.
/// </summary>
static class HireRun
{
    public static string Play()
    {
        City.Open();
        var game = CityGame.Take(new CityRuns([new("", "", 0, 0, 0, Map: true)], "out", null, size: new(1280, 720)) { Traffic = true });
        game.ShowMap(false);
        game.Runs = new CityRuns(Array.Empty<string>());
        var lines = new List<string>();
        var jobs = game.Story.Book.Spots.Where(s => s.Plays != null).ToList();
        var (first, second) = (jobs[0], jobs[1]);
        game.Load(GameState.Parse(FormattableString.Invariant($"state hired\nat {first.Place.X},{first.Place.Y}\nhour 13:00\nmoney 0\n"))[0]);
        var story = game.Story;
        var down = (List<Keys>)typeof(Keyboard).GetField("_keys", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!.GetValue(null)!;
        void Frames(int count) { for (int i = 0; i < count; i++) game.RunOneFrame(); }
        void Until(Func<bool> there, string what)
        {
            for (var since = System.Diagnostics.Stopwatch.StartNew(); !there(); game.RunOneFrame()) if (since.Elapsed.TotalSeconds > 60) throw new InvalidOperationException($"never came: {what}; seen {game.StoryView.Seen}; {string.Join(" / ", lines)}");
        }
        void Press(Keys key) { down.Add(key); game.RunOneFrame(); down.Remove(key); game.RunOneFrame(); }
        void Stand(Flat at) { game.Put(at, 0, "test"); Until(() => game.Cover == 0 && !game.Jumps, "the car"); Frames(40); }
        string Map() => string.Join(", ", story.Signs.Select(s => $"{s.Called} as {s.Sign ?? (s.Plays != null ? StoryBook.Job : s.Opens)}").Order(StringComparer.Ordinal));
        // every line up to the drive, then the drive and the customer
        string Rows()
        {
            var said = new List<string>();
            for (var since = System.Diagnostics.Stopwatch.StartNew(); story.Playing != null && story.Doing is not { Drives: true }; game.RunOneFrame())
            {
                if (since.Elapsed.TotalSeconds > 60) throw new InvalidOperationException($"no drive came; {string.Join(" / ", lines)}");
                if (!game.StoryView.Talks) continue;
                game.StoryView.Finish();
                said.Add($"{story.Speaker}: {story.Text}");
                Press(Keys.Enter);
            }
            if (story.Playing == null) return string.Join(" | ", said) + "; and it is over";
            string goal = story.Active(story.Current!)!.Text;
            Stand(story.DrivesTo!.Place);
            for (var since = System.Diagnostics.Stopwatch.StartNew(); story.Playing != null && since.Elapsed.TotalSeconds < 60; game.RunOneFrame())
                if (game.StoryView.Talks) { game.StoryView.Finish(); Press(Keys.Enter); }
            return string.Join(" | ", said) + $"; drive {goal}";
        }
        // Enter in the circle of a job: the offer and Yes, or the line of a refusal
        string Job(Stories.Spot shop)
        {
            Stand(shop.Place + new Flat(0, 40));
            Stand(shop.Place);
            Until(() => game.StoryView.Seen.Contains("hint"), "the hint");
            Press(Keys.Enter);
            Until(() => game.Pause.Open || game.StoryView.Talks, "the offer");
            if (game.Pause.Open) Press(Keys.Enter);
            return Rows();
        }

        Until(() => !game.StateComes, "the state");
        for (int i = 1; i <= 12; i++)
        {
            if (i is 10 or 11 or 12) lines.Add($"map before delivery {i}: {Map()}");
            string said = Job(first);
            if (i is 1 or 10 or 11 or 12) lines.Add($"delivery {i}: {said}");
        }
        lines.Add($"done {story.Times(first.Plays!)} times");

        Stand(second.Place);
        lines.Add($"at the second shop before the hiring: {(game.Pause.Open ? game.Pause.Words : "NOTHING IS OFFERED")}");
        Press(Keys.Enter);
        lines.Add($"the hiring: {Rows()}");
        lines.Add($"map after the hiring: {Map()}");
        lines.Add($"in another paint, {game.LookWorn}: {Job(second)}; done {story.Times(second.Plays!)} times");
        game.Purse.Earn(100000);
        string look = PaintPlan.Parse(File.ReadAllText(Path.Combine(CityFiles.Root, "paint.txt")), CityFiles.Colors()).Looks.First(l => File.ReadAllText(Path.Combine(CityFiles.Root, "quests", second.Plays + ".csv")).Contains($"the car isn't {l.Name}:")).Name;
        lines.Add($"painted {look}: {game.Wear(look)}, {game.LookWorn}");
        lines.Add($"in that paint: {Job(second)}; done {story.Times(second.Plays!)} times");
        lines.Add($"in that paint again: {Job(second)}; done {story.Times(second.Plays!)} times");

        return string.Join('\n', lines);
    }

    /// <summary>For the real city: the map around Riku's Pizza before Mrs. Tomo has named it and after, each with its label. folder: for the two pictures.</summary>
    public static string Map(string folder)
    {
        City.Open();
        var game = CityGame.Take(new CityRuns([new("", "", 0, 0, 0, Map: true)], "out", null, size: new(1280, 720)));
        game.Runs = new CityRuns(Array.Empty<string>());
        game.Name("Alex");
        var shop = game.Story.Book.Marks.First(s => s.Sign == StoryBook.Job);
        var lines = new List<string>();
        Directory.CreateDirectory(folder);
        void See(string label, string file)
        {
            game.Put(shop.Place + new Flat(0, -60), 0, "test");
            for (var since = System.Diagnostics.Stopwatch.StartNew(); (game.Cover > 0 || game.Jumps) && since.Elapsed.TotalSeconds < 60;) game.RunOneFrame();
            game.ShowMap(true, 900);
            game.Caption = label;
            for (int i = 0; i < 40; i++) game.RunOneFrame();
            Capture.Save(game.GraphicsDevice, Path.Combine(folder, file));
            game.Caption = null;
            lines.Add($"{label}: {string.Join(", ", game.Story.Signs.Where(s => Flat.Distance(s.Place, shop.Place) < 450).Select(s => $"{s.Called} as {s.Sign ?? (s.Plays != null ? StoryBook.Job : s.Opens)}"))}");
            game.ShowMap(false);
        }
        game.Story.Remember(["opening", "birthday", "aunt", "tofu"]);
        game.Story.Remember([("tofu_job", "10")], []);
        See("BEFORE: 10 tofu deliveries, Mrs. Tomo has not named Riku's Pizza", "map_before.png");
        game.Story.Remember([("tofu_job", "11")], []);
        See("AFTER: the delivery at whose start she named it is done, Riku's Pizza is on the map", "map_after.png");
        return string.Join('\n', lines);
    }
}
