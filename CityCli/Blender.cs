using System.Diagnostics;
using CityCelTest;

namespace CityCli;

/// <summary>Builds models with the Blender scripts.</summary>
static class Blender
{
    public static string Scripts => Path.GetFullPath(Environment.GetEnvironmentVariable("CITY_ART") ?? Path.Combine(CityFiles.Root, "art"));

    static string Program()
    {
        if (Environment.GetEnvironmentVariable("CITY_BLENDER") is { } set) return set;
        const string mac = "/Applications/Blender.app/Contents/MacOS/Blender", windows = @"C:\Program Files\Blender Foundation";
        if (File.Exists(mac)) return mac;
        return Directory.Exists(windows) ? Directory.GetFiles(windows, "blender.exe", SearchOption.AllDirectories).Order().LastOrDefault() ?? "blender" : "blender";
    }

    /// <summary>Builds these models, and replaces the old ones only when all of them worked.</summary>
    public static void Export(string[] pieces)
    {
        if (pieces.Length == 0) return;
        var script = Path.Combine(Scripts, "realtime.py");
        if (!File.Exists(script)) throw new CliError($"the scripts that build the models are not at {script}. Set CITY_ART to the folder with realtime.py.");
        var folder = Directory.CreateDirectory(Path.Combine(CityFiles.Root, "out", $"models-{Environment.ProcessId}")).FullName;
        try
        {
            var list = Path.Combine(folder, "pieces.txt");
            File.WriteAllLines(list, pieces);
            var start = new ProcessStartInfo(Program()) { RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true };
            foreach (var a in new[] { "-b", "--python-exit-code", "1", "-P", script, "--", "--export", folder, "--pieces", list, "--buildings", CityFiles.Buildings }) start.ArgumentList.Add(a);
            using var blender = Start(start);
            blender.StandardInput.Close();
            var errors = blender.StandardError.ReadToEndAsync();
            var output = blender.StandardOutput.ReadToEnd() + "\n" + errors.Result;
            blender.WaitForExit();
            var failed = pieces.Where(p => !File.Exists(Path.Combine(folder, p + ".mesh"))).ToArray();
            if (blender.ExitCode != 0 || failed.Length > 0)
            {
                int at = output.IndexOf("Traceback", StringComparison.Ordinal);
                throw new CliError($"Blender could not build {string.Join(", ", failed)}. The models are as they were. It said:\n{(at >= 0 ? output[at..] : output).Trim()}");
            }
            Directory.CreateDirectory(CityFiles.Models);
            foreach (var p in pieces) File.Move(Path.Combine(folder, p + ".mesh"), CityFiles.Model(p), true);
            File.Move(Path.Combine(folder, "palette.txt"), Path.Combine(CityFiles.Models, "palette.txt"), true);
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    static Process Start(ProcessStartInfo start)
    {
        try { return Process.Start(start)!; }
        catch (System.ComponentModel.Win32Exception) { throw new CliError($"Blender did not start from '{start.FileName}'. Install it, or set CITY_BLENDER to its program file."); }
    }
}
