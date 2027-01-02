using System.Text.RegularExpressions;
using Xunit;

namespace CityCli.Tests;

public class SpendTests
{
    // only the game fills the bar and counts the money on the shop's plate, by its own clock
    [Fact]
    public void Paying_fills_the_bar_before_the_panel_says_what_is_and_the_plate_counts_the_cost_down_as_it_counts_a_gain_up()
    {
        using var f = new Folder(Folder.Plan[..Folder.Plan.IndexOf("freeway")]);
        f.Write("talks/shops.txt", string.Join("\n", new[] { ("repair_shop", 25), ("gas_station", 10) }.Select((s, i) => $"spot shop{i}\nplace Alpha.Side at {s.Item2}\nradius 5\naction Go in\nname Yuki's\nopens {s.Item1}")));
        var (text, code) = f.Draw("spend");
        Assert.True(code == 0, text);
        var said = text.Split('\n').Select(l => l.Split(": ", 2)).ToDictionary(l => l[0], l => l[1]);
        void Has(string step, params string[] parts) => Assert.All(parts, p => Assert.True(said[step].Contains(p), $"{step} without '{p}': {said[step]}"));
        double Seconds(string step) => double.Parse(Regex.Match(said[step], @"(\d+\.\d+) s").Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);

        // a full bar is round at both ends, as much as the guide says (UI-STYLE.md)
        string round = FormattableString.Invariant($"round {CityCelTest.Panels.Corner.BarEnd}|{CityCelTest.Panels.Corner.BarEnd}");

        // 15 of 27 liters: the white part has 232 of the bar's 418 to go, at 30 % of the bar each second
        Has("gas before", "¥12,300;", "Fill the tank ¥1,366", "Enter Buy", "white 0-186 ");
        // paid at once; the bill stays while the bar fills, without the key to pay, and Enter buys nothing more
        Has("gas paid", "fills True, purse 1366 less", "¥12,300;", "Fill the tank ¥1,366", "Money after ¥10,934", "Enter nothing", "bar +15.0 L");
        Has("gas filled", "white to 30", "bar +15.0 L", "purse 1366 less");
        Assert.InRange(Seconds("gas filled"), 1.7, 2.1);                    // 232 / 418 / 0.3 = 1.85
        // ends exactly at the new level, and then the panel says what is
        Has("gas after", "Gas 27.0 of 27 L", "The tank is full", "Enter nothing", $"shape of 418: white 0-418 {round}");
        // the six steps of a gain, with a minus: the line under a total that still holds the cost, in a plate one line higher
        Assert.Equal("¥12,300 −¥1,366, plate 79 high", said["gas line"]);
        Assert.InRange(Seconds("gas stood"), 2.1, 2.7);                     // .25 to open, and 2 that it stands
        var counts = Regex.Match(said["gas counts"], @"^¥([\d,]+) −¥([\d,]+), plate 79 high$");
        Assert.True(counts.Success, text);
        Assert.Equal(10934, int.Parse(counts.Groups[1].Value.Replace(",", "")) - int.Parse(counts.Groups[2].Value.Replace(",", "")));      // what the line loses, the total loses
        Assert.InRange(Seconds("gas counted"), .8, 1.3);
        Assert.Equal("¥10,934, plate 79 high", said["gas gone"]);           // the line goes in a plate that is still open
        Assert.InRange(Seconds("gas closed"), .1, .6);
        Assert.Matches(@"¥10,934, plate 5[23] high$", said["gas closed"]);

        // a repair: 38 % of the bar in 1.27 s, and the player leaves when it is whole. The plate over the road goes on with the same cost
        Has("repair paid", "fills True", "Repair everything ¥1,330", "Enter nothing", "bar +38 %");
        Assert.InRange(Seconds("repair filled"), 1.1, 1.5);
        Has("repair after", "Damage 0 %", "Nothing to repair", $"white 0-418 {round}");
        Assert.Equal("outside, ¥12,300 −¥1,330", said["repair left"]);
        Assert.Equal("¥10,970, purse 10970", said["repair later"]);
    }
}
