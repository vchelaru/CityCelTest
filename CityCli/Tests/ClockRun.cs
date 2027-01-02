using CityCelTest;
using CityCli;
using Microsoft.Xna.Framework.Input;

/// <summary>
/// Where the ink of each letter of the clock and of the money at the top right lands on the screen, in a window of a size. A line for each time: the column at which each
/// letter begins, counted from the right edge of its plate, and a number for its pixels, so that the same digit at the same place can be compared between two times.
/// Then the same in every frame while the key for a later hour (.) lets the clock run ("runs"), while money that came in is counted over, and while a cost is ("money",
/// the lines of the plate apart by " | ").
/// With a folder: the plate of some times above each other, four times as large, with a line down each letter's left edge (clock_WIDTHxHEIGHT.png), and the money likewise.
/// </summary>
static class ClockRun
{
    /// <summary>Every digit in every place, with hours of one digit and of two.</summary>
    public static readonly string[] Times = ["0:00", "1:10", "2:25", "3:35", "4:40", "5:55", "6:05", "7:15", "8:20", "9:30", "9:55", "10:00", "11:10", "11:15", "12:20", "13:35", "14:45", "15:50", "16:05", "17:10", "18:25", "19:30", "20:00", "21:05", "22:20", "23:55"];

    public static string Play(int wide, int high, string? folder)
    {
        City.Open();
        var game = CityGame.Take(new CityRuns([new("", "", 0, 0, 0)], "out", null, size: new(wide, high)) { Traffic = false });
        game.Runs = new CityRuns(Array.Empty<string>());
        var lines = new List<string>();
        var down = (List<Keys>)typeof(Keyboard).GetField("_keys", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!.GetValue(null)!;
        for (int i = 0; i < 5; i++) game.RunOneFrame();
        var kept = new List<(string Name, int Wide, int High, bool[] Ink)>();
        // the lines of ink inside a plate, each with its letters; keep: for the picture
        string Look((int Left, int Top, int Right, int Bottom) box, string? keep = null)
        {
            var all = Capture.Pixels(game.GraphicsDevice);
            int w = box.Right - box.Left, h = box.Bottom - box.Top;
            if (w <= 0 || h <= 0) return "";
            var ink = new bool[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++) ink[y * w + x] = all[(box.Top + y) * wide + box.Left + x] is var c && c.G > 185 | c.R > 185;        // white, green or red on navy, and only the core of a letter, since the soft edges of 44 meet
            if (keep != null && folder != null) kept.Add((keep, w, h, ink));
            bool Row(int y) { for (int x = 0; x < w; x++) if (ink[y * w + x]) return true; return false; }
            var rows = new List<string>();
            for (int y = 0; y < h; y++)
            {
                if (!Row(y)) continue;
                int top = y;
                while (y < h && (Row(y) || y + 1 < h && Row(y + 1) || y + 2 < h && Row(y + 2))) y++;        // the dots of a colon are apart
                int bottom = y;
                bool Column(int x) { for (int r = top; r < bottom; r++) if (ink[r * w + x]) return true; return false; }
                var letters = new List<string>();
                for (int x = 0; x < w; x++)
                {
                    if (!Column(x)) continue;
                    int from = x;
                    var hash = new HashCode();                      // of where its ink is in the plate, whatever stands beside it
                    for (; x < w && Column(x); x++)
                        for (int r = top; r < bottom; r++) if (ink[r * w + x]) hash.Add((x - from, r));
                    letters.Add($"{w - from},{(uint)hash.ToHashCode() % 100000}");
                }
                rows.Add(string.Join(" ", letters));
            }
            return string.Join(" | ", rows);
        }
        foreach (string time in Times)
        {
            var parts = time.Split(':');
            game.At(int.Parse(parts[0]) + (int.Parse(parts[1]) + .5) / 60);
            game.RunOneFrame();
            game.RunOneFrame();
            lines.Add($"{game.Dashboard.ClockShown} = {Look(game.Dashboard.ClockInside, time)}");
        }
        // every frame of something that counts. The picture that can be read is of the frame before, so it goes with what that one showed
        void Watch(string name, double seconds, Func<string> shown, Func<(int, int, int, int)> box, int each = 0)
        {
            var seen = new HashSet<string>();
            var (before, inside) = (shown(), box());
            int n = 0;
            for (var since = System.Diagnostics.Stopwatch.StartNew(); since.Elapsed.TotalSeconds < seconds;)
            {
                game.RunOneFrame();
                string now = shown();
                seen.Add($"{name} {before} = {Look(inside, each > 0 && before.Contains(' ') && n++ % each == 0 && kept.Count(k => k.Name == name) < 14 ? name : null)}");
                (before, inside) = (shown(), box());
            }
            lines.AddRange(seen);
        }
        // the real key
        game.At(9 + 40.5 / 60);
        game.RunOneFrame();
        down.Add(Keys.OemPeriod); game.RunOneFrame(); down.Remove(Keys.OemPeriod);
        Watch("runs", 1.2, () => game.Dashboard.ClockShown, () => game.Dashboard.ClockInside);
        // money, as ClockMoneyRun has it: a gain is counted over, then a cost
        game.Name("Alex");
        game.Load(GameState.Parse("state guide\nhour 13:00\nmode story\nmoney 98765\n")[0]);
        for (var since = System.Diagnostics.Stopwatch.StartNew(); (game.StateComes || game.Cover != 0 || game.Jumps) && since.Elapsed.TotalSeconds < 40;) game.RunOneFrame();
        for (int i = 0; i < 5; i++) game.RunOneFrame();
        game.Purse.Earn(2468);
        Watch("money", Panels.GainGrows * 2 + Panels.GainWaits + Panels.GainCounts + .5, () => game.Dashboard.MoneyShown, () => game.Dashboard.MoneyInside, 6);
        game.Purse.Pay(1357);
        Watch("money", Panels.GainGrows * 2 + Panels.GainWaits + Panels.GainCounts + .5, () => game.Dashboard.MoneyShown, () => game.Dashboard.MoneyInside);
        if (folder != null)
        {
            Directory.CreateDirectory(folder);
            foreach (var group in kept.GroupBy(k => k.Name is "money" ? "money" : "clock"))
            {
                const int zoom = 4;
                var all = group.ToArray();
                int w = all.Max(k => k.Wide), h = all.Max(k => k.High);
                var picture = new Microsoft.Xna.Framework.Color[w * zoom * h * zoom * all.Length];
                Array.Fill(picture, new Microsoft.Xna.Framework.Color(34, 47, 100));
                var last = all[^1];             // its letters' left edges are the lines; all are held at their right
                bool Column(int x) { for (int y = 0; y < last.High; y++) if (last.Ink[y * last.Wide + x]) return true; return false; }
                int[] guides = [.. Enumerable.Range(0, last.Wide).Where(x => Column(x) && (x == 0 || !Column(x - 1))).Select(x => last.Wide - x)];
                for (int i = 0; i < all.Length; i++)
                    for (int y = 0; y < all[i].High * zoom; y++)
                        for (int x = 0; x < all[i].Wide * zoom; x++)
                        {
                            int fromRight = all[i].Wide - x / zoom;
                            picture[(i * h * zoom + y) * w * zoom + (w - all[i].Wide) * zoom + x] = x % zoom == 0 && guides.Contains(fromRight) ? Microsoft.Xna.Framework.Color.Red
                                : all[i].Ink[y / zoom * all[i].Wide + x / zoom] ? Microsoft.Xna.Framework.Color.White : new(34, 47, 100);
                        }
                Png.Save(Path.Combine(folder, $"{group.Key}_{wide}x{high}.png"), picture, w * zoom, h * zoom * all.Length);
            }
        }
        return string.Join("\n", lines);
    }
}
