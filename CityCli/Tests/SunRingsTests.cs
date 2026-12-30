using Xunit;

namespace CityCli.Tests;

[Collection("pictures")]
public class SunRingsTests
{
    /// <summary>Two flat rings with hard edges, to 1.65 and 2.55 times the radius of the sun, and none around the moon.</summary>
    [Fact]
    public void The_sun_has_two_flat_rings_and_the_moon_has_none()
    {
        using var f = new Folder(Folder.Plan[..Folder.Plan.IndexOf("hub Beta")], here: false);
        var (text, code) = f.Draw("sun-rings");
        Assert.True(code == 0, text);
        var at = text.Split('\n').Select(l => l.Split(' ')).ToArray();
        // at .5   1.3 1.55   1.75 2.1 2.45   2.65 3
        var sun = at[0];
        Assert.True(sun[1] == sun[2] && sun[3] == sun[4] && sun[4] == sun[5] && sun[6] == sun[7], text);
        Assert.True(sun.Distinct().Count() == 4, text);
        Assert.True(at[1][4] == at[1][7] && at[1][5] == at[1][7], text);
    }
}
