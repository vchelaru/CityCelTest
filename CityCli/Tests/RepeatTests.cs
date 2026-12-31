using Xunit;

namespace CityCli.Tests;

/// <summary>How much buildings repeat, on made-up streets.</summary>
public class RepeatTests
{
    static Repeats.House House(string model, string colors, double x, double y = 0) => new(model, colors, x, y, $"{x},{y}");

    [Fact]
    public void Twins_have_the_same_model_and_colors_within_60_m()
    {
        var (twins, alike, worst) = Repeats.Count([House("a", "red", 0), House("a", "red", 60), House("a", "blue", 100), House("a", "red", 200), House("b", "red", 10)]);
        Assert.Equal((.4, .6), (twins, alike));
        Assert.Equal((2, 1), (worst[0].Alike, worst[0].Twins));
        Assert.Equal((0d, 0d, 0), Repeats.Count([]) is var (t, a, w) ? (t, a, w.Count) : default);
    }

    [Fact]
    public void The_worst_places_come_first_and_each_only_once()
    {
        var row = Enumerable.Range(0, 5).Select(i => House("a", "red", i * 10));                       // all within 60 m
        var colored = Enumerable.Range(0, 6).Select(i => House("b", $"color {i}", i * 10, 500));
        var many = Enumerable.Range(0, 30).Select(i => House("c", "red", i / 2 * 100 + i % 2, 1000));     // 15 pairs
        var (_, _, worst) = Repeats.Count([.. many, .. colored, .. row]);
        Assert.Equal(10, worst.Count);
        Assert.Equal((4, 4), (worst[0].Alike, worst[0].Twins));
        Assert.Equal(("b", 5, 0), (worst[1].At.Model, worst[1].Alike, worst[1].Twins));
        Assert.All(worst.Skip(2), w => Assert.Equal("c", w.At.Model));
    }

    [Fact]
    public void Check_tells_it_for_a_hub_and_does_not_fail_for_it()
    {
        using var f = new Folder();
        Assert.DoesNotContain("repeated buildings", f.Run("check").Text);
        var (text, code) = f.Run("check", "Alpha");
        Assert.Matches(@"repeated buildings, within 60 m, of \d+: \d+ % have one of the same model and colors, \d+ % one of the same model", text);
        Assert.Matches(@"\n  Alpha\.\w+ at [\d.]+ (north|south|east|west): \w+ with \d+ more, \w+ of them in its colors", text);
        Assert.Equal(f.Run("check").Code, code);
    }
}
