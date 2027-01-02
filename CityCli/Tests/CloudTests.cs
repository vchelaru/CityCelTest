using System.Numerics;
using CityCelTest;
using Daylight;
using Xunit;

namespace CityCli.Tests;

public class CloudTests
{
    static readonly string Text = File.ReadAllText(Path.Combine(Folder.Real, "clouds.txt"));
    static readonly CloudPlan Plan = CloudPlan.Parse(Text);

    /// <summary>A recording has only the steps of the car, and its pictures must be the same again.</summary>
    /// <summary>Clouds high overhead keep their shapes in the rain for an eye near the ground only: from a plane they have all of the haze, as the land does (mark 127), and nothing jumps on the way up.</summary>
    [Fact]
    public void Clouds_overhead_lose_their_share_of_the_haze_as_the_eye_climbs()
    {
        var plan = CloudPlan.Parse(Text.Replace("\nveil ", "\nveil 0.25 0.85 0.65 20 60 #"));
        Assert.Equal((.65f, .65f, 1f, 1f), (plan.OverheadAt(2), plan.OverheadAt(20), plan.OverheadAt(60), plan.OverheadAt(900)));
        for (float m = 0; m < 80; m += .5f) Assert.InRange(plan.OverheadAt(m + .5f) - plan.OverheadAt(m), 0, .01f);
        Assert.Equal(1, CloudPlan.Parse(Text.Replace("\nveil ", "\nveil 0.25 0.85 #")).OverheadAt(2));
    }

    [Fact]
    public void The_same_plan_and_the_same_steps_give_the_same_clouds()
    {
        Assert.Equal(new CloudField(Plan).Clouds, new CloudField(CloudPlan.Parse(Text)).Clouds);
        Vector2 After(int steps) { var sky = new CloudSkyNow(); sky.Begin(Plan.Sky); for (int i = 0; i < steps; i++) sky.Step(1 / 120f); return sky.Drifted; }
        Assert.Equal(After(12000), After(12000));
        Assert.Equal(Plan.Sky.Wind.Length() * 100, After(12000).Length(), 1f);
    }

    /// <summary>One cloud alone: under the middle of it as the sun shines, and not right below it when the sun is low.</summary>
    [Theory, InlineData(14.0), InlineData(17.0)]
    public void The_shade_lies_where_the_sun_puts_it(double hour)
    {
        var sun = Daylight.SunPath.Light(hour);
        var shape = new CloudShape(Plan.Models[0], 100);
        var cloud = new CloudField.Cloud(new(5000, 6000, 0), new(300), 1, 0, 0, true, 0);
        bool Shaded(float x, float y, float height) => Clouds.Shades([cloud], [shape], [(0, 1)], Plan.Sky, new(x, y), height, sun);
        foreach (float height in new[] { 0f, 400 })
        {
            float down = (Plan.Sky.Foot + 60 - height) / sun.Z;
            Assert.True(Shaded(5000 - sun.X * down, 6000 - sun.Y * down, height));
            Assert.False(Shaded(5000 + sun.X * down, 6000 + sun.Y * down, height));
        }
        Assert.False(Shaded(5000, 6000, Plan.Sky.Foot + 900));             // over it
    }

    /// <summary>The field is a square that repeats, seen for ten minutes with the wind and a fast car. What stands anywhere stood close to it one second before, or was nearly nothing.</summary>
    [Fact]
    public void No_cloud_comes_or_goes_at_once()
    {
        var field = new CloudField(Plan).Clouds;
        const float gone = 17400;
        List<(Vector3 Off, float Size)> At(int second)
        {
            var all = new List<(Vector3, float)>();
            var here = new Vector2(second * 60 - 11000, second * 23 - 6000);
            foreach (var c in field)
                for (int k = 0; k < 4; k++)
                    if (Clouds.Stands(c, k, 1, Plan.Sky, null, here, default, 300, gone, out var off) is > 0 and var size) all.Add((off.ToNumerics(), size));
            return all;
        }
        var before = At(0);
        for (int s = 1; s < 600; s++)
        {
            var now = At(s);
            foreach (var (one, other) in new[] { (now, before), (before, now) })
                foreach (var c in one) Assert.True(c.Size < .05f || other.Exists(o => Vector3.Distance(o.Off, c.Off) < 70 && MathF.Abs(o.Size - c.Size) < .05f), $"second {s}: {c}");
            before = now;
        }
    }

