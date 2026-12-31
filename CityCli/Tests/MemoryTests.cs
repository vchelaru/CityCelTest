using System.Diagnostics;
using System.Globalization;
using System.Text.RegularExpressions;
using Xunit;

namespace CityCli.Tests;

/// <summary>Beside the others, since it has a game of its own.</summary>
[Collection("pictures")]
public class MemoryTests
{
    /// <summary>
    /// The browser's game ran out of memory on jumps from town to town. It takes a whole game, because only one with a graphics card has anything to hand over.
    /// The last jump is made by one thread, as in a browser: there all that a town has for the card waited until its last piece was made, more than 1000 pieces.
    /// </summary>
    [Fact]
    public void Towns_that_were_left_are_let_go_and_little_waits_for_the_card()
    {
        const int kept = 560, grows = 30, waits = 60;                 // MB, MB and pieces of up to 1 MB
        var start = new ProcessStartInfo("dotnet", [Path.Combine(AppContext.BaseDirectory, "CityCelTest.dll"), "--memory", "Shinto,Tenjin,Shinto,Sakura", "--alone"]) { WorkingDirectory = Folder.Real, RedirectStandardOutput = true, RedirectStandardError = true };
        using var game = Process.Start(start)!;
        var errors = game.StandardError.ReadToEndAsync();
        string text = game.StandardOutput.ReadToEnd();
        game.WaitForExit();
        var towns = Regex.Matches(text, @"kept (\d+) MB.* waited for the card (\d+)").Select(m => (Kept: Number(m, 1), Waited: Number(m, 2))).ToArray();
        Assert.True(game.ExitCode == 0 && towns.Length == 4, text + errors.Result);
        Assert.True(towns.All(t => t.Kept <= kept), text);
        Assert.True(towns[2].Kept - towns[0].Kept <= grows, text);
        Assert.True(towns[^1].Waited <= waits, text);

        static int Number(Match m, int i) => int.Parse(m.Groups[i].Value, CultureInfo.InvariantCulture);
    }
}
