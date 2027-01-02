using CityCelTest;
using Daylight;
using Xunit;
using Xunit.Abstractions;

/// <summary>The weather that changes by itself, as WeatherPlan works it out, and the chaser that moves the sky toward it. The lines are those of clouds.txt.</summary>
public class WeatherTests(ITestOutputHelper output)
{
    static readonly GroundWind Ground = new(.3f, 12, 90);
    static WeatherPlan Plan() => new([new(.15f, 8, 0), new(.4f, 12, 0), new(.7f, 15, 0), new(.95f, 20, 0), new(.95f, 27, 0), new(1, 20, .25f), new(1, 24, .5f), new(1, 30, .6f, .3f)], Ground);
    static readonly WeatherNow StoryStorm = new(1, 26, .8f);

    static IEnumerable<(int Day, double Hour, WeatherNow Is)> Moments(WeatherPlan plan, int seed, int days, double step = .1)
    {
        for (int day = 1; day <= days; day++)
            for (int i = 0; i * step < 24; i++) yield return (day, i * step, plan.At(seed, day, i * step));
    }

    [Fact]
    public void The_same_seed_day_and_hour_give_the_same_weather_in_another_run_and_another_seed_gives_another_month()
    {
        var (a, b) = (Plan(), Plan());
        foreach (int day in new[] { 400, 3, 77, 1, 30, 31 }) b.Day(7, day);                       // looked at in another order
        Assert.Equal(Moments(a, 7, 90, .5).ToArray(), Moments(b, 7, 90, .5).ToArray());
        Assert.Equal(Enumerable.Range(1, 90).Select(d => a.Day(7, d)), Enumerable.Range(1, 90).Select(d => b.Day(7, d)));
        Assert.NotEqual(Enumerable.Range(1, 30).Select(d => a.Day(7, d).Kind), Enumerable.Range(1, 30).Select(d => a.Day(8, d).Kind));
    }

    [Fact]
    public void Every_month_has_the_shares_of_the_deck_and_keeps_the_rules_of_the_calendar()
    {
        var plan = Plan();
        foreach (int seed in new[] { 1, 7, -3 })
        {
            var all = Enumerable.Range(1, 200 * WeatherPlan.Month).Select(d => plan.Day(seed, d)).ToArray();
            for (int month = 0; month < 200; month++)
            {
                var days = all[(month * 30)..(month * 30 + 30)];
                Assert.Equal(WeatherPlan.Deck, Enumerable.Range(0, 6).Select(k => days.Count(d => (int)d.Kind == k)));
                Assert.Equal(WeatherKind.Fine, days[0].Kind);
                Assert.False(days[^1].Wet);
            }
            Assert.Equal((WeatherKind.Fine, WeatherKind.Fine), (all[0].Kind, all[1].Kind));
            // over the whole row, so from month to month too
            for (int i = 0; i < all.Length - 2; i++)
            {
                if (all[i].Wet) Assert.True(all[i + 1].Kind == WeatherKind.Fine && !all[i + 2].Wet, $"seed {seed} day {i + 1}");
                Assert.False(all[i].Kind != 0 && all[i + 1].Kind != 0 && all[i + 2].Kind != 0, $"seed {seed}: three days from {i + 1} on aren't fine");
            }
        }
    }

    [Fact]
    public void The_peak_and_the_rain_lie_between_9_and_18_and_it_is_dry_outside_of_them()
    {
        var plan = Plan();
        for (int day = 1; day <= 300; day++)
        {
            var d = plan.Day(7, day);
            if (d.Kind == WeatherKind.Fine) continue;
            Assert.True(d.From >= 1 && d.Peak >= 9 && d.Ends <= 18 && d.Clear <= 24, $"{d}");
            for (double hour = 0; hour < 24; hour += .05)
                if (plan.At(7, day, hour).Rain > 0) Assert.True(d.Wet && hour > d.Peak && hour < d.Ends, $"day {day} is {d.Kind} and wet at {hour:F2}");
            if (d.Wet) Assert.True(plan.At(7, day, (d.Peak + d.Ends) / 2).Rain > 0);
        }
    }

