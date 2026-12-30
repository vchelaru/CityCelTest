using System.Numerics;
using CityCelTest;
using Effects;
using Xunit;

public class SunRaysTests
{
    const float Frame = 1 / 60f;
    static readonly Vector2 Half = new(.7f, .39f);

    const float Rings = 10.7f * MathF.PI / 180;

    /// <summary>A low sun in the east, for a camera turned to the right of it. up: how high the sun is, uphill: how far the camera looks up, in degrees.</summary>
    static void Look(SunRays rays, double turned, float lit = 1, float up = 6, double uphill = 0, float flicker = 1)
    {
        var (sin, cos) = Math.SinCos(-turned * Math.PI / 180);
        var ahead = new Vector3((float)cos, (float)sin, (float)Math.Tan(uphill * Math.PI / 180));
        rays.Step(lit, Sun(up), Rings, Matrix4x4.CreateLookAt(Vector3.Zero, ahead, Vector3.UnitZ), Half, flicker, Frame);
    }
    static Vector3 Sun(float up) => new(MathF.Cos(up * MathF.PI / 180), 0, MathF.Sin(up * MathF.PI / 180));

    static float Light(SunRays rays) => rays.Rays.Sum(r => r.Bright);

    static SunRays InSun(double degrees, float up = 6)
    {
        var rays = new SunRays();
        Look(rays, degrees, up: up);
        return rays;
    }

    /// <summary>Whether some of the outer ring is in the picture.</summary>
    static bool RingsShow(double turned, float up)
    {
        var (sin, cos) = Math.SinCos(-turned * Math.PI / 180);
        var view = Matrix4x4.CreateLookAt(Vector3.Zero, new((float)cos, (float)sin, 0), Vector3.UnitZ);
        var sun = Sun(up);
        Vector3 side = Vector3.UnitY, over = Vector3.Cross(sun, side);
        return Enumerable.Range(0, 180).Any(i =>
        {
            var p = Vector3.TransformNormal(sun * MathF.Cos(Rings) + (side * MathF.Cos(i * .0349f) + over * MathF.Sin(i * .0349f)) * MathF.Sin(Rings), view);
            return p.Z < 0 && Math.Abs(p.X / p.Z) < Half.X && Math.Abs(p.Y / p.Z) < Half.Y;
        });
    }

    static double Tilt(Vector2 along) => Math.Atan2(Math.Abs(along.Y), Math.Abs(along.X)) * 180 / Math.PI;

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

    /// <summary>They swung like a windshield wiper.</summary>
    [Theory, InlineData(5), InlineData(20), InlineData(-20)]
    public void In_a_turn_a_beam_keeps_its_angle_and_slides_with_the_scenery(double speed)
    {
        var rays = InSun(90);
        var first = rays.Rays[1];
        double end = Math.Atan((first.Begins + first.Along * first.Length).X * Half.Y * 2);
        for (int i = 1; i < 20; i++)
        {
            Look(rays, 90 + speed * i * Frame);
            var now = rays.Rays[1];
            Assert.Equal(first.Along, now.Along);
            // its end stays over the same place, but for what its length swells
            Assert.Equal(end - speed * i * Frame * Math.PI / 180, Math.Atan((now.Begins + now.Along * now.Length).X * Half.Y * 2), .035);
        }
    }

    [Fact]
    public void They_lie_nearly_flat_or_there_are_none()
    {
        int some = 0, none = 0;
        for (float up = 2; up < 60; up += 3)
            for (double d = 40; d < 130; d += 5)
            {
                var rays = InSun(d, up);
                Assert.All(rays.Rays, r => Assert.True(r.Bright == 0 || Tilt(r.Along) <= 35.01, $"{Tilt(r.Along)} with the sun at {up}, {d}"));
                if (Light(rays) > 0) some++; else none++;
            }
        Assert.True(some > 50 && none > 50, $"{some} {none}");
    }

    [Fact]
    public void There_are_none_while_the_sun_or_its_rings_are_in_the_picture()
    {
        for (float up = 0; up < 30; up += 7)
            for (double speed = 5; speed < 200; speed *= 1.5)
            {
                var rays = InSun(120, up);
                for (double d = 120; d > -120; d -= speed * Frame)
                {
                    Look(rays, d, up: up);
                    if (RingsShow(d, up)) Assert.True(Light(rays) < .02f, $"{Light(rays)} at {d:F0}, {speed:F0} degrees a second, the sun {up} high");
                }
            }
    }

