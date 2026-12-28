using System.Numerics;
using CityCelTest;
using Effects;
using Xunit;

public class SunRaysTests
{
    const float Frame = 1 / 60f;
    static readonly Vector2 Half = new(.7f, .39f);

    /// <summary>The sun at an angle from the view, up and to the left.</summary>
    static Vector3 At(double degrees)
    {
        var (sin, cos) = Math.SinCos(degrees * Math.PI / 180);
        return new((float)(-sin * .6), (float)(sin * .8), (float)cos);
    }

    static float Light(SunRays rays) => rays.Rays.Sum(r => r.Bright);

    static SunRays InSun(double degrees)
    {
        var rays = new SunRays();
        rays.Step(1, At(degrees), Half, 1, Frame);
        return rays;
    }

    [Fact]
    public void They_show_until_the_sun_is_well_behind_and_fade_without_a_step()
    {
        for (int d = 0; d <= 180; d++)
        {
            float now = SunRays.Strength(MathF.Cos(d * MathF.PI / 180)), next = SunRays.Strength(MathF.Cos((d + 1) * MathF.PI / 180));
            Assert.InRange(now - next, -1e-4f, .06f);
            if (d <= 99) Assert.Equal(1, now, 1e-4f);
            if (d >= 136) Assert.Equal(0, now, 1e-4f);
        }
        Assert.True(Light(InSun(90)) > 1);
        Assert.Equal(0, Light(InSun(150)));
    }

    [Fact]
    public void A_swing_of_the_camera_toward_the_sun_brings_them_in_smoothly()
    {
        var rays = InSun(150);
        var swing = new CameraSwing();
        float last = Light(rays), most = 0;
        for (int i = 0; i < 60; i++)
        {
            swing.Turn(-1, 0, Frame);
            rays.Step(1, At(150 - swing.Angle * 180 / Math.PI), Half, 1, Frame);
            float now = Light(rays);
            most = Math.Max(most, Math.Abs(now - last));
            last = now;
        }
        Assert.True(last > 1, $"{last}");
        Assert.True(most < .3f * last, $"{most} of {last} in one frame");
    }

    [Fact]
    public void The_sun_goes_over_the_edge_of_the_picture_without_a_jump()
    {
        var rays = InSun(50);
        float last = Light(rays);
        for (double d = 50; d > 3; d -= .25)
        {
            rays.Step(1, At(d), Half, 1, Frame);
            Assert.InRange(Light(rays) - last, -.25f, .25f);
            last = Light(rays);
            Assert.True(last > .5f, $"{last} at {d}");
        }
    }

    /// <summary>What shows after each frame, with the car's light from a function of time.</summary>
    static List<float> Drive(Func<float, float> lit, float seconds, float flicker = 1)
    {
        var rays = new SunRays();
        var all = new List<float>();
        for (int i = 0; i < seconds / Frame; i++)
        {
            rays.Step(lit(i * Frame), At(90), Half, flicker, Frame);
            all.Add(rays.Shown);
        }
        return all;
    }

    /// <summary>The frames in which it has become this much brighter than it was at its darkest since the time before.</summary>
    static List<int> Flashes(List<float> shown, float by)
    {
        var all = new List<int>();
        float low = shown[0], high = shown[0];
        bool rises = shown[0] > .5f;
        for (int i = 0; i < shown.Count; i++)
        {
            if (rises)
            {
                high = Math.Max(high, shown[i]);
                if (shown[i] < high - by) (rises, low) = (false, shown[i]);
            }
            else
            {
                low = Math.Min(low, shown[i]);
                if (shown[i] <= low + by) continue;
                (rises, high) = (true, shown[i]);
                all.Add(i);
            }
        }
        return all;
    }

    [Fact]
    public void They_flicker_off_in_the_shade_and_on_in_the_sun()
    {
        var shown = Drive(t => t is > 2 and < 4 ? 0 : 1, 6);
        Assert.Equal(1, shown[119]);
        Assert.Equal(0, shown[145]);                                  // 0.4 s later
        Assert.Equal(0, shown[238]);
        Assert.Equal(1, shown[266]);
        Assert.Equal(2, Flashes(shown.GetRange(100, 100), .15f).Count);
        Assert.Equal(3, Flashes(shown.GetRange(200, 100), .15f).Count);
        Assert.Empty(Flashes(Drive(t => t is > 2 and < 4 ? 0 : 1, 3.9f, 0), .05f));             // without flicker it only fades
    }

    [Fact]
    public void A_wire_over_the_car_changes_nothing() => Assert.All(Drive(t => t is > 1 and < 2 ? .75f : 1, 3), s => Assert.Equal(1, s));

    /// <summary>More than 3 flashes in a second can harm people.</summary>
    [Fact]
    public void Along_poles_and_trees_they_never_flash_more_than_three_times_in_a_second()
    {
        for (float every = .06f; every < 2.5f; every *= 1.07f)
            foreach (float share in new[] { .3f, .5f, .7f })
            {
                var flashes = Flashes(Drive(t => t % every < every * share ? 0 : 1, 20), .3f);
                for (int i = 3; i < flashes.Count; i++) Assert.True((flashes[i] - flashes[i - 3]) * Frame > 1, $"4 flashes in {(flashes[i] - flashes[i - 3]) * Frame:F2} s with a pole every {every:F2} s, {share} of it dark");
            }
    }

    [Fact]
    public void Each_streak_lives_in_its_own_rhythm()
    {
        var rays = InSun(90);
        var seen = Enumerable.Range(0, 600).Select(_ => { rays.Step(1, At(90), Half, 1, Frame); return rays.Rays.Take(3).ToArray(); }).ToList();
        for (int i = 0; i < 3; i++)
        {
            Assert.True(seen.Max(r => r[i].Bright) > 1.2f * seen.Min(r => r[i].Bright));
            Assert.True(seen.Max(r => r[i].Length) > 1.1f * seen.Min(r => r[i].Length));
            Assert.All(seen.Zip(seen.Skip(1)), p => Assert.InRange(p.Second[i].Bright / p.First[i].Bright, .95f, 1.05f));      // calmly
        }
        // never in step: whether one gets brighter says little about its neighbor
        for (int i = 0; i < 2; i++) Assert.InRange(seen.Zip(seen.Skip(1)).Count(p => p.Second[i].Bright > p.First[i].Bright == p.Second[i + 1].Bright > p.First[i + 1].Bright), 150, 450);
    }
}
