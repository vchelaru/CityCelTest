using CityCelTest;
using CityCli;
using Microsoft.Xna.Framework.Input;

/// <summary>Pictures of a car's instruments, for the user to judge: standing with a blinker, in town speed, fast with an empty tank, at night, and pulling away through the gears.
/// Each line says what the instruments show and how many draws the whole interface took in that frame.</summary>
static class ClusterRun
{
    public static string Play(string folder, string? car)
    {
        City.Open();
        var game = CityGame.Take(new CityRuns([new("", "", 0, 0, 0, Map: true)], "out", null, size: new(1280, 720)) { Traffic = false });
        game.ShowMap(false);
        game.Runs = new CityRuns(Array.Empty<string>());
        game.ChangeTo(string.IsNullOrEmpty(car) ? "kei" : car);        // which also gives it a tank
        var lines = new List<string>();
        var down = (List<Keys>)typeof(Keyboard).GetField("_keys", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!.GetValue(null)!;
        Directory.CreateDirectory(folder);
        var (w, h) = (game.GraphicsDevice.PresentationParameters.BackBufferWidth, game.GraphicsDevice.PresentationParameters.BackBufferHeight);
        void Frames(int count) { for (int i = 0; i < count; i++) game.RunOneFrame(); }
        void Until(Func<bool> there, string what)
        {
            for (var since = System.Diagnostics.Stopwatch.StartNew(); !there(); game.RunOneFrame()) if (since.Elapsed.TotalSeconds > 120) throw new InvalidOperationException($"never came: {what}; {string.Join('\n', lines)}");
        }
        void Press(Keys key) { down.Add(key); game.RunOneFrame(); down.Remove(key); game.RunOneFrame(); }
        string Shows() => $"{game.Dashboard.Shown}, number {game.Dashboard.SpeedNumber}, gas {game.GasShown}, signal {game.SignalShown}";
        void See(string what, Tour? tour = null, float kmh = 0)
        {
            for (int i = 0; i < 3 && tour != null; i++) { game.Drive(tour.Follow(game.Car, kmh / 3.6f), 1 / 60f); game.RunOneFrame(); }      // the picture is of a frame or two ago
            if (tour != null) game.Drive(tour.Follow(game.Car, kmh / 3.6f), 1 / 60f);
            game.RunOneFrame();
            lines.Add($"{what}: {Shows()}; draws {game.Dashboard.Draws}");
            Capture.Save(game.GraphicsDevice, Path.Combine(folder, $"{what}.png"));
        }
        Tour Road(double share)
        {
            var tour = new Tour(game.Region, true, 1);
            var leg = tour.Legs.MaxBy(l => l.To - l.From);                  // the longest freeway, so that the drive ends before it does
            if (lines.Count == 0) lines.Add($"on {leg.Freeway.Plan.Name}, {(leg.To - leg.From) * 4} m");
            tour.Begin(leg.From + (int)((leg.To - leg.From) * share));
            game.Put(tour.Path[tour.At], tour.Heading(tour.At), "test");
            Until(() => game.Cover == 0 && !game.Jumps, "the car");
            Frames(60);
            return tour;
        }
        // drives along the freeway at so many km/h until this holds, at most so many seconds
        void Go(Tour tour, float kmh, double seconds, Func<bool> done, Action? each = null)
        {
            for (int i = 0; i < seconds * 60 && !done(); i++)
            {
                game.Drive(tour.Follow(game.Car, kmh / 3.6f), 1 / 60f);
                each?.Invoke();
            }
        }
        void Blink(Keys key, string side)
        {
            if (game.SignalShown == "none") Press(key);
            for (int i = 0, lit = 0; i < 600 && lit < 3; i++) { game.RunOneFrame(); lit = game.SignalShown == side ? lit + 1 : 0; }     // the picture is of a frame or two ago
        }

        game.At(13);
        var road = Road(.04);
        Blink(Keys.Q, "left");
        See("1 standing, left signal");
        Press(Keys.Q);

        Go(road, 47, 40, () => game.Car.Gear == 3);
        Go(road, 40, 6, () => false);
        See("2 about 40 in 3rd", road, 40);

        road = Road(.04);
        game.AddGas(-game.TankSize);
        game.AddGas(game.TankSize * .09f);
        float most = 0;
        Go(road, 92, 60, () => game.Car.Speed * 3.6f > 89.5f && game.GasShown.Contains("lamp"), () => most = MathF.Max(most, game.Car.Rpm));
        See("3 about 90, low gas", road, 92);
        lines.Add($"most turns on the way there: {most:F0}");
        game.FillTank();

        game.At(21.5);
        road = Road(.04);
        Go(road, 60, 30, () => game.Car.Speed * 3.6f > 58);
        Frames(90);                                                         // until the light of that hour is there
        Go(road, 60, 30, () => game.Car.Speed * 3.6f > 58);
        Press(Keys.E);
        Go(road, 60, 3, () => false);
        for (int i = 0; i < 200 && game.SignalShown != "right"; i++) game.Drive(road.Follow(game.Car, 60 / 3.6f), 1 / 60f);
        See("4 night, right signal", road, 60);
        Press(Keys.E);

        // pulling away through the gears with the left blinker: every third step of the physics is a picture of the bottom right, 20 in a second
        game.At(13);
        road = Road(.04);
        Blink(Keys.Q, "left");
        const int wide = 460, high = 270;
        string moving = Path.Combine(folder, "moving");
        Directory.CreateDirectory(moving);
        int taken = 0;
        down.Add(Keys.W);                                                   // a frame of the game drives too, with what the keys say
        Go(road, 100, 11.5, () => false, () =>
        {
            if (taken++ % 3 != 0) return;
            game.RunOneFrame();
            var all = Capture.Pixels(game.GraphicsDevice);
            var part = new Microsoft.Xna.Framework.Color[wide * high];
            for (int y = 0; y < high; y++) for (int x = 0; x < wide; x++) part[y * wide + x] = new(all[(h - high + y) * w + w - wide + x], 255);
            Png.Save(Path.Combine(moving, $"{taken / 3:000}.png"), part, wide, high);
            if (taken % 60 == 1) lines.Add($"moving {taken / 60f:0.0} s: {Shows()}");
        });
        down.Remove(Keys.W);
        return string.Join('\n', lines);
    }

    /// <summary>What a car's instruments show beside what the car does: ahead, then in reverse, then with a blinker.</summary>
    public static string Reads()
    {
        City.Open();
        var game = CityGame.Take(new CityRuns([new("", "", 0, 0, 0, Map: true)], "out", null, size: new(1280, 720)));
        game.ShowMap(false);
        game.Runs = new CityRuns(Array.Empty<string>());
        var lines = new List<string>();
        var down = (List<Keys>)typeof(Keyboard).GetField("_keys", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!.GetValue(null)!;
        void Line(string what, float throttle, int steps)
        {
            for (int i = 0; i < steps; i++) game.Drive(new(throttle, 0), 1 / 60f);
            game.Pause.Show(true);                                          // the car stands still while the frame is drawn
            game.RunOneFrame();
            var car = game.Car;
            lines.Add(FormattableString.Invariant($"{what}: car {MathF.Abs(car.Speed) * 3.6f:F1} km/h {car.Rpm:F0} rpm {(car.Gear <= 0 ? "R" : car.Gear.ToString())} number {MathF.Round(MathF.Abs(car.Speed) * 3.6f):0}, shows {game.Dashboard.Shown} number {game.Dashboard.SpeedNumber}"));
            game.Pause.Show(false);
            game.RunOneFrame();
        }
        game.Put(default, 0, "test");
        Line("ahead", 1, 150);
        Line("reverse", -1, 400);
        down.Add(Keys.Q);
        game.RunOneFrame();
        down.Remove(Keys.Q);
        bool lit = false, dark = false;
        for (int i = 0; i < 600 && !(lit && dark); i++) { game.RunOneFrame(); if (game.SignalShown == "left") lit = true; else if (lit && game.SignalShown == "none") dark = true; }
        lines.Add($"left blinker: on {lit}, then off {dark}");
        return string.Join('\n', lines);
    }
}
