using CityCelTest;
using Xunit;

namespace CityCli.Tests;

/// <summary>The screen that G opens, with the real keys and any number of cars in cars/. count: of the cards. The last one is the plane.</summary>
public class CarMenuTests
{
    [Theory]
    [InlineData(4, "D S W A A", "0 1 1 1 0 3")]                                   // one row: up and down do nothing, and left of the first car is the last one
    [InlineData(8, "S W Up Down", "0 4 0 0 4")]
    [InlineData(10, "Right D S S Down W W A A S S A D W W", "0 1 2 6 9 9 5 1 0 9 9 9 8 9 5 1")]      // the last row has two cars: above its gap down goes to the last one
    public void Every_chosen_car_is_in_view_on_a_card_as_wide_as_with_four(int count, string keys, string chosen)
    {
        using var f = new Folder("hub Alpha A町 at 100,50\nroad Main main 0,0 -> 120,0");
        foreach (var extra in CityFiles.Cars(f.Root).Skip(Math.Min(4, count - 1))) File.Delete(Path.Combine(f.Root, extra));
        string van = File.ReadAllText(Path.Combine(Folder.Real, "cars", "van.txt"));
        for (int i = 5; i < count; i++) f.Write($"cars/w{i:00}.txt", van.Replace("name ", $"name Car_{i} # "));
        var told = f.Draw("car-menu", keys);
        Assert.True(told.Code == 0, told.Text);
        var lines = told.Text.Split('\n').Select(l => l.Split(": ", 2)).ToLookup(l => l[0], l => l[1]);
        var seen = told.Text.Split('\n').Select(l => l.Split(": ", 2)[1].Split(' ')).Where(l => l.Length == 11).ToArray();
        Assert.Equal(chosen.Split(' '), seen.Take(keys.Split(' ').Length + 1).Select(s => s[0]));
        Assert.All(seen, s =>
        {
            int[] x = Array.ConvertAll(s[1..10], int.Parse);
            Assert.True(x[0] >= x[4] && x[1] >= x[5] && x[2] <= x[6] && x[3] <= x[7] && x[4] >= 40 && x[5] >= 40 && x[6] <= 1240 && x[7] <= 680, string.Join(' ', s));
            Assert.Equal(262, x[8]);
            Assert.Equal(count > 8 ? "True" : "False", s[10]);
        });
        // the mouse scrolls down to the end, and the chosen car goes along into the last row
        if (count > 8) Assert.Equal("5", lines["dragged"].Single().Split(' ')[0]);
        Assert.Equal("2 0 True", lines["mouse, over 2"].Single());
        Assert.Equal("1 0 True", lines["mouse, lies still, A"].Single());
        foreach (var beside in new[] { "above the cards", "between two cards", "outside" }) Assert.Equal("1 0 True", lines["mouse, " + beside].Single());
        Assert.Equal("2 2 False", lines["mouse, click on 2"].Single());
        Assert.Equal("2 2 True", lines["mouse, held from before"].Single());
        if (count > 8)
        {
            Assert.Equal("0 2 True", lines["mouse, below the view"].Single());
            Assert.Equal("8 2 True", lines["mouse, over what shows of 8"].Single());
            Assert.Equal("8 8 False", lines["mouse, click on what shows of 8"].Single());
            Assert.Equal("9 plane False", lines["mouse, scrolled, click on 9"].Single());
            Assert.Equal("5 5 False", lines["mouse, scrolled, click on 5"].Single());
            Assert.Equal("9 5 True", lines["mouse, scrolled below it"].Single());
            Assert.Equal("0 5 True", lines["mouse, click on the bar"].Single());
            Assert.Equal("5 True", lines["mouse, bar let go over a card"].Single());
        }
        Assert.Equal("False True", lines["Enter"].Single());
        Assert.Equal("True True 0", lines["H at night"].Single());
        Assert.Equal(count, lines["picture"].Count());
        Assert.All(lines["picture"], p => { Assert.InRange(int.Parse(p.Split(' ')[0]), 25, 90); Assert.EndsWith(" 0", p); });
    }
}
