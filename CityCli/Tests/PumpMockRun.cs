using CityCelTest;
using CityCli;
using Microsoft.Xna.Framework.Input;

/// <summary>MOCK for issue 104, not for main: pictures of the gas station's panel as it is and in three looks of the player's own price, each for 0, 5 and 30 tanks bought there.</summary>
static class PumpMockRun
{
    public static string Play(string folder)
    {
        City.Open();
        var game = CityGame.Take(new CityRuns([new("", "", 0, 0, 0)], "out", null, size: new(1280, 720)) { Traffic = true });
        game.Runs = new CityRuns(Array.Empty<string>());
        game.Name("Alex");
        Directory.CreateDirectory(folder);
        var down = (List<Keys>)typeof(Keyboard).GetField("_keys", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!.GetValue(null)!;
        void Frames(int count) { for (int i = 0; i < count; i++) game.RunOneFrame(); }
        bool Until(Func<bool> there, double most = 40) { for (var since = System.Diagnostics.Stopwatch.StartNew(); !there() && since.Elapsed.TotalSeconds < most;) game.RunOneFrame(); return there(); }
        void Press(Keys key) { down.Add(key); game.RunOneFrame(); down.Remove(key); game.RunOneFrame(); }
        game.Load(GameState.Parse("state guide\nhour 13:00\nmode story\nmoney 12300\nfinished opening birthday\n")[0]);
        Until(() => !game.StateComes);
        Until(() => game.Cover == 0 && !game.Jumps);
        Frames(30);
        game.Put(game.Story.Book.Spots.First(p => p.Opens == "gas_station").Place, 0, "test");
        Until(() => game.Cover == 0 && !game.Jumps);
        Until(() => game.StoryView.Seen.Contains("hint"), 20);
        var seen = new List<string>();
        var states = new (string Name, double Tanks, double Liters, long Money)[] { ("new", 0, 12, 12300), ("five", 5, 12, 12300), ("nearfull", 0, 25.5, 12300), ("poor", 0, 12, 1200) };
        foreach (int look in new[] { 0, 1, 2, 3, 4 })
            foreach (var state in states)
            {
                (BillMenu.Look, game.MockTanks) = (look, state.Tanks);
                game.MockMoney(state.Money);
                game.TakeGas(state.Liters);
                Press(Keys.Enter);
                Frames(90);
                Capture.Save(game.GraphicsDevice, Path.Combine(folder, $"look{look}_{state.Name}.png"));
                seen.Add($"{look} {state.Name}");
                Press(Keys.Escape);
                Frames(40);
                Until(() => game.StoryView.Seen.Contains("hint"), 10);
            }
        game.MockMoney(12300);
        BillMenu.Look = 0;
        game.MockTanks = 0;
        return string.Join('\n', seen);
    }
}
