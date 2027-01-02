using CityCelTest;
using CityCli;
using Microsoft.Xna.Framework.Input;
using Stories;

/// <summary>
/// Two nights in the bed of a folder whose first quest waits for the morning "without asking" and whose second one waits for the morning after it: Enter at the bed, Enter, and what the morning shows.
/// A line for every step. folder: for pictures, or none.
/// </summary>
static class WakeRun
{
    public static string Play(string? folder)
    {
        City.Open();
        Blender.Export(City.ToExport(City.Build()));
        var game = CityGame.Take(new CityRuns([new("", "", 0, 0, 0, Map: true)], "out", null, size: new(1280, 720)));
        game.ShowMap(false);
        game.Runs = new CityRuns(Array.Empty<string>());
        game.Name("Alex");
        var (lines, story) = (new List<string>(), game.Story);
        var bed = story.Book.Spots.Single(s => s.Opens == StoryBook.Bed);
        var down = (List<Keys>)typeof(Keyboard).GetField("_keys", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!.GetValue(null)!;
        void Frames(int count) { for (int i = 0; i < count; i++) game.RunOneFrame(); }
        void Until(Func<bool> there, string what)
        {
            for (var since = System.Diagnostics.Stopwatch.StartNew(); !there(); game.RunOneFrame()) if (since.Elapsed.TotalSeconds > 120) throw new InvalidOperationException($"never came: {what}; {string.Join(" / ", lines)}");
        }
        void Press(Keys key) { down.Add(key); game.RunOneFrame(); down.Remove(key); game.RunOneFrame(); }
        void See(string what)
        {
            Frames(3);
            lines.Add($"{what}: {(game.Pause.Open ? $"asks {game.Pause.Words}" : "no offer")}; {story.Playing?.Quest.Name ?? "no quest"}; {game.StoryView.Seen}".TrimEnd(' ', ';'));
            if (folder == null) return;
            Directory.CreateDirectory(folder);
            game.Caption = what.ToUpperInvariant();
            Frames(12);
            CityCelTest.Capture.Save(game.GraphicsDevice, Path.Combine(folder, $"{lines.Count:00}_{what.Replace(' ', '_')}.png"));
            game.Caption = null;
        }
        void Night(string morning)
        {
            game.Put(bed.Place, 0, "place");
            Until(() => game.StoryView.Seen.Contains("hint"), "the bed");
            Press(Keys.Enter);
            Press(Keys.Enter);
            Until(() => !game.Sleeps && !game.Darkens && game.Cover == 0 && game.Dark == 0, morning);
            Frames(90);
            game.StoryView.Finish();
            See(morning);
        }

        game.At(14 + 20 / 60.0);
        Night("the first morning");
        Press(Keys.Enter);
        Until(() => story.Doing is { Drives: true } && game.WayOfQuest() != null, "the drive");
        See("after her line");
        Until(() =>                                                            // its last drive ends in the circle of the bed, and the car stays there until the morning
        {
            if (story.DrivesTo is not { } to) return story.Playing == null;
            game.Put(to.Place, 0, "test");
            Until(() => story.DrivesTo != to, "the end of a drive");
            return false;
        }, "the end of the first quest");
        lines.Add($"the first quest: {story.State(story.Book.Played[0].Quest.Name)}");
        Frames(30);
        Night("the second morning");
        Press(Keys.Enter);
        Frames(30);
        game.StoryView.Finish();
        See("after Yes");
        story.Leave();
        return string.Join('\n', lines);
    }
}
