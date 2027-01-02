using CityCelTest;
using CityCli;
using Microsoft.Xna.Framework.Input;

/// <summary>A drive with the real keys and with a gamepad, in the game that the tests share: where the driving camera looks while the car brakes, rolls backward, is steered, put back and talks. A line for every step.</summary>
static class LookBackRun
{
    /// <summary>folder: for pictures, or none.</summary>
    public static string Play(string? folder)
    {
        City.Open();
        var game = CityGame.Take(new CityRuns([new("", "", 110, 50, 180)], "out", 14, size: new(1280, 720)) { Traffic = false });
        game.Runs = new CityRuns(Array.Empty<string>());
        var lines = new List<string>();
        var down = (List<Keys>)typeof(Keyboard).GetField("_keys", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!.GetValue(null)!;
        // the first frame after a change, or the most seconds
        bool Until(Func<bool> done, double most = 4) { for (var all = System.Diagnostics.Stopwatch.StartNew(); all.Elapsed.TotalSeconds < most && !done();) game.RunOneFrame(); return done(); }
        float Most(double seconds) { float most = 0; Until(() => { most = Math.Max(most, MathF.Abs(game.LooksAside)); return false; }, seconds); return most; }
        // not after a fixed time: a busy computer gives the game less of it. How quick it is: Tests/RearLookTests.cs
        void Turned(float to) => Until(() => MathF.Abs(MathF.Abs(game.LooksAside) - to) < .4f);
        void Say(string what) => lines.Add(FormattableString.Invariant($"{what}: {MathF.Abs(MathF.Round(game.LooksAside)):0}"));
        Microsoft.Xna.Framework.Color[] See(string name)
        {
            Microsoft.Xna.Framework.Color[] pixels = [];
            var see = new Seen(game, () =>
            {
                pixels = CityCelTest.Capture.Pixels(game.GraphicsDevice);
                if (folder != null) CityCelTest.Capture.Save(game.GraphicsDevice, Path.Combine(folder, $"{name}.png"));
            });
            game.Components.Add(see);
            game.RunOneFrame();
            game.Components.Remove(see);
            return pixels;
        }
        // the frames before the view has changed all the way, then how far the eye moves from the car in the worst later frame
        void Cut(string what, float to, string name)
        {
            int between = 0;
            float from = MathF.Abs(game.LooksAside), worst = 0;
            if (folder != null) See($"{name}-before");
            bool there = Until(() =>
            {
                float now = MathF.Abs(game.LooksAside);
                if (MathF.Abs(now - from) > .1f && MathF.Abs(now - to) > .1f) between++;
                if (MathF.Abs(now - to) < .1f) return true;
                if (folder != null) See($"{name}-cut");              // of the next frame, so the last one is that of the cut
                return false;
            });
            var eye = game.EyeFromCar;
            if (folder != null) See($"{name}-next");
            else
                for (int i = 0; i < 20; i++)
                {
                    game.RunOneFrame();
                    var now = game.EyeFromCar;
                    worst = Math.Max(worst, (now - eye).Length());
                    eye = now;
                }
            lines.Add($"{what}: {(there ? "there" : "never there")}, {between} frames between, the eye {(worst < .2f ? "stays" : $"goes on by {worst:0.00} m")}");
        }
        void Pad(float gas, float reverse, float right = 0, float up = 0) =>
            game.HandPad = new(new GamePadThumbSticks(default, new(right, up)), new(reverse, gas), default(GamePadButtons), default);
        try
        {
            down.Add(Keys.W);
            Most(1.5);
            down.Remove(Keys.W);
            down.Add(Keys.S);
            float braking = 0;
            Until(() => { braking = Math.Max(braking, MathF.Abs(game.LooksAside)); return game.Car.Speed < .2f; });
            down.Remove(Keys.S);
            lines.Add(FormattableString.Invariant($"braked to a stop: {Math.Max(braking, Most(1)):0}"));

            // a short roll, and the gas that stops it
            down.Add(Keys.S);
            float moment = Most(.2);
            down.Remove(Keys.S);
            down.Add(Keys.W);
            lines.Add(FormattableString.Invariant($"S for a moment, then W: {Math.Max(moment, Most(.5)):0}"));
            down.Remove(Keys.W);
            down.Add(Keys.S);
            Cut("S", 180, "1");
            Most(1.5);
            Say("S held");
            var back = See("3-back");
            // the frame of the mirror was a bar of one dark color all across here
            int dark = Enumerable.Range(390, 500).Count(x => back[16 * 1280 + x] is var c && c.R + c.G + c.B < 120);
            lines.Add($"pixels of a mirror: {(dark > 250 ? dark : 0)}");
            down.Add(Keys.Right);
            Turned(90);
            Say("and the right arrow");
            down.Remove(Keys.Right);
            Turned(180);
            Say("let go");
            down.Remove(Keys.S);
            Until(() => game.Car.Speed > -.1f);
            Say("stands");
            down.Add(Keys.W);
            Cut("W", 0, "2");
            Most(2);
            Say("W held");
            down.Remove(Keys.W);

            // away from a wall before the nose, where the eye has no room before the car and is closer
            var world = new World(game.Region);
            float wall = 62;
            while (world.Clear(new(wall, 40), 1) > .05f) wall += .05f;
            game.Put(new(wall - 2, 40), 0);
            down.Add(Keys.S);
            Cut("S at a wall", 180, "3");
            down.Remove(Keys.S);

            Pad(0, 1);
            Most(3);
            Say("left trigger held");
            Pad(0, 1, up: 1);
            Turned(0);
            Say("and the right stick ahead");
            Pad(0, 1);
            Turned(180);
            Say("let go");
            down.Add(Keys.R);
            game.HandPad = default;
            game.RunOneFrame();
            down.Remove(Keys.R);
            Say("R");

            game.Put(new(60, 50), 0);
            Pad(0, 1);
            Most(2);
            Say("left trigger held");
            game.PlayQuest(game.Story.Book.Played.Single());
            lines.Add($"somebody talks: {Until(() => game.StoryView.Talks, 8)}");
            Most(1.5);
            Say("in the talk");
            game.Story.Leave();
        }
        finally
        {
            game.HandPad = default;
            down.Clear();
        }
        return string.Join('\n', lines);
    }
}
