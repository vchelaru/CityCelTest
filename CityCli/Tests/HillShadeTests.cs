using Xunit;

namespace CityCli.Tests;

public class HillShadeTests
{
    /// <summary>The user saw a road in full evening light behind a mountain.</summary>
    [Fact]
    public void A_mountain_before_the_low_sun_puts_the_road_in_the_shade()
    {
        using var f = new Folder(Folder.Plan[..Folder.Plan.IndexOf("hub Beta")]);
        var (text, code) = f.Draw("hill");
        Assert.True(code == 0, text);
        var lit = text.Split(' ').Select(int.Parse).ToArray();
        Assert.True(lit[0] > 50000 && lit[1] < lit[0] / 50, text);
        Assert.True(lit[2] > 20 && lit[3] == 0, text);        // and no rays of the sun come through it
    }
}
