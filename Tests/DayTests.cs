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
        // the rings come and go with the light
        foreach (var r in new[] { l.Outer, l.Inner }) all.AddRange(new[] { r.X, r.Y, r.Z, r.W * SunPath.Strength(day.Hour) });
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

    /// <summary>In the mock the outer ring nearly disappeared on the pink and orange bands. Of 255, in the color that differs most. The pale bands of the morning leave less room.</summary>
    [Fact]
    public void The_rings_stand_out_from_the_sky_at_every_hour()
    {
        for (double hour = 6; hour < 18.2; hour += .1)
        {
            var look = At(hour).Look;
            float up = SunPath.Disc(hour).Z, reach = SunPath.Radius(up) * SunPath.Outer;
            // the bands that it lies on, as SkyBands in Cel.fx has them
            int Band(double angle) => (int)(Math.Clamp(Math.Sin(angle) * 600 / 210, 0, 1) * 7);
            for (int band = Band(Math.Asin(up) - reach); band <= Band(Math.Asin(up) + reach); band++)
            {
                var sky = look.Sky[band];
                var outer = Vector3.Lerp(sky, new(look.Outer.X, look.Outer.Y, look.Outer.Z), look.Outer.W);
                var inner = Vector3.Lerp(outer, new(look.Inner.X, look.Inner.Y, look.Inner.Z), look.Inner.W);
                foreach (var (name, a, b) in new[] { ("outer", sky, outer), ("inner", outer, inner), ("sun", inner, look.Sun) })
                {
                    var d = Vector3.Abs(a - b) * 255;
                    Assert.True(Math.Max(d.X, Math.Max(d.Y, d.Z)) > (hour < 12 ? 12 : 24), $"the {name} one differs by {d} on band {band} at {hour:F1}");
                }
            }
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

    /// <summary>Somebody who goes to sleep chooses one of the next 24 full hours, and midnight in between makes it tomorrow.</summary>
    [Fact]
    public void The_hours_to_wake_up_at_are_the_next_24_full_ones()
    {
        double now = 14 + 20 / 60.0;
        Assert.Equal((15, false, 40), (Sleep.Hour(now, 1), Sleep.NextDay(now, 1), (int)Math.Round(Sleep.Lasts(now, 1) * 60)));
        Assert.Equal((23, false), (Sleep.Hour(now, 9), Sleep.NextDay(now, 9)));
        Assert.Equal((0, true), (Sleep.Hour(now, 10), Sleep.NextDay(now, 10)));
        Assert.Equal((7, true, 16 * 60 + 40), (Sleep.Hour(now, 17), Sleep.NextDay(now, 17), (int)Math.Round(Sleep.Lasts(now, 17) * 60)));
        Assert.Equal((14, true, 24.0), (Sleep.Hour(14, Sleep.Choices), Sleep.NextDay(14, Sleep.Choices), Sleep.Lasts(14, Sleep.Choices)));
        for (int hour = 0; hour < 24; hour++)
        {
            int choice = Sleep.Choice(now, hour);
            Assert.InRange(choice, 1, Sleep.Choices);
            Assert.Equal(hour, Sleep.Hour(now, choice));
        }
    }

    /// <summary>The weather of a night that was slept through goes on for as long as the clock would have taken to get there by itself, with or without a drawn night.</summary>
    [Theory]
    [InlineData(false, 14.33, 16.67)]
    [InlineData(true, 14.33, 16.67)]
    [InlineData(true, 23.5, 2.5)]
    [InlineData(false, 3, 24)]
    public void The_time_that_a_sleep_takes_is_what_the_clock_needs_for_those_hours(bool night, double from, double hours)
    {
        var day = At(from);
        day.Whole = night;
        double seconds = day.SecondsFor(hours);
        Assert.InRange(seconds, 1, day.Minutes * 60 + .001);
        day.Advance(seconds);
        Assert.Equal(0, Math.IEEERemainder(day.Hour - from - hours, 24), 6);
        Assert.Equal(day.Minutes * 60, At(from).SecondsFor(24), 6);
        Assert.Equal(0, Day.Parse(System.Text.RegularExpressions.Regex.Replace(Text, @"(?m)^minutes\s+\S+", "minutes 0")).SecondsFor(8));
    }

    [Fact]
    public void Waking_up_is_at_the_hour_at_once_also_in_the_middle_of_a_glide()
    {
        var day = At(22.4);
        day.Shift(1);
        day.Advance(.1);
        day.Jump(7);
        Wait(day);
        Assert.InRange(day.Hour, 7, 7.2);
    }

    static void Wait(Day day)
    {
        for (int i = 0; i < 60; i++) day.Advance(1 / 60.0);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(-1)]
    public void A_time_key_moves_half_an_hour_and_wraps_at_the_ends_of_the_day(int way)
    {
        var day = Day.Parse(System.Text.RegularExpressions.Regex.Replace(Text, @"(?m)^minutes\s+\S+", "minutes 0"));
        day.Shift(way * Day.Step);
        day.Advance(1 / 60.0);
        Assert.InRange((day.Hour - 14) * way, .001, .2);                            // glides
        Wait(day);
        Assert.Equal(14 + way * .5, day.Hour, 6);
        day.Shift(way * Day.Step);
        Wait(day);
        Assert.Equal(14 + way, day.Hour, 6);                                        // two presses: an hour
        double most = 0;
        for (int i = 0; i < 40; i++)
        {
            double before = day.Hour;
            day.Shift(way * Day.Step);
            Wait(day);
            Assert.InRange(day.Hour, SunPath.Rise - 1e-6, SunPath.Set + 1e-6);
            Assert.Equal(Math.Round(day.Hour * 2) / 2, day.Hour, 6);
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
