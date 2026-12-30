using System.Numerics;
using CityCelTest;
using Xunit;

namespace CityCli.Tests;

public class CloudTests
{
    static readonly string Text = File.ReadAllText(Path.Combine(Folder.Real, "clouds.txt"));
    static readonly CloudPlan Plan = CloudPlan.Parse(Text);

    /// <summary>A recording has only the steps of the car, and its pictures must be the same again.</summary>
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

    /// <summary>The user saw clouds cut into mountains. On the real land, with the wind for as long as a cloud needs to cross it, at two heights. A step is four seconds.</summary>
    [Theory, InlineData(680f), InlineData(1010)]
    public void No_cloud_touches_the_land_and_none_jumps(float foot)
    {
        var rough = Tiles.Value.Rough;
        var first = Tiles.Value.At(0);
        var hills = new HillShade(first.X0, first.Y0, LandTile.Size / LandFar.N, rough.W, rough.Heights);
        var land = new CloudLift(hills, Plan);
        bool Drawn(double x, double y) => x > hills.X0 && y > hills.Y0 && x < hills.X0 + (hills.Nx - 1) * hills.Step && y < hills.Y0 + (hills.Ny - 1) * hills.Step;
        var shapes = Plan.Models.Select((m, i) => new CloudShape(m, 100 + i * 7)).ToArray();
        var field = new CloudField(Plan).Clouds;
        var ground = Tiles.Value.Look.Ground;
        var sky = Plan.Sky with { Much = 1, Foot = foot };
        var before = new (float Up, float Left)[field.Length];
        int raised = 0, gone = 0, plain = 0;
        for (int step = 0; step < 500; step++)
        {
            var drifted = sky.Wind * 4 * step;
            for (int i = 0; i < field.Length; i++)
            {
                var c = field[i];
                var at = land.Middle + new Vector2(CloudField.Closest(c.At.X + drifted.X - land.Middle.X), CloudField.Closest(c.At.Y + drifted.Y - land.Middle.Y));
                var now = land.At(at, foot, c.At.Z, c.Reach * shapes[c.Model].Wide);
                if (step > 0) Assert.True(MathF.Abs(now.Up - before[i].Up) < 20 && MathF.Abs(now.Left - before[i].Left) < .15f, $"{c} at {at}: {before[i]} to {now}");
                before[i] = now;
                if (now.Up > 100) raised++;
                if (now.Left == 0) gone++;
                if (now == (0, 1)) plain++;
                if (step % 25 != 0 || now == (0, 1) || now.Left == 0) continue;
                foreach (var b in shapes[c.Model].Balls)
                {
                    var p = new Vector3(at, 0) + CloudField.Turned(b.At * c.Size * now.Left, c.Turn);
                    float r = b.R * c.Reach * now.Left, low = foot + c.At.Z + now.Up;
                    for (int k = 0; k < 5; k++)
                    {
                        var (y, x) = MathF.SinCos(k * MathF.Tau / 4);
                        if (k == 4) (x, y) = (0, 0);
                        if (!Drawn(p.X + x * r, p.Y + y * r)) continue;
                        float z = (float)ground.At(p.X + x * r, p.Y + y * r).Z;
                        Assert.True(z < low, $"{c} at {at}, {now}: the land is {z} m high under its foot at {low}");
                    }
                }
            }
        }
        Assert.True(raised > 1000 && gone > 100 && plain > field.Length * 150, $"{raised} {gone} {plain}");
    }

    /// <summary>A plateau 100 m over the foot of the clouds: they all pass over it whole. Far from it they keep their height.</summary>
    [Fact]
    public void Clouds_rise_over_land_that_is_a_little_higher()
    {
        var land = new CloudLift(new(0, 0, 32, 201, Enumerable.Repeat(Plan.Sky.Foot + 100, 201 * 201).ToArray()), Plan);
        var (up, left) = land.At(new(3200, 3200), Plan.Sky.Foot, -15, 1000);
        Assert.True(up > 100 && left == 1, $"{up} {left}");
        Assert.Equal((0, 1), land.At(new(-1900, 3200), Plan.Sky.Foot, -15, 100));
        Assert.Equal((0, 1), land.At(new(20000, 3200), Plan.Sky.Foot, -15, 1000));
    }

    /// <summary>Less than a millimeter from the end of the land, the distance from its beginning is rounded up to all of it.</summary>
    [Fact]
    public void A_cloud_may_be_anywhere_at_the_edge_of_the_land()
    {
        var land = new CloudLift(new(-6000, -6000, 32, 401, new float[401 * 401]), Plan);
        for (float end = 6000; end < 12000; end += 16)
            foreach (float at in new[] { MathF.BitDecrement(end), end, MathF.BitIncrement(end) })
                foreach (var place in new Vector2[] { new(at, at), new(0, at), new(at, 0), new(-at, -at) })
                    Assert.Equal((0, 1), land.At(place, Plan.Sky.Foot, 0, 100));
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

    [Theory]
    [InlineData("model pile     lumps", "model pile     lump", "clouds.txt line 14: 'lumps' is missing")]
    [InlineData("models rag shred", "models rug shred", "clouds.txt line 32: no model line above has the name 'rug'")]
    [InlineData("\nseed ", "\n# ", "clouds.txt has no seed")]
    public void A_mistake_is_told_with_its_line(string from, string to, string told) =>
        Assert.StartsWith(told, Assert.Throws<FormatException>(() => CloudPlan.Parse(Text.Replace(from, to))).Message);
}

[Collection("pictures")]
public class CloudPictureTests
{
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
