using CityCelTest;
using Xunit;

namespace CityCli.Tests;

public class GainCountTests
{
    [Theory]
    [InlineData(0, 2550)]          // it stands for two seconds
    [InlineData(1.99, 2550)]
    [InlineData(2.5, 1275)]        // then it counts down, and the total up by as much
    [InlineData(2.999, 3)]
    [InlineData(3, 0)]             // and is gone
    [InlineData(60, 0)]
    public void What_came_in_stands_two_seconds_and_is_counted_over_in_another(double seconds, long left) => Assert.Equal(left, Dashboard.GainLeft(2550, seconds));

    /// <summary>What was paid stands below 0, and the total loses it as the line does.</summary>
    [Theory]
    [InlineData(0, -1366)]
    [InlineData(1.99, -1366)]
    [InlineData(2.5, -683)]
    [InlineData(2.999, -2)]
    [InlineData(3, 0)]
    public void What_was_paid_stands_two_seconds_and_is_counted_out_in_another(double seconds, long left) => Assert.Equal(left, Dashboard.GainLeft(-1366, seconds));

    [Fact]
    public void A_cost_takes_the_six_steps_of_a_gain()
    {
        var steps = new Dashboard.GainSteps();
        steps.Add(-1366);
        Assert.Equal((0, -1366, false), (steps.Open, steps.Left, steps.Shows));
        steps = After(steps, .25);                                                      // 1 the plate is open, 2 the line appears
        Assert.Equal((1, -1366, true), (steps.Open, steps.Left, steps.Shows));
        steps = After(steps, 127 / 64.0);                                               // 3 it stands
        Assert.Equal((1, -1366, true), (steps.Open, steps.Left, steps.Shows));
        steps = After(steps, 33 / 64.0);                                                // 4 it is counted out
        Assert.Equal((1, -683, true), (steps.Open, steps.Left, steps.Shows));
        steps = After(steps, .5);                                                       // 5 it is gone, in a plate that is still open
        Assert.Equal((1, 0, false), (steps.Open, steps.Left, steps.Shows));
        Assert.Equal(0, After(steps, .25).Open);                                        // 6 which closes as it opened
    }

    [Fact]
    public void A_gain_and_a_cost_together_add_up_and_stand_anew()
    {
        var steps = new Dashboard.GainSteps();
        steps.Add(2000);
        steps = After(steps, .25 + 2.5);
        Assert.Equal(1000, steps.Left);
        steps.Add(-1366);                                                               // more was paid than is left of the gain
        steps = After(steps, 127 / 64.0);
        Assert.Equal((-366, true), (steps.Left, steps.Shows));
        steps.Add(500);
        Assert.Equal((134, true), (steps.Left, steps.Shows));
        steps.Add(-134);                                                                // as much as is left: nothing stands, and the plate closes as slowly as ever
        Assert.Equal((1, 0, false), (steps.Open, steps.Left, steps.Shows));
        Assert.Equal(.5, Math.Round(After(steps, .125).Open, 2));
    }

    /// <summary>Issue 117: a tip stands on a line of its own under the pay that it came with, and both are counted over at once.</summary>
    [Fact]
    public void A_tip_is_a_part_of_what_is_left_that_stands_by_itself_and_is_counted_over_with_the_rest()
    {
        var steps = new Dashboard.GainSteps();
        steps.Add(2460);
        steps.Add(490, true);
        Assert.Equal((0, 2950, 490, false), (steps.Open, steps.Left, steps.Tip, steps.Shows));
        steps = After(steps, .25 + 127 / 64.0);                                         // the plate is open, and both stand
        Assert.Equal((2950, 490, true), (steps.Left, steps.Tip, steps.Shows));
        steps = After(steps, 33 / 64.0);                                                // half of each is counted over
        Assert.Equal((1230 + 245, 245), (steps.Left, steps.Tip));
        steps = After(steps, .5);
        Assert.Equal((0, 0, false), (steps.Left, steps.Tip, steps.Shows));
        steps.Add(2460);
        steps.Add(490, true);
        steps.Add(-2500);                                                               // a cost meanwhile takes from the pay first, and from the tip what the pay can't give
        Assert.Equal((450, 450), (steps.Left, steps.Tip));
        steps.Add(-1000);                                                               // more was paid than came in: no tip stands
        Assert.Equal((-550, 0), (steps.Left, steps.Tip));
        steps.Add(0);
        Assert.Equal((0, 0), (steps.Left, steps.Tip));
    }

