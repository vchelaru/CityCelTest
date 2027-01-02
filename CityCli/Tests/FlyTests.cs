using Xunit;

namespace CityCli.Tests;

[Collection("pictures")]
public class FlyTests
{
    // only in a game do the keys, the hints, the place beside the car and the way back meet, so all of it is one run. PICTURES: a folder for pictures of it
    [Fact]
    public void Into_the_plane_up_around_down_and_back_into_the_car_with_keys_and_then_with_the_gamepad()
    {
        using var f = new Folder("hub Alpha A町 at 100,50\nroad Main main 0,0 -> 400,0", here: false);
        var (text, code) = f.Draw(["fly", Environment.GetEnvironmentVariable("PICTURES") ?? "", "-600,-600,3.9"]);
        Assert.True(code == 0, text);
        string Line(string begins) => text.Split('\n').FirstOrDefault(l => l.StartsWith(begins)) ?? throw new Xunit.Sdk.XunitException($"no {begins} in\n{text}");
        float Of(string line, string what) => float.Parse(System.Text.RegularExpressions.Regex.Match(line, what).Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
        Assert.Contains("J, G, F", Line("car:"));
        Assert.Equal("L, B: flies False, cars False", Line("L, B:"));
        Assert.Equal(["0", "plane", "plane", "0", "plane"], text.Split('\n').Where(l => l.StartsWith("marked: ")).Take(5).Select(l => l[8..]));
        Assert.Contains("flies True", Line("G: flies"));
        Assert.Equal("plane to plane: flies True", Line("plane to plane"));
        foreach (string later in new[] { "after: ", "at the end: " }) Assert.Equal(Line("before: ")["before: ".Length..], Line(later)[later.Length..]);      // the same dents and gas
        Assert.InRange(Of(Line("before:"), @"condition ([\d.]+)"), 1, 99.5f);
        Assert.Equal("hints: Arrow up, Arrow down, S, W, A D, Arrow left right, G, M, R, T, C, V, K, I, Esc", Line("hints:"));
        Assert.StartsWith("Up: up True", Line("Up: "));
        Assert.InRange(Of(Line("S:"), @"([-\d.]+) m high"), 25, 90);
        Assert.InRange(Of(Line("A:"), @"bank ([-\d]+)"), 30, 50);
        Assert.InRange(Of(Line("nothing:"), @"climbs ([-\d.]+)"), -1, 1);
        // at full engine down to the ground and along it, and up again only when it is pulled (#100)
        Assert.StartsWith("full W: down True", Line("full W:"));
        Assert.InRange(Of(Line("full W held:"), @"up to ([-\d.]+) m"), -.3f, .6f);
        Assert.InRange(Of(Line("stick forward held:"), @"([-\d.]+) m high"), -.3f, .6f);
        foreach (string pulled in new[] { "full S:", "stick back again:" }) Assert.InRange(Of(Line(pulled), @"([-\d.]+) m high"), 20, 90);
        foreach (string step in new[] { "full W held:", "full S:", "stick forward held:", "stick back again:" }) Assert.Contains("fades (0, False", Line(step));
        Assert.InRange(Of(Line("Down brakes:"), @"([\d.]+) m/s"), 0, .5f);
        Assert.Contains("fades (0, False", Line("Down brakes:"));
        Assert.InRange(Of(Line("dial:"), @"km/h (-?\d+) m [^;]*;") - Of(Line("dial:"), @"; (-?\d+) over the sea"), -2, 2);
        Assert.EndsWith("free", Line("G back: flies False"));
        Assert.Contains("flies True", Line("X: flies"));
        Assert.Contains("hints RT, LT, Left stick, Right stick, X", Line("RT:"));
        Assert.InRange(Of(Line("stick back:"), @"([-\d.]+) m high"), 25, 90);
        Assert.InRange(Of(Line("stick right:"), @"bank ([-\d]+)"), -50, -30);
        Assert.Contains(" 0.0 m from where the car was, free", Line("X back: flies False"));             // left in the air: the car stands where it was
        Assert.EndsWith("free", Line("other on the ground: flies False, car 1"));
        Assert.InRange(Of(Line("other on the ground"), @"([\d.]+) m from the plane"), 0, 14);
        Assert.EndsWith("free", Line("own in the air: flies False"));
        Assert.InRange(Of(Line("own in the air"), @"([\d.]+) m from where"), 0, 14);
    }

    // the picture and the steps of the plane meet only in a game: no picture may show the hit (#101)
    [Fact]
    public void It_is_dark_before_a_hit_and_stays_light_when_a_late_turn_clears_the_house()
    {
        using var f = new Folder("hub Alpha A町 at 100,50 skyline=towers\nroad Main main 0,0 -> 400,0", here: false);
        var (text, code) = f.Draw(["fly-late", Environment.GetEnvironmentVariable("PICTURES") ?? ""]);
        Assert.True(code == 0, text);
        var said = text.Split('\n').Select(l => l.Split(": ", 2)).Where(l => l.Length == 2).ToDictionary(l => l[0], l => l[1]);
        foreach (string into in new[] { "wall", "corner without a turn" })
        {
            Assert.True(said[into].StartsWith("crash True"), text);
            Assert.All(said[into].Split("; ").Where(p => p.EndsWith("inside")), p => Assert.Contains("light 0 ", p));
            Assert.True(said[into].Contains("light 0"), text);
        }
        Assert.StartsWith("crash False", said["corner"]);
        Assert.DoesNotContain("inside", said["corner"]);
    }

    [Fact]
    public void A_wreck_of_a_car_leaves_nothing_on_the_plane_and_comes_back_as_it_was_left()
    {
        using var f = new Folder("hub Alpha A町 at 100,50\nroad Main main 0,0 -> 400,0", here: false);
        var (text, code) = f.Draw(["fly-wreck", Environment.GetEnvironmentVariable("PICTURES") ?? ""]);
        Assert.True(code == 0, text);
        var said = text.Split('\n').Select(l => l.Split(": ", 2)).ToDictionary(l => l[0], l => l[1]);
        // the car smokes, blinks and has hardly any gas: or the rest shows nothing
        Assert.True(System.Text.RegularExpressions.Regex.IsMatch(said["car"], @"^flies False, steams True, blinks True, dial True, condition [0-4]?\d\.\d, lamps out [123], wheels .*, signal 1, 1\.\d l$"), text);
        string kept = said["car"][said["car"].IndexOf("condition")..];
        foreach (string step in new[] { "plane", "after the fade" }) Assert.Equal("flies True, steams False, blinks False, dial False, " + kept, said[step]);
        foreach (string step in new[] { "back on the ground", "back from the air", "back with R" }) Assert.Equal("flies False, steams True, blinks True, dial True, " + kept, said[step]);
        Assert.Equal("True", said["a last hit is shown before"]);
    }

    /// <summary>More than 1 km from where the flight began: it stands again beside the crash, twice, and the keys take it off from there.</summary>
    [Fact]
    public void After_a_crash_it_stands_near_it_and_takes_off_again()
    {
        using var f = new Folder("hub Alpha A町 at 100,50\nroad Main main 0,0 -> 400,0", here: false);
        var (text, code) = f.Draw(["fly-crash", Environment.GetEnvironmentVariable("PICTURES") ?? "", "-600,-600,3.9", "500,200,30,o2u"]);
        Assert.True(code == 0, text);
        var lines = text.Split('\n');
        foreach (string line in lines[1..3])
        {
            Assert.True(line.Contains("crash="), text);
            Assert.Matches(@"crash=(4[89]\d|5[0-4]\d)\.\d,(1[89]\d|2[0-4]\d)\.\d ", line);
            Assert.InRange(float.Parse(System.Text.RegularExpressions.Regex.Match(line, @" away=(\d+) ").Groups[1].Value), 0, 100);
            Assert.EndsWith("fades False, 0.0 m/s, 0.0 m high", line);
        }
        Assert.StartsWith("up again: True", lines[3]);
    }

    [Fact]
    public void The_dial_of_the_height_goes_around_and_its_digits_show_all_of_it()
    {
        using var f = new Folder("hub Alpha A町 at 100,50\nroad Main main 0,0 -> 400,0", here: false);
        var (text, code) = f.Draw(["fly-dial", Environment.GetEnvironmentVariable("PICTURES") ?? ""]);
        Assert.True(code == 0, text);
        Assert.Equal(["120: 0120, needle 120", "640: 0640, needle 140", "2350: 2350, needle 350"], text.Split('\n'));
    }
}