    /// <summary>The panel sets the wind at the ground. The clouds are never slower, and more wind is more for both, up to a tornado.</summary>
    [Fact]
    public void The_wind_at_the_ground_catches_up_with_the_clouds_in_a_storm()
    {
        Assert.Equal(3.6f, Plan.AtGround(Plan.Sky.Wind).Length(), 1e-4f);
        Assert.Equal(12, Plan.Over(3.6f), 1e-3f);
        float before = 0;
        for (int ground = 1; ground <= 100; ground++)
        {
            float clouds = Plan.Over(ground);
            Assert.True(clouds > before && clouds >= ground && clouds < 101, $"{clouds} m/s over {ground}");
            Assert.Equal(ground, Plan.AtGround(new(0, clouds)).Y, .001f);
            before = clouds;
        }
        Assert.Equal(100, before);
    }

    [Fact]
    public void Clouds_drift_on_from_where_they_are_when_the_wind_turns()
    {
        var sky = new CloudSkyNow();
        sky.Begin(Plan.Sky);
        for (int i = 0; i < 1200; i++) sky.Step(1 / 120f);
        var before = sky.Drifted;
        sky.Set(sky.Now.Toward(new(0, -3)));
        Assert.Equal(before, sky.Drifted);
        for (int i = 0; i < 120; i++) sky.Step(1 / 120f);
        Assert.True(Vector2.Distance(before + new Vector2(0, -12), sky.Drifted) < .01f, $"from {before} to {sky.Drifted}");
    }

    /// <summary>A line "model shrub mesh": it can be drawn, and there are balls in it that throw its shade. A shrub is no cloud, but as lumpy as one.</summary>
    [Fact]
    public void A_model_from_Blender_can_be_a_cloud()
    {
        CityFiles.FindRoot();
        Assert.Null(CloudPlan.Parse(Text.Replace("\nmodel giant", "\nmodel shrub mesh\nmodel giant")).Models[0].Large);
        var shape = new CloudShape(Clouds.Files("shrub", new Palette(CityFiles.Materials)));
        var corners = shape.Levels[0].Corners;
        Assert.True(shape.Levels[2].Indices.Length > 0 && shape.Balls.Length > 0);
        Assert.All(shape.Balls, b => Assert.True(b.At.Z > 0 && b.At.Z < shape.High && corners.All(c => Vector3.Distance(c.P, b.At) > b.R * .8f)));
    }

    static readonly Lazy<LandTiles> Tiles = new(() =>
    {
        CityFiles.FindRoot();
        return new(CityFiles.Read(CityFiles.CityTexts(), new Playground(Playground.InCity), new Countryside(Countryside.InCity)));
    });

    static readonly CloudShape[] Shapes = Plan.Models.Select((m, i) => new CloudShape(m, 100 + i * 7)).ToArray();
    static readonly Lazy<(HillShade Hills, CloudLift Lift)> Real = new(() =>
    {
        var rough = Tiles.Value.Rough;
        var first = Tiles.Value.At(0);
        var hills = new HillShade(first.X0, first.Y0, LandTile.Size / LandFar.N, rough.W, rough.Heights);
        return (hills, new(hills, Plan, new CloudField(Plan).Clouds.Max(Wide)));
    });
    static float Wide(CloudField.Cloud c) => c.Reach * Shapes[c.Model].Wide;

    /// <summary>The user saw clouds cut into mountains, and wants them to climb over every one. Everywhere over the real land, for all sizes, from the lowest to the highest that the panel can set.</summary>
    [Theory, InlineData(200f), InlineData(680), InlineData(2000)]
    public void Clouds_stay_over_the_land_everywhere(float foot)
    {
        var (hills, lift) = Real.Value;
        int climbs = 0;
        foreach (float wide in new CloudField(Plan).Clouds.Select(Wide).Order().Chunk(280).Select(c => c[^1]))
            Parallel.For(0, hills.Ny / 5, y =>
            {
                for (int x = 0; x < hills.Nx; x += 5)
                {
                    var at = new Vector2((float)(hills.X0 + x * hills.Step) + 11, (float)(hills.Y0 + y * 5 * hills.Step) + 7);
                    float up = lift.At(at, foot, wide), top = 0;
                    int r = (int)(wide / hills.Step);
                    for (int b = Math.Max(y * 5 - r, 0); b <= Math.Min(y * 5 + r, hills.Ny - 1); b++)
                        for (int a = Math.Max(x - r, 0); a <= Math.Min(x + r, hills.Nx - 1); a++)
                            if ((a - x) * (a - x) + (b - y * 5) * (b - y * 5) <= r * r) top = Math.Max(top, hills.Rough[b * hills.Nx + a]);
                    Assert.True(foot + up > top + 10, $"{wide} m wide at {at}: {foot} + {up} m, the land {top}");
                    if (up > 0) Interlocked.Increment(ref climbs);
                }
            });
        Assert.True(foot == 2000 ? climbs < 5000 : climbs > 5000, $"{climbs}");
    }

