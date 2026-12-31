using Xunit;

namespace CityCli.Tests;

[Collection("pictures")]
public class CasterEndTests
{
    /// <summary>
    /// Mark 84: 2 more than the depth means that it moves, and from 1.5 on the shader reads it so. Woods beyond the end of the map wrote their depth of 1.5 and more,
    /// and were dark in a patch that turned with the camera.
    /// </summary>
    [Fact]
    public void What_stands_beyond_the_end_of_a_shadow_map_does_not_count_as_what_moves()
    {
        using var f = new Folder(Folder.Plan[..Folder.Plan.IndexOf("hub Beta")], here: false);
        Assert.Equal(("0.5 1 2.5 3", 0), f.Draw("caster-end"));
    }
}
