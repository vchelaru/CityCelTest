using System.Diagnostics;
using Xunit;

namespace CityCli.Tests;

/// <summary>Beside the others, since it has a game of its own.</summary>
[Collection("pictures")]
public class CostTests
{
    /// <summary>What was added a little at a time made the game slow without anybody noticing.</summary>
    [Fact]
    public void A_frame_draws_and_allocates_no_more_than_budget_txt_allows()
    {
        var start = new ProcessStartInfo("dotnet", [Path.Combine(AppContext.BaseDirectory, "CityCelTest.dll"), "--costs"]) { WorkingDirectory = Folder.Real, RedirectStandardOutput = true, RedirectStandardError = true };
        using var game = Process.Start(start)!;
        var errors = game.StandardError.ReadToEndAsync();
        string text = game.StandardOutput.ReadToEnd();
        game.WaitForExit();
        Assert.True(game.ExitCode == 0 && text.Contains("Yatsuda north,"), text + errors.Result);
    }
}
