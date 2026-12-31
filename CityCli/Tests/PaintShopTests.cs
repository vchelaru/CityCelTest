using System.Text.RegularExpressions;
using Xunit;

namespace CityCli.Tests;

/// <summary>The paint shop in the game, with the real keys: from the circle on the ground through the shop and back.</summary>
public class PaintShopTests
{
    [Fact]
    public void A_look_is_bought_in_the_shop_and_stays_on_the_car_also_when_dented()
    {
        using var f = new Folder(Folder.Plan[..Folder.Plan.IndexOf("freeway")]);
        f.Write("talks/shop.txt", "spot shop\nplace Alpha.Side at 40\nopens paint_shop");
        var told = f.Draw("paint-shop");
        Assert.True(told.Code == 0, told.Text);
        var said = told.Text.Split('\n').Select(l => l.Split(": ", 2)).ToDictionary(l => l[0], l => l[1]);
        void Has(string step, params string[] parts) => Assert.All(parts, p => Assert.True(said[step].Contains(p), $"{step} without '{p}': {said[step]}"));
        int Pixels(string step, string color) => int.Parse(Regex.Match(said[step], color + @" (\d+)").Groups[1].Value);

        Has("circle", "outside", "[Enter] Go in", "money 999999999");
        Has("open", ">[Plain red Owned]", "Your car has it now");
        Has("tried", ">[Mint ice ¥80,000]", "¥999,919,999", "Enter Buy", "money 999999999");
        Has("bought", ">[Mint ice Owned]", "money 999919999");
        Has("bought_again", "money 999919999");
        Has("street", "outside", "paused False", "money 999919999");
        Has("first_again", ">[Plain red Owned]", "Your car has it now", "money 999919999");
        Has("back_to_it", ">[Mint ice Owned]", "Your car has it now", "money 999919999");
        Has("mouse_over", ">[Cherry ¥80,000]", "money 999919999");
        Has("mouse_click", ">[Cherry Owned]", "money 999839999");
        // the car is where it stopped, and in the colors that it has or tries
        string At(string step) => Regex.Match(said[step], @"at \S+ \S+,").Value;
        Assert.All(new[] { "street", "left_with_another_tried", "dented_left" }, s => Assert.Equal(At("circle"), At(s)));
        int road = Pixels("circle", "teal");                         // the streets are teal too
        Assert.True(Pixels("circle", "red") > 5 && Pixels("street", "red") == 0 && Pixels("left_with_another_tried", "red") == 0 && Pixels("dented", "red") == 0, told.Text);
        Assert.True(Pixels("tried", "teal") > Pixels("open", "teal") + 5, told.Text);
        Assert.True(Pixels("street", "teal") > road && Pixels("dented_left", "teal") > road, told.Text);
        Assert.True(Pixels("dented_tried", "black") > Pixels("bought", "black") + 5 && Pixels("dented_left", "black") < Pixels("dented_tried", "black") / 2, told.Text);
    }
}