    /// <summary>With the wind for as long as a cloud needs to cross the land, in steps of four seconds: no cloud touches the fine ground, none jumps, and over the plain they keep their level.</summary>
    [Fact]
    public void Clouds_climb_without_a_jump()
    {
        var (hills, lift) = Real.Value;
        var field = new CloudField(Plan).Clouds;
        var ground = Tiles.Value.Look.Ground;
        bool Drawn(double x, double y) => x > hills.X0 && y > hills.Y0 && x < hills.X0 + (hills.Nx - 1) * hills.Step && y < hills.Y0 + (hills.Ny - 1) * hills.Step;
        var before = new float[field.Length];
        int level = 0;
        float steep = 0;
        for (int step = 0; step < 500; step++)
        {
            var drifted = Plan.Sky.Wind * 4 * step;
            for (int i = 0; i < field.Length; i++)
            {
                var c = field[i];
                var at = lift.Middle + new Vector2(CloudField.Closest(c.At.X + drifted.X - lift.Middle.X), CloudField.Closest(c.At.Y + drifted.Y - lift.Middle.Y));
                float up = lift.At(at, Plan.Sky.Foot + c.At.Z, Wide(c)), low = Plan.Sky.Foot + c.At.Z + up;
                if (step > 0) steep = Math.Max(steep, MathF.Abs(up - before[i]) / 48);
                before[i] = up;
                if (up == 0) level++;
                if (step % 25 != 0 || up == 0) continue;
                foreach (var b in Shapes[c.Model].Balls)
                {
                    var p = new Vector3(at, 0) + CloudField.Turned(b.At * c.Size, c.Turn);
                    for (int k = 0; k < 5; k++)
                    {
                        var (y, x) = MathF.SinCos(k * MathF.Tau / 4);
                        if (k == 4) (x, y) = (0, 0);
                        var on = new Vector2(p.X, p.Y) + new Vector2(x, y) * b.R * c.Reach;
                        if (Drawn(on.X, on.Y) && ground.At(on.X, on.Y).Z is var z) Assert.True(z < low, $"{c} at {at}: the land is {z} m high under its foot at {low}");
                    }
                }
            }
        }
        Assert.True(steep < 1.4f, $"it climbs {steep} m for each on its way");
        Assert.True(level > field.Length * 150, $"{level}");
    }

    /// <summary>One wide hill: a cloud keeps its level until near it, is over it whole, and lower than a hill that isn't there would ask for.</summary>
    [Fact]
    public void A_cloud_begins_to_climb_near_the_mountain()
    {
        var lift = new CloudLift(new(0, 0, 32, 401, Enumerable.Range(0, 401 * 401).Select(i => i % 401 > 200 ? 1500f : 0).ToArray()), Plan, 600);
        float Up(float x) => lift.At(new(x, 6400), 680, 300);
        Assert.Equal(0, Up(6400 - 600 - Plan.Land.Way - 400));
        Assert.InRange(680 + Up(6400 - 300), 1500, 1500 + Plan.Land.Gap + 1);
    }

    /// <summary>Less than a millimeter from the end of the land, the distance from its beginning is rounded up to all of it.</summary>
    [Fact]
    public void A_cloud_may_be_anywhere_at_the_edge_of_the_land()
    {
        var land = new CloudLift(new(-7000, -7000, 32, 401, new float[401 * 401]), Plan, 600);
        for (float end = 6000; end < 12000; end += 8)
            foreach (float at in new[] { MathF.BitDecrement(end), end, MathF.BitIncrement(end) })
                foreach (var place in new Vector2[] { new(at, at), new(0, at), new(at, 0), new(-at, -at) })
                    Assert.Equal(0, land.At(place, Plan.Sky.Foot, 100));
    }

    /// <summary>The free camera flies through a cloud, meter by meter: clear far from it, half at its surface, all mist deep inside, and no jump.</summary>
    [Fact]
    public void The_mist_of_a_cloud_comes_little_by_little()
    {
        var cloud = new CloudField.Cloud(new(5000, 6000, 0), new(500, 450, 550), 1, 0, 0, true, 0);
        CloudShape[] shapes = [new(Plan.Models[0], 100)];
        var mist = Enumerable.Range(-900, 1800).Select(x => Clouds.Outside(cloud, shapes[0], Plan, 1, new(-x, 0, -150))).Select(d => (Of: Clouds.MistAt(Plan, d), To: d)).ToArray();
        Assert.True(mist[0].Of == 0 && mist[900].Of == 1 && mist[^1].Of == 0);
        Assert.InRange(mist.MinBy(m => MathF.Abs(m.To)).Of, .48f, .52f);
        for (int i = 1; i < mist.Length; i++) Assert.True(MathF.Abs(mist[i].Of - mist[i - 1].Of) < .03f, $"{i - 900} m: {mist[i - 1]} to {mist[i]}");
    }

