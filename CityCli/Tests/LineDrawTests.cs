using CityCelTest;
using Xunit;

namespace CityCli.Tests;

public class LineDrawTests
{
    /// <summary>Each distance of a model had a draw of its own for its outlines, 16 of Sakura's 321 draws and 17 of Tenjin's 498.</summary>
    [Fact]
    public void Farther_copies_share_the_draw_of_the_nearer_ones_while_that_adds_few_edges()
    {
        int[] edges = [900, 400, 400, 100, 0, 0], copies = [1, 2, 3, 4, 50, 0];
        // 500 x 2 + 500 x 3 = 2500 more edges are in, 800 x 4 on top are over the limit
        Assert.Equal(3, CelRenderer.LinesUntil(edges, copies, 0, 6));
        // a level without edges had no draw and gets none
        Assert.Equal(4, CelRenderer.LinesUntil(edges, copies, 3, 6));
        // another model begins at 2
        Assert.Equal(2, CelRenderer.LinesUntil(edges, copies, 0, 2));
        // a row of a hundred far copies stays a draw of its own
        Assert.Equal(1, CelRenderer.LinesUntil([900, 100], [1, 100], 0, 2));
        Assert.Equal(2, CelRenderer.LinesUntil([900, 100], [1, 3], 0, 2));
    }
}
