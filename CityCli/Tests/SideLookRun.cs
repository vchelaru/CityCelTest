using CityCelTest;
using CityCli;
using Microsoft.Xna.Framework.Input;

/// <summary>A car that comes out between two houses onto a road, in the game that the tests share: where the driving camera is and looks while an arrow key or the right stick is held. A line for each.</summary>
static class SideLookRun
{
    /// <summary>folder: for pictures, or none.</summary>
    public static string Play(string? folder)
    {
        City.Open();
        var game = CityGame.Take(new CityRuns([new("", "", 110, 50, 180)], "out", 14, size: new(1280, 720)) { Traffic = false });
        game.Runs = new CityRuns(Array.Empty<string>());
        var lines = new List<string>();
        var down = (List<Keys>)typeof(Keyboard).GetField("_keys", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!.GetValue(null)!;
        void Frames(double seconds) { for (var all = System.Diagnostics.Stopwatch.StartNew(); all.Elapsed.TotalSeconds < seconds;) game.RunOneFrame(); }
        void Say(string what)
        {
            // not after a fixed time: a busy computer gives the game less of it
            float last = -1, now;
            for (var all = System.Diagnostics.Stopwatch.StartNew(); all.Elapsed.TotalSeconds < 4 && MathF.Abs((now = game.LooksAside + game.LooksDown + game.EyeFromCar.Length()) - last) > .01f;)
            {
                last = now;
                for (int i = 0; i < 10; i++) game.RunOneFrame();
            }
            var eye = game.EyeFromCar;
            lines.Add(FormattableString.Invariant($"{what}: turned {MathF.Round(game.LooksAside) + 0f:0}, {game.LooksDown:0} down, the eye {eye.Z:0.0} m high and {MathF.Sqrt(eye.X * eye.X + eye.Y * eye.Y):0} m away"));
            if (folder == null) return;
            var see = new Seen(game, () => CityCelTest.Capture.Save(game.GraphicsDevice, Path.Combine(folder, $"{what}.png")));
            game.Components.Add(see);
            game.RunOneFrame();
            game.Components.Remove(see);
        }
        try
        {
            // on Side where it comes out between two houses onto Main: the eye of a look to the right has no room there
            game.Put(new(165, 62.5f), -MathF.PI / 2);
            Frames(.5);
            Say("ahead");
            down.Add(Keys.Right);
            Say("right arrow");
            down.Remove(Keys.Right);
            down.Add(Keys.Left);
            Say("left arrow");
            down.Remove(Keys.Left);
            game.HandPad = new(new GamePadThumbSticks(default, new(1, 0)), default, default(GamePadButtons), default);
            Say("stick right");
            game.HandPad = default;
            Say("let go");
        }
        finally
        {
            game.HandPad = default;
            down.Clear();
        }
        return string.Join('\n', lines);
    }
}
