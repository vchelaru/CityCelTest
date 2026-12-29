using Xunit;

namespace CityCli.Tests;

[Collection("pictures")]
public class NightPictureTests
{
    /// <summary>The light on the ground is a picture with half a meter to a pixel. A car whose own light began too close to it looked that up on its front, which flickered as it drove.</summary>
    [Theory]
    [InlineData("carbody")]
    [InlineData("taxibody")]
    [InlineData("truckbody")]
    public void The_front_of_a_driving_car_does_not_flicker_in_its_own_light(string model)
    {
        using var f = new Folder(File.ReadAllText(Path.Combine(Folder.Real, "Tests", "tiny_town.txt")), here: false);
        var (text, code) = f.Draw("oncoming", model);
        Assert.True(code == 0 && text != "no car", text);
        var n = text.Split(' ').Select(float.Parse).ToArray();
        Assert.True(n[2] == 0, text);                      // the second drive went as the first
        Assert.True(n[0] < 100, text);                     // up to 20, and 588 to 8523 with the light that began at the nose
        Assert.True(n[1] == 0, text);
    }
}
