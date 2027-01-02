using CityCelTest;
using CityCli.Commands;
using Xunit;

namespace CityCli.Tests;

/// <summary>The weather that changes by itself, from the lines of the real clouds.txt. The plan itself: Tests/WeatherTests.cs.</summary>
public class WeatherCommandTests
{
    static readonly CloudPlan Clouds = CloudPlan.Parse(File.ReadAllText(Path.Combine(Folder.Real, "clouds.txt")));

    [Fact]
    public void The_calendar_of_a_month_has_each_day_of_the_deck_with_its_strength_and_hours()
    {
        string text = WeatherCommand.Calendar(Clouds.Changing(), 7, 1, 30, false);
        Assert.Equal(text, WeatherCommand.Calendar(Clouds.Changing(), 7, 1, 30, false));
        var lines = text.Split('\n');
        int Days(string kind) => lines.Count(l => l.Length > 10 && l[10..].StartsWith(kind + " "));
        Assert.Equal((5, 1, 2, 1, 1), (Days("cloudy"), Days("grey"), Days("light rain"), Days("rain"), Days("storm")));
        Assert.Matches(@"^1(, 2| to \d+) +fine$", lines[2]);                                   // a new game begins with two fine days
        Assert.Matches(@"^\d+ +storm +(mild|normal|strong) +(yes)? +\d+:\d\d +\d+:\d\d to \d+:\d\d +\d+:\d\d$", lines.Single(l => l.Contains(" storm ")));
        Assert.NotEqual(text, WeatherCommand.Calendar(Clouds.Changing(), 8, 1, 30, false));
    }

    [Fact]
    public void The_hours_of_a_storm_s_day_show_its_states_and_stay_under_the_cap_with_the_lines_of_clouds_txt()
    {
        var plan = Clouds.Changing();
        int day = Enumerable.Range(1, 30).First(d => plan.Day(7, d).Kind == WeatherKind.Storm);
        string text = WeatherCommand.Calendar(plan, 7, day, 1, true);
        Assert.Equal(27, text.Split('\n').Length);
        foreach (string state in new[] { "fair", "cloudy", "overcast", "wind", "light rain", "rain", "storm" }) Assert.Contains($":00  {state} ", text);
        for (int d = 1; d <= 240; d++)
            for (double hour = 0; hour < 24; hour += .25)
                Assert.True(plan.At(7, d, hour) is var now && plan.Ground.Under(now.Wind) < WeatherPlan.MostWind && now.Rain <= WeatherPlan.MostRain, $"day {d} {hour}");
    }

    /// <summary>The story's lines keep their numbers, and a name may have two words.</summary>
    [Fact]
    public void A_quest_can_ask_for_every_line_and_the_old_ones_are_as_they_were()
    {
        Assert.Equal((.4f, 0, 12, null), Clouds.Weathers["clear"]);
        Assert.Equal((1, .8f, 26, null), Clouds.Weathers["storm"]);
        Assert.Equal((1, .25f, 20, 0), Clouds.Weathers["light rain"]);
        Assert.All(CloudPlan.Free, name => Assert.Contains(name, Clouds.Weathers.Keys));
        Assert.Equal(.25f, Clouds.Under("light rain").Rain);
    }
}
