using System.Diagnostics;
using System.Globalization;
using CityCelTest;
using Xunit;

namespace CityCli.Tests;

public class StartTests
{
#if DEBUG
    const string Build = "Debug";
#else
    const string Build = "Release";
#endif

    /// <summary>
    /// The game as it is played on Windows, on DirectX, without its window, in a tiny town, with a start that stands still for 2 s. Its recording says what the
    /// window showed. Only that build shows it: its swap chain hands the window's picture over in a way that MonoGame doesn't know, see DxWindow.Bound. It takes
    /// the build that is there and makes one if there is none, which is why it takes seconds.
    /// </summary>
    [Fact]
    public void A_slow_start_shows_the_loading_screen_and_never_a_bare_cover()
    {
        if (!OperatingSystem.IsWindows()) return;
        string game = Path.Combine(Folder.Real, "bin", "dx", Build, "net10.0-windows", "CityCelTest.dll");
        if (!File.Exists(game)) Run(Folder.Real, "build", "CityCelTest.csproj", "-c", Build, "-nologo", "-v", "q");
        using var f = new Folder();
        f.FillModels();
        Run(f.Root, game, "--hidden", "--slow-start", "2");
        var lines = File.ReadLines(Assert.Single(Directory.GetFiles(Path.Combine(f.Root, "out", "sessions")))).Where(l => l.Contains(" ! shows ") || l.Contains(" ! start ")).ToList();
        var shows = lines.Where(l => l.Contains(" ! shows ")).Select(l => (What: Word(l, "what"), Bare: Word(l, "bare") == "1", At: double.Parse(Word(l, "at"), CultureInfo.InvariantCulture) / 1000)).ToList();
        Assert.Equal("loading", shows[0].What);
        Assert.False(shows[0].Bare);
        Assert.NotEqual("loading", shows[^1].What);
        for (int i = 0; i < shows.Count; i++)
            if (shows[i].Bare) Assert.True(i + 1 < shows.Count && shows[i + 1].At - shows[i].At <= StartWatch.Fade, $"a bare cover over \"{shows[i].What}\" from {shows[i].At:F1} s:\n{string.Join('\n', lines)}");
        var files = Assert.Single(lines, l => l.Contains("start phase=files "));
        Assert.True(double.Parse(Word(files, "ms"), CultureInfo.InvariantCulture) >= 2000, files);
        Assert.Contains(lines, l => l.Contains("start phase=roads "));

        static string Word(string line, string name) => line.Split(' ').First(w => w.StartsWith(name + "="))[(name.Length + 1)..];
    }

    static void Run(string folder, params string[] args)
    {
        var start = new ProcessStartInfo("dotnet") { WorkingDirectory = folder, RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (string a in args) start.ArgumentList.Add(a);
        using var run = Process.Start(start)!;
        var errors = run.StandardError.ReadToEndAsync();
        string said = run.StandardOutput.ReadToEnd();
        run.WaitForExit();
        Assert.True(run.ExitCode == 0, $"{string.Join(' ', args)}\n{said}\n{errors.Result}");
    }
}
