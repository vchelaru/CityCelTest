using System.Numerics;
using CityCelTest;
using Daylight;
using Xunit;

public class NightTests
{
    static float Free(HeadlightShade shade, float aside) => shade.Free[(int)((aside / HeadlightShade.Widest + 1) / 2 * HeadlightShade.Columns)] - HeadlightShade.Behind;

    [Fact]
    public void Headlights_end_at_a_car_and_go_past_it_beside()
    {
        foreach (float heading in new[] { 0, 1.3f, -2.5f })
        {
            Vector2 at = new(20, -7), ahead = new(MathF.Cos(heading), MathF.Sin(heading));
            var shade = new HeadlightShade();
            shade.Begin(at, heading);
            shade.Box(at + ahead * 12, ahead, 2, .8f);
            Assert.InRange(Free(shade, 0), 9.99f, 10.01f);                  // its near side
            Assert.True(Free(shade, .2f) > 100 && Free(shade, -.2f) > 100);
        }
    }

    [Fact]
    public void What_is_behind_or_farther_away_shades_nothing_more()
    {
        var shade = new HeadlightShade();
        shade.Begin(Vector2.Zero, 0);
        shade.Side(new(-5, -3), new(-5, 3));
        Assert.True(Free(shade, 0) > 100);
        shade.Side(new(8, -3), new(8, 3));
        shade.Side(new(20, -3), new(20, 3));
        Assert.InRange(Free(shade, 0), 7.99f, 8.01f);
    }

    [Fact]
    public void The_night_leaves_the_day_as_it_is()
    {
        string Read(string f) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, f));
        Day day = Day.Parse(Read("daylight.txt")), both = Day.Parse(Read("daylight.txt")).With(Day.Parse(Read("night.txt")));
        for (double hour = 6.2; hour < 17.8; hour += .1)       // between its first and last time
        {
            day.Set(hour);
            both.Set(hour);
            Assert.True(day.Look.Light == both.Look.Light, $"at {hour:F1}");
            Assert.Equal(day.Look.Sky, both.Look.Sky);
        }
    }
}
