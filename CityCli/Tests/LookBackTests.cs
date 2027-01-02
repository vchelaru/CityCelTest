using Xunit;

namespace CityCli.Tests;

/// <summary>In reverse the driving camera looks back by itself. It took the place of a mirror. What counts as reversing is in Tests/RearLookTests.cs.</summary>
[Collection("pictures")]
public class LookBackTests
{
    [Fact]
    public void In_reverse_the_view_is_cut_to_the_back_and_what_is_held_braking_a_reset_and_a_talk_come_first()
    {
        using var f = new Folder(Folder.Plan[..Folder.Plan.IndexOf("hub Beta")] + "place home on Side at 20 west", here: false);
        f.Write("quests/night.csv", "point,place,action,who,details\nhome,home,start,,Night\n,,say,Dad,Are you awake?\n,,end,,");
        var (text, code) = f.Draw("look-back");
        Assert.True(code == 0, text);
        Assert.Equal(["braked to a stop: 0", "S for a moment, then W: 0", "S: there, 0 frames between, the eye stays", "S held: 180", "pixels of a mirror: 0", "and the right arrow: 90", "let go: 180", "stands: 180", "W: there, 0 frames between, the eye stays", "W held: 0", "S at a wall: there, 0 frames between, the eye stays",
            "left trigger held: 180", "and the right stick ahead: 0", "let go: 180", "R: 0", "left trigger held: 180", "somebody talks: True", "in the talk: 0"], text.Split('\n'));
    }
}