    [Fact]
    public void Free_weather_stays_under_its_cap_and_has_lightning_only_in_a_storm()
    {
        var plan = Plan();
        float wind = 0, rain = 0;
        foreach (var (day, hour, now) in Moments(plan, 7, 600))
        {
            (wind, rain) = (Math.Max(wind, Ground.Under(now.Wind)), Math.Max(rain, now.Rain));
            Assert.InRange(now.Much, .15f, 1);
            if (now.Lightning > 0 || now.Hail) Assert.Equal(WeatherKind.Storm, plan.Day(7, day).Kind);
            if (now.Lightning > 0) Assert.True(now.Rain > .2f && now.Lightning <= .3f);
            if (now.Rain > 0) Assert.True(now.Much >= WeatherChaser.RainFrom, $"day {day} {hour:F1}: rain under {now.Much}");
            Assert.InRange(now.Turn, -WeatherPlan.Turns, WeatherPlan.Turns);
        }
        output.WriteLine($"most wind at the ground {wind:F1} m/s, most rain {rain:F2}");
        Assert.True(wind < WeatherPlan.MostWind && wind > 13, $"{wind}");
        Assert.Equal(WeatherPlan.MostRain, rain, 3);
    }

    [Fact]
    public void A_storm_comes_through_wind_before_its_rain_and_no_step_is_skipped()
    {
        var plan = Plan();
        // the steps that are allowed, both ways
        var next = new[] { (WeatherState.Clear, WeatherState.Fair), (WeatherState.Fair, WeatherState.Cloudy), (WeatherState.Cloudy, WeatherState.Overcast), (WeatherState.Overcast, WeatherState.LightRain), (WeatherState.Overcast, WeatherState.Wind), (WeatherState.Wind, WeatherState.LightRain), (WeatherState.LightRain, WeatherState.Rain), (WeatherState.Rain, WeatherState.Storm) };
        int storms = 0;
        for (int day = 1; day <= 600; day++)
        {
            var kind = plan.Day(7, day).Kind;
            var seen = new List<WeatherState>();
            for (double hour = 0; hour < 24; hour += .05)
                if (plan.StateAt(7, day, hour) is var state && (seen.Count == 0 || seen[^1] != state)) seen.Add(state);
            for (int i = 1; i < seen.Count; i++) Assert.True(next.Contains((seen[i - 1], seen[i])) || next.Contains((seen[i], seen[i - 1])), $"day {day}: {string.Join(" ", seen)}");
            Assert.Equal(kind == WeatherKind.Storm, seen.Contains(WeatherState.Storm));
            Assert.Equal(kind is WeatherKind.Storm, seen.Contains(WeatherState.Wind));
            if (kind != WeatherKind.Storm) continue;
            storms++;
            Assert.True(seen.IndexOf(WeatherState.Wind) < seen.IndexOf(WeatherState.LightRain) && seen.IndexOf(WeatherState.LightRain) < seen.IndexOf(WeatherState.Storm), string.Join(" ", seen));
        }
        Assert.Equal(20, storms);
    }

    [Fact]
    public void One_storm_of_four_has_hail_for_a_short_while_at_its_peak()
    {
        var plan = Plan();
        foreach (int seed in new[] { 1, 7 })
        {
            var storms = Enumerable.Range(1, 40 * 30).Where(d => plan.Day(seed, d).Kind == WeatherKind.Storm).ToArray();
            for (int i = 0; i < storms.Length; i += 4) Assert.Equal(1, storms[i..(i + 4)].Count(d => plan.Day(seed, d).Hail));
            foreach (int day in storms)
            {
                var d = plan.Day(seed, day);
                var hours = Enumerable.Range(0, 24 * 60).Select(m => m / 60.0).Where(h => plan.At(seed, day, h).Hail).ToArray();
                if (!d.Hail) { Assert.Empty(hours); continue; }
                Assert.InRange(hours.Length, 10, 35);                                               // minutes of the game's clock
                Assert.All(hours, h => Assert.Equal(WeatherState.Storm, plan.StateAt(seed, day, h)));
            }
        }
    }

