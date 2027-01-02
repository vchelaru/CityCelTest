using CityCelTest;
using CityCli;
using Microsoft.Xna.Framework.Input;
using Flat = System.Numerics.Vector2;

/// <summary>A car that points east on a road, in the game that the tests share: where the land ahead of it and to its right is on the round map, how its arrow is turned and where the N is, with the view straight, while the right stick turns it, and on its way back. A line for each.</summary>
static class MiniMapRun
{
    /// <summary>folder: for pictures, or none.</summary>
    public static string Play(string? folder)
    {
        City.Open();
        var game = CityGame.Take(new CityRuns([new("", "", 110, 50, 180)], "out", 14, size: new(1280, 720)) { Traffic = false });
        game.Runs = new CityRuns(Array.Empty<string>());
        var lines = new List<string>();
        void Frames(double seconds) { for (var all = System.Diagnostics.Stopwatch.StartNew(); all.Elapsed.TotalSeconds < seconds;) game.RunOneFrame(); }
        static float Tenth(float x) => MathF.Round(x * 10) / 10 + 0f;             // no -0.0
        string Now()
        {
            Flat east = game.OnMiniMap(game.Car.InWorld + new Flat(60, 0)), south = game.OnMiniMap(game.Car.InWorld + new Flat(0, -60));
            var (arrow, north) = game.Dashboard.MapShown;
            return FormattableString.Invariant($"view {MathF.Round(game.LooksAside) + 0f:0}, east {Tenth(east.X):0.0} {Tenth(east.Y):0.0}, south {Tenth(south.X):0.0} {Tenth(south.Y):0.0}, arrow {arrow:0}, N {MathF.Round(north.X) + 0f:0} {MathF.Round(north.Y) + 0f:0}");
        }
        void Say(string what)
        {
            // not after a fixed time: a busy computer gives the game less of it
            float last = -1, now;
            for (var all = System.Diagnostics.Stopwatch.StartNew(); all.Elapsed.TotalSeconds < 4 && MathF.Abs((now = game.LooksAside + game.EyeFromCar.Length()) - last) > .01f;)
            {
                last = now;
                Frames(.2);
            }
            lines.Add($"{what}: {Now()}");
            if (folder == null) return;
            var see = new Seen(game, () => CityCelTest.Capture.Save(game.GraphicsDevice, Path.Combine(folder, $"{what}.png")));
            game.Components.Add(see);
            game.RunOneFrame();
            game.Components.Remove(see);
        }
        try
        {
            game.Put(new(150, 50), 0);
            Frames(.5);
            Say("straight");
            game.HandPad = new(new GamePadThumbSticks(default, new(1, 0)), default, default(GamePadButtons), default);
            Say("stick right");
            game.HandPad = default;
            // every frame of the way back: the arrow between the two, and the land that the eye looks over still up
            int between = 0;
            float off = 0;
            for (var all = System.Diagnostics.Stopwatch.StartNew(); all.Elapsed.TotalSeconds < 4 && game.LooksAside != 0;)
            {
                game.RunOneFrame();
                var back = game.EyeFromCar;
                var ahead = game.OnMiniMap(game.Car.InWorld - Flat.Normalize(new(back.X, back.Y)) * 60);
                off = MathF.Max(off, MathF.Abs(ahead.X));
                if (game.Dashboard.MapShown.Arrow is > 95 and < 175) between++;
            }
            lines.Add(FormattableString.Invariant($"on the way back: {between} frames with the arrow between, ahead of the eye off the middle by at most {off:0.00}"));
            Say("let go");
        }
        finally
        {
            game.HandPad = default;
        }
        return string.Join('\n', lines);
    }
}
