using CityCelTest;
using CityCli;
using Microsoft.Xna.Framework.Input;

/// <summary>
/// The weather that changes by itself in the game, in the made-up town of QuestTests: the sky of a storm's day is what WeatherPlan says for the clock, and goes with it;
/// a slider holds it until Reset; and the storm of a quest wins over it, until the quest is left.
/// </summary>
static class WeatherRun
{
    public static string Play()
    {
        City.Open();
        var game = CityGame.Take(new CityRuns([new CityRuns.Shot("", "", 0, 0, 0, Map: true)], "out", null, size: new(1280, 720)) { Traffic = true });
        game.ShowMap(false);
        game.Runs = new CityRuns(Array.Empty<string>());
        ((ITogether)game).Typed[PauseMenu.Name] = "Alex";
        var lines = new List<string>();
        var down = (List<Keys>)typeof(Keyboard).GetField("_keys", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!.GetValue(null)!;
        void Frames(int count) { for (int i = 0; i < count; i++) game.RunOneFrame(); }
        void Press(Keys key) { down.Add(key); game.RunOneFrame(); down.Remove(key); game.RunOneFrame(); }
        string Sky() => FormattableString.Invariant($"cloudy {game.Sky.Now.Much:0.00}, wind {game.Sky.Now.Wind.Length():0}, rain {game.Sky.Now.Rain:0.00}");

        // tests and pictures have the sky of clouds.txt
        Frames(5);
        lines.Add($"a test: {Sky()}");

        var plan = CloudPlan.Parse(File.ReadAllText("clouds.txt")).Changing();
        int seed = CloudPlan.Parse(File.ReadAllText("clouds.txt")).Seed, day = Enumerable.Range(1, 30).First(d => plan.Day(seed, d).Kind == WeatherKind.Storm);
        var storm = plan.Day(seed, day);
        bool AsPlanned()
        {
            var (sky, wanted) = (game.Sky.Now, plan.At(seed, day, game.Day.Hour));
            return Math.Abs(sky.Much - wanted.Much) < .02f && Math.Abs(sky.Wind.Length() - wanted.Wind) < .5f && Math.Abs(sky.Rain - wanted.Rain) < .02f;
        }
        void At(float hour)
        {
            game.Load(GameState.Parse($"state weather\nhour {(int)hour}:{(int)MathF.Round(hour % 1 * 60):00}\nweather day {day}")[0]);
            for (var since = System.Diagnostics.Stopwatch.StartNew(); (game.StateComes || game.Cover > 0 || game.Jumps) && since.Elapsed.TotalSeconds < 60;) game.RunOneFrame();
            Frames(3);
        }
        foreach (var (name, hour) in new[] { ("morning", 7f), ("wind", storm.Peak - .5f), ("rain", storm.Peak + 1.75f), ("storm", storm.Peak + 2.6f) })
        {
            At(hour);
            lines.Add($"{name}: {plan.StateAt(seed, day, game.Day.Hour).ToString().ToLowerInvariant()}, {Sky()}, as planned {AsPlanned()}, held {game.Changing!.Held}, lightning {game.Changing.Wanted(game.Day.Hour).Lightning > 0}");
        }

        // the rain comes as the clock goes on
        At(storm.Peak);
        float most = 0, rain = game.Sky.Now.Rain;
        bool planned = true;
        for (var since = System.Diagnostics.Stopwatch.StartNew(); since.Elapsed.TotalSeconds < 5;)
        {
            game.RunOneFrame();
            (most, rain, planned) = (Math.Max(most, Math.Abs(game.Sky.Now.Rain - rain)), game.Sky.Now.Rain, planned && AsPlanned());
        }
        lines.Add($"with the clock: rain comes {rain > .01f}, as planned {planned}, no jump {most < .01f}");

        // a slider of K holds it, and Reset gives it back to the plan, which the sky goes to little by little
        game.Sky.Set(game.Sky.Now with { Much = .3f, Rain = 0 });
        Frames(30);
        lines.Add($"a slider: held {game.Changing!.Held}, {Sky()}");
        game.FreeWeather();
        Frames(30);
        lines.Add($"Reset: held {game.Changing.Held}, closing {game.Sky.Now.Much is > .3f and < .9f}");

        // a quest's storm wins, and the quest's end gives the sky back
        At(7);
        string before = Sky();
        game.PlayQuest(game.Story.Book.Played[0]);
        for (var since = System.Diagnostics.Stopwatch.StartNew(); game.Story.Row < 9 && since.Elapsed.TotalSeconds < 20; game.RunOneFrame())
            if (game.StoryView.Talks) { game.StoryView.Finish(); game.StoryView.Press(); }
        Frames(30);
        lines.Add($"in the quest: story {game.Changing!.InStory}, {Sky()}");
        game.Pause.Show(true);
        for (int i = 0; i < 8 && !game.Pause.Seen.Contains("Leave the story"); i++) Press(Keys.S);
        Press(Keys.Enter);
        for (var since = System.Diagnostics.Stopwatch.StartNew(); since.Elapsed.TotalSeconds < 4 && (game.Story.Playing != null || game.Darkens || game.Cover > 0 || since.Elapsed.TotalSeconds < .2);) game.RunOneFrame();
        lines.Add($"left: story {game.Changing?.InStory}, held {game.Changing?.Held}, as before {Sky() == before}, as planned {AsPlanned()}");
        return string.Join('\n', lines);
    }
}
