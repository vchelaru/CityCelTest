using System.Numerics;
using Daylight;
using Xunit;

public class DayTests
{
    static readonly string Text = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "daylight.txt"));

    static Day At(double hour)
    {
        var day = Day.Parse(Text);
        day.Set(hour);
        return day;
    }

    /// <summary>Every number a frame takes from the time of day. The direction counts as much as there is light to show it.</summary>
    static float[] Frame(Day day)
    {
        var l = day.Look;
        var light = SunPath.Light(day.Hour) * SunPath.Strength(day.Hour);
        var disc = SunPath.Disc(day.Hour);
        var all = new List<float> { light.X, light.Y, light.Z, disc.X, disc.Y, disc.Z, SunPath.Strength(day.Hour), l.Ink.X, l.Ink.Y, l.Ink.Z, l.Sun.X, l.Sun.Y, l.Sun.Z };
        foreach (var c in l.Sky) all.AddRange(new[] { c.X, c.Y, c.Z });
        foreach (var t in new[] { l.Light, l.Mid, l.Shadow, l.Clouds, l.Mountain }) all.AddRange(new[] { t.X, t.Y, t.Z, t.W });
        return all.ToArray();
    }

    [Fact]
    public void The_sun_goes_from_east_through_south_to_west()
    {
        foreach (Func<double, Vector3> sun in new Func<double, Vector3>[] { SunPath.Light, SunPath.Disc })
        {
            Vector3 morning = sun(7), noon = sun(12), evening = sun(17);
            Assert.True(morning.X > .8f, $"at 7:00 {morning}");
            Assert.True(MathF.Abs(noon.X) < .001f && noon.Y < -.5f && noon.Z > .7f, $"at 12:00 {noon}");
            Assert.True(evening.X < -.8f, $"at 17:00 {evening}");
        }
    }

    [Fact]
    public void The_light_never_gets_too_low()
    {
        for (double h = 0; h < 24; h += .05)
        {
            var light = SunPath.Light(h);
            Assert.True(light.Z > .17f, $"{light} at {h:F2}");
            Assert.Equal(1, light.Length(), .0001f);
        }
    }

    [Fact]
    public void Nothing_jumps_over_the_whole_day()
    {
        var day = At(4);
        float[] last = Frame(day);
        double seconds = 0, turned = 0;
        while (turned < 25)                                                         // more than once around, 60 frames a second
        {
            double hour = day.Hour;
            day.Advance(1 / 60.0);
            seconds += 1 / 60.0;
            turned += (day.Hour - hour + 24) % 24;
            var now = Frame(day);
            for (int i = 0; i < now.Length; i++)
                Assert.True(MathF.Abs(now[i] - last[i]) < .01f, $"number {i} went from {last[i]} to {now[i]} at {day.Hour:F3}");
            last = now;
        }
        Assert.InRange(seconds, day.Minutes * 60 * .95, day.Minutes * 60 * 1.1);    // 25 hours at the speed the file asks for
    }

    [Fact]
    public void There_is_no_light_in_the_hours_without_sun()
    {
        Assert.Equal(0, SunPath.Strength(SunPath.Set));
        Assert.Equal(0, SunPath.Strength(0));
        Assert.Equal(0, SunPath.Strength(SunPath.Rise));
        Assert.Equal(1, SunPath.Strength(12));
        Assert.True(SunPath.Disc(0).Z < -.5f);
    }

    [Fact]
    public void A_stopped_clock_changes_nothing()
    {
        var day = Day.Parse(System.Text.RegularExpressions.Regex.Replace(Text, @"(?m)^minutes\s+\S+", "minutes 0"));
        var before = Frame(day);
        for (int i = 0; i < 600; i++) day.Advance(1 / 60.0);
        Assert.Equal(14, day.Hour);
        Assert.Equal(before, Frame(day));
    }

    [Fact]
    public void It_starts_with_the_look_the_city_was_painted_for()
    {
        var day = Day.Parse(Text);
        Look now = day.Look, painted = Look.Painted();
        Assert.Equal(Vector3.Normalize(new Vector3(-.50f, -.62f, .75f)), SunPath.Light(day.Hour));
        Assert.Equal(1, SunPath.Strength(day.Hour));
        Assert.Equal(painted.Sky, now.Sky);
        Assert.Equal((painted.Ink, Vector4.Zero, Vector4.Zero, Vector4.Zero, Vector4.Zero, Vector4.Zero), (now.Ink, now.Light, now.Mid, now.Shadow, now.Clouds, now.Mountain));
        Assert.Equal(new Vector3(.2f, .5f, .7f), Look.Apply(now.Light, new(.2f, .5f, .7f)));
    }

    static void Wait(Day day)
    {
        for (int i = 0; i < 60; i++) day.Advance(1 / 60.0);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(-1)]
    public void An_hour_key_moves_one_hour_and_wraps_at_the_ends_of_the_day(int way)
    {
        var day = Day.Parse(System.Text.RegularExpressions.Regex.Replace(Text, @"(?m)^minutes\s+\S+", "minutes 0"));
        day.Shift(way);
        day.Advance(1 / 60.0);
        Assert.InRange((day.Hour - 14) * way, .001, .2);                            // glides
        Wait(day);
        Assert.Equal(14 + way, day.Hour, 6);
        double most = 0;
        for (int i = 0; i < 20; i++)
        {
            double before = day.Hour;
            day.Shift(way);
            Wait(day);
            Assert.InRange(day.Hour, SunPath.Rise - 1e-6, SunPath.Set + 1e-6);
            Assert.Equal(Math.Round(day.Hour), day.Hour, 6);
            most = Math.Max(most, Math.Abs(day.Hour - before));
        }
        Assert.True(most > 10, "never wrapped");
    }

    [Fact]
    public void The_next_key_goes_through_every_time_in_the_file()
    {
        var day = Day.Parse(Text);
        int times = Text.Split('\n').Count(l => l.StartsWith("time "));
        var names = Enumerable.Range(0, times).Select(_ => day.Next()).ToArray();
        Assert.Equal(times, names.Distinct().Count());
        Assert.Equal(14, day.Hour);
    }
}
