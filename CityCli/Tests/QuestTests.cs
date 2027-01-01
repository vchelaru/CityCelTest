using Xunit;

namespace CityCli.Tests;

/// <summary>The quests of quests/ in the game.</summary>
public class QuestTests
{
    static readonly string Plan = Folder.Plan[..Folder.Plan.IndexOf("hub Beta")] + """
        place home on Side at 20 west
        place doctor on Back at 100 north
        """;
    const string Night = """
        point,place,action,who,details
        home,home,start,,Night
        ,,fade,,out
        ,,hour,,23:30
        ,,weather,,storm
        ,,traffic,,none
        ,,car,,oldhatch
        ,,lights,,off
        ,,lights,,on
        ,,look,,
        ,,fade,,in 0.2
        ,,say,Dad (worried),"Is it time, dear?"
        ,doctor,look,,home 0.2
        ,,wait,,0.1
        ,,lights,,on
        ,,say,Neighbor,"Get in, ""now""!"
        ,,fade,,out 0.2
        drive,home,car,,oldhatch
        ,,traffic,,normal
        ,,fade,,in 0.2
        ,,fail,Dad,hit over 5: Be sure to drive safely.
        ,,fail,Mom,off the way over 30: Let's get there quickly!
        ,doctor,drive,,Drive to the doctor
        arrive,,look,,
        ,,say,Neighbor,Here we are.
        ,,fade,,out 0.2
        ,,ask,,name
        ,,end,,waking
        """;
    const string Morning = """
        point,place,action,who,details
        morning,home,start,,Morning
        ,,fade,,out
        ,,hour,,"9:00, goes on"
        ,,weather,,clear
        ,,car,,
        ,,look,,
        ,,fade,,in 0.2
        ,,say,Mom (happy),"Good morning, {player}!"
        ,,look,,"car, in 0.5"
        ,,end,,
        """;

    static Folder City()
    {
        var f = new Folder(Plan);
        f.Write("quests/night.csv", Night);
        f.Write("quests/waking.csv", Morning);
        return f;
    }

    [Theory]
    [InlineData("keys")]
    [InlineData("pad")]
    public void A_quest_plays_from_the_window_of_Esc_to_its_end_and_a_hard_hit_or_a_detour_starts_its_drive_over(string with)
    {
        using var f = City();
        var told = f.Draw("quest", with);
        Assert.True(told.Code == 0, told.Text);
        const string day = "14:00, rain 0.0, wind 12, car 0, damage 0, traffic normal, dark 0.0, clock goes, lights as ever, engine on;", night = "rain 0.8, wind 26, car 2, ", ride = "at 158 70: 23:00, " + night + "damage 0, traffic normal, dark 0.0, clock stands, lights 2 lit, engine on; quest [Night / Drive to the doctor]";
        Assert.Equal($"""
            before: {day}
            Main Stories
            Stories Night
            Stories Morning
            first: 23:00, {night}damage 0, traffic none, dark 0.0, clock stands, lights 1 lit, engine off; talk Dad: Is it time, dear? (more)
            second: 23:00, {night}damage 0, traffic none, dark 0.0, clock stands, lights 2 lit, engine off; talk Neighbor: Get in, "now"! (more)
            drive, {ride}
            gas: drives
            keys: {(with == "pad" ? "RT, LT, Left stick" : "W, S, A D")} True, after some seconds False
            hit: damage 5, goes on
            hit: damage 11, fails
            hit: 12:00, {night}damage 11, traffic normal, dark 1.0, clock stands, lights 2 lit, engine on; talk Dad: Be sure to drive safely. (more)
            again, {ride}
            a wrong turn: goes on
            detour: 23:00, {night}damage 0, traffic normal, dark 1.0, clock stands, lights 2 lit, engine on; talk Mom: Let's get there quickly! (more)
            once more, {ride}
            arrived: 23:00, {night}damage 0, traffic normal, dark 0.0, clock stands, lights 2 lit, engine on; talk Neighbor: Here we are. (more)
            asks: 23:00, {night}damage 0, traffic normal, dark 1.0, clock stands, lights 2 lit, engine on;
            no name: Type your name first, in English letters or digits.
            typed: {(with == "pad" ? "AB" : "WR")}, stands
            morning: 9:00, rain 0.0, wind 12, car 0, damage 0, traffic normal, dark 0.0, clock stands, lights as ever, engine off; talk Mom: Good morning, {(with == "pad" ? "AB" : "WR")}! (more)
            the camera goes to the car without a cut
            after: {day.Replace("14:00", "9:00")}
            """, told.Text);
    }

    [Fact]
    public void Check_and_talk_refuse_a_quest_with_a_name_that_is_on_no_map()
    {
        using var f = City();
        f.Write("quests/night.csv", Night.Replace("arrive,,look", "arrive,\"100,50\",look"));
        foreach (var command in new[] { "check", "talk" })
        {
            var told = f.Run(command);
            Assert.Equal(1, told.Code);
            Assert.Contains("quests/night.csv, row 24: there is no place '100,50' on any map", told.Text);
        }
    }

    /// <summary>More than fit: the list moves along with the chosen one, which is always in view.</summary>
    [Theory]
    [InlineData("keys")]
    [InlineData("pad")]
    public void The_list_of_stories_shows_every_file_and_scrolls(string with)
    {
        using var f = new Folder(Plan);
        for (int i = 1; i <= 30; i++) f.Write($"quests/s{i:00}.csv", $"point,place,action,who,details\na,home,start,,Story number {i}\n,,say,Dad,Number {i}.\n,,end,,");
        var told = f.Draw("stories", with);
        Assert.True(told.Code == 0, told.Text);
        Assert.Equal($"""
            first: Story number 1, 1 to 7, {(with == "pad" ? "D-pad: choose     A: start     B: back" : "Up, Down: choose     Enter: start     Esc: back")}
            6 down: Story number 7, 1 to 7
            7 down: Story number 8, 2 to 8
            29 down: Story number 30, 24 to 30
            30 down: Back, 24 to 30
            31 down: Story number 1, 1 to 7
            2 up: Story number 30, 24 to 30
            9 up: Story number 23, 23 to 29
            the wheel: Story number 24, 24 to 30
            back: Main Resume
            begins: Number 8.
            leave: Main Leave the story: Story number 8
            left: closed, nothing plays
            """, told.Text);
    }

    /// <summary>A leftover would show in the free drive after it.</summary>
    [Fact]
    public void Left_at_any_row_it_leaves_nothing_behind()
    {
        using var f = City();
        var told = f.Draw("quest-left");
        Assert.True(told.Code == 0, told.Text);
        Assert.Equal("all as before", told.Text);
    }
}
