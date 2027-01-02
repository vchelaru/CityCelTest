using Xunit;

namespace CityCli.Tests;

/// <summary>Issue 121, in the game: the order "weather" of the shared hidden game plays WeatherRun.</summary>
public class WeatherRunTests
{
    [Fact]
    public void The_plan_drives_the_sky_a_slider_holds_it_until_Reset_and_a_quest_s_storm_wins_until_the_quest_is_left()
    {
        using var f = QuestTests.City();
        var told = f.Draw("weather");
        Assert.True(told.Code == 0, told.Text);
        Assert.Equal("""
            a test: cloudy 0.00, wind 12, rain 0.00
            morning: fair, cloudy 0.40, wind 12, rain 0.00, as planned True, held False, lightning False
            wind: wind, cloudy 0.95, wind 24, rain 0.00, as planned True, held False, lightning False
            rain: rain, cloudy 1.00, wind 22, rain 0.38, as planned True, held False, lightning False
            storm: storm, cloudy 1.00, wind 26, rain 0.41, as planned True, held False, lightning True
            with the clock: rain comes True, as planned True, no jump True
            a slider: held True, cloudy 0.30, wind 24, rain 0.00
            Reset: held False, closing True
            in the quest: story True, cloudy 1.00, wind 26, rain 0.80
            left: story False, held False, as before True, as planned True
            """, told.Text);
    }
}
