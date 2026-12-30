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
}
