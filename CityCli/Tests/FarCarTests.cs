using Xunit;

namespace CityCli.Tests;

[Collection("pictures")]
public class FarCarTests
{
    /// <summary>The line around a car stayed a pixel wide at any distance, so that far down the road a car was mostly black.</summary>
    [Fact]
    public void Far_away_a_car_is_not_mostly_outline()
    {
        using var f = new Folder(Folder.Plan[..Folder.Plan.IndexOf("hub Beta")], here: false);
        var (text, code) = f.Draw("far-car");
        Assert.True(code == 0, text);
        var at = text.Split('\n').Select(l => l.Split(' ').Select(int.Parse).ToArray()).ToArray();
        Assert.True(at[0][0] > 100, text);           // near, the line is as it was: 142
        Assert.True(at[1][1] > 5, text);
        Assert.True(at[1][0] == 0, text);            // 18 with a line a pixel wide, beside 16 red ones
    }

    /// <summary>
    /// The far shadow maps take turns, so every second frame a car read one with its own shadow from the frame before. When it drove away from the sun, that lay on its back,
    /// which went dark and light in turns.
    /// </summary>
    [Fact]
    public void Far_away_a_car_that_drives_away_from_the_sun_does_not_flicker()
    {
        using var f = new Folder(Folder.Plan[..Folder.Plan.IndexOf("hub Beta")], here: false);
        var (text, code) = f.Draw("far-shade");
        Assert.True(code == 0, text);
        var n = text.Split(' ').Select(int.Parse).ToArray();
        Assert.True(n[0] >= 10, text);              // all kinds of cars
        Assert.True(n[1] < 20 && n[2] < 20, text);  // 0 and 0, and 346 and 106 in the shadow from the frame before. The grass between the cars isn't counted: with two samples of MSAA its edges change up to 60 pixels as they slide by
    }
}
