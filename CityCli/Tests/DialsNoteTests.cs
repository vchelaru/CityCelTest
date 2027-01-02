using CityCelTest;
using Microsoft.Xna.Framework;
using Xunit;

public class DialsNoteTests
{
    [Fact]
    public void The_recording_says_broken_when_the_middle_of_a_dial_lets_the_scene_through()
    {
        var blue = new Color(30, 40, 90, 255);
        Assert.Equal("dials why=new picture=1920x1044 middles=1e285aff,1e285aff shapes=118/16", Dashboard.DrawnNote("new", new(1920, 1044), [blue, blue], "118/16"));
        Assert.EndsWith(" broken=yes", Dashboard.DrawnNote("size", new(1920, 1044), [blue, new Color(0, 0, 0, 0)], "118/16"));
    }
}