    /// <summary>The white part of a shop's bar grows by 30 % of the bar each second into what was paid for, and stops exactly there.</summary>
    [Theory]
    [InlineData(.25, 1, 0, .25)]
    [InlineData(.25, 1, 1, .55)]
    [InlineData(.25, 1, 2.5, 1)]
    [InlineData(.25, 1, 60, 1)]
    [InlineData(.5, .62, .5, .62)]
    public void What_was_paid_for_fills_the_bar_by_30_percent_of_it_each_second(float has, float to, double seconds, float filled) =>
        Assert.Equal(filled, BillMenu.Filled(has, to, seconds), 5);

    static Dashboard.GainSteps After(Dashboard.GainSteps steps, double seconds)
    {
        for (int i = 0, frames = (int)Math.Round(seconds * 64); i < frames; i++) steps.Step(1 / 64.0);      // steps that add up without a rest
        return steps;
    }

    [Fact]
    public void The_plate_opens_before_the_line_shows_and_closes_as_slowly_after_it_went()
    {
        var steps = new Dashboard.GainSteps();
        steps.Add(2550);
        Assert.Equal((0, 2550, false), (steps.Open, steps.Left, steps.Shows));          // not in the total yet, and no line
        steps = After(steps, .125);
        Assert.Equal((.5, 2550, false), (Math.Round(steps.Open, 2), steps.Left, steps.Shows));
        steps = After(steps, .125);                                                     // 1 the plate is open, 2 the line appears
        Assert.Equal((1, 2550, true), (steps.Open, steps.Left, steps.Shows));
        steps = After(steps, 127 / 64.0);                                               // 3 it stands
        Assert.Equal((1, 2550, true), (steps.Open, steps.Left, steps.Shows));
        steps = After(steps, 33 / 64.0);                                                    // 4 it is counted over
        Assert.Equal((1, 1275, true), (steps.Open, steps.Left, steps.Shows));
        steps = After(steps, .5);                                                       // 5 it is gone, in a plate that is still open
        Assert.Equal((1, 0, false), (steps.Open, steps.Left, steps.Shows));
        steps = After(steps, .125);                                                     // 6 which closes as it opened
        Assert.Equal((.5, 0, false), (Math.Round(steps.Open, 2), steps.Left, steps.Shows));
        Assert.Equal(0, After(steps, .125).Open);
    }

    [Fact]
    public void More_that_comes_in_joins_what_is_left_and_stands_anew_and_reopens_a_plate_that_closes()
    {
        var steps = new Dashboard.GainSteps();
        steps.Add(1000);
        steps = After(steps, .25 + 2.5);
        Assert.Equal(500, steps.Left);
        steps.Add(200);
        steps = After(steps, 127 / 64.0);
        Assert.Equal((700, true), (steps.Left, steps.Shows));
        steps = After(steps, 65 / 64.0 + .125);
        Assert.Equal((.5, 0), (Math.Round(steps.Open, 2), steps.Left));
        steps.Add(300);                                                                 // while it closes: it opens again from where it is
        Assert.Equal((.5, 300, false), (Math.Round(steps.Open, 2), steps.Left, steps.Shows));
        steps = After(steps, .125);
        Assert.Equal((1, 300, true), (Math.Round(steps.Open, 2), steps.Left, steps.Shows));
        steps.Add(0);                                                                   // a loaded game: nothing shows, at once
        Assert.Equal((0, 0), (steps.Open, steps.Left));
    }
}

