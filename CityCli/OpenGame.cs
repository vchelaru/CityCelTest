using System.Diagnostics;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using CityCelTest;

namespace CityCli;

/// <summary>
/// A hidden game that stays open between runs of "talk &lt;name&gt;", so that the next one doesn't wait for the game to start: the same as the game that the tests share
/// (Tests/Program.cs), but in a program of its own that outlives the command. It runs from a copy of this program in the temporary folder, and is in the city's folder only
/// while it works, so that it is in the way of no build, no pull and no removed worktree. There is one for each folder, each build of this program and each size of picture.
/// It reads talks/ and quests/ again in every run. When anything else that a picture follows from has changed, it ends, and a new one starts. Unused, it ends by itself.
/// </summary>
static class OpenGame
{
    /// <summary>After this long without a run it ends.</summary>
    static readonly TimeSpan Unused = TimeSpan.FromMinutes(10);
    const string AsGame = "--open-game", Alone = "--alone", State = "game.txt", Whole = "copied.txt";

    /// <summary>This program is such a game.</summary>
    public static bool Serves { get; internal set; }
    /// <summary>In such a game: since the run before, nothing changed in the folder but talks/ and quests/, and the folder and the size of the pictures are the same.</summary>
    public static bool Same { get; internal set; }

    /// <summary>The folder of the copies and of what is known of each game.</summary>
    static string Home => Path.Combine(Path.GetTempPath(), "citycli-open");

    /// <summary>The runs that it is for: a state of states.txt, a talk or a quest by its name, and the sheet of places.</summary>
    internal static bool Takes(string[] args) => args is ["state", ..] && !args.Contains(Alone) && !args.Contains("--help") && !args.Contains("-h") && Enumerable.Range(1, args.Length - 1).Any(i => !args[i].StartsWith('-') && args[i - 1] is not ("--size" or "--dir"))
        || args is ["talk", ..] && !args.Contains(Alone) && !args.Contains("--help") && !args.Contains("-h")
        && !args.Contains("--text") && !args.Contains("--type") && !args.SkipWhile(a => a != "--places").Skip(1).Take(1).Any(a => a.Contains('.')) && (args.Contains("--places") || Enumerable.Range(1, args.Length - 1).Any(i => !args[i].StartsWith("--") && (i == 1 || !args[i - 1].StartsWith("--"))));

    /// <summary>
    /// Everything but talks/ and quests/ that a picture follows from, as a hash of names, sizes and times: the text files of the folder and of towns/, buildings/ and cars/,
    /// and all of Content/. marks.txt is left out, which the game of the user writes, and states.txt, which "state" reads in every run.
    /// </summary>
    internal static string Plan(string root)
    {
        var all = new StringBuilder();
        void Add(string folder, SearchOption deep)
        {
            var at = new DirectoryInfo(Path.Combine(root, folder));
            if (!at.Exists) return;
            foreach (var f in at.GetFiles("*", deep).OrderBy(f => f.FullName, StringComparer.Ordinal))
                if (folder != "" || f.Extension == ".txt" && f.Name is not ("marks.txt" or "states.txt")) all.Append(f.FullName).Append(' ').Append(f.Length).Append(' ').Append(f.LastWriteTimeUtc.Ticks).Append('\n');
        }
        Add("", SearchOption.TopDirectoryOnly);
        foreach (var folder in new[] { "towns", "buildings", "cars", "Content" }) Add(folder, SearchOption.AllDirectories);
        return Hash(all.ToString());
    }

    /// <summary>This build of the program, as a hash of the names, sizes and times of its files.</summary>
    internal static string Build(string program) => Hash(string.Join('\n', new DirectoryInfo(program).GetFiles("*", SearchOption.AllDirectories).Where(f => f.Name != State && f.Name != Whole)
        .OrderBy(f => f.FullName, StringComparer.Ordinal).Select(f => $"{Path.GetRelativePath(program, f.FullName)} {f.Length} {f.LastWriteTimeUtc.Ticks}")));