    /// <summary>A cloud that the eye comes close to goes as a whole. What is behind it comes out up to the surface and not farther, and what is beside it only gets mistier.</summary>
    [Fact]
    public void Nothing_gets_clearer_at_the_surface_of_a_cloud()
    {
        float behind = 0, beside = 1;
        for (float d = Plan.MistFrom; d > -Plan.MistFull; d -= .5f)
        {
            float clear = 1 - Clouds.MistAt(Plan, d), through = (1 - Clouds.Left(Plan, d)) * clear;
            Assert.True(clear <= beside, $"{d} m");
            Assert.True(d > 0 ? through >= behind - 1e-4f && through <= 1 - Clouds.MistAt(Plan, 0) + 1e-4f : through == clear, $"{d} m: {behind} to {through}");
            Assert.True(MathF.Abs(through - behind) < .03f, $"{d} m: {behind} to {through}");
            (behind, beside) = (through, clear);
        }
    }

    /// <summary>What the artist asked for: scraps are the most, giants stand alone and far apart, and a cloudy day has banks instead of more of the same.</summary>
    [Fact]
    public void Clouds_come_in_groups_of_every_size()
    {
        var field = new CloudField(Plan).Clouds;
        var fair = field.Where(c => c.Needs < Plan.Sky.Much).ToArray();
        float Away(CloudField.Cloud a, CloudField.Cloud b) => new Vector2(CloudField.Closest(a.At.X - b.At.X), CloudField.Closest(a.At.Y - b.At.Y)).Length();
        int[] of = [fair.Count(c => c.Size.X >= 950), fair.Count(c => c.Size.X is >= 200 and < 950), fair.Count(c => c.Size.X < 200)];
        Assert.True(of[0] is > 0 and < 4 && of[1] > of[0] * 20 && of[2] > of[1] * 1.5, string.Join(' ', of));
        Assert.All(fair.Where(c => c.Size.X < 200), c => Assert.Contains(fair, o => o.Size.X >= 190 && Away(o, c) < o.Reach + c.Reach + 600));
        // seen from anywhere, some way of 4 km is clear
        Assert.All(Enumerable.Range(0, 100), i => Assert.True(Enumerable.Range(0, 100).Any(j =>
        {
            var at = new CloudField.Cloud(new(i % 10 * 2458 + (j % 10 - 5) * 1200, i / 10 * 2458 + (j / 10 - 5) * 1200, 0), default, 0, 0, 0, false, 0);
            return fair.All(c => Away(c, at) > 1100 + c.Reach);
        }), $"{i}"));
        Assert.True(field.Except(fair).Average(c => c.Size.X) > 700);
    }

    /// <summary>The user: "the darkness of the mountain doesn't match the clouds above". Under a closed sky the land gets darker and grayer, and what is far away fades into the color of the clouds. Neither on a fair day, and the night is dark enough.</summary>
    [Fact]
    public void Land_and_haze_are_as_dark_as_the_clouds()
    {
        static float Bright(Vector3 c) => c.X * .299f + c.Y * .587f + c.Z * .114f;
        var red = new Vector3(.9f, .2f, .2f);
        var fair = Look.Turn(new(1, .6f, .3f), .7f);
        Vector3 before = Look.Apply(fair, red), after = Look.Apply(Plan.Gloomy(fair, 1), red);
        Assert.InRange(Bright(after), Bright(before) * .6f, Bright(before) * .85f);
        Assert.True((after.X - after.Z) / Bright(after) < (before.X - before.Z) / Bright(before) * .9f);
        Assert.True(Vector4.Distance(fair, Plan.Gloomy(fair, 0)) < 1e-5f);
        Assert.Equal(0, Night.Day(21));
        Assert.Equal(0, Night.Day(3));
        foreach (double hour in new[] { 6.5, 12, 17.5 }) Assert.Equal(1, Night.Day(hour), 1e-5f);

        var open = new Microsoft.Xna.Framework.Vector3(.4f, .7f, 1);
        Assert.Equal(open, Clouds.Air(Look.Painted(), Plan, .5f, open));
        Assert.True((Clouds.Colors(Look.Painted(), Plan, 1).Mid - Clouds.Air(Look.Painted(), Plan, 1, open)).Length() < 1e-5f);
    }

    /// <summary>Mark 74: a ring of painted clouds stood around Tenjin, white in any weather.</summary>
    [Fact]
    public void All_clouds_are_those_of_the_weather()
    {
        using var f = new Folder();
        var scene = new Scene(_ => { }, Folder.Materials, new(0, 0, 1, 1), [], null) { Areas = [] };
        Assert.Contains(scene.Batches, b => b.Tinted == Tinted.Mountain);
        Assert.DoesNotContain(scene.Batches, b => b.Tinted == Tinted.Clouds);
    }

