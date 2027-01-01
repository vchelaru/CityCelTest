using Xunit;

namespace CityCli.Tests;

/// <summary>The gas station and the repair shop in the game, and the paint shop with a damaged car, with the real keys.</summary>
public class ShopTests
{
    [Fact]
    public void Gas_and_a_repair_are_paid_for_and_a_damaged_car_is_not_painted()
    {
        using var f = new Folder(Folder.Plan[..Folder.Plan.IndexOf("freeway")]);
        f.Write("talks/shops.txt", string.Join("\n", new[] { ("paint_shop", 40), ("repair_shop", 25), ("gas_station", 10) }.Select((s, i) => $"spot shop{i}\nplace Alpha.Side at {s.Item2}\nradius 5\naction Go in\nopens {s.Item1}")));
        var told = f.Draw("shops");
        Assert.True(told.Code == 0, told.Text);
        var said = told.Text.Split('\n').Select(l => l.Split(": ", 2)).ToDictionary(l => l[0], l => l[1]);
        void Has(string step, params string[] parts) => Assert.All(parts, p => Assert.True(said[step].Contains(p), $"{step} without '{p}': {said[step]}"));

        // 19 liters for 170 yen each, and what the engine used on the way
        Has("gas", "Gas 8.0 of 27 liters", "Fill the tank ¥3,2", "Enter Buy", "money 999999999");
        Has("gas_bought", "The tank is full", "Enter nothing", "money 9999967", "gas 27.0");
        string money = said["gas_bought"].Split("money ")[1].Split(',')[0];
        Has("gas_again", $"money {money},");
        Has("gas_left", "outside", $"money {money},");

        Has("repair_whole", "Damage 0 %", "Nothing to repair", "Enter nothing");
        Has("repair_whole_paid", $"money {money},");
        Has("repair", "Damage 38 %", "Repair everything ¥30,400", "Enter Repair");
        // too damaged to be painted, and nothing is paid
        Has("paint_refused", ">[Milk tea ¥80,000]", "Damage 38 %, limit 20 %", "Enter nothing");
        Has("paint_refused_again", "Milk tea ¥80,000", $"money {money},", "damage 38");
        string left = (long.Parse(money) - 30400).ToString();
        Has("repaired", "Nothing to repair", $"money {left},", "damage 0");
        Has("repair_left", "outside", "damage 0");
        Has("painted", ">[Milk tea Owned]", $"money {long.Parse(left) - 80000},");
    }
}