[Collection("pictures")]
public class ClockMoneyTests
{
    // only Gum says how large the plates get, and only the game counts the money on the screen
    [Fact]
    public void The_money_is_a_plate_of_its_own_width_under_the_clock_and_a_gain_is_a_line_in_it_until_it_is_counted_over()
    {
        using var f = new Folder("hub Alpha A町 at 100,50\nroad Main main 0,0 -> 400,0\nroad Side street 60,0 -> 60,80\nroad Back street 0,80 -> 400,80\nroad East street 340,0 -> 340,80", here: false);
        var (text, code) = f.Draw("clock-money");
        Assert.True(code == 0, text);
        var lines = text.Split('\n');
        var drive = System.Text.RegularExpressions.Regex.Match(lines[0], @"^drive: ¥12,300 \| (\d+)x(\d+) at 14; (\d+)x52 at (\d+)$");
        Assert.True(drive.Success, text);
        Assert.Equal(14 + int.Parse(drive.Groups[2].Value) + 6, int.Parse(drive.Groups[4].Value));                // 6 under the clock
        string wide = drive.Groups[1].Value, clock = $@"{wide}x{drive.Groups[2].Value} at 14; {drive.Groups[3].Value}x", at = drive.Groups[4].Value;
        var opens = System.Text.RegularExpressions.Regex.Match(lines[1], $@"^opens: ¥12,300 \| {clock}(\d+) at {at}$");     // no line yet, nothing in the total, and the plate on its way
        Assert.True(opens.Success && int.Parse(opens.Groups[1].Value) is >= 52 and < 79, text);
        var open = System.Text.RegularExpressions.Regex.Match(lines[2], $@"^open: {clock}(\d+) at {at}$");                  // 1 the plate was open before 2 the line showed
        Assert.True(open.Success && int.Parse(open.Groups[1].Value) >= 78, text);
        Assert.Equal($"paid: ¥12,300 +¥2,550 | {clock}79 at {at}", lines[3]);                                            // the total without what stands under it, in a plate one line higher
        var stood = System.Text.RegularExpressions.Regex.Match(lines[4], @"^stood: (\d\.\d)$");                              // 3 two seconds
        Assert.True(stood.Success && double.Parse(stood.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture) is >= 1.9 and <= 2.4, text);
        var counts = System.Text.RegularExpressions.Regex.Match(lines[5], $@"^counts: ¥([\d,]+) \+¥([\d,]+) \| {wide}x\d+ at 14; \d+x79 at {at}$");   // 4 what the total gets, the line loses
        Assert.True(counts.Success, text);
        Assert.Equal(14850, int.Parse(counts.Groups[1].Value.Replace(",", "")) + int.Parse(counts.Groups[2].Value.Replace(",", "")));
        Assert.Matches(@"^counted: \d\.\d, least 79$", lines[6]);                                                         // the plate kept its size while the line showed
        Assert.Matches($@"^gone: ¥14,850 \| {wide}x\d+ at 14; \d+x79 at {at}$", lines[7]);                                                    // 5 the line goes in a plate that is still open
        var closed = System.Text.RegularExpressions.Regex.Match(lines[8], @"^closed: (\d\.\d\d)$");                         // 6 which takes its time to close
        Assert.True(closed.Success && double.Parse(closed.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture) is >= .15 and <= .6, text);
        Assert.Matches($@"^later: ¥14,850 \| {wide}x\d+ at 14; \d+x52 at {at}$", lines[9]);
        // the clock's plate is as wide at every time and with any money; only the money's plate grows with what it holds
        int Money(int line, string has)
        {
            var m = System.Text.RegularExpressions.Regex.Match(lines[line], $@"^has: {has} \| {wide}x\d+ at 14; (\d+)x52 at {at}$");
            Assert.True(m.Success, text);
            return int.Parse(m.Groups[1].Value);
        }
        int little = Money(10, "¥5");
        Assert.Equal(little, Money(11, "¥5"));
        Assert.True(little < int.Parse(wide) && int.Parse(wide) < Money(12, "¥999,999,999"), text);
    }
}
