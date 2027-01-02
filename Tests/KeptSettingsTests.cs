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
