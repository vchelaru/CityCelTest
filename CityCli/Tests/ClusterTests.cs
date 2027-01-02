using Xunit;

namespace CityCli.Tests;

/// <summary>The instruments of a car in a played game.</summary>
public class ClusterTests
{
    [Fact]
    public void The_needles_the_seal_and_the_number_say_what_the_car_does_and_R_in_reverse()
    {
        using var f = new Folder("hub Alpha A町 at 100,50\nroad Main main 0,0 -> 400,0");
        f.FillModels();
        var told = f.Draw("cluster-reads");
        Assert.True(told.Code == 0, told.Text);
        var lines = told.Text.Split('\n').Select(l => l.Split(": ", 2)).ToDictionary(l => l[0], l => l[1]);
        foreach (string step in new[] { "ahead", "reverse" })
        {
            var sides = lines[step].Split(", shows ");
            Assert.True(sides[0] == "car " + sides[1], told.Text);
        }
        Assert.Matches(@"^car [2-9]\d\.\d km/h \d+ rpm [2-5] ", lines["ahead"]);          // it got somewhere, so the needles left their ends
        Assert.Matches(@"^car [1-9]\d?\.\d km/h \d+ rpm R ", lines["reverse"]);
        Assert.Equal("on True, then off True", lines["left blinker"]);
    }
}
