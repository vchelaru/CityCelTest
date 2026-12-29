using System.Diagnostics;
using System.Text.Json;
using CityCelTest;
using Xunit;

[assembly: CollectionBehavior(DisableTestParallelization = true)]          // the current folder and the building types are shared

namespace CityCli.Tests;

/// <summary>A copy of the city's text files with a small plan. The models are the real ones.</summary>
sealed class Folder : IDisposable
{
    public const string Plan = """
        hub Alpha A町 at 100,50
        road Main main 0,0 -> 120,0
        road Side street 60,0 -> 60,80
        road Back street 0,80 -> 120,80
        lot on Side at 40 east = konbini
        hub Beta B町 at 900,50
        road Gate main 0,0 -> 120,0
        freeway Link 線 Alpha.Main east -> Beta.Gate west
        """;
    public static readonly string Real = FindReal();
    static readonly string Before = Directory.GetCurrentDirectory();
    public string Root { get; private set; } = Directory.CreateTempSubdirectory("citycli").FullName;

    static Folder()
    {
        if (Environment.GetEnvironmentVariable("CITY_ART") == null) Environment.SetEnvironmentVariable("CITY_ART", Path.Combine(Real, "art"));
    }

    static string FindReal()
    {
        var d = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(d!.FullName, "city.txt"))) d = d.Parent;
        return d.FullName;
    }

    public Folder(string plan = Plan)
    {
        Directory.CreateDirectory(Path.Combine(Root, "cars"));
        foreach (var f in new[] { "handling.txt", "daylight.txt", "effects.txt", "traffic.txt" }.Concat(CityFiles.Cars(Real))) File.Copy(Path.Combine(Real, f), Path.Combine(Root, f));
        Write("city.txt", plan);
        Directory.CreateDirectory(Path.Combine(Root, "Content", "Models", "City"));
        var models = Path.Combine("Content", "Models");
        foreach (var f in Directory.GetFiles(Path.Combine(Real, models), "*", SearchOption.AllDirectories)) File.Copy(f, Path.Combine(Root, Path.GetRelativePath(Real, f)));
        Directory.SetCurrentDirectory(Root);
        Root = Directory.GetCurrentDirectory();                  // without the links in the path of a Mac's temporary folder
    }

    public void Write(string file, string text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(Root, file))!);
        File.WriteAllText(Path.Combine(Root, file), text);
    }

    /// <summary>Models without a triangle in place of the models that the plan needs and the real city doesn't have.</summary>
    public void FillModels()
    {
        City.Open();
        foreach (var p in City.ToExport(City.Build())) File.WriteAllBytes(CityFiles.Model(p), new byte[36]);
    }

    public bool Has(params string[] file) => File.Exists(Path.Combine(file.Prepend(Root).ToArray()));
    public (string Text, int Code) Run(params string[] args) => Cli.Run(args);
    public string Refuses(params string[] args) => Assert.ThrowsAny<Exception>(() => Cli.Run(args)) is var e && e is CliError or FormatException ? e.Message : throw e;

    static Process? _game;

    /// <summary>A command that draws, in this folder. All tests share one game for it; see Program.cs.</summary>
    public (string Text, int Code) Draw(params string[] args)
    {
        _game ??= Start(typeof(Folder).Assembly.Location);
        _game.StandardInput.WriteLine(JsonSerializer.Serialize(args.Prepend(Root)));
        _game.StandardInput.Flush();
        var answer = JsonSerializer.Deserialize<string[]>(_game.StandardOutput.ReadLine() ?? throw new InvalidOperationException("the game that the tests share has stopped"))!;
        return (answer[0].Trim(), int.Parse(answer[1]));
    }

    static Process Start(string program, params string[] args)
    {
        var start = new ProcessStartInfo("dotnet") { RedirectStandardOutput = true, RedirectStandardError = args.Length > 0, RedirectStandardInput = true };
        start.ArgumentList.Add(program);
        foreach (var a in args) start.ArgumentList.Add(a);
        return Process.Start(start)!;
    }

    /// <summary>The program itself, in this folder, as a person starts it. Slow: Run and Draw do for all but a few tests.</summary>
    public (string Text, int Code) Launch(params string[] args)
    {
        using var p = Start(typeof(Cli).Assembly.Location, args);
        p.StandardInput.Close();
        var errors = p.StandardError.ReadToEndAsync();
        var text = p.StandardOutput.ReadToEnd() + errors.Result;
        p.WaitForExit();
        return (text.Trim(), p.ExitCode);
    }

    public void Dispose()
    {
        Directory.SetCurrentDirectory(Before);
        Directory.Delete(Root, true);
    }
}
