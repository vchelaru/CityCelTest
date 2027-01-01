using System.Runtime.InteropServices;
using CityCelTest;
using Microsoft.Xna.Framework;
using Xunit;

namespace CityCli.Tests;

public class PngTests
{
    /// <summary>Flat parts, slopes both ways and noise, so that both kinds of rows come up, and the smallest picture.</summary>
    [Theory]
    [InlineData(1, 1)]
    [InlineData(67, 90)]
    public void A_picture_is_read_as_it_was_written(int wide, int high)
    {
        var dice = new Random(1);
        var pixels = Enumerable.Range(0, wide * high).Select(i => (X: i % wide, Y: i / wide)).Select(p => p.Y < 30 ? new Color(p.Y * 8, 200, 255 - p.Y, 255) : p.Y < 60 ? new Color(p.X * 3, p.X, 128, p.X) : new Color(dice.Next(256), dice.Next(256), dice.Next(256), dice.Next(256))).ToArray();
        var file = Path.GetTempFileName();
        try
        {
            Png.Save(file, pixels, wide, high);
            Assert.Equal(MemoryMarshal.AsBytes(pixels.AsSpan()).ToArray(), CloudPictureTests.Bytes(file));
            Assert.Equal([0, 0, 0, 0, .. "IEND"u8, 0xae, 0x42, 0x60, 0x82], File.ReadAllBytes(file)[^12..]);          // with the sum that the format names for it
        }
        finally { File.Delete(file); }
    }
}
