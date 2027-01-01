using CityCelTest;
using Xunit;

namespace CityCli.Tests;

public class HealthLookTests
{
    [Fact]
    public void The_color_goes_from_green_over_yellow_to_red_as_health_falls()
    {
        Assert.Equal(HealthLook.Full, HealthLook.Of(1));
        Assert.Equal(HealthLook.Half, HealthLook.Of(.5f));
        Assert.Equal(HealthLook.Empty, HealthLook.Of(0));
        Assert.Equal(HealthLook.Full, HealthLook.Of(3));                       // more than whole is whole
        var high = HealthLook.Of(.75f);
        var low = HealthLook.Of(.25f);
        Assert.True(high.G > high.R && high.R > HealthLook.Full.R, high.ToString());     // between green and yellow
        Assert.True(low.R > low.G && low.G > HealthLook.Empty.G, low.ToString());        // between yellow and red
    }

    [Theory]
    [InlineData(1f, 42, 42)]
    [InlineData(.5f, 42, 21)]
    [InlineData(.001f, 42, 1)]               // whoever still drives has a pixel left
    [InlineData(0f, 42, 0)]
    [InlineData(2f, 42, 42)]
    public void The_fill_is_the_share_of_the_width_in_whole_pixels(float health, int width, int filled) => Assert.Equal(filled, HealthLook.Filled(health, width));

    [Fact]
    public void A_negative_health_has_no_bar()
    {
        Assert.False(HealthLook.Shown(-1));
        Assert.False(HealthLook.Shown(-.01f));
        Assert.False(HealthLook.Shown(float.NaN));
        Assert.True(HealthLook.Shown(0));
        Assert.True(HealthLook.Shown(1));
    }

    [Theory]
    [InlineData(360, 42, 4, 1)]              // 1280 x 720 at 0.5x
    [InlineData(720, 84, 8, 2)]
    [InlineData(180, 21, 2, 1)]              // 640 x 360 at 0.5x: still a frame and a fill
    [InlineData(1440, 168, 16, 4)]
    public void The_bar_is_whole_pixels_at_every_sharpness(int picture, int width, int height, int frame) => Assert.Equal((width, height, frame), HealthLook.Size(picture));
}

[Collection("pictures")]
public class HealthBarTests
{
    // only in a game do the cars of the others, the camera and Gum meet. PICTURES: a folder for pictures of it, and SHARPNESS: another one than 0.5 for them, which the numbers here don't fit
    [Fact]
    public void A_bar_stands_over_each_car_follows_it_and_goes_when_hidden()
    {
        using var f = new Folder("hub Alpha A町 at 100,50\nroad Main main 0,0 -> 120,0", here: false);
        var (text, code) = f.Draw(Environment.GetEnvironmentVariable("PICTURES") is { Length: > 0 } pictures ? ["health-bars", pictures, "1280x720", Environment.GetEnvironmentVariable("SHARPNESS") ?? "0.5"] : ["health-bars"]);
        Assert.True(code == 0, text);
        // of each step: the bars by car, as "middle top width filled r,g,b window r,g,b", in pixels of the picture
        var steps = new Dictionary<string, Dictionary<int, string[]>>();
        string step = "";
        foreach (var line in text.Split('\n'))
            if (line.EndsWith(':')) steps[step = line[..^1]] = [];
            else if (step != "" && line.Split(": ") is [var car, var bar] && int.TryParse(car, out int n)) steps[step][n] = bar.Split(' ');
        Assert.StartsWith("picture 640 x 360", text);
        Assert.Empty(steps["no bars"]);
        var three = steps["three bars"];
        Assert.Equal([0, 1, 2], three.Keys.Order());
        float At(string[] bar, int i) => float.Parse(bar[i], System.Globalization.CultureInfo.InvariantCulture);
        // the own car is in the middle of the picture, and its bar over its roof, which is in the upper half
        Assert.InRange(At(three[0], 0), 317, 323);
        Assert.InRange(At(three[0], 1), 100, 175);
        // Ann stands ahead to the left and Ben to the right, both farther up in the picture
        Assert.True(At(three[1], 0) < 300 && At(three[2], 0) > 340 && At(three[1], 1) < At(three[0], 1) && At(three[2], 1) < At(three[0], 1), text);
        // whole, half and 15 % of 42 pixels, each in its color, and the window shows that color there
        Assert.Equal(["42", "21", "6"], new[] { 0, 1, 2 }.Select(i => three[i][3]));
        Assert.Equal(["70,225,95", "250,210,50", "239,105,50"], new[] { 0, 1, 2 }.Select(i => three[i][4]));
        Assert.All(three.Values, bar => Assert.Equal(bar[4], bar[6]));
        // it follows the car: farther ahead on the same side of the road is closer to the middle, the others stay
        var ahead = steps["Ann farther ahead"];
        Assert.True(At(ahead[1], 0) > At(three[1], 0) + 20 && At(ahead[1], 0) < 320, text);
        Assert.Equal(three[0], ahead[0]);
        Assert.Equal(three[2], ahead[2]);
        Assert.Equal([0, 2], steps["Ann behind the camera"].Keys.Order());
        // a negative health takes the bar away, and one of 0 leaves the dark frame
        var last = steps["Ben without, the own car at 0"];
        Assert.Equal([0], last.Keys);
        Assert.Equal(["0", "235,60,50", "window", "26,28,44"], last[0][3..]);
        Assert.Equal("draws: 1 more with three bars", text.Split('\n').Single(l => l.StartsWith("draws")));           // 3 if their tracks clip, as Gum makes them (Gum issue 10065)
    }
}
