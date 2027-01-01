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
        Assert.Contains("J, G, L, F", Line("car:"));
        Assert.Contains("flies True", Line("L: flies True"));
        Assert.Equal("hints: W, S, A D, Arrow down, Arrow up, L, M, R, T, C, V, K, I, Esc", Line("hints:"));
        Assert.StartsWith("W: up True", Line("W: "));
        Assert.InRange(Of(Line("W Down:"), @"([-\d.]+) m high"), 25, 90);
        Assert.InRange(Of(Line("A:"), @"bank ([-\d]+)"), 30, 50);
        Assert.InRange(Of(Line("nothing:"), @"climbs ([-\d.]+)"), -1, 1);
        Assert.InRange(Of(Line("S:"), @"([\d.]+) m/s"), 0, .5f);
        Assert.Contains("fades (0, False", Line("S:"));
        Assert.EndsWith("free", Line("L: flies False"));
        Assert.Contains("flies True", Line("B: flies True"));
        Assert.Contains("hints RT, LT, Left stick, Right stick, B", Line("RT:"));
        Assert.InRange(Of(Line("stick back:"), @"([-\d.]+) m high"), 25, 90);
        Assert.InRange(Of(Line("stick right:"), @"bank ([-\d]+)"), -50, -30);
        Assert.Contains(" 0.0 m from where the car was, free", Line("B: flies False"));                  // left in the air: the car stands where it was
    }
}
