using CityCelTest;
using Xunit;

namespace CityCli.Tests;

/// <summary>The hours of the night in plain numbers. Night.cs needs the graphics, so these can't be beside Tests/NightTests.cs.</summary>
public class NightHoursTests
{
    [Fact]
    public void The_glow_over_a_town_falls_with_its_windows()
    {
        for (double hour = 17.5; hour <= 21.5; hour += .25) Assert.Equal(Night.Lamps(hour), Night.Glow(hour));                 // the evening, dusk included
        Assert.Equal(1, Night.Glow(21.5));
        float last = 1;
        for (double late = 21.5; late <= 25.5; late += .25)                           // falls until 1:30, never rises
        {
            float glow = Night.Glow(late % 24);
            Assert.True(glow <= last, $"at {late % 24}");
            last = glow;
        }
        for (double hour = 1.5; hour <= 5.5; hour += .25) Assert.Equal(.6f * Night.Lamps(hour), Night.Glow(hour), 5);           // deep night, dawn included
        Assert.Equal(.6f, Night.Glow(3), 5);
        Assert.Equal(0, Night.Glow(5.5));
        Assert.Equal(0, Night.Glow(12));
    }
}
