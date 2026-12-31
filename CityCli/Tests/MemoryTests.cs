using System.Diagnostics;
using System.Globalization;
using System.Text.RegularExpressions;
using Xunit;

namespace CityCli.Tests;

/// <summary>The browser's game ran out of memory on jumps from town to town.</summary>
[Collection("pictures")]
public class MemoryTests
{
    static readonly string Saves = Regex.Match(File.ReadAllText(Path.Combine(Folder.Real, "CityWeb", "City.props")), "<RuntimeHostConfigurationOption Include=\"System.GC.ConserveMemory\" Value=\"(.)\"").Groups[1].Value;

    /// <summary>Without it a browser needs twice the memory. As a property the SDK ignores it.</summary>
    [Fact]
    public void The_browser_version_has_the_setting_for_the_collector() => Assert.InRange(Saves == "" ? 0 : int.Parse(Saves), 5, 9);

    /// <summary>
    /// The start and a jump to a town, as in a browser: one thread does all the work, and garbage is collected in the browser's way (clrgc.dll) with the setting above. Without it "most" comes to 1240 to 1380 MB.
    /// What the town has for the card once waited until its last piece was made, more than 1000 pieces.
    /// It takes half a minute and only runs with GAMES set, as Tests/full.py does: only a whole game hands anything to a graphics card, and in a small town no limit tells garbage from what the game always needs.
    /// </summary>
    [Fact]
    public void A_jump_to_a_town_needs_little_more_than_what_stays()
    {
        if (Environment.GetEnvironmentVariable("GAMES") is not { Length: > 0 }) return;
        const int kept = 640, most = 950, waits = 60;                             // MB, and pieces of up to 1 MB
        var start = new ProcessStartInfo("dotnet", [Path.Combine(AppContext.BaseDirectory, "CityCelTest.dll"), "--memory", "Sakura", "--alone"]) { WorkingDirectory = Folder.Real, RedirectStandardOutput = true, RedirectStandardError = true };
        if (OperatingSystem.IsWindows()) start.Environment["DOTNET_GCName"] = "clrgc.dll";
        start.Environment["DOTNET_gcConcurrent"] = "0";
        start.Environment["DOTNET_GCConserveMemory"] = Saves == "" ? "0" : Saves;
        using var game = Process.Start(start)!;
        var errors = game.StandardError.ReadToEndAsync();
        string text = game.StandardOutput.ReadToEnd();
        game.WaitForExit();
        var towns = Regex.Matches(text, @"kept (\d+) MB, most (\d+) MB.* waited for the card (\d+)").Select(m => (Kept: Number(m, 1), Most: Number(m, 2), Waited: Number(m, 3))).ToArray();
        Assert.True(game.ExitCode == 0 && towns.Length == 1, text + errors.Result);
        Assert.True(towns.All(t => t.Kept <= kept && t.Most <= most && t.Waited <= waits), text);

        static int Number(Match m, int i) => int.Parse(m.Groups[i].Value, CultureInfo.InvariantCulture);
    }
}
