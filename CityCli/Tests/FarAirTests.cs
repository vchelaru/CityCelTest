using CityCelTest;
using Daylight;
using Microsoft.Xna.Framework;
using Xunit;

namespace CityCli.Tests;

public class FarAirTests
{
    /// <summary>The clock runs all the time: no hour may bring another color at once.</summary>
    [Fact]
    public void Its_color_changes_slowly_all_day()
    {
        var day = Day.Parse(File.ReadAllText(Path.Combine(Folder.Real, "daylight.txt")));
        Vector3 At(double hour) { day.Set(hour % 24); return FarAir.Color(day.Look, hour % 24); }
        for (double hour = 0; hour < 24; hour += 1 / 60.0) Assert.True(Vector3.Distance(At(hour), At(hour + 1 / 60.0)) < .04f, $"{hour:F2}");
    }

    /// <summary>What was agreed on, for a game that asks for nothing.</summary>
    [Fact]
    public void Without_a_wish_it_begins_at_the_eye_builds_up_over_550_m_and_ends_at_45_percent()
    {
        Assert.Equal(new Haze(0, 550, .45f), new HazeNow().Now);
        Assert.Equal(new Haze(0, 550, .45f), Haze.At(1));
        Assert.Equal(0, Haze.At(0).Most);
    }

    /// <summary>To thick haze over 4 seconds, and after 2 of them to none: what a place 1.5 km away shows never jumps, and it ends where it was asked to.</summary>
    [Fact]
    public void A_glide_has_no_jump()
    {
        static float Share(Haze h) => (1 - MathF.Exp(Math.Min(h.Begins - 1500, 0) / h.Deep)) * h.Most;
        var haze = new HazeNow();
        float last = Share(haze.Now), most = 0;
        for (int i = 0; i < 400; i++)
        {
            if (i == 0) haze.Glide(Haze.At(2), 4);
            if (i == 120) haze.Glide(Haze.At(0), 4);
            haze.Step(1 / 60f);
            float now = Share(haze.Now);
            Assert.True(MathF.Abs(now - last) < .01f, $"frame {i}: {last} to {now}");
            (last, most) = (now, Math.Max(most, now));
        }
        Assert.True(most > .4f, $"{most}");
        Assert.Equal(Haze.At(0), haze.Now);
    }

    /// <summary>Mark 75. Lights of a clear night stay as they are, also in the thinner air after rain, and none gets through a haze that hides them.</summary>
    [Fact]
    public void Only_a_haze_thicker_than_the_default_takes_from_a_light_and_later_than_from_the_land()
    {
        var rain = CloudPlan.Parse(File.ReadAllText(Path.Combine(Folder.Real, "clouds.txt"))).Rain.Haze;
        foreach (float far in new[] { 5f, 100, 700, 4000 })
            foreach (var haze in new[] { Haze.Default, Haze.At(0), Haze.At(.5f), Haze.Between(Haze.Default, Haze.None, .7f) }) Assert.Equal(1, FarAir.Through(haze, far, 5));
        Assert.True(FarAir.Through(rain, 30, 5) > .75f, $"{FarAir.Through(rain, 30, 5)}");
        Assert.InRange(FarAir.Through(rain, 120, 5), .25f, .5f);              // mark 112: with .86 a lit window stood out of a house that the haze hid
        Assert.True(FarAir.Through(rain, 120, 5) > 2 * (1 - (1 - MathF.Exp((rain.Begins - 120) / rain.Deep)) * rain.Most * (1 + FarAir.Low(rain).X)), "later than the land");
        Assert.True(FarAir.Through(rain, 400, 5) < .1f);
        Assert.True(FarAir.Through(rain, 2000, 5) < .1f && FarAir.Through(Haze.At(2), 2000, 5) < .3f);
        // smooth as the rain comes
        for (float wet = 0; wet < 1; wet += .01f) Assert.InRange(FarAir.Through(Haze.Between(Haze.Default, rain, wet), 1000, 5) - FarAir.Through(Haze.Between(Haze.Default, rain, wet + .01f), 1000, 5), 0, .03f);
    }
}

[Collection("pictures")]
public class FarAirPictureTests
{
    /// <summary>Mark 75: lamps and windows kilometers away were as bright in a downpour as near ones. Mark 112: so were those down the street.</summary>
    [Fact]
    public void In_a_downpour_near_lights_stay_and_those_two_kilometers_away_are_gone()
    {
        using var f = new Folder(Folder.Plan[..Folder.Plan.IndexOf("hub Beta")], here: false);
        var (text, code) = f.Draw("lights-in-rain");
        Assert.True(code == 0, text);
        var n = text.Split(' ').Select(int.Parse).ToArray();
        Assert.True(n[0] > 200 && n[1] * 2 > n[0], text);
        Assert.True(n[2] > 20 && n[3] * 10 < n[2], text);
        Assert.True(n[4] > 100, text);                    // a graphics card once drew none of the lamps
        Assert.True(n[5] > 200 && n[6] is > 30 and < 65, text);          // mark 112: 100 to 200 m away they kept 85 % and looked as if no haze lay before them
    }

    [Fact]
    public void Far_things_turn_toward_the_horizon_and_what_is_right_by_the_car_and_the_lights_of_a_city_barely_change()
    {
        using var f = new Folder(Folder.Plan[..Folder.Plan.IndexOf("hub Beta")], here: false);
        var (text, code) = f.Draw("far-air");
        Assert.True(code == 0, text);
        var n = text.Split(' ').Select(int.Parse).ToArray();
        Assert.True(n[0] == 0, text);
        Assert.True(n[1] > 5000 && n[2] * 10000 < n[1], text);
        Assert.True(n[3] > 20 && n[4] * 20 < n[3], text);
    }
}
