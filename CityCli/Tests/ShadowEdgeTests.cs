using Xunit;

namespace CityCli.Tests;

public class ShadowEdgeTests
{
    /// <summary>The user saw saw teeth along the shadow of the car when the sun was low.</summary>
    [Fact]
    public void The_shadow_of_the_car_has_no_teeth_in_the_low_sun()
    {
        using var f = new Folder(Folder.Plan[..Folder.Plan.IndexOf("hub Beta")]);
        var (text, code) = f.Draw("teeth");
        Assert.True(code == 0, text);
        Assert.True(text.Split(' ').Sum(int.Parse) < 30, text);        // 17, which are its corners. With the filter of far shadows: 56
    }
}
