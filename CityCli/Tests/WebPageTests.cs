using System.Text.RegularExpressions;
using CityCelTest;
using Xunit;

namespace CityCli.Tests;

public class WebPageTests
{
    /// <summary>
    /// A browser that allows less than the shadow map's width (Firefox with privacy.resistFingerprinting: 2048) ended with "OpenGL framebuffer incomplete".
    /// The page asks first and says it in words, with the width the game really has.
    /// </summary>
    [Fact]
    public void The_page_asks_for_the_width_of_the_shadow_map()
    {
        string page = File.ReadAllText(Path.Combine(Folder.Real, "CityWeb", "wwwroot", "index.html"));
        Assert.Equal((CelRenderer.ShadowSize * CelRenderer.CascadeCount).ToString(), Regex.Match(page, @"const Widest = (\d+)").Groups[1].Value);
    }
}
