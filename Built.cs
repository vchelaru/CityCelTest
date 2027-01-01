using System.Globalization;
using System.Reflection;

namespace CityCelTest;

/// <summary>Which version of the game this is, in one line for a corner of the loading screen and of the window of Esc: two computers with the same line have the same game.</summary>
public static class Built
{
    /// <summary>When the commit was made, as git writes it. Directory.Build.props puts it into the assembly at every build, so that a browser has it too. Empty where there was no git.</summary>
    public static string Time { get; } = typeof(Built).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().FirstOrDefault(a => a.Key == "CommitTime")?.Value ?? "";

    public static string Line { get; } = Says(Time, SessionLog.Commit, Online.Same.Version);

    /// <summary>The same as numbers, which a host sends so that two games that differ can say whose is older.</summary>
    public static Online.Build Here { get; } = Of(Time, SessionLog.Commit);

    const string Clock = "yyyy-MM-dd'T'HH:mm:sszzz";

    public static Online.Build Of(string time, string commit)
    {
        bool timed = DateTimeOffset.TryParseExact(time, Clock, CultureInfo.InvariantCulture, DateTimeStyles.None, out var made);
        return new(timed ? (uint)made.ToUnixTimeSeconds() : 0, timed ? (sbyte)(made.Offset.TotalMinutes / 15) : (sbyte)0,
            commit.Length >= 8 && uint.TryParse(commit.AsSpan(0, 8), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out uint hex) ? hex : 0);
    }

    /// <summary>The line of another computer's game. Null: it is from before games sent it.</summary>
    public static string Says(Online.Build? build, int net) => build is not { } b ? "not sent" :
        Says(b.Time == 0 ? "" : DateTimeOffset.FromUnixTimeSeconds(b.Time).ToOffset(TimeSpan.FromMinutes(b.Zone * 15)).ToString(Clock, CultureInfo.InvariantCulture), b.Commit == 0 ? "unknown" : b.Commit.ToString("x8"), net);

    /// <summary>The time stays by the clock of whoever made the commit, so that it reads the same everywhere. time: 2026-12-31T15:58:00-07:00, and left out when it isn't one.</summary>
    public static string Says(string time, string commit, int net)
    {
        string when = DateTimeOffset.TryParseExact(time, Clock, CultureInfo.InvariantCulture, DateTimeStyles.None, out var made) ? made.ToString("d MMM yyyy HH:mm", CultureInfo.InvariantCulture) + " · " : "";
        return $"{when}{(commit.Length > 8 ? commit[..8] : commit)} · net {net}";
    }
}
