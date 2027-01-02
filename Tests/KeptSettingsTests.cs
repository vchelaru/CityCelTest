using CityCelTest;
using Xunit;

public class KeptSettingsTests
{
    [Fact]
    public void The_name_and_the_sharpness_are_kept_beside_each_other()
    {
        string file = Path.Combine(Directory.CreateTempSubdirectory("settings").FullName, "out", "settings.txt");
        KeptSettings.Write(file, "name", "Ann B");
        new Sharpness(file, 2).Turn(1);
        KeptSettings.Write(file, "name", "Alex");
        Assert.Equal(("Alex", 1.5f), (KeptSettings.Read(file, "name"), new Sharpness(file, 2).Now));
        Assert.Null(KeptSettings.Read(file, "other"));
    }

    /// <summary>Restart of the title screen: the quests that were played and the money of Story Mode with what it bought go. The name, the settings and all of Free Mode stay.</summary>
    [Fact]
    public void A_story_that_begins_anew_loses_its_lines_and_no_others()
    {
        string file = Path.Combine(Directory.CreateTempSubdirectory("settings").FullName, "out", "settings.txt");
        var look = new PaintLook("Red", "red", "white", 100);
        KeptSettings.Write(file, "name", "Alex");
        new Sharpness(file, 2).Turn(1);
        new Purse(1000, file).Earn(50);
        new Mods(new Purse(1000, file), file).Buy("cars/kei.txt", Mods.RamBar, 10);
        Assert.False(KeptSettings.HasStory(file));
        KeptSettings.ForgetStory(file);
        string free = File.ReadAllText(file);
        KeptSettings.Write(file, "finished", "opening tofu");
        CarsKept.Write(file, "played", [("tofu_job", "12")]);
        CarsKept.Write(file, "said", [("tofu_job", "hint")]);
        var purse = new Purse(300, file, "story_");
        purse.Earn(700);
        Assert.True(new PaintJobs(purse, file, [look], "story_").Paint("cars/kei.txt", look));
        Assert.True(new Mods(purse, file, "story_").Buy("cars/kei.txt", Mods.RamBar, 10));
        new Bought("gas", file, "story_").Buy("station", 3);
        new Bought("repair", file, "story_").Buy("shop", 20);
        Assert.True(KeptSettings.HasStory(file));
        KeptSettings.ForgetStory(file);
        Assert.False(KeptSettings.HasStory(file));
        Assert.Equal(free, File.ReadAllText(file));
        var now = new Purse(300, file, "story_");
        Assert.Equal((300, false, false, 0, 1040), (now.Money, new PaintJobs(now, file, [look], "story_").Owns("cars/kei.txt", look), new Mods(now, file, "story_").Owns("cars/kei.txt", Mods.RamBar), new Bought("gas", file, "story_").At("station"), new Purse(1000, file).Money));
    }

    [Fact]
    public void A_file_with_a_line_that_holds_nothing_has_no_story()
    {
        string file = Path.Combine(Directory.CreateTempSubdirectory("settings").FullName, "out", "settings.txt");
        KeptSettings.Write(file, "finished", "");
        Assert.False(KeptSettings.HasStory(file));
        Assert.False(KeptSettings.HasStory(null));
    }

    [Fact]
    public void A_player_begins_at_1x_on_every_desktop_and_at_half_in_a_browser_and_what_was_chosen_stays()
    {
        string file = Path.Combine(Directory.CreateTempSubdirectory("settings").FullName, "out", "settings.txt");
        Assert.Equal((1, .5f), (new Sharpness(file, Sharpness.Begins(browser: false)).Now, new Sharpness(null, Sharpness.Begins(browser: true)).Now));
        foreach (float kept in Sharpness.Steps)
        {
            KeptSettings.Write(file, "sharpness", FormattableString.Invariant($"{kept}"));
            Assert.Equal(kept, new Sharpness(file, Sharpness.Begins(browser: false)).Now);
        }
    }

    [Fact]
    public void Without_a_file_nothing_is_kept()
    {
        KeptSettings.Write(null, "name", "Alex");
        Assert.Null(KeptSettings.Read(null, "name"));
    }
}
