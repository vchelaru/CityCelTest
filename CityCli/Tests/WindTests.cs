using CityCelTest;
using Xunit;
using Xunit.Abstractions;

namespace CityCli.Tests;

public class SwayTests
{
    static readonly CloudPlan Plan = CloudPlan.Parse(File.ReadAllText(Path.Combine(Folder.Real, "clouds.txt")));

    /// <summary>More wind bends more, and no storm lays a tree flat.</summary>
    [Fact]
    public void The_lean_grows_with_the_wind_up_to_a_limit()
    {
        float Leans(float wind) => Sway.Of(Plan, new(wind, 0), default).Breeze.X;
        Assert.Equal(0, Leans(0));
        Assert.All(Enumerable.Range(0, 20), i => Assert.True(Leans(i * 5) < Leans(i * 5 + 5)));
        Assert.InRange(Leans(3.6f), .04f, .1f);
        Assert.InRange(Leans(100), .4f, .7f);
    }

    /// <summary>However the wind changes, the angles only go on, so nothing that swings jumps.</summary>
    [Fact]
    public void What_swings_goes_on_from_where_it_is_when_the_wind_changes()
    {
        var sky = new CloudSkyNow();
        sky.Begin(Plan.Sky);
        for (int i = 0; i < 20000; i++)
        {
            var was = sky.Swung;
            if (i % 700 == 0) sky.Set(sky.Now.Blowing(i % 1400 == 0 ? 100 : 0));
            sky.Step(1 / 120f, sky.Now.Wind);
            var on = sky.Swung - was;
            foreach (float a in new[] { on.X, on.Y, on.Z }) Assert.InRange(MathF.IEEERemainder(a, MathF.Tau), .001f, .06f);
        }
    }
}

[Collection("pictures")]
public class SwayPictureTests(ITestOutputHelper output)
{
    /// <summary>
    /// Trees and their shadows bend, more in more wind, and go on swinging. Without wind the picture is that of a game without all this. A tree 600 m away bends in a storm too: a far row stood straight until the car came near. In a light wind that would not be seen.
    /// </summary>
    [Fact]
    public void Trees_bend_as_far_as_it_is_seen_and_only_in_wind()
    {
        using var f = new Folder(Folder.Plan[..Folder.Plan.IndexOf("hub Beta")], here: false);
        var (text, code) = f.Draw("wind");
        Assert.True(code == 0, text);
        output.WriteLine(text);
        var lines = text.Split('\n').Select(l => l.Trim().Split(' ')).ToDictionary(l => l[0], l => Array.ConvertAll(l[1..], int.Parse));
        Assert.All(lines.Values, l => Assert.InRange(l[0], 0, 20));            // the wind is never quite 0
        foreach (var name in new[] { "tree", "woods", "shadow" }) Assert.True(lines[name] is [_, > 500, var storm, > 500] && storm > lines[name][1], text);
        foreach (var name in new[] { "rice", "grass" }) Assert.True(lines[name] is [_, > 100, var storm, > 500] && storm > lines[name][1], text);
        Assert.True(lines["stubble"] is [_, 0, 0, 0], text);
        Assert.True(lines["wires"] is [_, 0, > 1000, > 500], text);                       // they hang still in a light wind
        Assert.True(lines["far"] is [_, <= 4, > 5, _], text);                         // 3 in a light wind with the 2 samples of MSAA at Sharpness 2x, 0 with 4
    }
}
