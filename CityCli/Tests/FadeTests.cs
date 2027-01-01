using Xunit;

namespace CityCli.Tests;

/// <summary>What the picture of the street shares with all that lies over it: the dark of a scene, and its sharpness.</summary>
[Collection("pictures")]
public class FadeTests
{
    /// <summary>One picture for everything: finer dials stand out of a coarse street.</summary>
    [Fact]
    public void The_dials_are_as_sharp_as_the_street_beside_them()
    {
        using var f = new Folder(Folder.Plan[..Folder.Plan.IndexOf("hub Beta")], here: false);
        var (text, code) = f.Draw("dial-sharpness");
        Assert.True(code == 0, text);
        Assert.Equal(["2x: 2560 x 1440", "1.5x: 1920 x 1080", "1x: 1280 x 720", "0.75x: 960 x 540", "0.5x: 640 x 360", "dials as coarse as the scene"], text.Split('\n'));
    }

    /// <summary>The clock and the rest of what lies over the street once stayed in the dark of a bed and of a scene. What a scene says in the dark has to be read.</summary>
    [Fact]
    public void When_the_picture_fades_to_black_the_clock_and_the_dials_go_with_it_and_only_a_talk_stays()
    {
        using var f = new Folder(Folder.Plan[..Folder.Plan.IndexOf("hub Beta")] + "place home on Side at 20 west", here: false);
        f.Write("quests/night.csv", "point,place,action,who,details\nhome,home,start,,Night\n,,fade,,out\n,,say,Dad,Are you awake?\n,,end,,");
        var (text, code) = f.Draw("fade-on-top");
        Assert.True(code == 0, text);
        var seen = text.Split('\n').Select(l => l.Split(": ")).ToDictionary(l => l[0], l => l[1].Split(", ").Select(p => int.Parse(p.Split(' ')[^1])).ToArray());
        Assert.True(seen["light"].All(b => b > 300), text);                     // there is something to go dark
        Assert.True(seen["half"].All(b => b is > 100 and < 400), text);         // half of it, as the street
        Assert.All(seen["light"][1..3].Zip(seen["half"][1..3]), p => Assert.True(Math.Abs(p.First - 2 * p.Second) < 16, text));      // the speedometer and the small map dim too. They vanished as a fade began
        Assert.True(seen["black"].All(b => b == 0), text);
        Assert.True(seen["covered"].Length == 8 && seen["covered"].All(b => b == 0), text);        // at 0.5x and 2x, and from the first frame after the window got another size
        Assert.True(seen["talk"][0] > 600 && seen["talk"][1] == 0, text);
    }
}
