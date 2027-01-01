using System.Globalization;

namespace CityCelTest;

/// <summary>
/// What the player is told when the game stops with an error: that it stopped, and which two files say why. A window of the system shows it (CrashBox), because the game's own
/// drawing may be what failed. Nothing of it goes anywhere but to that screen, the console and the player's own files: the paths have the name of their account in them.
/// </summary>
/// <param name="Version">Built.Line.</param>
/// <param name="Recording">Null: the game stopped before it recorded.</param>
/// <param name="Error">The file in out/crashes.</param>
public sealed record CrashNote(string Version, string? Recording, string Error)
{
    public const string Title = "CityCelTest stopped", OpenFolder = "Open folder", CopyPaths = "Copy paths", Close = "Close";
    /// <summary>The buttons, by the number that Ask's box answers with. Enter is the first and Esc the last.</summary>
    public static readonly string[] Buttons = [OpenFolder, CopyPaths, Close];

    /// <summary>What Copy paths puts on the clipboard: a path in each line.</summary>
    public string Paths => Recording == null ? Error : Recording + "\n" + Error;

    /// <summary>What Open folder opens: out, with sessions and crashes in it.</summary>
    public string Folder => Path.GetDirectoryName(Path.GetDirectoryName(Error)) ?? "";

    public string Text => (Recording == null
        ? "The game stopped because of an error. Please send us this file, which says what happened:"
        : "The game stopped because of an error. Please send us these two files, which say what happened:")
        + $"\n\n{Paths}\n\nVersion: {Version}";

    /// <summary>Shows it until Close, Esc or a closed window. box: shows the text with the buttons and answers with the number of the chosen one, or below 0 when it can't show anything.</summary>
    public void Ask(Func<CrashNote, int> box, Action<string> open, Action<string> copy)
    {
        while (true)
            switch (box(this))
            {
                case 0: open(Folder); break;
                case 1: copy(Paths); break;
                default: return;
            }
    }
}

/// <summary>What the game wrote before it stopped with an error: all of it in a file of its own in out/crashes, and one line in the recording of the drive.</summary>
public static class Crash
{
    public static string Folder => Path.Combine(CityFiles.Root, "out", "crashes");
    static int _wrote;

    /// <summary>--crash: the game stops on purpose at its first picture of the city, with an error as in issue 79, to try what a player gets then. See CelRenderer.Draw.</summary>
    public static bool OnPurpose;

    /// <summary>The message of an error out of VertexBuffer.SetData, which itself names neither the buffer nor a size. room: what the buffer was made for. given: the length of the array. count: how many of it were to go in.</summary>
    public static string Filling(string buffer, int room, int given, int count, int batches) =>
        $"filling {buffer}: the buffer has room for {room}, the array has {given}, and {count} of them were to go in (0 or more than either fails). {batches} batches were drawn";

    /// <summary>Shows the player where the files are, after they are written. Null: a run without a window, which only writes it to the console.</summary>
    public static Action<CrashNote>? Tell;

    /// <summary>Errors on any thread that nobody catches. session: the recording at that time.</summary>
    public static void Watch(Func<SessionLog?> session) => AppDomain.CurrentDomain.UnhandledException += (_, e) => Write(e.ExceptionObject, session());

    /// <summary>Always true. As the filter of a catch it runs before anything is cleaned up: the recording is still open, and so is the window.</summary>
    public static bool Write(object error, SessionLog? session)
    {
        if (Interlocked.Exchange(ref _wrote, 1) == 0) Write(error, session, Folder);            // the same one comes from the filter and from Watch
        return true;
    }

    /// <summary>folder: for the file with the error.</summary>
    public static void Write(object error, SessionLog? session, string folder)
    {
        try
        {
            var now = DateTime.Now;
            string line = error is Exception e ? $"{e.GetType().Name}: {e.Message}" : $"{error}";
            Directory.CreateDirectory(folder);
            var path = Path.Combine(folder, now.ToString("yyyy-MM-dd_HH-mm-ss-fff", CultureInfo.InvariantCulture) + ".txt");
            File.WriteAllText(path, $"time={now.ToString("yyyy-MM-ddTHH:mm:sszzz", CultureInfo.InvariantCulture)} commit={SessionLog.Commit} recording={Path.GetFileName(session?.Path) ?? "none"} thread={Thread.CurrentThread.Name ?? $"{Environment.CurrentManagedThreadId}"}\n{error}\n");
            session?.Crashed(line.ReplaceLineEndings(" "));
            var note = new CrashNote(Built.Line, session?.Path, path);
            Console.Error.WriteLine($"{error}\n\n{note.Text}");
            Tell?.Invoke(note);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }        // the error itself is what counts
    }
}
