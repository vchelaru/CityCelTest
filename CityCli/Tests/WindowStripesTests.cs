using System.Text.RegularExpressions;
using CityCelTest;
using Xunit;

namespace CityCli.Tests;

/// <summary>The stripes on the windows of the driven car, which move as reflections of a world that stands still.</summary>
[Collection("pictures")]
public class WindowStripesTests
{
    static readonly string[] Lines = Look();

    static string[] Look()
    {
        using var f = new Folder(Folder.Plan[..Folder.Plan.IndexOf("hub Beta")], here: false);
        var (text, code) = f.Draw("window-stripes");
        Assert.True(code == 0, text);
        return text.Split('\n');
    }

    /// <summary>How many pixels the row of stripes moved to the left, and how many pixels it doesn't explain. New stripes may come in at the right.</summary>
    static (int Left, int Wrong) Moved(string from, string to) =>
        Enumerable.Range(-45, 91).Select(d => (d, Enumerable.Range(0, from.Length).Count(x => x + d >= 0 && x + d < from.Length && to[x] != from[x + d]))).MinBy(m => (m.Item2, Math.Abs(m.d)));

    /// <summary>Is a stripe in view that no edge cuts off? Without one, nothing can be measured.</summary>
    static bool Whole(string row) => Regex.IsMatch(row, "01{5,}0");

    [Theory]
    [InlineData(0, 12, 22)]      // rear
    [InlineData(1, 15, 30)]      // right
    [InlineData(2, 15, 30)]      // left
    [InlineData(3, 12, 30)]      // front
    public void Every_step_of_a_left_turn_moves_them_equally_far_to_the_left(int window, int least, int most)
    {
        var rows = Lines[window].Split(' ');
        var steps = rows.Zip(rows.Skip(1), Moved).Where((_, i) => Whole(rows[i]) && Whole(rows[i + 1])).ToArray();
        string all = string.Join(' ', steps);
        Assert.True(steps.Length > 4, all);
        Assert.All(steps, s => Assert.True(s.Left >= least && s.Left <= most && s.Wrong <= 3, all));
        Assert.True(steps.Max(s => s.Left) - steps.Min(s => s.Left) <= 3, all);
    }

    [Fact]
    public void A_full_turn_closes_and_seldom_leaves_the_rear_window_bare()
    {
        var rows = Lines[0].Split(' ');
        Assert.Equal(rows[0], rows[^1]);
        Assert.InRange(rows.Count(r => !r.Contains('1')), 0, rows.Length / 5);
    }

    [Fact]
    public void The_time_of_day_does_not_move_them() =>
        Assert.All(Lines[0].Split(' ').Zip(Lines[4].Split(' ')), r => Assert.InRange(r.First.Zip(r.Second).Count(p => p.First != p.Second), 0, 4));

    [Fact]
    public void Only_the_cars_to_drive_and_the_delivery_truck_have_them()
    {
        var moving = Directory.GetFiles(Path.Combine(Folder.Real, "Content", "Models", "City"), "*.mesh")
            .Where(p => new CelModel(null, p, Folder.Materials).Corners.Any(c => c.Shade.A == 0)).Select(Path.GetFileNameWithoutExtension);
        Assert.Equal(["carbody", "carbody_boxtruck", "carbody_offroad", "carbody_oldhatch", "carbody_sports", "carbody_storm", "carbody_super", "carbody_van", "carbody_vanopen"], moving.Order(StringComparer.Ordinal));
    }
}
