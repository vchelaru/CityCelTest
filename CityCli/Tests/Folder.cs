using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text.Json;
using CityCelTest;
using Xunit;

// One after the other, since they share the current folder and the building types. The tests in "pictures" need neither, and run beside them
[assembly: CollectionBehavior(CollectionBehavior.CollectionPerAssembly)]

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
    static readonly string Models = Path.Combine("Content", "Models");
    public static readonly string Real = FindReal();
    public static readonly Palette Materials = new(Path.Combine(Real, "materials.txt"));
    static readonly string Before = Directory.GetCurrentDirectory();
    readonly bool _here;
    public string Root { get; } = Directory.CreateTempSubdirectory("citycli").FullName;

    static Folder()
    {
        if (Environment.GetEnvironmentVariable("CITY_ART") == null) Environment.SetEnvironmentVariable("CITY_ART", Path.Combine(Real, "art"));
        AppDomain.CurrentDomain.ProcessExit += (_, _) => { foreach (var s in Spare) Directory.Delete(Path.GetDirectoryName(s.At)!, true); };
    }

    static string FindReal()
    {
        var d = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(d!.FullName, "city.txt"))) d = d.Parent;
        return d.FullName;
    }

    /// <summary>here: it is the current folder, which Run and City need. Without it, only a test in the collection "pictures" may use it.</summary>
    public Folder(string plan = Plan, bool here = true)
    {
        _here = here;
        if (OperatingSystem.IsMacOS() && Root.StartsWith("/var/")) Root = "/private" + Root;           // what the programs call it: /var is a link
        Directory.CreateDirectory(Path.Combine(Root, "cars"));
        foreach (var f in new[] { "handling.txt", "daylight.txt", "night.txt", "materials.txt", "effects.txt", "lightning.txt", "traffic.txt", "people.txt", "paint.txt", "shops.txt" }.Concat(CityFiles.Cars(Real))) File.Copy(Path.Combine(Real, f), Path.Combine(Root, f));
        Write("effects.txt", System.Text.RegularExpressions.Regex.Replace(File.ReadAllText(Path.Combine(Real, "effects.txt")), @"(?m)^(leaves|dust|paper)_amount\s+\S+", "$1_amount 0"));       // nor may leaves fly through one
        Write("city.txt", plan);
        Write("clouds.txt", File.ReadAllText(Path.Combine(Real, "clouds.txt")).Replace("\nsky ", "\nsky 0 0 # ").Replace("\nsway ", "\nsway 0 0 0 1 # "));       // the shadow of one would change what a picture counts, and so would trees in the wind
        Write("stars.txt", System.Text.RegularExpressions.Regex.Replace(File.ReadAllText(Path.Combine(Real, "stars.txt")), @"(?m)^use\s+\S+", "use now"));       // the game names a missing file as trouble. The night sky stays as the pictures counted it
        Directory.CreateDirectory(Path.Combine(Root, "Content", "Portraits"));
        File.Copy(Path.Combine(Real, "Content", "Portraits", "nobody.png"), Path.Combine(Root, "Content", "Portraits", "nobody.png"));       // the face of who has none
        if (Spare.TryTake(out var spare)) Directory.Move((_models = spare).At, Path.Combine(Root, Models));
        else
        {
            _models = new ModelSet(Directory.CreateTempSubdirectory("citycli-models").FullName);
            foreach (var d in Directory.GetDirectories(Path.Combine(Real, Models))) Directory.CreateDirectory(Path.Combine(Root, Path.GetRelativePath(Real, d)));
            foreach (var f in Directory.GetFiles(Path.Combine(Real, Models), "*", SearchOption.AllDirectories)) File.Copy(f, Path.Combine(Root, Path.GetRelativePath(Real, f)));
            _models.Files = Files();
        }
        if (here) Directory.SetCurrentDirectory(Root);
    }

    /// <summary>
    /// Models that go from one folder to the next instead of a new copy: all of the real ones, and those that Blender built for one of them,
    /// such as the signs of a freeway. It takes a second to start.
    /// </summary>
    sealed class ModelSet(string at)
    {
        public readonly string At = Path.Combine(at, "Models");
        public Dictionary<string, (long, DateTime)> Files = new();
    }
    static readonly ConcurrentBag<ModelSet> Spare = new();
    readonly ModelSet _models;

    Dictionary<string, (long, DateTime)> Files() => new DirectoryInfo(Path.Combine(Root, Models)).GetFiles("*", SearchOption.AllDirectories)
        .ToDictionary(f => Path.GetRelativePath(Root, f.FullName), f => (f.Length, f.LastWriteTimeUtc));

    /// <summary>Gives the models back as they were. New ones of its own buildings go, as another folder has others, and so do empty ones.</summary>
    void GiveBack()
    {
        var now = Files();
        foreach (var file in now.Keys.Union(_models.Files.Keys))
        {
            bool had = _models.Files.TryGetValue(file, out var before), has = now.TryGetValue(file, out var after);
            bool own = !had && (after.Item1 == EmptyModel.File.Length || File.Exists(Path.Combine(Root, "buildings", Path.GetFileNameWithoutExtension(file) + ".txt")));
            if (had && has && before == after || !had && !own) continue;
            File.Delete(Path.Combine(Root, file));
            if (File.Exists(Path.Combine(Real, file))) File.Copy(Path.Combine(Real, file), Path.Combine(Root, file));
        }
        _models.Files = Files();
        Directory.Move(Path.Combine(Root, Models), _models.At);
        Spare.Add(_models);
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
        var missing = City.ToExport(City.Build());
        foreach (var p in missing) File.WriteAllBytes(CityFiles.Model(p), EmptyModel.File);
        CityFiles.Exported(missing);
    }

    public bool Has(params string[] file) => File.Exists(Path.Combine(file.Prepend(Root).ToArray()));
    public (string Text, int Code) Run(params string[] args) => Cli.Run(args);
    public string Refuses(params string[] args) => Assert.ThrowsAny<Exception>(() => Cli.Run(args)) is var e && e is CliError or FormatException ? e.Message : throw e;

    static readonly Process?[] Games = new Process?[2];

    /// <summary>A command that draws, in this folder. All tests share one game for it, and those in "pictures" another; see Program.cs.</summary>
    public (string Text, int Code) Draw(params string[] args)
    {
        var game = Games[_here ? 0 : 1] ??= Start(typeof(Folder).Assembly.Location);
        game.StandardInput.WriteLine(JsonSerializer.Serialize(args.Prepend(Root)));
        game.StandardInput.Flush();
        var answer = JsonSerializer.Deserialize<string[]>(game.StandardOutput.ReadLine() ?? throw new InvalidOperationException("the game that the tests share has stopped"))!;
        return (answer[0].Trim(), int.Parse(answer[1]));
    }

    /// <summary>The same in a game that has just started. Slow, so only for what a start changes.</summary>
    public string DrawAnew(params string[] args)
    {
        using var game = Start(typeof(Folder).Assembly.Location);
        game.StandardInput.WriteLine(JsonSerializer.Serialize(args.Prepend(Root)));
        game.StandardInput.Close();
        var text = JsonSerializer.Deserialize<string[]>(game.StandardOutput.ReadLine()!)![0];
        game.WaitForExit();
        return text;
    }

    Process Start(string program, params string[] args)
    {
        var start = new ProcessStartInfo("dotnet") { WorkingDirectory = Root, RedirectStandardOutput = true, RedirectStandardError = args.Length > 0, RedirectStandardInput = true };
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
        if (_here)
        {
            Directory.SetCurrentDirectory(Before);
            CityFiles.OtherPlan = CityFiles.OtherLand = null;        // they lie in this folder, and the next test may read the city without City.Open
            CityFiles.FindRoot();                                    // and so did the root, for a test that reads CityFiles.Root without asking for it again
        }
        GiveBack();
        Directory.Delete(Root, true);
    }
}

/// <summary>A .mesh without a triangle.</summary>
static class EmptyModel
{
    public static readonly byte[] File = [.. new byte[36], 7, 0, 0, 0, .. "0 white"u8];
}
