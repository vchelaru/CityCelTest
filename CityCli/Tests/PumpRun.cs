using CityCelTest;
using CityCli;
using Microsoft.Xna.Framework.Input;

/// <summary>
/// Pictures of the gas station's panel in the real game, for a player who has bought 0, 1 and 10 tanks there and for one with too little money, and of the repair shop's with a damaged car, for a new customer and after 3 full repairs there.
/// It answers with what each shows. "pump &lt;folder&gt;" in the game that the tests share.
/// </summary>
static class PumpRun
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
        game.Load(GameState.Parse("state pump\nhour 13:00\nmode story\nmoney 12300\nfinished opening birthday\n")[0]);
        Until(() => !game.StateComes);
        var seen = new List<string>();
        void Shop(string opens, string file, string label)
        {
            game.Put(game.Story.Book.Spots.First(p => p.Opens == opens).Place, 0, "test");
            Frames(30);
            Until(() => game.Cover == 0 && !game.Jumps);
            Until(() => game.StoryView.Seen.Contains("hint"), 20);
            Press(Keys.Enter);
            Frames(90);
            Capture.Save(game.GraphicsDevice, Path.Combine(folder, file + ".png"));
            seen.Add($"{file}.png  {label}: {game.BillMenu.Seen}");
            Press(Keys.Escape);
            Frames(40);
        }
        string station = game.Story.Book.Spots.First(p => p.Opens == "gas_station").Name;
        foreach (int tanks in new[] { 0, 1, 10 })
        {
            game.GasBought.Buy(station, tanks * game.Prices.Tank - game.GasBought.At(station));
            game.TakeGas(12);
            Shop("gas_station", $"gas_{tanks}_tanks", $"Gas station: {tanks} tanks bought here, {game.Prices.GasOff(game.GasBought.At(station))} % off");
        }
        // the bar with a thin part at either end: 2 % of the tank missing, and 2 % left in it
        foreach (var (percent, name) in new[] { (98, "gas_2_percent_missing"), (2, "gas_2_percent_left") })
        {
            game.TakeGas(.27 * percent);
            Shop("gas_station", name, $"Gas station: the tank {percent} % full, 10 tanks bought here");
        }
        game.GasBought.Buy(station, -game.GasBought.At(station));
        game.Purse.Be(1200);
        game.TakeGas(12);
        Shop("gas_station", "gas_little_money", "Gas station: new customer with 1,200 yen");
        game.Purse.Be(50000);
        float was = game.Condition;
        game.Struck(new(new(1.5f, .3f, .6f), new(-1, 0, 0), 20, 9, 9));
        Until(() => game.Condition != was);
        Frames(2);
        Shop("repair_shop", "repair_0_repairs", $"Repair shop: new customer, {game.DamagePercent} % damage");
        string shop = game.Story.Book.Spots.First(p => p.Opens == "repair_shop").Name;
        game.RepairsBought.Buy(shop, 300 - game.RepairsBought.At(shop));
        Shop("repair_shop", "repair_3_repairs", $"Repair shop: 3 full repairs here, {game.Prices.RepairOff(game.RepairsBought.At(shop))} % off, {game.DamagePercent} % damage");
        game.RepairsBought.Buy(shop, -game.RepairsBought.At(shop));
        game.Repair();
        return string.Join('\n', seen);
    }
}
