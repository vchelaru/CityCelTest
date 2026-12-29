using Xunit;

namespace CityCli.Tests;

public class SmokeShadowTests
{
    [Fact]
    public void Tire_smoke_casts_a_shadow_on_the_road()
    {
        using var f = new Folder(Folder.Plan[..Folder.Plan.IndexOf("hub Beta")]);
        var (text, code) = f.Draw("smoke");
        Assert.True(code == 0, text);
        Assert.True(int.Parse(text) > 400, text);             // 1599. Without the shadow: 92
    }
}
