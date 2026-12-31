using System.Globalization;
using System.Reflection;

namespace CityCelTest;

/// <summary>Which version of the game this is, in one line for a corner of the loading screen and of the window of Esc: two computers with the same line have the same game.</summary>
public static class Built
{
    /// <summary>When the commit was made, as git writes it. Directory.Build.props puts it into the assembly at every build, so that a browser has it too. Empty where there was no git.</summary>
    public static string Time { get; } = typeof(Built).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().FirstOrDefault(a => a.Key == "CommitTime")?.Value ?? "";

    public static string Line { get; } = Says(Time, SessionLog.Commit, Online.Same.Version);

    /// <summary>The time stays by the clock of whoever made the commit, so that it reads the same everywhere. time: 2026-12-31T15:58:00-07:00, and left out when it isn't one.</summary>
    public static string Says(string time, string commit, int net)
    {
        string when = DateTimeOffset.TryParseExact(time, "yyyy-MM-dd'T'HH:mm:sszzz", CultureInfo.InvariantCulture, DateTimeStyles.None, out var made) ? made.ToString("d MMM yyyy HH:mm", CultureInfo.InvariantCulture) + " · " : "";
        return $"{when}{(commit.Length > 8 ? commit[..8] : commit)} · net {net}";
    }
}
