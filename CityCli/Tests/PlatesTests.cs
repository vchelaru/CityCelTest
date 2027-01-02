using Xunit;

namespace CityCli.Tests;

[Collection("pictures")]
public class PlatesTests
{
    // only the game draws a notice, and only Gum says how large its plate gets
    [Fact]
    public void A_notice_is_a_plate_at_the_top_that_breaks_a_long_line_and_goes_after_its_time()
    {
        using var f = new Folder("hub Alpha A町 at 100,50\nroad Main main 0,0 -> 400,0\nroad Side street 60,0 -> 60,80\nroad Back street 0,80 -> 400,80\nroad East street 340,0 -> 340,80", here: false);
        var (text, code) = f.Draw("plates");
        Assert.True(code == 0, text);
        var lines = text.Split('\n');
        var box = System.Text.RegularExpressions.Regex.Match(lines[0], @"^notice: Mika is here \| (\d+)x(\d+) at (\d+)$");
        Assert.True(box.Success, text);
        Assert.InRange(int.Parse(box.Groups[1].Value), 120, 220);                // as wide as its words, with the rim
        Assert.Equal(("52", "14"), (box.Groups[2].Value, box.Groups[3].Value));  // as high as the prompt, and as far from the edge as everything
        var wide = System.Text.RegularExpressions.Regex.Match(lines[1], @"\| (\d+)x(\d+) at 14$");
        Assert.True(wide.Success, text);
        Assert.InRange(int.Parse(wide.Groups[1].Value), 300, 598);               // between the goal and the clock
        Assert.InRange(int.Parse(wide.Groups[2].Value), 70, 85);                 // two lines
        Assert.Equal("after its time: none", lines[2]);
    }
}
