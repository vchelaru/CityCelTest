using CityCelTest;
using CityCli;

/// <summary>The dials at the bottom right as the game draws them, for looking at: the corner with them for each of these cars ("plane" for the plane's, "kei empty" with an empty tank, so that the lamp is lit), in a window of this size. A line for each.</summary>
static class DialsRun
{
    public static string Play(string folder, int wide, int high, string[] cars)
    {
        City.Open();
        var game = CityGame.Take(new CityRuns([new("", "", 0, 0, 0)], "out", null, size: new(wide, high)) { Traffic = false });
        game.Runs = new CityRuns(Array.Empty<string>());
        game.Record();                                      // a played game, so that the car has a tank
        game.At(13);
        Directory.CreateDirectory(folder);
        var lines = new List<string>();
        void Frames(int count) { for (int i = 0; i < count; i++) game.RunOneFrame(); }
        void To(int card)
        {
            game.Choose(card);
            for (var since = System.Diagnostics.Stopwatch.StartNew(); since.Elapsed.TotalSeconds < 20 && (game.Searches || game.Flies != (card == game.PlaneCard));) game.RunOneFrame();
        }
        int first = game.Driven;
        try
        {
            foreach (string car in cars)
            {
                string name = car.Split(' ')[0];
                To(name == "plane" ? game.PlaneCard : game.Card(name));
                if (car.EndsWith(" empty")) game.AddGas(-game.TankSize);
                Frames(200);                                    // until its letters have the size of the window
                float zoom = high / 720f;
                int w = (int)(330 * zoom), h = (int)(245 * zoom);
                var all = Capture.Pixels(game.GraphicsDevice);
                var corner = new Microsoft.Xna.Framework.Color[w * h];
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++) corner[y * w + x] = new(all[(high - h + y) * wide + wide - w + x], 255);
                Png.Save(Path.Combine(folder, $"{car.Replace(' ', '-')}-{high}.png"), corner, w, h);
                lines.Add($"{car}: {game.Dashboard.Shown}, gas {game.GasShown}");
                if (car.EndsWith(" empty")) game.FillTank();
            }
            return string.Join('\n', lines);
        }
        finally { To(first); }
    }
}
