using System.Globalization;

namespace CityCelTest;

/// <summary>What the game wrote before it stopped with an error: all of it in a file of its own in out/crashes, and one line in the recording of the drive.</summary>
public static class Crash
{
    public static string Folder => Path.Combine(CityFiles.Root, "out", "crashes");
    static int _wrote;

    /// <summary>Errors on any thread that nobody catches. session: the recording at that time.</summary>
    public static void Watch(Func<SessionLog?> session) => AppDomain.CurrentDomain.UnhandledException += (_, e) => Write(e.ExceptionObject, session());

    /// <summary>Always false: as the filter of a catch it runs before anything is cleaned up, and the error goes on as if nobody had looked at it.</summary>
    public static bool Write(object error, SessionLog? session)
    {
        if (Interlocked.Exchange(ref _wrote, 1) != 0) return false;             // the same one comes from the filter and from Watch
        try
        {
            var now = DateTime.Now;
            string line = error is Exception e ? $"{e.GetType().Name}: {e.Message}" : $"{error}";
            Directory.CreateDirectory(Folder);
            var path = Path.Combine(Folder, now.ToString("yyyy-MM-dd_HH-mm-ss-fff", CultureInfo.InvariantCulture) + ".txt");
            File.WriteAllText(path, $"time={now.ToString("yyyy-MM-ddTHH:mm:sszzz", CultureInfo.InvariantCulture)} commit={SessionLog.Commit} recording={Path.GetFileName(session?.Path) ?? "none"} thread={Thread.CurrentThread.Name ?? $"{Environment.CurrentManagedThreadId}"}\n{error}\n");
            session?.Crashed(line.ReplaceLineEndings(" "));
            Console.Error.WriteLine($"The game crashed. The error is in {path}");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }        // the error itself is what counts
        return false;
    }
}
