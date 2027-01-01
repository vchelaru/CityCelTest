using CityCelTest;
using Xunit;

/// <summary>What a player gets when the game stops with an error. The window itself is never shown here: a stand-in takes its place.</summary>
public sealed class CrashTests : IDisposable
{
    readonly string _out = Directory.CreateTempSubdirectory("crash").FullName;
    string Sessions => Path.Combine(_out, "sessions");
    string Crashes => Path.Combine(_out, "crashes");

    public void Dispose()
    {
        Crash.Tell = null;
        Directory.Delete(_out, true);
    }

    [Fact]
    public void A_crash_writes_both_files_and_tells_the_player_where_they_are()
    {
        var told = new List<CrashNote>();
        Crash.Tell = told.Add;
        var session = new SessionLog(Sessions);
        var error = new InvalidOperationException(Crash.Filling("the places", 100, 100, 101, 7), new ArgumentOutOfRangeException("data", "not the correct size"));

        Crash.Write(error, session, Crashes);

        var note = Assert.Single(told);
        Assert.Equal(session.Path, note.Recording);
        Assert.Equal(Crashes, Path.GetDirectoryName(note.Error));
        Assert.True(Path.IsPathFullyQualified(note.Recording!) && Path.IsPathFullyQualified(note.Error));
        Assert.Equal(Built.Line, note.Version);
        Assert.Equal(_out, note.Folder);

        // the recording is closed and ends with the crash, and the file of the error names the commit, the recording, both errors and the sizes
        string recorded = File.ReadAllText(session.Path), written = File.ReadAllText(note.Error);
        Assert.Contains($"commit={SessionLog.Commit}", recorded);
        Assert.Contains(" ! crash InvalidOperationException: filling the places", recorded.TrimEnd('\n').Split('\n')[^1]);
        Assert.Contains($"commit={SessionLog.Commit} recording={Path.GetFileName(session.Path)} ", written);
        Assert.Contains("the buffer has room for 100, the array has 100, and 101 of them were to go in", written);
        Assert.Contains("ArgumentOutOfRangeException: not the correct size", written);

        Assert.Equal("The game stopped because of an error. Please send us these two files, which say what happened:\n\n" +
            $"{session.Path}\n{note.Error}\n\nVersion: {Built.Line}", note.Text);
        Assert.Equal(2, note.Text.Split('\n')[0].Count(c => c is '.' or ':'));             // two sentences
    }

    [Fact]
    public void Before_there_is_a_recording_the_player_is_asked_for_the_one_file()
    {
        var told = new List<CrashNote>();
        Crash.Tell = told.Add;
        Crash.Write(new InvalidOperationException("no graphics"), null, Crashes);
        var note = Assert.Single(told);
        Assert.Null(note.Recording);
        Assert.Contains("recording=none", File.ReadAllText(note.Error));
        Assert.Equal($"The game stopped because of an error. Please send us this file, which says what happened:\n\n{note.Error}\n\nVersion: {Built.Line}", note.Text);
        Assert.Equal(note.Error, note.Paths);
    }

    [Fact]
    public void The_buttons_open_the_folder_and_copy_both_paths_until_it_is_closed()
    {
        var note = new CrashNote("1 Jan 2027 10:00 · 12345678 · net 1", Path.Combine(Sessions, "a.txt"), Path.Combine(Crashes, "b.txt"));
        Assert.Equal(["Open folder", "Copy paths", "Close"], CrashNote.Buttons);
        var pressed = new Queue<int>([1, 0, 1, 2, 0]);
        var did = new List<string>();
        int shown = 0;
        note.Ask(n => { shown++; Assert.Same(note, n); return pressed.Dequeue(); }, f => did.Add("open " + f), t => did.Add("copy " + t));
        Assert.Equal(4, shown);                 // nothing after Close
        string both = Path.Combine(Sessions, "a.txt") + "\n" + Path.Combine(Crashes, "b.txt");
        Assert.Equal(["copy " + both, "open " + _out, "copy " + both], did);

        // a box that can't be shown, or whose window was closed, ends it too
        note.Ask(_ => -1, _ => Assert.Fail("opened"), _ => Assert.Fail("copied"));
    }

    /// <summary>The next starts of the game delete old recordings. The one that a player is asked to send stays.</summary>
    [Fact]
    public void The_recording_of_a_crash_is_not_cleaned_up()
    {
        var now = DateTime.UtcNow;
        string crashed, ended;
        using (var s = new SessionLog(Sessions)) { crashed = s.Path; s.Crashed("ArgumentOutOfRangeException: not the correct size"); }
        using (var s = new SessionLog(Sessions)) ended = s.Path;
        string last;
        using (var s = new SessionLog(Sessions)) last = s.Path;
        foreach (string f in new[] { crashed, ended }) File.SetLastWriteTimeUtc(f, now.AddMinutes(-60));
        SessionLog.CleanUp(Sessions, now);
        Assert.Equal(new[] { crashed, last }.Order(), Directory.GetFiles(Sessions).Order());
    }
}