    [Fact]
    public void Storms_and_rain_vary_in_strength_and_strong_ones_are_the_rarest()
    {
        var plan = Plan();
        var peaks = new Dictionary<WeatherKind, SortedSet<float>>();
        var strengths = new int[3];
        for (int day = 1; day <= 240 * 30; day++)
        {
            var d = plan.Day(7, day);
            if (!d.Wet) continue;
            float rain = Enumerable.Range(0, 240).Max(i => plan.At(7, day, i * .1).Rain), wind = Enumerable.Range(0, 240).Max(i => Ground.Under(plan.At(7, day, i * .1).Wind)), flashes = Enumerable.Range(0, 240).Max(i => plan.At(7, day, i * .1).Lightning);
            (peaks.TryGetValue(d.Kind, out var set) ? set : peaks[d.Kind] = new()).Add(MathF.Round(rain, 3));
            if (d.Kind != WeatherKind.Storm) continue;
            strengths[d.Strength]++;
            Assert.Equal(new[] { .35f, .475f, .6f }[d.Strength], rain, 3);
            Assert.InRange(wind, new[] { 7.9f, 10.9f, 13.7f }[d.Strength], new[] { 8.1f, 11.1f, 14f }[d.Strength]);
            Assert.Equal(new[] { 0, .15f, .3f }[d.Strength], flashes, 3);
        }
        output.WriteLine($"240 storms: {strengths[0]} mild, {strengths[1]} normal, {strengths[2]} strong");
        Assert.Equal([.15f, .2f, .25f], peaks[WeatherKind.LightRain]);
        Assert.Equal([.3f, .4f, .5f], peaks[WeatherKind.Rain]);
        Assert.True(strengths[2] > 20 && strengths[2] < strengths[0] && strengths[2] < strengths[1], string.Join(" ", strengths));
    }

