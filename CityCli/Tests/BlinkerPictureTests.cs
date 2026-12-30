using Xunit;

namespace CityCli.Tests;

[Collection("pictures")]
public class BlinkerPictureTests
{
    /// <summary>The lit part of a blinker is a model of its own. The thick line around a car was drawn over it, as if there were no car.</summary>
    [Fact]
    public void A_lit_blinker_has_the_fine_lines_of_its_car()
    {
        using var f = new Folder(File.ReadAllText(Path.Combine(Folder.Real, "Tests", "tiny_town.txt")), here: false);
        var (text, code) = f.Draw("blinker");
        Assert.True(code == 0 && text != "no car", text);
        var n = text.Split(' ').Select(int.Parse).ToArray();
        Assert.True(n[1] > 500, text);                    // the lamp is in the picture, and lit
        Assert.True(n[0] < 350, text);                    // 212, and 686 with the thick line
    }
}
