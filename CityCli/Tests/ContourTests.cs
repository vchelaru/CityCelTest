using Xunit;

namespace CityCli.Tests;

[Collection("pictures")]
public class ContourTests
{
    /// <summary>Marks 143 and 144: the outer half of the line around the driven car or plane lies over what is behind it, and the lines and lights of the town, drawn later, showed on it.</summary>
    [Fact]
    public void Nothing_behind_the_driven_car_shows_on_the_line_around_it()
    {
        using var f = new Folder(Folder.Plan[..Folder.Plan.IndexOf("hub Beta")], here: false);
        var (text, code) = f.Draw("contour");
        Assert.True(code == 0, text);
        Assert.Equal("0", text.Split('/')[0]);            // of 2488. Without depth: 71
    }
}
