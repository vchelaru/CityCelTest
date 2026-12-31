using Xunit;

namespace CityCli.Tests;

public class TireWaterPictureTests
{
    [Fact]
    public void Tracks_that_cross_look_like_one()
    {
        using var f = new Folder(Folder.Plan[..Folder.Plan.IndexOf("hub Beta")]);
        var (text, code) = f.Draw("tire-water");
        Assert.True(code == 0, text);
        var n = text.Split(' ').Select(int.Parse).ToArray();
        Assert.True(n[1] > 5000 && n[0] < 110, text);             // where the crossing doubles: 169
    }
}
