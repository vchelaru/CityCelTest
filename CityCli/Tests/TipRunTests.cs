using System.Text.RegularExpressions;
using Xunit;

namespace CityCli.Tests;

/// <summary>Issue 117: the tip of a delivery in time, in the made-up town of JobRunTests. The order "tip" plays one delivery in time and one that is late, with the real keys.</summary>
public class TipRunTests(Xunit.Abstractions.ITestOutputHelper output)
{
    static Folder Town()
    {
        var f = JobRunTests.Town();
        f.Write("quests/roses.csv", File.ReadAllText(Path.Combine(f.Root, "quests", "roses.csv")).ReplaceLineEndings("\n")
            .Replace("there,,say,{customer},Lovely!\n", "there,,say one of,{customer},Lovely!\n,,say in time one of,{customer},Still fresh!\n").Replace(",,pay,,by the minute\n", ",,pay,,by the minute\n,,tip,,in time\n"));
        return f;
    }

    [Fact]
    public void A_delivery_in_time_pays_its_tip_on_a_second_green_line_and_a_late_one_pays_the_pay_alone()
    {
        using var f = Town();
        var told = f.Draw("tip");
        output.WriteLine(told.Text);
        Assert.True(told.Code == 0, told.Text);
        var said = told.Text.Split('\n').Select(l => l.Split(": ", 2)).Where(l => l.Length == 2).GroupBy(l => l[0]).ToDictionary(g => g.Key, g => g.First()[1]);
        long Yen(string text) => long.Parse(text.Replace("¥", "").Replace(",", ""));
        (string Pay, string Tip, string Time) Offered(string when)
        {
            var offer = Regex.Match(said[$"{when}, the offer"], @"^Roses \| (¥[\d,]+) \| Tip (¥[\d,]+) in (\d+:\d\d) \| \[Yes\] \| \[No\]$");      // the pay, and under it the tip with its time
            Assert.True(offer.Success, said[$"{when}, the offer"]);
            return (offer.Groups[1].Value, offer.Groups[2].Value, offer.Groups[3].Value);
        }
        int High(string line) => int.Parse(Regex.Match(said[line], @"plate (\d+) high").Groups[1].Value);

        // in time: the goal plate has the line with the time that is left, and the pay comes as two green lines that are counted over
        var (pay, tip, time) = Offered("in time");
        Assert.Equal((long)Math.Round(Yen(pay) * .02, MidpointRounding.AwayFromZero) * 10, Yen(tip));   // 20 %, in whole tens
        Assert.Matches($@"quest \[Roses / Bring the roses to [^/]+ / Tip {Regex.Escape(tip)} {time}\], plate", said["in time, the drive begins"]);
        int seconds = int.Parse(time.Split(':')[0]) * 60 + int.Parse(time.Split(':')[1]);
        string At(int left) => $"{left / 60}:{left % 60:00}";
        Assert.Matches($@"/ Tip {Regex.Escape(tip)} ({At(seconds - 4)}|{At(seconds - 5)})\]", said["in time, after 4 s"]);
        var third = Regex.Match(said["in time, a third is left"], @"white (\d+) of (\d+)$");
        Assert.Contains(", seams none,", said["in time, a third is left"]);      // the white part's seam is not on the seam of the bar under it (issue 122)
        Assert.InRange(double.Parse(third.Groups[1].Value) / double.Parse(third.Groups[2].Value), .28, .34);
        Assert.Contains(": Still fresh!", said["in time, the customer"]);
        Assert.Equal($"paid {Yen(pay) + Yen(tip)}", said["in time"]);
        Assert.Matches($@"^¥12,300 \+{Regex.Escape(pay)} \+{Regex.Escape(tip)} tip, plate \d+ high, 5[0-9] more$", said["in time, the pay"]);       // two lines under the total, which has neither yet
        var counts = Regex.Match(said["in time, it counts"], @"^¥([\d,]+) \+¥([\d,]+) \+¥([\d,]+) tip$");
        Assert.True(counts.Success, said["in time, it counts"]);
        Assert.Equal(12300 + Yen(pay) + Yen(tip), counts.Groups.Values.Skip(1).Sum(g => Yen(g.Value)));   // what the lines lose, the total gets
        Assert.True(Yen(counts.Groups[2].Value) < Yen(pay) && Yen(counts.Groups[3].Value) <= Yen(tip), said["in time, it counts"]);
        long has = 12300 + Yen(pay) + Yen(tip);
        Assert.Equal($"¥{has:N0}, has {has}, plate {High("in time, the pay") - int.Parse(Regex.Match(said["in time, the pay"], @"(\d+) more").Groups[1].Value)} high", said["in time, counted"]);

        // late: the line is there until its time is over, then the plate is as without a tip, and the pay is one line
        var (latePay, lateTip, _) = Offered("late");
        Assert.Contains($"/ Tip {lateTip} 0:0", said["late, 2 s are left"]);
        Assert.Matches(@"quest \[Roses / Bring the roses to [^/\]]+\], plate", said["late, the time is over"]);
        Assert.True(High("late, the time is over") + 20 < High("late, 2 s are left"), told.Text);
        Assert.Contains(": Lovely!", said["late, the customer"]);
        Assert.Equal($"paid {Yen(latePay)}", said["late"]);
        Assert.Matches($@"^¥{has:N0} \+{Regex.Escape(latePay)}, plate \d+ high, 2[0-9] more$", said["late, the pay"]);
        Assert.Equal($"¥{has + Yen(latePay):N0}, has {has + Yen(latePay)}, plate {High("in time, counted")} high", said["late, counted"]);
    }
}
