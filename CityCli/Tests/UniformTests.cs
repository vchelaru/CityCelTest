using System.Text;
using System.Text.RegularExpressions;
using CityCelTest;
using Microsoft.Xna.Framework;
using Xunit;

namespace CityCli.Tests;

public class UniformTests
{
    /// <summary>
    /// In the browser every draw sends the whole list of a shader's uniforms again, and each shader has all of Cel.fx: with 362 vectors that was half of a frame's time.
    /// Whoever adds one: pack it into a vector that has room, or take it from a texture. Lower Most when the list gets shorter.
    /// </summary>
    [Fact]
    public void No_shader_has_more_uniform_vectors_than_before()
    {
        const int Most = 218;
        string built = Encoding.Latin1.GetString(File.ReadAllBytes(Path.Combine(Folder.Real, "Content", "Cel.mgfx")));
        var lists = Regex.Matches(built, @"uniform vec4 [vp]s_uniforms_vec4\[(\d+)\]").Select(m => int.Parse(m.Groups[1].Value)).ToArray();
        Assert.NotEmpty(lists);
        Assert.True(lists.Max() <= Most, $"a shader of Cel.mgfx has {lists.Max()} uniform vectors, and {Most} is the limit");
    }

    /// <summary>Three colors of a paint travel in one vector, a number each, and the shader takes them apart again.</summary>
    [Fact]
    public void Packed_paints_give_back_every_color()
    {
        var colors = Enumerable.Range(0, 72 * 3).Select(i => new Color(i * 37 % 256, i * 101 % 256, i * 7 % 256).ToVector4()).ToArray();
        var packed = CelRenderer.Packed(colors);
        Assert.Equal(72, packed.Length);
        for (int i = 0; i < colors.Length; i++)
        {
            float number = i % 3 == 0 ? packed[i / 3].X : i % 3 == 1 ? packed[i / 3].Y : packed[i / 3].Z;
            // as Painted in Cel.fx
            float blue = MathF.Floor(number / 65536), green = MathF.Floor((number - blue * 65536) / 256);
            Assert.Equal((colors[i].X, colors[i].Y, colors[i].Z), ((number - blue * 65536 - green * 256) / 255, green / 255, blue / 255));
        }
    }
}