    [Fact]
    public void Nothing_moves_faster_than_the_chaser_allows_also_from_day_to_day()
    {
        var plan = Plan();
        var clock = Day.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "daylight.txt")));
        clock.Whole = true;
        const double Step = .1;
        // real minutes that the clock takes for such a step from each hour on
        var minutes = Enumerable.Range(0, 240).Select(i => { clock.Set(i * Step); return (float)(clock.SecondsFor(Step) / 60); }).ToArray();
        var last = plan.At(7, 1, 0);
        int at = 0;
        foreach (var (day, hour, now) in Moments(plan, 7, 400, Step))
        {
            float most = minutes[(at++ + 239) % 240] * 1.001f;
            Assert.True(Math.Abs(now.Much - last.Much) <= WeatherChaser.Clouds * most && Math.Abs(now.Wind - last.Wind) <= WeatherChaser.Wind * most && Math.Abs(now.Rain - last.Rain) <= WeatherChaser.Rain * most && Math.Abs(now.Turn - last.Turn) <= WeatherChaser.Turn * most,
                $"day {day} ({plan.Day(7, day).Kind}) {hour:F1}: {last} to {now} in {most:F3} minutes");
            last = now;
        }
    }

    [Fact]
    public void The_chaser_goes_from_the_story_s_storm_to_a_fair_day_without_a_jump_and_the_rain_is_gone_before_the_clouds_open()
    {
        WeatherNow fair = new(.4f, 12, 0), now = StoryStorm;
        float seconds = 0;
        for (; now != fair; seconds += 1 / 60f)
        {
            var next = WeatherChaser.Step(now, fair, 1 / 60f);
            Assert.True(Math.Abs(next.Much - now.Much) < .01f && Math.Abs(next.Rain - now.Rain) < .02f && Math.Abs(next.Wind - now.Wind) < .2f);
            if (next.Rain > 0) Assert.True(next.Much >= WeatherChaser.RainFrom, $"{next}");
            now = next;
            Assert.True(seconds < 600);
        }
        output.WriteLine($"{seconds:F0} s");
        Assert.InRange(seconds, 120, 240);

        // and back: the rain waits for the clouds
        for (int i = 0; now != StoryStorm && i < 60 * 600; i++)
        {
            now = WeatherChaser.Step(now, StoryStorm, 1 / 60f);
            if (now.Rain > 0) Assert.True(now.Much >= WeatherChaser.RainFrom, $"{now}");
        }
        Assert.Equal(StoryStorm, now);
    }

    [Fact]
    public void A_hold_wins_over_the_plan_and_a_story_over_both_until_each_is_released()
    {
        var plan = Plan();
        int day = Enumerable.Range(1, 60).First(d => plan.Day(7, d).Kind == WeatherKind.Rain);
        double hour = plan.Day(7, day).Peak + 2;
        var free = new FreeWeather(plan, 7, day);
        var slider = new WeatherNow(.2f, 5, 0);
        Assert.True(free.Wanted(hour).Rain > 0);

        free.Story(StoryStorm);                                                 // a quest with a weather row
        Assert.Equal(StoryStorm, free.Wanted(hour));
        free.StoryEnds();
        Assert.Equal(plan.At(7, day, hour), free.Wanted(hour));

        free.Hold(slider);                                                      // a slider, a state or a mark
        Assert.Equal(slider, free.Wanted(hour));
        free.Story(StoryStorm);
        Assert.Equal(StoryStorm, free.Wanted(hour));
        free.StoryEnds();                                                       // back to what was held, not to the plan
        Assert.Equal(slider, free.Wanted(hour));
        free.Release();
        Assert.Equal(plan.At(7, day, hour), free.Wanted(hour));
    }

    [Fact]
    public void The_day_goes_up_at_midnight_and_the_weather_is_that_of_the_new_day()
    {
        var plan = Plan();
        var free = new FreeWeather(plan, 7, 3);
        foreach (double hour in new[] { 14, 20, 23.9, .1, 6 }) free.See(hour);
        Assert.Equal(4, free.Day);
        foreach (double hour in new[] { 23.5, 14, 6 }) free.See(hour);          // a story sets the clock and puts it back: no day passes
        Assert.Equal(4, free.Day);
        foreach (double hour in new[] { .2, 23.9, 23.5 }) free.See(hour);       // the clock was turned back past midnight, hour by hour
        Assert.Equal(3, free.Day);
        free.Slept(23.5, true);                                                 // a sleep of 24 hours
        Assert.Equal((4, plan.At(7, 4, 23.5)), (free.Day, free.Wanted(23.5)));
        free.Slept(7, true);                                                    // and one past midnight, which counts once
        free.See(7.1);
        Assert.Equal(5, free.Day);
    }

    [Fact]
    public void The_seed_is_kept_at_the_first_start_and_every_start_is_the_next_day_for_each_mode_by_itself()
    {
        string file = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        try
        {
            Assert.Equal((5, 1), WeatherKept.Start(file, "", 5));
            Assert.Equal((5, 2), WeatherKept.Start(file, "", 9));                   // clouds.txt has another seed by now: the game keeps its month
            WeatherKept.Day(file, "", 3);                                           // midnight
            Assert.Equal((5, 4), WeatherKept.Start(file, "", 9));
            Assert.Equal((9, 1), WeatherKept.Start(file, "story_", 9));
            Assert.Equal(("5", "4", "9", "1"), (KeptSettings.Read(file, "weatherseed"), KeptSettings.Read(file, "day"), KeptSettings.Read(file, "story_weatherseed"), KeptSettings.Read(file, "story_day")));
            Assert.Equal((7, 1), WeatherKept.Start(null, "", 7));                   // pictures and tests keep nothing
        }
        finally { File.Delete(file); }
    }

    [Fact]
    public void Asking_for_the_weather_makes_no_garbage()
    {
        var free = new FreeWeather(Plan(), 7);
        float sum = 0;
        void Go() { for (int day = 1; day <= 60; day++) for (int i = 0; i < 24; i++) sum += free.Plan.At(7, day, i).Much + WeatherChaser.Step(default, free.Wanted(i), 1 / 60f).Much; }
        Go();
        Assert.Equal(0, Allocations.Least(Go));
    }
}