    /// <summary>Mark 68: a pale patch at the horizon at night in the rain, brighter than the clouds over it.</summary>
    [Fact]
    public void The_horizon_of_a_cloudy_night_is_no_brighter_than_the_clouds()
    {
        static float Bright(Vector3 c) => c.X * .299f + c.Y * .587f + c.Z * .114f;
        var day = Day.Parse(File.ReadAllText(Path.Combine(Folder.Real, "daylight.txt"))).With(Day.Parse(File.ReadAllText(Path.Combine(Folder.Real, "night.txt"))));
        Look Under(double hour, float cloudy, float rain)
        {
            day.Set(hour);
            var look = new Look();
            look.Blend(day.Look, day.Look, 0);
            float much = Plan.Dark(new CloudSky(cloudy, 0, default).Under(rain));
            Clouds.Dim(look, Plan, much, Clouds.Dims(Plan, much, Plan.Rain.Shows(rain), hour));
            return look;
        }
        foreach (double hour in new[] { 21, 2.8 })
            foreach (var (cloudy, rain) in new[] { (.4f, .3f), (.4f, .58f), (.4f, 1), (.75f, 0), (1, 0), (1, 1) })
            {
                var look = Under(hour, cloudy, rain);
                float cloud = Bright(Clouds.Colors(look, Plan, Plan.Dark(new CloudSky(cloudy, 0, default).Under(rain))).Mid.ToNumerics()) + .001f;
                Assert.All(look.Sky, band => Assert.True(Bright(band) <= cloud, $"{hour} {cloudy} {rain}: {Bright(band)} over {cloud}"));
                Assert.True(Bright(FarAir.Color(look, hour).ToNumerics()) <= cloud);
            }
        // a clear night keeps it, and so does the day in any weather
        foreach (var (hour, cloudy, rain) in new[] { (2.8, .4f, 0f), (14, 1, 1), (17.8, 1, 1) })
        {
            var look = Under(hour, cloudy, rain);
            Assert.Equal(day.Look.Sky, look.Sky);
        }
    }

    /// <summary>Mark 73: dark sky behind pale houses, and white clouds in it.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void In_the_rain_the_sky_is_as_hazy_as_the_land_and_no_cloud_is_brighter(bool hail)
    {
        static float Bright(Vector3 c) => c.X * .299f + c.Y * .587f + c.Z * .114f;
        static float Rises(float from, float to, float at) { float t = Math.Clamp((at - from) / (to - from), 0, 1); return t * t * (3 - 2 * t); }
        var day = Day.Parse(File.ReadAllText(Path.Combine(Folder.Real, "daylight.txt"))).With(Day.Parse(File.ReadAllText(Path.Combine(Folder.Real, "night.txt"))));
        var haze = new HazeNow();
        foreach (double hour in new[] { 2.8, 7, 14.8, 17.5, 21 })
            foreach (float cloudy in new[] { 0, .2f, .4f, .6f, .75f, .9f })
                foreach (float rain in new[] { 0, .1f, .2f, .3f, .6f, .8f, 1 })
                {
                    haze.Settle(rain, Plan.Rain, hail ? Plan.Hail.Haze : 1);
                    if (rain == 0) { Assert.Equal(0, haze.OnSky); Assert.Equal(Math.Max(cloudy, Plan.StormFrom), Plan.Dark(new CloudSky(cloudy, 0, default).Under(0))); continue; }
                    float land = haze.Shown.Most * (1 + FarAir.Low(haze.Shown).X);
                    Assert.True(haze.OnSky >= land - 1e-4f, $"{rain}: {haze.OnSky} under {land}");
                    day.Set(hour);
                    var look = new Look();
                    look.Blend(day.Look, day.Look, 0);
                    for (int i = 0; i < Look.Bands; i++) look.Sky[i] = CityGame.Gray(look.Sky[i], haze.Wet * Plan.Rain.Gray);
                    var now = new CloudSky(cloudy, 0, default).Under(rain);
                    float dark = Plan.Dark(now), storm = now.Stormy;
                    Clouds.Dim(look, Plan, dark, Clouds.Dims(Plan, dark, haze.Wet, hour));
                    var air = Clouds.Air(look, Plan, dark, FarAir.Color(look, hour));
                    var light = Clouds.Colors(look, Plan, dark).Light;
                    float cloud = Bright(light.ToNumerics()) * Clouds.Kept(look, Plan, light, air, Plan.Closed(now.Much), haze.OnClouds, haze.OnSky, storm);
                    // from three quarters on the closed layer hides nearly all of the open sky
                    if (Plan.Closed(now.Much) > .75f) continue;
                    // the light side of a cloud that is close, before the sky at each height
                    foreach (float up in new[] { 0, .1f, .2f, .4f, .7f, 1 })
                    {
                        float sky = float.Lerp(Bright(look.Sky[(int)Math.Min(up * 20, Look.Bands - 1)]), Bright(air.ToNumerics()), haze.OnSky * float.Lerp(1, Plan.SkyVeil * Clouds.Rains(storm), Rises(.15f, .8f, up)));
                        // at any height it may be close, with little of the haze, or far away, with all of it
                        foreach (float share in new[] { Plan.Veil, 1 })
                        {
                            float seen = float.Lerp(cloud, Bright(air.ToNumerics()), haze.OnClouds * (share < 1 ? share : haze.Shown.Most));
                            // as the layer closes there is less and less open sky to see it before
                            // and a hazy one is as bright as the haze, which in light rain is a little brighter than the open sky high up
                            Assert.True(seen <= sky + (share < 1 ? .02f : .08f) + .1f * Plan.Closed(now.Much), $"{hour} h, sky {cloudy}, rain {rain}, up {up}, share {share}: cloud {seen}, sky {sky}");
                        }
                    }
                }
    }

