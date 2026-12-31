using System.Text.RegularExpressions;
using CityCelTest;
using Xunit;
using Flat = System.Numerics.Vector2;

namespace CityCli.Tests;

/// <summary>How many draws check expects, without a graphics card.</summary>
public class DrawEstimateTests
{
    [Fact]
    public void Too_many_draws_are_a_warning_with_the_worst_places_apart_from_each_other()
    {
        var places = new List<(string, Flat, int)> { ("a", new(0, 0), 690), ("b", new(50, 0), 720), ("c", new(300, 0), 640), ("d", new(600, 0), 600), ("e", new(900, 0), 500) };
        var lines = DrawEstimate.Lines(places).ToArray();
        Assert.Contains("at most about 720 in a frame, give or take 50, at b.", lines[0]);
        Assert.StartsWith("PROBABLY OVER THE DRAW LIMIT", lines[1]);
        Assert.EndsWith("Next: 640 at c, 600 at d", lines[1]);                      // a is beside b
        Assert.Single(DrawEstimate.Lines([("a", new(0, 0), 700)]));
    }

    /// <summary>
    /// The far land that is kept in Content/Land follows from the places on it. When the estimate had others than the game, check and the game made it again in turns,
    /// 10 s each time, and changed a committed file.
    /// </summary>
    [Fact]
    public void It_counts_on_the_land_of_the_game()
    {
        using var f = new Folder();
        f.FillModels();
        var (region, game) = (City.Build(), CityGame.Play(City.Build()).Region);
        Assert.NotEqual(region.Hubs.Count, game.Hubs.Count);
        Assert.NotEmpty(DrawEstimate.Report(CityGame.Play(region), 0, null));
        Assert.Equal(game.Hubs.Select(h => h.Bounds), region.Hubs.Select(h => h.Bounds));
    }

    /// <summary>The estimate goes through the batches by itself, so a change of how CelRenderer draws them has to come there too.</summary>
    [Fact]
    public void It_is_close_to_what_the_game_draws()
    {
        using var f = new Folder("hub Alpha A at 100,50\nroad Main main 0,0 -> 120,0\nroad Side street 0,0 -> 0,60\nroad Back street 0,60 -> 160,60\nroad East street 120,0 -> 120,60\n");
        int Most(string text, string pattern) => Regex.Match(text, pattern) is { Success: true } m ? int.Parse(m.Groups[1].Value) : throw new Xunit.Sdk.XunitException(text);
        int real = Most(f.Draw("drive", "--hand", "4 speed 20", "--from", "Alpha.Main at 10 east", "--every", "4").Text, @"most draws: (\d+)");
        var (text, code) = f.Run("check", "Alpha");
        int estimated = Most(text, @"draws, estimated: at most about (\d+)");
        // 42: a town this small has less traffic than the estimate counts with. It was 59 while the estimate still took a draw of outlines for every distance of a model
        Assert.True(estimated - real is >= 15 and <= 50, $"{estimated} estimated, {real} drawn");
        Assert.DoesNotContain("PROBABLY OVER", text);
        Assert.Equal(0, code);
    }
}
