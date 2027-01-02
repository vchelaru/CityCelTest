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

    /// <summary>Mark 141: the beam of the driven car was on from 17:24 to 6:00 and the glass of its lamps, like the lamps of all cars and of the streets, from 17:36 to 5:18.</summary>
    [Fact]
    public void The_lamps_of_the_driven_car_come_on_with_those_of_the_traffic_and_the_streets()
    {
        foreach (double hour in new[] { 0, 3, 5.1, 5.2, 5.5, 5.9, 6.5, 12, 14, 17, 17.5, 17.7, 17.8, 18.06, 19, 23.9 })
        {
            Assert.Equal(Night.Lamps(hour), Night.CarLights(hour));
            Assert.Equal(.5f * Night.Lamps(hour), Night.CarLights(hour, .5f));
            Assert.Equal(0, Night.CarLights(hour, 0));                                 // a car that is off, or a wreck
        }
        Assert.Equal((0f, 0f, 1f, 1f, 0f), (Night.CarLights(14), Night.CarLights(17.5), Night.CarLights(18.06), Night.CarLights(2), Night.CarLights(5.5)));
        Assert.Equal((", own lights: off", ", own lights: coming on, 50 %", ", own lights: on"), (Night.AboutLights(0), Night.AboutLights(Night.CarLights(17.75)), Night.AboutLights(1)));
    }
}