    [Fact]
    public void The_sun_leaves_the_clouds_little_by_little()
    {
        Assert.Equal(0, Plan.Even(.75f));
        Assert.Equal(1, Plan.Even(1));
        float before = 0;
        for (float much = .7f; much <= 1; much += .01f)
        {
            float now = Plan.Even(much);
            Assert.InRange(now, before, before + .07f);
            before = now;
        }
    }

    /// <summary>The clouds that come above half a sky go into the closed layer again. Up to three quarters all is as it was, and nothing opens a gap or changes at once, also when rain closes the sky.</summary>
    [Fact]
    public void Clouds_sink_into_the_closed_layer_without_a_jump()
    {
        var field = new CloudField(Plan).Clouds;
        var cover = new CloudCover(Plan, field);
        static float Before(CloudField.Cloud c, float much) { float t = Math.Clamp((much - c.Needs) / CloudField.Grows, 0, 1); return t * t * (3 - 2 * t); }
        CloudSky At(float much) => Plan.Sky with { Much = much };
        foreach (float much in new[] { 0, .3f, .5f, .6f, .75f }) Assert.All(field, c => Assert.Equal(Before(c, much), c.Grown(At(much))));
        Assert.All(field, c => Assert.Equal(c.Needs < CloudField.Added ? Before(c, 1) : 0, c.Grown(At(1))));
        Assert.Contains(field, c => c.Needs >= CloudField.Added && c.Grown(At(.75f)) == 1);
        // the panel moves by a hundredth
        for (float much = .5f; much < 1; much += .001f) Assert.All(field, c => Assert.True(Math.Abs(c.Grown(At(much + .001f)) - c.Grown(At(much))) < .03f, $"{much}"));
        // rain takes about 140 steps for it: none swells up and goes
        for (float falls = 0; falls < 1; falls += .01f)
            Assert.All(field.Where(c => c.Needs >= CloudField.Added), c => Assert.True(c.Grown(At(.7f).Under(falls + .01f)) <= c.Grown(At(.7f).Under(falls))));

        // the open sky straight above, over the whole square
        float Open(float much)
        {
            var solid = field.Select(c => (c.At, R: c.Reach * .7f * c.Grown(At(much)))).Where(c => c.R > 100).ToArray();
            return Enumerable.Range(0, 2500).Count(i => new Vector2(i % 50 + .5f, i / 50 + .5f) * CloudField.Tile / 50 is var p && !cover.At(p, Plan.Closed(much))
                && !solid.Any(c => new Vector2(CloudField.Closest(c.At.X - p.X), CloudField.Closest(c.At.Y - p.Y)).Length() < c.R)) / 2500f;
        }
        float open = Open(.5f);
        for (float much = .55f; much <= 1.001f; much += .05f)
        {
            float now = Open(Math.Min(much, 1));
            Assert.True(now <= open + .005f, $"{much}: {open} to {now}");
            open = now;
        }
        Assert.Equal(0, open);
    }

    /// <summary>The user wants clouds without a gap at the end of the slider, and a fair day as it was. In between the layer covers more and more, and never opens again.</summary>
    [Fact]
    public void The_sky_closes_step_by_step()
    {
        var map = new CloudCover(Plan, new CloudField(Plan).Clouds);
        Assert.Equal(0, Plan.Closed(.5f));
        var places = Enumerable.Range(0, 90000).Select(i => new Vector2(i % 300, i / 300) * 82.1f).ToArray();
        bool[] before = new bool[places.Length];
        foreach (float much in new[] { .4f, .5f, .6f, .7f, .8f, .9f, 1 })
        {
            float closed = Plan.Closed(much);
            var now = Array.ConvertAll(places, p => map.At(p, closed));
            Assert.InRange(now.Count(n => n) / (float)places.Length, Math.Min(closed * CloudCover.Over, 1) - .01f, closed * CloudCover.Over + .01f);
            for (int i = 0; i < now.Length; i++) Assert.True(now[i] || !before[i]);
            before = now;
        }
        Assert.DoesNotContain(false, before);
        // it repeats as the clouds do
        Assert.All(places.Take(900), p => Assert.Equal(map.At(p, .5f), map.At(p + new Vector2(CloudField.Tile, -CloudField.Tile), .5f)));
    }