    /// <summary>In the mock they waited until the view was still, and the picture stayed bare for seconds.</summary>
    [Fact]
    public void During_a_turn_they_come_back_as_soon_as_the_sun_is_out_of_the_picture_and_do_not_pulse()
    {
        var rays = InSun(0);
        double back = 0;
        float full = Light(InSun(90)), least = 9;
        for (double d = 0; d < 100; d += 20 * Frame)
        {
            Look(rays, d);
            if (back == 0 && Light(rays) > .6f * full) back = d;
            if (back > 0) least = Math.Min(least, Light(rays));
        }
        Assert.InRange(back, 40, 70);
        Assert.True(least > .4f * full, $"{least} of {full}");
    }

    /// <summary>In a turn away from the sun they slide out of the picture.</summary>
    [Fact]
    public void After_a_turn_they_show_whole()
    {
        for (int to = 80; to < 100; to += 2)
        {
            var rays = InSun(60);
            for (double d = 60; d < to; d += 20 * Frame) Look(rays, d);
            for (int i = 0; i < 120; i++) Look(rays, to);
            // with what the length of the middle one swells
            Assert.True(rays.Rays.Max(r => r.Length) > .84f * .62f - .05f, $"{rays.Rays.Max(r => r.Length)} after a turn to {to}");
        }
    }

    [Fact]
    public void They_come_and_go_in_half_a_second()
    {
        var rays = InSun(150);
        for (double d = 150; d > 90; d -= 20 * Frame) Look(rays, d);
        float last = Light(rays), most = 0;
        for (double d = 90; d > 20; d -= 20 * Frame)
        {
            Look(rays, d);
            most = Math.Max(most, Math.Abs(Light(rays) - last));
            last = Light(rays);
        }
        Assert.InRange(most, .02f, .2f);                                                         // of about 2.3, in one frame
    }

    /// <summary>What shows after each frame, with the car's light from a function of time.</summary>
    static List<float> Drive(Func<float, float> lit, float seconds, float flicker = 1)
    {
        var rays = new SunRays();
        var all = new List<float>();
        for (int i = 0; i < seconds / Frame; i++)
        {
            Look(rays, 90, lit(i * Frame), flicker: flicker);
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

    /// <summary>The light of all of them together, with their own coming and going in turns of the car and over hills.</summary>
    [Fact]
    public void Turning_along_trees_they_never_flash_more_than_three_times_in_a_second_either()
    {
        float full = Light(InSun(90));
        foreach (float every in new[] { .1f, .23f, .4f, .7f, 1.1f, 1.7f })
            foreach (double speed in new[] { 3, 8, 15, 25, 34, 60 })
                foreach (double sways in new[] { .3, 1, 3 })
                foreach (float up in new[] { 6, 14, 20, 26 })                                     // a higher one makes them come and go at every hill
                {
                    var rays = InSun(90, up);
                    var all = new List<float>();
                    for (int i = 0; i < 20 / Frame; i++)
                    {
                        float t = i * Frame;
                        // to and fro around the side of the sun
                        double turned = 90 + 45 * Math.Sin(t * speed / 45), hill = 4 * Math.Sin(t * sways);
                        Look(rays, turned, t % every < every * .4f && t % 7 > 2 ? 0 : 1, up, hill);
                        all.Add(Light(rays) / full);
                    }
                    var flashes = Flashes(all, .3f);
                    for (int i = 3; i < flashes.Count; i++) Assert.True((flashes[i] - flashes[i - 3]) * Frame > 1, $"4 flashes in {(flashes[i] - flashes[i - 3]) * Frame:F2} s at {flashes[i] * Frame:F1} s, a tree every {every} s, {speed} degrees a second, hills {sways}, the sun {up} high");
                }
    }

    [Fact]
    public void Each_streak_lives_in_its_own_rhythm()
    {
        var rays = InSun(90);
        var seen = Enumerable.Range(0, 600).Select(_ => { Look(rays, 90); return rays.Rays.Take(3).ToArray(); }).ToList();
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
