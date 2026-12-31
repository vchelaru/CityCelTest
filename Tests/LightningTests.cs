using System.Numerics;
using CarPhysics;
using Effects;
using Xunit;
using Xunit.Abstractions;

public class LightningTests(ITestOutputHelper output)
{
    static readonly string Text = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "lightning.txt"));
    static LightningSettings Settings(float? perMinute = null, float? again = null)
    {
        var s = LightningSettings.Parse(Text);
        (s.PerMinute, s.Again) = (perMinute ?? s.PerMinute, again ?? s.Again);
        return s;
    }

    static void Put(Strike? s, float meters = 400) => s?.Put(new(meters, 0), new(0, 0, 700), 0, meters, 7);

    [Fact]
    public void There_is_none_under_few_clouds_then_a_rare_one_and_several_a_minute_when_all_is_cloudy()
    {
        float Counts(float cloudy, float rain)
        {
            var all = new Lightning(Settings());
            int n = 0;
            for (int i = 0; i < 120 * 60 * 60; i++) if (all.Step(cloudy, rain) != null) n++;
            output.WriteLine($"{cloudy}, rain {rain}: {n / 60f:F2} a minute");
            return n / 60f;
        }
        Assert.Equal(0, Counts(.6f, 1));
        Assert.Equal(0, Counts(.7f, 1));
        Assert.InRange(Counts(.8f, 1), .2f, 1.5f);
        Assert.InRange(Counts(1, 0), 2, 4);
        Assert.InRange(Counts(1, 1), 4, 8);
    }

    /// <summary>The steps in which it has become this much brighter than at its darkest since the time before.</summary>
    static List<int> Flashes(List<float> shown, float by)
    {
        var all = new List<int>();
        float low = 0, high = 0;
        bool rises = false;
        for (int i = 0; i < shown.Count; i++)
        {
            if (rises)
            {
                high = Math.Max(high, shown[i]);
                if (shown[i] < high - by) (rises, low) = (false, shown[i]);
                continue;
            }
            low = Math.Min(low, shown[i]);
            if (shown[i] <= low + by) continue;
            (rises, high) = (true, shown[i]);
            all.Add(i);
        }
        return all;
    }

    sealed record Shown(List<float> Light, List<float> Bolts, List<double> Times);

    /// <summary>What shows in each step, of the light on everything and of the bolts. press: whether the button is pressed before that step.</summary>
    static Shown Runs(Lightning all, float cloudy, int steps, Func<int, bool> press)
    {
        var run = new Shown(new(), new(), new());
        for (int i = 0; i < steps; i++)
        {
            foreach (var s in new[] { press(i) ? all.Ask(0) : null, all.Step(cloudy, 1) })
                if (s != null) { Put(s, 400 + 37 * i % 900); run.Times.AddRange(s.Flares.Select(f => f.At)); }
            run.Light.Add(all.Light(1));
            run.Bolts.Add(all.Now.Select(s => s.Width(all.Time)).DefaultIfEmpty().Max());
        }
        run.Times.Sort();
        return run;
    }

    static void Calm(Shown run, string how)
    {
        for (int i = 3; i < run.Times.Count; i++) Assert.True(run.Times[i] - run.Times[i - 3] > 1, $"4 flashes in {run.Times[i] - run.Times[i - 3]:F2} s at {run.Times[i]:F1} s, {how}");
        foreach (var shown in new[] { run.Light, run.Bolts })
        {
            var flashes = Flashes(shown, .05f);
            for (int i = 3; i < flashes.Count; i++) Assert.True((flashes[i] - flashes[i - 3]) * Car.Step > 1, $"4 flashes to be seen in {(flashes[i] - flashes[i - 3]) * Car.Step:F2} s, {how}");
        }
    }

    /// <summary>More than 3 flashes in a second can harm people. The button hammered at any pace, in a storm with far more strikes than usual, each of which flares up twice if it may.</summary>
    [Fact]
    public void It_never_flashes_more_than_three_times_in_a_second()
    {
        foreach (float often in new[] { 0f, 6, 60 })
            foreach (int every in new[] { 1, 7, 13, 24, 40, 55, 90, 100000 })
            {
                var run = Runs(new(Settings(often, 1)), 1, 120 * 60, i => i % every == every / 2);
                Calm(run, $"{often} a minute, pressed every {every} steps");
                if (every < 50) Assert.True(run.Times.Count > 100, "the button does nothing");
            }
    }

    /// <summary>The streaks of the sun blink along poles, and lightning strikes by itself and by the button. Each has 3 flashes in a second at its worst.</summary>
    [Fact]
    public void With_the_streaks_of_the_sun_it_never_flashes_more_than_three_times_in_a_second_either()
    {
        const int Steps = 2;                                          // of the car in a frame
        var (worst, how, struck, blinked) = (0, "", 0, 0);
        var view = Matrix4x4.CreateLookAt(Vector3.Zero, -Vector3.UnitY, Vector3.UnitZ);
        foreach (float often in new[] { 0f, 6, 60 })
            foreach (int press in new[] { 1, 7, 45, 80, 170, 100000 })
                foreach (float pole in new[] { .3f, .7f, 1.1f, 1.9f, 3.1f })
                {
                    var (all, rays) = (new Lightning(Settings(often, 1)), new SunRays());
                    var (times, streaks) = (new List<double>(), new List<float>());
                    for (int i = 0; i < 60 * 40; i++)
                    {
                        var strikes = new List<Strike?> { i % press == press / 2 ? all.Ask(rays.Flashed) : null };
                        for (int k = 0; k < Steps; k++) strikes.Add(all.Step(1, 1));
                        foreach (var s in strikes)
                            if (s != null) { Put(s); times.AddRange(s.Flares.Select(f => f.At)); struck++; }
                        float t = i / 60f;
                        rays.Step(t % pole < pole * .4f ? 0 : 1, new(.995f, 0, .1f), .19f, view, new(.7f, .39f), 1, Steps * (float)Car.Step, all.Near);
                        streaks.Add(rays.Rays.Sum(r => r.Bright) / 2.7f);
                    }
                    var blinks = Flashes(streaks, .3f);
                    blinked += blinks.Count;
                    times.AddRange(blinks.Select(i => (i + 1) * Steps * Car.Step));
                    times.Sort();
                    for (int i = 0; i < times.Count; i++)
                        if (times.Count(t => t >= times[i] && t < times[i] + 1) is var n && n > worst) (worst, how) = (n, $"at {times[i]:F1} s, {often} a minute, pressed every {press} frames, a pole every {pole} s");
                }
        output.WriteLine($"{worst} {how}, {struck} strikes, {blinked} of the streaks");
        Assert.True(worst <= 3, $"{worst} flashes in a second {how}");
        Assert.True(struck > 1000 && blinked > 500, $"{struck} strikes, {blinked} of the streaks");
    }

    /// <summary>A recording has only the steps of the car, so the button is not in it.</summary>
    [Fact]
    public void A_drive_that_is_repeated_has_the_same_strikes_and_is_as_calm()
    {
        (string Text, Shown Run) Tells(Lightning all)
        {
            var text = new List<string>();
            all.Begin();
            var run = Runs(all, 1, 120 * 300, i =>
            {
                if (all.Now.Count > 0) text.Add($"{i} {all.Now[^1].At} {all.Now[^1].Inside} {all.Light(1)} {string.Join(' ', all.Now[^1].Bolt.Select(l => l.Points[^1]))}");
                return false;
            });
            return (string.Join('\n', text), run);
        }
        var game = new Lightning(Settings());
        var first = Tells(game).Text;
        Runs(game, 1, 500, i => i % 9 == 0);                          // what was before doesn't matter
        var again = Tells(game);
        Assert.Equal(first, again.Text);
        Assert.Equal(first, Tells(new(Settings())).Text);
        Assert.NotEqual(first, Tells(new(Settings(), 8)).Text);
        Calm(again.Run, "again");
    }

    [Fact]
    public void A_close_one_is_brighter_than_a_far_one_and_brighter_at_night()
    {
        float Light(float meters, float dark) { var all = new Lightning(Settings()); Put(all.Ask(0), meters); return all.Light(dark); }
        Assert.True(Light(500, 1) > 1.5f * Light(4000, 1));
        Assert.True(Light(500, 1) > 1.5f * Light(500, 0));
        Assert.True(Light(4000, 0) > .05f);
    }

    [Fact]
    public void Thunder_comes_as_much_later_as_sound_takes()
    {
        var s = new Lightning(Settings()).Ask(0)!;
        Put(s, 3430);
        Assert.Equal(10, s.ThunderAt - s.At, .001);
    }

    [Fact]
    public void A_bolt_goes_from_its_cloud_to_the_ground_with_branches_that_end_in_the_air()
    {
        for (int i = 0; i < 40; i++)
        {
            var s = new Lightning(Settings(), i).Ask(0)!;
            s.Put(default, new(80, -50, 700), 20, 900, 7);
            Assert.Equal((new Vector3(80, -50, 700), new Vector3(0, 0, 20)), (s.Bolt[0].Points[0], s.Bolt[0].Points[^1]));
            Assert.InRange(s.Bolt.Length, 6, 20);
            Assert.All(s.Bolt.Skip(1), l => Assert.True(l.Points[^1].Z > 20 && l.Points[^1].Z < l.Points[0].Z && l.Wide < 7, $"{l.Points[0]} to {l.Points[^1]}"));
        }
    }
}
