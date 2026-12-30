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
        var shape = new CloudShape(Plan.Models[0].Balls!, 100);
        var cloud = new CloudField.Cloud(new(5000, 6000, 0), new(300), 1, 0, 0, false);
        bool Shaded(float x, float y, float height) => Clouds.Shades([cloud], [shape], Plan.Sky, new(x, y), height, sun);
        foreach (float height in new[] { 0f, 400 })
        {
            float down = (Plan.Sky.Foot + 60 - height) / sun.Z;
            Assert.True(Shaded(5000 - sun.X * down, 6000 - sun.Y * down, height));
            Assert.False(Shaded(5000 + sun.X * down, 6000 + sun.Y * down, height));
        }
        Assert.False(Shaded(5000, 6000, Plan.Sky.Foot + 900));             // over it
    }

    /// <summary>The field is a square that repeats, seen for half an hour with the wind and a fast car. What stands anywhere stood close to it one second before, or was nearly nothing.</summary>
    [Fact]
    public void No_cloud_comes_or_goes_at_once()
    {
        var field = new CloudField(Plan).Clouds;
        const float gone = 17400;
        List<(Vector3 Off, float Size)> At(int second)
        {
            var all = new List<(Vector3, float)>();
            float x = CloudField.Wrap(second * 60 - 11000), y = CloudField.Wrap(second * 23);
            foreach (var c in field)
                for (int k = 0; k < 4; k++)
                    if (Clouds.Stands(c, k, Plan.Sky, x, y, 300, gone, out var off) is > 0 and var size) all.Add((off.ToNumerics(), size));
            return all;
        }
        var before = At(0);
        for (int s = 1; s < 1800; s += 1)
        {
            var now = At(s);
            foreach (var (one, other) in new[] { (now, before), (before, now) })
                foreach (var c in one) Assert.True(c.Size < .05f || other.Exists(o => Vector3.Distance(o.Off, c.Off) < 70 && MathF.Abs(o.Size - c.Size) < .05f), $"second {s}: {c}");
            before = now;
        }
    }

    [Theory]
    [InlineData("model heap     large 3", "model heap     big 3", "clouds.txt line 11: 'large' is missing")]
    [InlineData("models heap broad", "models heep broad", "clouds.txt line 22: no model line above has the name 'heep'")]
    [InlineData("\nseed ", "\n# ", "clouds.txt has no seed")]
    public void A_mistake_is_told_with_its_line(string from, string to, string told) =>
        Assert.StartsWith(told, Assert.Throws<FormatException>(() => CloudPlan.Parse(Text.Replace(from, to))).Message);
}

[Collection("pictures")]
public class CloudPictureTests
{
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