    static string Hash(string text) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)))[..16];

    static string Key(string folder, string build, string size) => Hash($"{folder} {build} {size}");

    /// <summary>The folder of the game for this folder of a city, this program and this size of pictures.</summary>
    internal static string HomeOf(string root, string program, string size) => Path.Combine(Home, Key(Hash(root.ToLowerInvariant()), Build(program), size));

    /// <summary>The size of the pictures, which is one for all of a game.</summary>
    static string Size(string[] args) => Array.IndexOf(args, "--size") is >= 0 and var i && i + 1 < args.Length ? args[i + 1] : "";

    /// <summary>
    /// Runs the command in the game that is open for this folder, and starts one when there is none that fits. tells: why a game started, and how long the run waited for what.
    /// Null: the command is not for it, or no such game answers, and then it runs here as before.
    /// </summary>
    public static (string Text, int Code)? Ask(string[] args, Action<string> tells)
    {
        if (!Takes(args)) return null;
        string root;
        try { root = CityFiles.FindRoot(); }
        catch (FileNotFoundException) { return null; }
        var began = Stopwatch.StartNew();
        string build = Build(AppContext.BaseDirectory), folder = Hash(root.ToLowerInvariant()), key = Key(folder, build, Size(args));
        string? why = null;                                                     // why a new game started
        for (int tries = 0; tries < 3; tries++)
        {
            string home = Path.Combine(Home, key);
            if (!Lives(home))
            {
                var older = Directory.Exists(Home) ? Directory.GetDirectories(Home).Where(d => Read(d) is { } s && s.Folder == folder && s.Build != build && Lives(d)).ToArray() : [];
                why ??= older.Length > 0 ? "the code changed" : "none was open";
                foreach (var old in older) End(old);
                try { Start(home, key, folder, build); }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
                {
                    tells($"no game could be started to stay open ({e.Message}): this run is by itself");
                    return null;
                }
            }
            using var pipe = Connect(home, key, tells);
            if (pipe == null) continue;
            string? line;
            try
            {
                var to = new StreamWriter(pipe, new UTF8Encoding(false)) { AutoFlush = true };
                to.WriteLine(JsonSerializer.Serialize(new[] { Directory.GetCurrentDirectory(), Plan(root) }.Concat(args)));
                line = new StreamReader(pipe, Encoding.UTF8).ReadLine();
            }
            catch (IOException) { line = null; }
            if (line == null)
            {
                tells($"the game that stays open stopped in this run, see {Path.Combine(home, "log.txt")}: this run is by itself");
                return null;
            }
            var answer = JsonSerializer.Deserialize<string[]>(line)!;
            if (answer[2] == "anew")
            {
                why = answer[0];
                for (int i = 0; i < 100 && Lives(home); i++) Thread.Sleep(100);
                continue;
            }
            tells(FormattableString.Invariant($"{(why == null ? "in the game that stays open" : $"a new game started and stays open, because {why}")}: {began.Elapsed.TotalSeconds:0} s. It ends after {Unused.TotalMinutes:0} minutes without a run. {Alone} runs without it"));
            return answer[2] == "error" ? throw new CliError(answer[0]) : (answer[0], int.Parse(answer[1]));
        }
        tells("the game that stays open didn't answer: this run is by itself");
        return null;
    }

    /// <summary>The program of a game and what it is for, from the file in its folder. Null without one.</summary>
    static (int Program, string Folder, string Build)? Read(string home)
    {
        try { return File.ReadAllText(Path.Combine(home, State)).Split(' ') is [var id, var folder, var build] && int.TryParse(id, out int program) ? (program, folder, build) : null; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return null; }
    }

    internal static bool Lives(string home)
    {
        if (Read(home) is not { } state) return false;
        try
        {
            using var p = Process.GetProcessById(state.Program);
            return !p.HasExited && p.ProcessName is "dotnet" or "citycli";
        }
        catch (Exception e) when (e is ArgumentException or InvalidOperationException) { return false; }
    }

    /// <summary>Waits for the game of this folder to take the run: it takes one at a time. Null when it is gone.</summary>
    static NamedPipeClientStream? Connect(string home, string key, Action<string> tells)
    {
        bool told = false;
        for (var since = Stopwatch.StartNew(); Lives(home);)
        {
            var pipe = new NamedPipeClientStream(".", "citycli-open-" + key, PipeDirection.InOut, PipeOptions.CurrentUserOnly);
            try
            {
                pipe.Connect(1000);
                return pipe;
            }
            catch (Exception e) when (e is TimeoutException or IOException) { pipe.Dispose(); }
            if (!told && since.Elapsed.TotalSeconds > 20) tells($"the game that stays open is busy with another run: waiting for it. {Alone} runs without it");
            told |= since.Elapsed.TotalSeconds > 20;
        }
        return null;
    }

    /// <summary>Tells a game to end, when it is not in a run.</summary>
    internal static void End(string home)
    {
        using var pipe = new NamedPipeClientStream(".", "citycli-open-" + Path.GetFileName(home), PipeDirection.InOut, PipeOptions.CurrentUserOnly);
        try
        {
            pipe.Connect(500);
            new StreamWriter(pipe, new UTF8Encoding(false)) { AutoFlush = true }.WriteLine("[]");
            pipe.ReadByte();                                                    // until it has closed its end
        }
        catch (Exception e) when (e is TimeoutException or IOException) { }
    }

    [DllImport("kernel32.dll")] static extern nint GetStdHandle(int which);
    [DllImport("kernel32.dll")] static extern bool SetHandleInformation(nint handle, int mask, int flags);

    /// <summary>Copies this program and starts the copy as a game that waits for runs. When two start at once, one of them gets to be the game of this folder.</summary>
    static void Start(string home, string key, string folder, string build)
    {
        Directory.CreateDirectory(Home);
        foreach (var old in Directory.GetDirectories(Home))                     // a game can't remove the program that it runs from, so the next start does
            if (old != home && !Lives(old) && (Read(old) != null || Directory.GetCreationTimeUtc(old) < DateTime.UtcNow.AddMinutes(-10)))        // one without its file may just be starting
                try { Directory.Delete(old, true); }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        if (!File.Exists(Path.Combine(home, Whole)))
        {
            foreach (var file in Directory.GetFiles(AppContext.BaseDirectory, "*", SearchOption.AllDirectories))
            {
                string to = Path.Combine(home, Path.GetRelativePath(AppContext.BaseDirectory, file));
                Directory.CreateDirectory(Path.GetDirectoryName(to)!);
                File.Copy(file, to, true);
            }
            File.WriteAllText(Path.Combine(home, Whole), "");
        }
        var start = new ProcessStartInfo("dotnet") { WorkingDirectory = home, RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true };
        foreach (var a in new[] { Path.Combine(home, "citycli.dll"), AsGame, key, folder, build }) start.ArgumentList.Add(a);
        start.Environment.Remove("CITYCLI_TIMES");
        // On Windows a new program gets all that this one can hand on, also what this one writes its answer to, and whoever reads that would wait until the game ends
        nint[] ours = OperatingSystem.IsWindows() ? [GetStdHandle(-10), GetStdHandle(-11), GetStdHandle(-12)] : [];
        foreach (var h in ours) SetHandleInformation(h, 1, 0);
        Process game;
        try { game = Process.Start(start)!; }
        finally { foreach (var h in ours) SetHandleInformation(h, 1, 1); }
        using (game)
            for (var since = Stopwatch.StartNew(); !Lives(home) && !game.HasExited && since.Elapsed.TotalSeconds < 30;) Thread.Sleep(50);       // it writes its file once it can take runs
    }

    /// <summary>The game: takes one run after the other, each a line with the folder it was asked in, the hash of the plan there and the command, and answers with what the command says, its exit code and "error" or "anew".</summary>
    public static int? Serve(string[] args)
    {
        if (args is not [AsGame, var key, _, _]) return null;
        var log = new StreamWriter(Path.Combine(AppContext.BaseDirectory, "log.txt"), false) { AutoFlush = true };
        Console.SetOut(log);
        Console.SetError(log);
        using var pipe = new NamedPipeServerStream("citycli-open-" + key, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
        File.WriteAllText(Path.Combine(AppContext.BaseDirectory, State), $"{Environment.ProcessId} {args[2]} {args[3]}");
        string? plan = null;
        Serves = true;
        while (true)
        {
            if (!pipe.WaitForConnectionAsync().Wait(Unused))
            {
                log.WriteLine($"{DateTime.Now:HH:mm:ss} unused for {Unused.TotalMinutes:0} minutes: ends");
                return 0;
            }
            bool ends = false;
            try
            {
                var order = JsonSerializer.Deserialize<string[]>(new StreamReader(pipe, Encoding.UTF8, false, 1024, true).ReadLine() ?? "[]")!;
                if (order.Length < 3)
                {
                    log.WriteLine($"{DateTime.Now:HH:mm:ss} told to end");
                    return 0;
                }
                string[] answer;
                var began = Stopwatch.StartNew();
                if (plan != null && plan != order[1]) (answer, ends) = (["a file of the city changed", "0", "anew"], true);
                else
                {
                    Directory.SetCurrentDirectory(order[0]);
                    Same = plan != null;
                    try
                    {
                        var (text, code) = Cli.Run(order[2..]);
                        answer = [text, code.ToString(), ""];
                    }
                    catch (Exception e) when (e is CliError or IOException or UnauthorizedAccessException or FormatException) { answer = [e.Message, "2", "error"]; }
                    catch (Exception e) { (answer, ends) = ([e.ToString(), "2", "error"], true); }     // what the game is like after that, nobody knows
                    plan = Plan(CityFiles.FindRoot());                           // after the run: it may have made models
                    Directory.SetCurrentDirectory(AppContext.BaseDirectory);    // Windows removes no folder that a program is in
                }
                log.WriteLine(FormattableString.Invariant($"{DateTime.Now:HH:mm:ss} {began.Elapsed.TotalSeconds:0.0} s  {string.Join(' ', order[2..])}  ->  {answer[1]} {answer[2]}{(ends ? ", and ends" : "")}"));
                var to = new StreamWriter(pipe, new UTF8Encoding(false), 1024, true) { AutoFlush = true };
                to.WriteLine(JsonSerializer.Serialize(answer));
                if (OperatingSystem.IsWindows()) pipe.WaitForPipeDrain();     // elsewhere what is written arrives also after the end is closed
            }
            catch (IOException e) { log.WriteLine($"{DateTime.Now:HH:mm:ss} the one who asked is gone: {e.Message}"); }
            if (ends) return 0;
            pipe.Disconnect();
        }
    }
}
