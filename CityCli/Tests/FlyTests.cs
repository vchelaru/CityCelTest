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
        Assert.InRange(Of(Line("Down brakes:"), @"([\d.]+) m/s"), 0, .5f);
        Assert.Contains("fades (0, False", Line("Down brakes:"));
        Assert.InRange(Of(Line("dial:"), @"(-?\d+) rpm [^;]*;") - Of(Line("dial:"), @"; (-?\d+) over the sea"), -2, 2);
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
}
