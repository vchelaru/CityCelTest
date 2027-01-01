using CityCelTest;
using Xunit;

public class HintsShownTests
{
    [Fact]
    public void The_key_hints_are_on_until_somebody_switches_them_off_and_that_is_kept_beside_the_rest()
    {
        string file = Path.Combine(Directory.CreateTempSubdirectory("hints").FullName, "out", "settings.txt");
        KeptSettings.Write(file, "name", "Alex");
        var hints = new HintsShown(file);
        Assert.Equal((true, "Key hints: on"), (hints.On, hints.Text));
        hints.Turn();
        Assert.Equal((false, "Key hints: off"), (hints.On, hints.Text));
        Assert.Equal((false, "Alex"), (new HintsShown(file).On, KeptSettings.Read(file, "name")));
        new HintsShown(file).Turn();
        Assert.True(new HintsShown(file).On);
    }

    [Fact]
    public void Without_a_file_they_are_on_again_at_the_next_start()
    {
        var hints = new HintsShown();
        hints.Turn();
        Assert.False(hints.On);
        hints.Reset();
        Assert.True(hints.On);
    }

    [Fact]
    public void While_they_are_off_the_screen_names_the_key_or_the_button_that_brings_them_back()
    {
        Assert.Equal("Key hints are off. I: show them", HintsShown.Off());
        Assert.Equal("Key hints are off. Press right stick: show them", HintsShown.Off(PadNames.Of(HintsShown.Button, PadKind.Nintendo)));
    }
}
