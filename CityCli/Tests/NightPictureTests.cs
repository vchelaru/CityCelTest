using Xunit;

namespace CityCli.Tests;

[Collection("pictures")]
public class NightPictureTests
{
    /// <summary>
    /// The light on the ground is a picture. A car whose own light began too close to it looked that up on its front, which flickered as it drove.
    /// With half a meter to a pixel of it near the eye, the edge of that light was wavy and crawled.
    /// </summary>
    [Theory]
    [InlineData("carbody")]
    [InlineData("taxibody")]
    [InlineData("truckbody")]
    public void A_driving_car_does_not_flicker_in_its_own_light_and_the_light_keeps_its_shape(string model)
    {
        using var f = new Folder(File.ReadAllText(Path.Combine(Folder.Real, "Tests", "tiny_town.txt")), here: false);
        var (text, code) = f.Draw("oncoming", model);
        Assert.True(code == 0 && text != "no car", text);
        var n = text.Split(' ').Select(float.Parse).ToArray();
        Assert.True(n[2] == 0, text);                      // the second drive went as the first
        Assert.True(n[0] < 100, text);                     // up to 20, and 588 to 8523 with the light that began at the nose
        Assert.True(n[1] == 0, text);
        Assert.True(n[3] < 250, text);                    // up to 110, and 520 to 710 with half a meter to a pixel
    }

    /// <summary>The faces of the rock beside a road only look turned. Each of them was lit or dark as if it were, in cut-off pieces.</summary>
    [Fact]
    public void Headlights_lie_on_broken_rock_as_on_a_flat_wall()
    {
        using var f = new Folder(Folder.Plan[..Folder.Plan.IndexOf("hub Beta")], here: false);
        var (text, code) = f.Draw("rock-light");
        Assert.True(code == 0, text);
        var n = text.Split(' ').Select(int.Parse).ToArray();
        Assert.True(n[0] == 0 && n[1] > 5000, text);
    }

    /// <summary>
    /// Whether a window is lit is drawn from its number and that of its building, which an RTX 5060 gave each pixel a little differently: whole panes were
    /// speckled and flickered. A Radeon shows none of it, so there this passes either way.
    /// </summary>
    [Fact]
    public void Each_window_is_lit_or_dark_as_a_whole()
    {
        using var f = new Folder(File.ReadAllText(Path.Combine(Folder.Real, "Tests", "tiny_town.txt")), here: false);
        var (text, code) = f.Draw("windows", "Machi.Omote at 100 north", "--hour", "22:00");
        Assert.True(code == 0, text);
        Assert.True(int.Parse(text.Split(' ')[0]) < 300, text);
    }

    /// <summary>Glass and splinters of a crash stayed blue in every light.</summary>
    [Fact]
    public void Headlights_light_the_small_bits_on_the_road()
    {
        using var f = new Folder(Folder.Plan[..Folder.Plan.IndexOf("hub Beta")], here: false);
        var (text, code) = f.Draw("glass-light");
        Assert.True(code == 0, text);
        var n = text.Split(' ').Select(int.Parse).ToArray();
        Assert.True(n[0] > 300 && n[1] < n[0] * .3, text);
    }

    /// <summary>
    /// Which windows are lit is drawn from the number of the building, and that from where it stands. A train had a new number every half meter of its way, so
    /// its windows went on and off as it drove. It holds for all that can move: trains, what a car knocks over, the props of a story.
    /// </summary>
    [Fact]
    public void The_windows_of_a_train_stay_lit_or_dark_as_it_drives()
    {
        using var f = new Folder("hub Eki 駅 at 0,0\nroad Hon main 0,0 -> 200,0\nroad Tate street 40,0 -> 40,-130\nrailway 0,-60 -> 200,-60", here: false);
        var (text, code) = f.Draw("train-windows");
        Assert.True(code == 0, text);
        var n = text.Split(' ').Select(int.Parse).ToArray();
        Assert.True(n.Min() > 1500, text);                               // the train is in the picture, with lit windows
        Assert.True(n.Max() - n.Min() < n.Max() * .03, text);             // 12089 to 21940 with a number from where it is
    }
}
