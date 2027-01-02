using CityCelTest;
using Xunit;

namespace CityCli.Tests;

public class GainCountTests
{
    [Theory]
    [InlineData(0, 2550)]          // it stands for a second
    [InlineData(.99, 2550)]
    [InlineData(1.5, 1275)]        // then it counts down, and the total up by as much
    [InlineData(1.999, 3)]
    [InlineData(2, 0)]             // and is gone
    [InlineData(60, 0)]
    public void What_came_in_stands_a_second_and_is_counted_over_in_another(double seconds, long left) => Assert.Equal(left, Dashboard.GainLeft(2550, seconds));
}

[Collection("pictures")]
public class ClockMoneyTests
{
    // only Gum says how large the plates get, and only the game counts the money on the screen
    [Fact]
    public void The_money_is_a_plate_as_wide_as_the_clock_under_it_and_a_gain_is_a_line_in_it_until_it_is_counted_over()
    {
        using var f = new Folder("hub Alpha A町 at 100,50\nroad Main main 0,0 -> 400,0\nroad Side street 60,0 -> 60,80\nroad Back street 0,80 -> 400,80\nroad East street 340,0 -> 340,80", here: false);
        var (text, code) = f.Draw("clock-money");
        Assert.True(code == 0, text);
        var lines = text.Split('\n');
        var drive = System.Text.RegularExpressions.Regex.Match(lines[0], @"^drive: ¥12,300 \| (\d+)x(\d+) at 14; (\d+)x52 at (\d+)$");
        Assert.True(drive.Success, text);
        Assert.Equal(drive.Groups[1].Value, drive.Groups[3].Value);                                               // one width
        Assert.Equal(14 + int.Parse(drive.Groups[2].Value) + 6, int.Parse(drive.Groups[4].Value));                // 6 under the clock
        Assert.Matches(@"^paid: ¥12,300 \+¥2,550 \| \d+x\d+ at 14; \d+x79 at \d+$", lines[1]);                    // the total without what stands under it, in a plate one line higher
        Assert.Matches(@"^later: ¥14,850 \| \d+x\d+ at 14; \d+x52 at \d+$", lines[2]);
    }
}