    /// <summary>The user: thick clouds must get darker, as in a storm. A fair day keeps the colors that it had, and a storm is dark at every hour.</summary>
    [Theory, InlineData(12.0), InlineData(17.5), InlineData(21.0)]
    public void Many_clouds_are_as_dark_as_a_storm(double hour)
    {
        var day = Day.Parse(File.ReadAllText(Path.Combine(Folder.Real, "daylight.txt"))).With(Day.Parse(File.ReadAllText(Path.Combine(Folder.Real, "night.txt"))));
        day.Set(hour);
        float[] Bright(float much) => Clouds.Colors(day.Look, Plan, much) is var c ? [Of(c.Light), Of(c.Mid), Of(c.Dark), Of(c.Rim), Of(c.Mist)] : [];
        static float Of(Microsoft.Xna.Framework.Vector3 c) => c.X * .299f + c.Y * .587f + c.Z * .114f;
        float[] fair = Bright(.4f), cloudy = Bright(.75f), storm = Bright(1);
        Assert.Equal(Clouds.Colors(day.Look, Plan, 0), Clouds.Colors(day.Look, Plan, .4f));
        for (int i = 0; i < 5; i++) Assert.True(storm[i] < fair[i] * .7f && cloudy[i] < fair[i] * .9f && cloudy[i] > storm[i] * 1.1f, $"{i}: {fair[i]}, {cloudy[i]}, {storm[i]}");
        Assert.True(storm[0] > storm[1] * 1.05f && storm[1] > storm[2] * 1.05f && storm[2] > storm[3] * 1.05f, string.Join(' ', storm));          // still three colors and a line
    }

    [Theory]
    [InlineData("model pile     lumps", "model pile     lump", "clouds.txt line #: 'lumps' is missing")]
    [InlineData("models rag shred", "models rug shred", "clouds.txt line #: no model line above has the name 'rug'")]
    [InlineData("\nseed ", "\n# ", "clouds.txt has no seed")]
    public void A_mistake_is_told_with_its_line(string from, string to, string told) =>
        Assert.StartsWith(told.Replace("#", $"{Text[..Text.IndexOf(from)].Count(c => c == '\n') + 1}"), Assert.Throws<FormatException>(() => CloudPlan.Parse(Text.Replace(from, to))).Message);
}

[Collection("pictures")]
public class CloudPictureTests
{
    /// <summary>The user saw clouds nearly black in the mirror that the game once had, after the car had left tire marks.</summary>
    [Fact]
    public void Clouds_are_light_in_the_view_back_over_tire_marks()
    {
        using var f = new Folder(Folder.Plan[..Folder.Plan.IndexOf("hub Beta")], here: false);
        var (text, code) = f.Draw("clouds-behind");
        Assert.True(code == 0, text);
        var n = text.Split(' ').Select(int.Parse).ToArray();
        Assert.True(n[0] == 0 && n[1] > 2000, text);
        // and the picture of it is opaque, though the marks leave numbers in alpha: mark 68 had a white sky at night in every viewer
        Assert.Equal(255, Alphas(Path.Combine(f.Root, "out", "clouds-behind.png")).Min());
    }

    [Fact]
    public void No_direction_is_blue_under_a_closed_sky()
    {
        using var f = new Folder(Folder.Plan[..Folder.Plan.IndexOf("hub Beta")], here: false);
        var (text, code) = f.Draw("closed-sky");
        Assert.True(code == 0, text);
        var n = text.Split(' ').Select(int.Parse).ToArray();
        Assert.True(n[0] > 200000 && n[1] == 0, text);             // 40 %: no layer
        Assert.True(n[2] == 0 && n[3] > 2000, text);
    }

    /// <summary>How opaque each pixel of a PNG with 8 bits for each of red, green, blue and alpha is.</summary>
    static List<byte> Alphas(string png) => Bytes(png).Where((_, i) => i % 4 == 3).ToList();

