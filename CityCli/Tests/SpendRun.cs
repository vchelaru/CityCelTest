using CityCelTest;
using CityCli;
using Microsoft.Xna.Framework.Input;

/// <summary>
/// Paying in a shop, in the real game with the real keys: the white part of the bar grows into what was paid for, and the money plate shows the cost as it shows a gain.
/// A fill at the pump that is watched to its end, and a repair that is left while the cost still stands, which the plate over the road goes on with. "spend [folder]" in the game that
/// the tests share, in a folder with a gas station and a repair shop; with a folder for pictures in the real city, and every frame of the panel is kept for a film (gas_000.png ..., gas_times.txt: the second of the game of each, 25 a second; the same for repair).
/// </summary>
static class SpendRun
{
    public static string Play(string? folder)
    {
        City.Open();
        var game = CityGame.Take(new CityRuns([new("", "", 0, 0, 0)], "out", null, size: new(1280, 720)) { Traffic = true });
        game.Runs = new CityRuns(Array.Empty<string>());
        game.Name("Alex");
        if (folder != null) Directory.CreateDirectory(folder);
        var lines = new List<string>();
        var down = (List<Keys>)typeof(Keyboard).GetField("_keys", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!.GetValue(null)!;
        void Frames(int count) { for (int i = 0; i < count; i++) game.RunOneFrame(); }
        bool Until(Func<bool> there, double most = 40) { for (var since = System.Diagnostics.Stopwatch.StartNew(); !there() && since.Elapsed.TotalSeconds < most;) game.RunOneFrame(); return there(); }
        game.Load(GameState.Parse($"state spend\nhour 13:00\nmode story\nmoney 12300\n{(folder == null ? "" : "finished opening birthday\n")}")[0]);
        Until(() => !game.StateComes);
        var bill = game.BillMenu;
        void Open(string opens)
        {
            game.Put(game.Story.Book.Spots.First(p => p.Opens == opens).Place, 0, "test");
            Frames(30);
            Until(() => game.Cover == 0 && !game.Jumps);
            Until(() => game.StoryView.Seen.Contains("hint"), 20);
            down.Add(Keys.Enter); game.RunOneFrame(); down.Remove(Keys.Enter);
            Frames(60);
        }
        // every frame of the panel is kept and written afterwards, so that the pictures don't slow down what they show
        const int Wide = 520, Tall = 430;
        var kept = new List<(Microsoft.Xna.Framework.Color[] Panel, double At)>();
        // by the game's own clock, which the pictures don't hold up
        void Frame()
        {
            game.RunOneFrame();
            if (folder == null || kept.Count >= 900 || kept.Count > 0 && bill.Drawn - kept[^1].At < 1 / 25.0) return;
            var all = Capture.Pixels(game.GraphicsDevice);
            var panel = new Microsoft.Xna.Framework.Color[Wide * Tall];
            for (int y = 0; y < Tall; y++)
                for (int x = 0; x < Wide; x++) panel[y * Wide + x] = new(all[y * 1280 + 1280 - Wide + x], 255);
            kept.Add((panel, bill.Drawn));
        }
        void Write(string name)
        {
            for (int i = 0; i < kept.Count; i++) Png.Save(Path.Combine(folder!, $"{name}_{i:000}.png"), kept[i].Panel, Wide, Tall);
            if (folder != null) File.WriteAllLines(Path.Combine(folder, $"{name}_times.txt"), kept.Select(k => FormattableString.Invariant($"{k.At:0.000}")));
            kept.Clear();
        }
        string White() => System.Text.RegularExpressions.Regex.Match(bill.Seen, @"white 0-(\d+)").Groups[1].Value;
        string Plate() => $"{bill.Seen.Split(';')[0]}, plate {bill.MoneyHigh:0} high";
        double Waited(Func<bool> there, double most)
        {
            double from = bill.Drawn;
            while (!there() && bill.Drawn - from < most) Frame();
            return bill.Drawn - from;
        }

        // a fill at the pump: 15 of the 27 liters are missing, at a station that has sold the player 10 tanks
        string station = game.Story.Book.Spots.First(p => p.Opens == "gas_station").Name;
        game.GasBought.Buy(station, 10 * game.Prices.Tank - game.GasBought.At(station));
        game.TakeGas(12);
        Open("gas_station");
        for (int i = 0; i < 20; i++) Frame();
        lines.Add($"gas before: {bill.Seen}");
        long had = game.Purse.Money;
        down.Add(Keys.Enter); Frame(); down.Remove(Keys.Enter); Frame();
        lines.Add($"gas paid: fills {bill.Fills}, purse {had - game.Purse.Money} less, {bill.Seen}");
        // Enter again while it fills buys nothing
        down.Add(Keys.Enter); Frame(); down.Remove(Keys.Enter); Frame();
        string half = "";
        double filled = Waited(() => { if (half == "" && int.TryParse(White(), out int w) && w >= 300) half = $"{White()}, {bill.Seen.Split("; ")[5]}"; return !bill.Fills; }, 10);
        lines.Add(FormattableString.Invariant($"gas filled: {filled:0.0} s, on the way white to {half}, purse {had - game.Purse.Money} less"));
        lines.Add($"gas after: {bill.Seen}");
        // the cost: the plate opens, the line appears, stands, is counted down, goes, and the plate closes
        double opened = Waited(() => bill.Seen.Split(';')[0].Contains('−'), 5);
        lines.Add($"gas line: {Plate()}");
        string all = bill.Seen.Split(';')[0];
        double stood = Waited(() => bill.Seen.Split(';')[0] != all, 10);
        lines.Add(FormattableString.Invariant($"gas stood: {stood + filled + opened:0.0} s since paying"));
        lines.Add($"gas counts: {Plate()}");
        double counted = Waited(() => !bill.Seen.Split(';')[0].Contains('−'), 10);
        lines.Add(FormattableString.Invariant($"gas counted: {counted:0.0} s"));
        lines.Add($"gas gone: {Plate()}");
        double closed = Waited(() => bill.MoneyHigh < 53, 5);
        lines.Add(FormattableString.Invariant($"gas closed: {closed:0.00} s, {Plate()}"));
        for (int i = 0; i < 40; i++) Frame();
        if (folder != null) Write("gas");
        down.Add(Keys.Escape); game.RunOneFrame(); down.Remove(Keys.Escape);
        Frames(40);

        // a repair, left as soon as the bar has filled: the plate over the road goes on with the cost
        game.Purse.Be(12300);
        game.Dashboard.Gain(0);
        float was = game.Condition;
        game.Struck(new(new(1.5f, .3f, .6f), new(-1, 0, 0), 20, 9, 9));
        Until(() => game.Condition != was);
        Frames(2);
        Open("repair_shop");
        for (int i = 0; i < 20; i++) Frame();
        lines.Add($"repair before: {bill.Seen}");
        down.Add(Keys.Enter); Frame(); down.Remove(Keys.Enter); Frame();
        lines.Add($"repair paid: fills {bill.Fills}, {bill.Seen}");
        filled = Waited(() => !bill.Fills, 10);
        lines.Add(FormattableString.Invariant($"repair filled: {filled:0.0} s"));
        lines.Add($"repair after: {bill.Seen}");
        if (folder != null)
        {
            Waited(() => bill.MoneyHigh < 53 && !bill.Seen.Split(';')[0].Contains('−') && game.Dashboard.Count.Left == 0 && game.Dashboard.Count.Open == 0, 10);
            for (int i = 0; i < 40; i++) Frame();
            Write("repair");
            game.Purse.Be(12300);
            return string.Join('\n', lines);
        }
        down.Add(Keys.Escape); game.RunOneFrame(); down.Remove(Keys.Escape);
        Until(() => game.Dashboard.MoneyShown.Contains('−'), 5);
        lines.Add($"repair left: {(bill.Open ? "in the shop" : "outside")}, {game.Dashboard.MoneyShown}");
        Until(() => !game.Dashboard.MoneyShown.Contains('−'), 10);
        lines.Add($"repair later: {game.Dashboard.MoneyShown}, purse {game.Purse.Money}");
        game.Dashboard.Gain(0);
        game.Purse.Be(12300);
        return string.Join('\n', lines);
    }
}
