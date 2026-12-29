using CityCelTest;
using Microsoft.Xna.Framework;
using Xunit;

/// <summary>The ground on the map that M opens, on made-up land of 100 x 100 squares of 32 m. A pixel is half a square.</summary>
public class MapReliefTests
{
    const int N = 101;

    /// <summary>water: squares to the sea.</summary>
    static HillShade Land(Func<int, int, float> height, Func<int, int, float> water)
    {
        float[] All(Func<int, int, float> f) => Enumerable.Range(0, N * N).Select(i => f(i % N, i / N)).ToArray();
        return new(1000, 2000, 32, N, All(height)) { Water = All(water) };
    }

    /// <summary>up: so many squares past the north and the south end.</summary>
    static Func<int, int, Color> Picture(HillShade land, int up = 0)
    {
        var size = new Point(200, 200 + up * 4);
        var pixels = MapRelief.Paint(land, new(1000, 2000 + (100 + up) * 32, 1 / 16.0), size);
        return (x, y) => pixels[(int)((100 + up - y) * 2) * size.X + x * 2];
    }
    static int Bright(Color c) => c.R + c.G + c.B;
    static float Far(int x, int y, int cx, int cy) => MathF.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));

    [Fact]
    public void AMountainIsBrightInTheNorthwestAndDarkInTheSoutheastAndTheSeaIsAroundIt()
    {
        var at = Picture(Land((x, y) => Math.Max(1000 - 40 * Far(x, y, 60, 40), 0), (x, y) => 40 - Far(x, y, 60, 40)));
        Assert.True(Bright(at(53, 47)) > Bright(at(67, 33)) + 60, $"{at(53, 47)} and {at(67, 33)}");
        Assert.NotEqual(at(60, 40), at(60, 70));                                    // the top and the plain
        Assert.Equal(MapRelief.Sea, at(5, 95));
        Assert.True(at(60, 70).G > at(60, 70).B && at(98, 40).G > at(98, 40).B && at(60, 90).B > at(60, 90).G, "the island is not at its place");
    }

    [Fact]
    public void PastItsNorthAndSouthEndTheLandGoesOnWithoutAnEdgeAndWithItsCoast()
    {
        // a ridge along the west that is cut off at both ends, and the sea in the east
        var at = Picture(Land((x, y) => Math.Max(600 - 20 * Math.Abs(x - 30) + 60 * MathF.Sin(y * .3f), 5), (x, y) => 70 - x), up: 150);
        foreach (int side in new[] { -1, 1 })
        {
            int Past(int squares) => side > 0 ? 100 + squares : -squares;
            for (int x = 0; x < 50; x += 5) Assert.True(Math.Abs(Bright(at(x, Past(1))) - Bright(at(x, Past(-2)))) < 150, $"an edge at {x}");
            for (int far = 0; far < 148; far++)
            {
                Assert.Equal(MapRelief.Sea, at(97, Past(far)));
                Assert.True(at(50, Past(far)).G > at(50, Past(far)).B, "land");
            }
            Assert.True(Enumerable.Range(2, 20).Select(k => at(30, Past(k * 2))).Distinct().Count() > 3, "stripes");
            Assert.Equal(at(30, Past(140)), at(5, Past(140)));                      // and becomes a plain
        }
    }

    [Fact]
    public void ALargeWindowGetsACoarserPictureOfTheSameShape()
    {
        Assert.Equal(new Point(1280, 720), MapRelief.Size(new(1280, 720)));
        foreach (var window in new Point[] { new(1920, 1080), new(3840, 2160), new(900, 4000) })
        {
            var size = MapRelief.Size(window);
            Assert.InRange(size.X * size.Y, 1_400_000, 1_500_000);
            Assert.Equal((float)window.X / window.Y, (float)size.X / size.Y, .01f);
        }
    }
}
