using System.Diagnostics;
using CityCelTest;
using Xunit;

namespace CityCli.Tests;

public class CrashTests
{
    /// <summary>The game itself, without its window, on a plan that it can't load.</summary>
    [Fact]
    public void A_crash_leaves_its_error_in_a_file_and_in_the_recording()
    {
        using var f = new Folder("hub Alpha A at 100,50\nroad Main main 0,0 -> 120,0\n");
        f.Write("broken.txt", "hub Alpha A at 100,50\nnonsense here\n");
        var start = new ProcessStartInfo("dotnet") { WorkingDirectory = f.Root, RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (var a in new[] { typeof(CityGame).Assembly.Location, "--hidden", "--plan", "broken.txt" }) start.ArgumentList.Add(a);
        using var game = Process.Start(start)!;
        var errors = game.StandardError.ReadToEndAsync();
        game.StandardOutput.ReadToEnd();
        game.WaitForExit();
        Assert.NotEqual(0, game.ExitCode);
        var crash = Assert.Single(Directory.GetFiles(Path.Combine(f.Root, "out", "crashes")));
        var recording = Assert.Single(Directory.GetFiles(Path.Combine(f.Root, "out", "sessions")));
        var text = File.ReadAllText(crash);
        Assert.Contains("recording=" + Path.GetFileName(recording), text);
        Assert.Contains("PlanException: city.txt:", text);
        Assert.Contains("   at CityCelTest.", text);
        Assert.Contains(crash, errors.Result.Replace("/private/", "/"));
        var last = File.ReadLines(recording).Last();
        Assert.Contains("! crash PlanException: city.txt:", last);
    }
}
