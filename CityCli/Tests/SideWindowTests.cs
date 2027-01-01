using CityCelTest;
using Microsoft.Xna.Framework;
using Xunit;

namespace CityCli.Tests;

/// <summary>Which walls of a house have a window that the night can light.</summary>
public class SideWindowTests
{
    /// <summary>
    /// The old town houses had panes only at their front: seen from the side, where a street bends or a lot beside them is open, they were
    /// dark all night among lit neighbors (mark 103, 2,821 houses). The barred window of each side has a paper screen behind it now.
    /// </summary>
    [Theory]
    [InlineData("machiya_54"), InlineData("machiya_64"), InlineData("machiya_74"), InlineData("tsumairi"), InlineData("sangai"), InlineData("hiraya"), InlineData("kurashop"), InlineData("mushiko")]
    public void An_old_town_house_has_a_window_to_light_on_each_side(string house)
    {
        foreach (string name in new[] { house, "far_" + house })
        {
            var file = new MeshFile(CityFiles.Model(name), Folder.Materials);
            NightPaint.Tag(name, file);
            // over 230 in the shadow color: a window, see NightPS in Cel.fx. Each pane has its number in the middle color
            var panes = file.Corners.Where(c => c.Shade.A > 230).GroupBy(c => c.Mid.A).Select(g => (Min: g.Aggregate(new Vector3(1e9f), (m, c) => Vector3.Min(m, c.Position)), Max: g.Aggregate(new Vector3(-1e9f), (m, c) => Vector3.Max(m, c.Position))));
            // a pane in a side wall is thin across the house, which is x
            var sides = panes.Where(p => p.Max.X - p.Min.X < p.Max.Y - p.Min.Y).ToArray();
            Assert.True(sides.Any(p => p.Max.X < 0), $"{name} has no window in its left side");
            Assert.True(sides.Any(p => p.Min.X > 0), $"{name} has no window in its right side");
        }
    }
}
