using Xunit;

namespace CityCli.Tests;

/// <summary>The hidden game that stays open between the runs of talk, so that the next one doesn't wait for a game to start.</summary>
public class OpenGameTests
{
    const string Plain = """
        point,place,action,who,details
        a,home,start,,Plain
        ,,say,Dad,One.
        b,,say,Dad,Two.
        ,,end,,
        """;

    [Theory]
    [InlineData(true, "talk", "opening")]
    [InlineData(true, "talk", "--dir", "out/o", "opening", "--only", "arrive")]
    [InlineData(true, "talk", "--places", "Watase")]
    [InlineData(false, "talk", "--places", "Watase", "--text")]
    [InlineData(false, "talk", "--places", "Watase.Sakae")]
    [InlineData(false, "talk", "--places", "Watase", "--type", "clinic")]
    [InlineData(false, "talk")]
    [InlineData(false, "talk", "--dir", "out")]
    [InlineData(false, "talk", "opening", "--alone")]
    [InlineData(false, "talk", "opening", "--help")]
    [InlineData(true, "state", "offer", "paid")]
    [InlineData(false, "state")]
    [InlineData(false, "state", "--dir", "out")]
    [InlineData(false, "state", "offer", "--alone")]
    [InlineData(false, "check", "Sakura")]
    public void It_takes_the_runs_of_talk_that_show_something(bool takes, params string[] args) => Assert.Equal(takes, OpenGame.Takes(args));

    [Theory]
    [InlineData("quests/night.csv", false)]
    [InlineData("talks/test.txt", false)]
    [InlineData("marks.txt", false)]
    [InlineData("states.txt", false)]
    [InlineData("out/talks/night_01.png", false)]
    [InlineData("city.txt", true)]
    [InlineData("clouds.txt", true)]
    [InlineData("towns/Alpha/east.txt", true)]
    [InlineData("buildings/konbini.txt", true)]
    [InlineData("cars/oldhatch.txt", true)]
    [InlineData("Content/Portraits/dad_worried.png", true)]
    public void A_changed_file_starts_a_new_game_unless_talk_reads_it_again_in_every_run(string file, bool anew)
    {
        using var f = new Folder(here: false);
        f.Write(file, "before");
        string before = OpenGame.Plan(f.Root);
        f.Write(file, "after it");
        Assert.Equal(anew, OpenGame.Plan(f.Root) != before);
    }

    [Fact]
    public void Another_build_of_the_program_is_another_game()
    {
        using var f = new Folder(here: false);
        f.Write("bin/citycli.dll", "one");
        string before = OpenGame.Build(Path.Combine(f.Root, "bin"));
        Assert.Equal(before, OpenGame.Build(Path.Combine(f.Root, "bin")));
        f.Write("bin/citycli.dll", "another");
        Assert.NotEqual(before, OpenGame.Build(Path.Combine(f.Root, "bin")));
    }

    /// <summary>The second run costs no loading of the city, and shows what a game that has just started shows.</summary>
    [Fact]
    public void A_run_in_the_game_of_the_run_before_reads_the_quest_again_and_is_like_one_in_a_new_game()
    {
        using var f = QuestTests.City();
        f.Write("quests/plain.csv", Plain);
        var told = f.Draw("talk-again");
        Assert.True(told.Code == 0, told.Text);
        Assert.Equal([
            "waking: morning, row 9: Mom (happy): Good morning, Alex!",
            "night: arrive, row 25: Neighbor: Here we are.",
            "night: arrive, row 27: asks the name, the scene is dark",
            "waking: morning, row 9: Mom (happy): Good day, Alex!",
            "plain: b, row 4: Dad: Two.",
            "the car is at its start",
            "the city was loaded 0 times since the first run",
        ], told.Text.Split('\n').Where(l => !l.Contains("the camera moves") && !l.Contains("after it")));
    }

    /// <summary>
    /// The programs themselves, which nothing else shows: a run starts a game that outlives it and doesn't hold on to what the run writes to, the next run is in that game,
    /// and a changed plan ends it and starts another. Three starts of a game in a town of three streets.
    /// </summary>
    [Fact]
    public void Talk_leaves_a_game_open_for_the_next_run_and_a_changed_plan_starts_another()
    {
        using var f = QuestTests.City();
        f.Write("quests/plain.csv", Plain);
        f.FillModels();
        string home = OpenGame.HomeOf(f.Root, Path.GetDirectoryName(typeof(Cli).Assembly.Location)!, "");
        try
        {
            var first = f.Launch("talk", "plain", "--only", "b");
            Assert.True(first.Code == 0, first.Text);
            Assert.Contains("b, row 4: Dad: Two.", first.Text);
            Assert.Contains("a new game started and stays open, because none was open", first.Text);

            f.Write("quests/plain.csv", Plain.Replace("Two.", "Three."));
            var second = f.Launch("talk", "plain", "--only", "b");
            Assert.Contains("b, row 4: Dad: Three.", second.Text);
            Assert.Contains("in the game that stays open", second.Text);

            f.Write("city.txt", File.ReadAllText(Path.Combine(f.Root, "city.txt")) + "\n# changed\n");
            var third = f.Launch("talk", "plain", "--only", "b");
            Assert.True(third.Text.Contains("b, row 4: Dad: Three.") && third.Text.Contains("a new game started and stays open, because a file of the city changed"), third.Text);

            Assert.Contains("unknown option --nope", f.Launch("talk", "plain", "--nope").Text);
        }
        finally
        {
            OpenGame.End(home);
        }
        Assert.False(OpenGame.Lives(home));
    }
}
