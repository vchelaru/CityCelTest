using CityCelTest;
using Microsoft.Xna.Framework;
using Xunit;

public class MergingTests
{
    /// <summary>The graphics card works out every corner that a triangle names, so a corner that comes twice costs twice.</summary>
    [Fact]
    public void Corners_that_are_the_same_in_everything_become_one_and_all_triangles_stay()
    {
        SolidVertex At(float x, float y, Color light) => new() { Position = new(x, y, 0), Light = light };
        // two triangles of a square with three corners each, and one beside them in another color
        SolidVertex[] v = [At(0, 0, Color.Red), At(1, 0, Color.Red), At(1, 1, Color.Red), At(0, 0, Color.Red), At(1, 1, Color.Red), At(0, 1, Color.Red), At(0, 0, Color.Blue), At(0, 1, Color.Blue), At(-1, 0, Color.Blue)];
        var merging = new CelModel.Merging(v.Length);
        for (int i = 0; i < v.Length; i++) merging.Add(v, i);
        var kept = merging.Kept(v);
        Assert.Equal(7, kept.Length);
        for (int i = 0; i < v.Length; i++) Assert.Equal((v[i].Position, v[i].Light), (kept[merging.Of[i]].Position, kept[merging.Of[i]].Light));
    }
}
