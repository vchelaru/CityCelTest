using Xunit;

namespace CityCli.Tests;

[Collection("pictures")]
public class DecalTests
{
    /// <summary>A wiper lies so closely on its window that its shadow is thinner than the texels of the shadow map. It broke up into bits that moved as the car turned.</summary>
    [Fact]
    public void A_wiper_casts_no_shadow_on_its_window()
    {
        using var f = new Folder(Folder.Plan[..Folder.Plan.IndexOf("hub Beta")], here: false);
        var (text, code) = f.Draw("wiper");
        Assert.True(code == 0, text);
        Assert.All(text.Split(' ').Select(int.Parse), n => Assert.True(n < 15, text));             // soft edges of outlines: 8 4 6. With the shadow: 118 40 54
    }
}
