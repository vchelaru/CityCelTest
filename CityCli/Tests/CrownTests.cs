using Xunit;

namespace CityCli.Tests;

[Collection("pictures")]
public class CrownTests
{
    /// <summary>A crown is made of flat faces and shaded as if it was round. Those that the sun grazes shadowed themselves in stripes and dots.</summary>
    [Fact]
    public void Faces_that_the_sun_grazes_have_no_stripes()
    {
        using var f = new Folder(Folder.Plan[..Folder.Plan.IndexOf("hub Beta")], here: false);
        var (text, code) = f.Draw("crown");
        Assert.True(code == 0, text);
        var hours = text.Split('\n').Select(l => l.Split(' ').Select(int.Parse).ToArray()).ToArray();
        Assert.All(hours, h => Assert.True(h[1] > 10000, text));
        Assert.True(hours.Sum(h => h[0]) < 1650, text);             // 1331, which are outlines, and 2002 with stripes
    }
}