    /// <summary>All of them, row by row.</summary>
    internal static List<byte> Bytes(string png)
    {
        var file = File.ReadAllBytes(png);
        int Number(int at) => System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(file.AsSpan(at));
        int wide = Number(16) * 4, high = Number(20);
        Assert.Equal((8, 6), (file[24], file[25]));
        var packed = new MemoryStream();
        for (int at = 8; at < file.Length; at += Number(at) + 12)
            if (file.AsSpan(at + 4, 4).SequenceEqual("IDAT"u8)) packed.Write(file, at + 8, Number(at));
        packed.Position = 0;
        using var rows = new System.IO.Compression.ZLibStream(packed, System.IO.Compression.CompressionMode.Decompress);
        var all = new List<byte>();
        byte[] above = new byte[wide + 4], row = new byte[wide + 4];
        for (int y = 0; y < high; y++, (above, row) = (row, above))
        {
            int filter = rows.ReadByte();
            rows.ReadExactly(row, 4, wide);
            for (int i = 4; i < row.Length; i++)
            {
                int a = row[i - 4], b = above[i], c = above[i - 4], pa = Math.Abs(b - c), pb = Math.Abs(a - c), pc = Math.Abs(a + b - 2 * c);
                row[i] += (byte)(filter switch { 1 => a, 2 => b, 3 => (a + b) / 2, 4 => pa <= pb && pa <= pc ? a : pb <= pc ? b : c, _ => 0 });
                all.Add(row[i]);
            }
        }
        return all;
    }

    /// <summary>The user: "with full clouds, it looks like clouds still get sun, but at full clouds it would be like a blanket".</summary>
    [Fact]
    public void No_side_of_a_cloud_faces_the_sun_under_a_closed_sky()
    {
        using var f = new Folder(Folder.Plan[..Folder.Plan.IndexOf("hub Beta")], here: false);
        var light = File.ReadAllText(Path.Combine(Folder.Real, "daylight.txt"));
        var times = System.Text.RegularExpressions.Regex.Split(light, @"(?m)^(?=time )");
        var noon = times.Single(t => t.Contains("12:00 noon"));
        f.Write("daylight.txt", times[0] + noon.Replace("12:00 noon", "7:00 morning") + noon + noon.Replace("12:00 noon", "17:00 evening"));
        var (text, code) = f.Draw("sun-sides");
        Assert.True(code == 0, text);
        var differ = text.Split(' ').Select(int.Parse).ToArray();
        Assert.True(differ[0] > 30000 && differ[1] < 500, text);
    }

    /// <summary>The user: "the hills in the background get foggy when the rain turns on, but the clouds themselves do not".</summary>
    [Fact]
    public void Rain_hides_clouds_as_much_as_land_that_is_as_far_away()
    {
        using var f = new Folder(Folder.Plan[..Folder.Plan.IndexOf("hub Beta")], here: false);
        var (text, code) = f.Draw("rain-veil");
        Assert.True(code == 0, text);
        var left = text.Split(' ').Select(int.Parse).ToArray();          // percent of the contrast: of the land, the clouds over it, and those high up
        Assert.True(Math.Abs(left[0] - left[1]) < 20, text);          // the haze lies a little thicker in low valleys
        // mark 127, "Why are these clouds not behind haze?": those overhead are farther away than the end of the rain's haze too, and had a quarter of it
        Assert.True(Math.Abs(left[2] - left[1]) < 10, text);          // 0 10 8. With a quarter of the haze for those high up: 0 17 78
    }

    /// <summary>The user saw shreds of the cloud that the eye was in.</summary>
    [Fact]
    public void Inside_of_a_cloud_there_is_only_mist()
    {
        using var f = new Folder(Folder.Plan[..Folder.Plan.IndexOf("hub Beta")], here: false);
        var (text, code) = f.Draw("cloud-inside");
        Assert.True(code == 0, text);
        var n = text.Split(' ').Select(int.Parse).ToArray();        // of 1320000
        Assert.True(n[0] < 1000 && n[1] > 500000, text);
    }

    /// <summary>The user: the haze of a cloud must not be stronger on what is far away.</summary>
    [Fact]
    public void The_mist_is_as_strong_near_as_far()
    {
        using var f = new Folder(Folder.Plan[..Folder.Plan.IndexOf("hub Beta")], here: false);
        var (text, code) = f.Draw("cloud-mist");
        Assert.True(code == 0, text);
        var share = text.Split(' ').Select(s => double.Parse(s, System.Globalization.CultureInfo.InvariantCulture)).ToArray();        // the ground close by, the land far away, the sky, and what it should be
        Assert.All(share, s => Assert.InRange(s, share[3] - .03, share[3] + .03));
        Assert.InRange(share[3], .4, .6);
    }

    /// <summary>The shade on the ground is drawn by the graphics card, and the streaks of the sun ask the game: both must mean the same clouds, also after the wind has moved them.</summary>
    [Fact]
    public void The_ground_is_dark_where_the_game_says_that_a_cloud_stands_before_the_sun()
    {
        using var f = new Folder(Folder.Plan[..Folder.Plan.IndexOf("hub Beta")], here: false);
        var (text, code) = f.Draw("clouds");
        Assert.True(code == 0, text);
        var n = text.Split(' ').Select(int.Parse).ToArray();
        Assert.True(n[1] < n[0] * .9 && n[3] < n[2] * .9, text);
    }
}
