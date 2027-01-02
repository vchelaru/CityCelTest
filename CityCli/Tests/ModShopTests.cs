using System.Text.RegularExpressions;
using Xunit;

namespace CityCli.Tests;

/// <summary>The shop for mods in the game, with the real keys, the gamepad and the mouse, and what the ram bar from there does to hits.</summary>
public class ModShopTests
{
    [Fact]
    public void A_ram_bar_is_bought_for_one_car_and_keeps_its_nose_whole_against_cars_but_not_against_walls()
    {
        using var f = new Folder(Folder.Plan[..Folder.Plan.IndexOf("freeway")]);
        f.Write("talks/shops.txt", "spot mods\nplace Alpha.Side at 40\nradius 5\naction Mods\nname Yuki's\nopens mod_shop");
        var told = f.Draw(Environment.GetEnvironmentVariable("PICTURES") is { Length: > 0 } pictures ? ["mods", pictures] : ["mods"]);
        Assert.True(told.Code == 0, told.Text);
        var said = told.Text.Split('\n').Select(l => l.Split(": ", 2)).ToDictionary(l => l[0], l => l[1]);
        void Has(string step, params string[] parts) => Assert.All(parts, p => Assert.True(said[step].Contains(p), $"{step} without '{p}': {said[step]}"));
        int Triangles(string step) => int.Parse(Regex.Match(said[step], @"triangles (\d+)").Groups[1].Value);

        Has("kei", "outside", "[Enter] Mods", "money 999999999", "bar False");
        Has("passing", "outside", "hint Yuki's;");
        Has("open", ">[Ram bar ¥60,000]", "Enter Buy", "money 999999999", "bar False");
        Has("left", "outside", "money 999999999", "bar False");
        Has("bought", ">[Ram bar Owned]", "Enter nothing", "money 999939999", "bar True");
        // the plate of the shop shows the cost as the plate over the road shows a gain: the total holds it until it is counted out
        Assert.StartsWith("¥999,999,999;", said["bought"]);
        Assert.StartsWith("¥999,999,999 −¥60,000;", said["bought_line"]);
        Assert.StartsWith("¥999,939,999;", said["bought_counted"]);
        Has("bought_again", "money 999939999");
        Has("street", "outside", "bar True");
        Assert.Equal(Triangles("kei") + 1084, Triangles("street"));
        foreach (string inside in new[] { "open", "bought" }) Assert.Equal(Triangles("street"), Triangles(inside));          // the car in the room wears what is marked
        Assert.Equal(Triangles("kei"), Triangles("left"));
        Has("dented", ">[Ram bar Owned]", "money 999939999");

        var (without, with) = (said["hits without"].Split(' ').Select(int.Parse).ToArray(), said["hits with"].Split(' ').Select(int.Parse).ToArray());
        Assert.All(without, h => Assert.Equal(without[2], h));
        Assert.Equal(0, with[0]);                                     // its nose into the side of another car
        Assert.InRange(with[1], 1, without[1] / 2);                   // nose against nose
        Assert.Equal(without[2], with[2]);                            // a wall

        Has("sports", "money 999939999", "bar False");                // it was for the other car
        Has("pad_in", ">[Ram bar ¥60,000]", "A Buy", "money 999939999");         // the A that went in bought nothing
        Has("pad_bought", ">[Ram bar Owned]", "A nothing", "money 999879999", "bar True");
        Has("pad_left", "outside", "bar True");
        Has("van", "bar False");
        Has("mouse_click", ">[Ram bar Owned]", "money 999819999", "bar True");
        Has("back_in_it", "bar True");
        Assert.Equal(Triangles("street"), Triangles("back_in_it"));
        Has("seated", "outside", "bar False");
    }
}
