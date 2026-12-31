using CityCelTest;
using Xunit;

namespace CityCli.Tests;

public class BuiltTests
{
    [Fact]
    public void The_line_says_when_the_commit_was_made_by_its_own_clock_then_the_short_commit_and_the_network_version()
    {
        Assert.Equal("31 Dec 2026 15:58 · c2f2e27d · net 11", Built.Says("2026-12-31T15:58:07-07:00", "c2f2e27d4a2e73b16a4e8132c2f2e27d4a2e73b1", 11));
        Assert.Equal("3 Jan 2027 09:05 · c2f2e27d · net 12", Built.Says("2027-01-03T09:05:00+09:00", "c2f2e27d", 12));
        Assert.Equal("unknown · net 11", Built.Says("fatal: not a git repository", "unknown", 11));
    }

    /// <summary>Without them nobody can tell two computers' games apart.</summary>
    [Fact]
    public void The_game_that_was_built_knows_its_commit_and_when_it_was_made()
    {
        Assert.Matches("^[0-9a-f]{40}$", SessionLog.Commit);
        Assert.Matches(@"^\d{1,2} [A-Z][a-z]{2} \d{4} \d\d:\d\d · [0-9a-f]{8} · net \d+$", Built.Line);
    }
}
