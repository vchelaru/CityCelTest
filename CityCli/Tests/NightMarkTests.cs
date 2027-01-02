using CityCelTest;
using Xunit;

namespace CityCli.Tests;

public class NightMarkTests
{
    /// <summary>The light of the lamps on the ground is a picture of 512 m, and a mark outside of it says so (marks 122 to 126 did not, and lay 900 to 1800 m out).</summary>
    [Fact]
    public void A_mark_says_how_far_outside_of_the_lamp_light_it_is()
    {
        Assert.Equal("", NightLights.Outside(new(200, -255)));
        Assert.Equal(", lamp light: its picture ends 944 m before this", NightLights.Outside(new(-300, 1200)));
    }
}
