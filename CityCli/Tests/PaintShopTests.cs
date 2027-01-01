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
        f.Write("talks/shop.txt", "spot shop\nplace Alpha.Side at 40\naction Go in\nname Yuki's\nopens paint_shop");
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
        Assert.Equal(string.Join("; ", Enumerable.Repeat("0 pixels see-through, True", 5)), said["pictures"]);
        Assert.Equal("True True", said["dented pictures"]);          // of the whole car
        Assert.Equal("True", said["hit inside"]);
        Has("hit_inside", ">[Pizza blue Owned]");
        Assert.Equal("Plain red, Your color, Your color", said["first look"]);
        Has("in the shop alone", "open True, time goes on False, dented False");
        Has("in the shop together", "open True, time goes on True, dented True");
        // the car is where it stopped, and in the colors that it has or tries
        string At(string step) => Regex.Match(said[step], @"at \S+ \S+,").Value;
        Assert.All(new[] { "street", "left_with_another_tried", "dented_left" }, s => Assert.Equal(At("circle"), At(s)));
        void Less(string few, string many, string color) => Assert.True(Pixels(few, color) + 80 < Pixels(many, color), $"{color}: {few} {Pixels(few, color)}, {many} {Pixels(many, color)}");
        Less("street", "circle", "red");                             // the lamps stay red
        Less("tried", "open", "red");
        Less("open", "tried", "teal");
        foreach (string outside in new[] { "street", "left_with_another_tried", "dented", "dented_left" }) Less("circle", outside, "teal");
        Less("bought", "dented_tried", "black");
        Less("dented_left", "dented_tried", "black");
        Less("before_choosing", "chosen_while_bending", "black");
    }
}
