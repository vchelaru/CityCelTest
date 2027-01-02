using System.Text.RegularExpressions;
using CityCelTest;
using Xunit;

namespace CityCli.Tests;

/// <summary>The stripes on the windows of the driven car, which move as reflections of a world that stands still.</summary>
[Collection("pictures")]
public class MirrorTests
{
    static readonly string[] Lines = Look();

    static string[] Look()
    {
        using var f = new Folder(Folder.Plan[..Folder.Plan.IndexOf("hub Beta")], here: false);
        var (text, code) = f.Draw("mirror");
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

    /// <summary>One picture for everything: a finer mirror and finer dials stand out of a coarse street.</summary>
    [Fact]
    public void The_mirror_and_the_dials_are_as_sharp_as_the_street_beside_them()
    {
        using var f = new Folder(Folder.Plan[..Folder.Plan.IndexOf("hub Beta")], here: false);
        var (text, code) = f.Draw("mirror-sharpness");
        Assert.True(code == 0, text);
        Assert.Equal(["2x: 2560 x 1440, mirror 1112 x 308", "1.5x: 1920 x 1080, mirror 834 x 231", "1x: 1280 x 720, mirror 556 x 154", "0.75x: 960 x 540, mirror 417 x 116", "0.5x: 640 x 360, mirror 278 x 77", "the same picture", "dials as coarse as the scene"], text.Split('\n'));
    }

    /// <summary>The mirror, the clock and the rest of what lies over the street once stayed in the dark of a bed and of a scene. What a scene says in the dark has to be read.</summary>
    [Fact]
    public void When_the_picture_fades_to_black_the_mirror_and_the_clock_go_with_it_and_only_a_talk_stays()
    {
        using var f = new Folder(Folder.Plan[..Folder.Plan.IndexOf("hub Beta")] + "place home on Side at 20 west", here: false);
        f.Write("quests/night.csv", "point,place,action,who,details\nhome,home,start,,Night\n,,fade,,out\n,,say,Dad,Are you awake?\n,,end,,");
        var (text, code) = f.Draw("fade-on-top");
        Assert.True(code == 0, text);
        var seen = text.Split('\n').Select(l => l.Split(": ")).ToDictionary(l => l[0], l => l[1].Split(", ").Select(p => int.Parse(p.Split(' ')[^1])).ToArray());
        Assert.True(seen["light"].All(b => b > 300), text);                     // the mirror is there
        Assert.True(seen["half"].All(b => b is > 100 and < 400), text);         // half of it, as the street
        Assert.All(seen["light"][2..4].Zip(seen["half"][2..4]), p => Assert.True(Math.Abs(p.First - 2 * p.Second) < 16, text));      // the speedometer and the small map dim too. They vanished as a fade began
        Assert.True(seen["black"].All(b => b == 0), text);
        Assert.True(seen["covered"].Length == 8 && seen["covered"].All(b => b == 0), text);        // at 0.5x and 2x, and from the first frame after the window got another size
        Assert.True(seen["talk"][0] > 600 && seen["talk"][1] == 0, text);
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
