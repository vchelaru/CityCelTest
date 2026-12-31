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
    /// The browser's game ran out of memory on jumps from town to town. It takes a whole game, because only one with a graphics card has anything to hand over. It runs as in a browser:
    /// one thread does all the work, and garbage is collected in the browser's way (clrgc.dll) with the setting of CityWeb/City.props. Without that setting "most" comes to 1380 MB.
    /// What a town has for the card once waited until its last piece was made, more than 1000 pieces.
    /// </summary>
    [Fact]
    public void A_town_keeps_little_after_another_one_and_a_jump_needs_little_more()
    {
        const int kept = 640, most = 1000, waits = 60;                             // MB, and pieces of up to 1 MB
        string saves = Regex.Match(File.ReadAllText(Path.Combine(Folder.Real, "CityWeb", "City.props")), "ConserveMemory\" Value=\"(.)\"").Groups[1].Value;
        var start = new ProcessStartInfo("dotnet", [Path.Combine(AppContext.BaseDirectory, "CityCelTest.dll"), "--memory", "Sakura,Shinto", "--alone"]) { WorkingDirectory = Folder.Real, RedirectStandardOutput = true, RedirectStandardError = true };
        if (OperatingSystem.IsWindows()) start.Environment["DOTNET_GCName"] = "clrgc.dll";
        start.Environment["DOTNET_gcConcurrent"] = "0";
        start.Environment["DOTNET_GCConserveMemory"] = saves == "" ? "0" : saves;
        using var game = Process.Start(start)!;
        var errors = game.StandardError.ReadToEndAsync();
        string text = game.StandardOutput.ReadToEnd();
        game.WaitForExit();
        var towns = Regex.Matches(text, @"kept (\d+) MB, most (\d+) MB.* waited for the card (\d+)").Select(m => (Kept: Number(m, 1), Most: Number(m, 2), Waited: Number(m, 3))).ToArray();
        Assert.True(game.ExitCode == 0 && towns.Length == 2, text + errors.Result);
        Assert.True(towns.All(t => t.Kept <= kept && t.Most <= most && t.Waited <= waits), text);

        static int Number(Match m, int i) => int.Parse(m.Groups[i].Value, CultureInfo.InvariantCulture);
    }
}
