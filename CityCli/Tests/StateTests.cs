using CityCelTest;
using Xunit;

namespace CityCli.Tests;

/// <summary>Named moments of the game, see states.txt.</summary>
public class StateTests(Xunit.Abstractions.ITestOutputHelper output)
{
    [Fact]
    public void A_state_shows_what_it_says_and_leaves_nothing_in_the_next_one()
    {
        using var f = JobRunTests.Town();
        f.Write("states.txt", """
            state offer
              label 1 THE OFFER
              at flowers
              hour 9:30
              money 3990
              finished roses
              shows offer roses
            state esc
              at cafe
              money 120
              shows esc
            state over
              at inn
              hour 21:00
              money 7
              shows wrap-up A load of roses 6720 30
            state paid
              at inn
              money 1000
              shows paid 500
            state plain
              at cafe
              hour 11:00
              mode free
            """);
        var told = f.Draw("states", "offer", "esc", "over", "paid", "plain");
        output.WriteLine(told.Text);
        Assert.True(told.Code == 0, told.Text);
        var said = told.Text.Split('\n').Select(l => l.Split(": ", 2)).ToDictionary(l => l[0], l => l[1]);
        Assert.StartsWith("1 THE OFFER: [Roses | ¥1,000 + ¥100 per 100 m | [Yes] | [No]]", said["offer"]);
        Assert.Contains("money ¥3,990; 9:30; story, , hints M,", said["offer"]);
        Assert.StartsWith("esc: [Main Resume: ", said["esc"]);
        Assert.DoesNotContain("Your money", said["esc"]);                   // the price tag says it
        Assert.Contains("money ¥120", said["esc"]);
        Assert.Contains("; story, , hints", said["esc"]);
        Assert.StartsWith("over: [A load of roses / Done! / Paid to you +¥6,720 / ", said["over"]);
        Assert.Contains("21:0", said["over"]);
        Assert.Contains("paid: money ¥1,000 +¥500;", told.Text);          // the receipt is out and has not counted over yet
        Assert.StartsWith("plain: money ¥999,999,999; 11:00; free, , hints M, J, G,", said["plain"]);          // no window, no plate, no gain, the other purse
        Assert.Contains("Roses | ¥1,000", said["--state"]);
        Assert.Contains("money ¥3,990", said["--state"]);
        Assert.Equal("no window, no mode, 0 finished", said["a new game after it"]);
    }

    [Theory]
    [InlineData("label x", "states.txt:1: 'label x': a state begins with state <name>")]
    [InlineData("state a\nhour 9", "states.txt:2: 'hour 9': write an hour such as 9:30")]
    [InlineData("state a\nmoney ten", "'ten' is no amount of yen")]
    [InlineData("state a\nshows dance", "write shows offer <quest>")]
    [InlineData("state a\nshows wrap-up 10 20", "write shows offer <quest>")]
    [InlineData("state a\nshows esc\nshows paid 5", "one thing shows at most")]
    [InlineData("state a\nstate a", "there is a state with this name already")]
    public void A_mistake_is_named_with_its_line(string text, string says) => Assert.Contains(says, Assert.Throws<FormatException>(() => GameState.Parse(text)).Message);

    /// <summary>A quest, a place or a weather that is gone is named when the state is asked for.</summary>
    [Fact]
    public void The_states_of_the_city_have_their_places_and_quests()
    {
        var states = GameState.Parse(File.ReadAllText(Path.Combine(Folder.Real, "states.txt")));
        var played = Directory.GetFiles(Path.Combine(Folder.Real, "quests"), "*.csv").Select(Path.GetFileNameWithoutExtension).ToHashSet();
        Assert.All(states.SelectMany(s => s.Finished.Concat(s.Shows is "offer" or "quest" ? [s.What] : [])), q => Assert.Contains(q, played));
        Assert.Contains("offer", states.Select(s => s.Name));
    }
}
