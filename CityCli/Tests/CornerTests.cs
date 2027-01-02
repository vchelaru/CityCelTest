using Xunit;

namespace CityCli.Tests;

[Collection("pictures")]
public class CornerTests
{
    /// <summary>Mark 140: the line of each edge ended square, and the corners of those ends stuck out wherever two lines met at an angle.</summary>
    [Fact]
    public void Where_outlines_meet_nothing_sticks_out_of_the_corner()
    {
        using var f = new Folder(Folder.Plan[..Folder.Plan.IndexOf("hub Beta")], here: false);
        var (text, code) = f.Draw("corners");
        Assert.True(code == 0, text);
        Assert.True(int.Parse(text) < 10, text);            // 4. With square ends: 22
    }
}
