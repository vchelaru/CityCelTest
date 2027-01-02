using System.Text;
using System.Text.RegularExpressions;
using Xunit;

namespace CityCli.Tests;

/// <summary>
/// Which windows are lit at night, and in which color, is Chance in Cel.fx. It was frac(sin(a number near a million) * 43758.5453), and every backend's sin gave
/// another result there: OpenGL and Vulkan on one Mac lit different windows (61250 of 921600 pixels apart, issue 105). The same input gives the same picture everywhere.
/// </summary>
public class ChanceTests
{
    static readonly string Source = File.ReadAllText(Path.Combine(Folder.Real, "Content", "Cel.fx"));

    // As Rest, Cubed and Draw in Cel.fx, in floats as a graphics card has them. times: the compiled shader multiplies by 1 / 1019 instead of dividing
    static float Rest(float x, bool times) => x - 1019 * MathF.Floor(times ? (x + .5f) * (1f / 1019) : (x + .5f) / 1019);
    static float Cubed(float x, bool times) => Rest(Rest(x * x, times) * x, times);
    static float Draw(float x, float y, bool times = false)
    {
        (x, y) = (Rest(x, times), Rest(y, times));
        return Cubed(Rest(Cubed(Rest(x * 419 + y * 577 + 1, times), times) + x, times), times);
    }

    // The same in whole numbers, where nothing is rounded
    static long Exact(long x, long y)
    {
        static long Rest(long v) => (v % 1019 + 1019) % 1019;
        static long Cubed(long v) => Rest(Rest(v * v) * v);
        (x, y) = (Rest(x), Rest(y));
        return Cubed(Rest(Cubed(Rest(x * 419 + y * 577 + 1)) + x));
    }

    [Fact]
    public void The_shader_draws_as_this_test_does_and_asks_no_card_for_a_sine()
    {
        int from = Source.IndexOf("float Rest(float x)"), to = Source.IndexOf('}', Source.IndexOf("float Chance(float2 p)"));
        Assert.True(from > 0 && to > from, "Cel.fx has no Rest before Chance");
        string body = Source[from..to];
        Assert.Contains("return x - 1019 * floor((x + .5) / 1019);", body);
        Assert.Contains("return Rest(Rest(x * x) * x);", body);
        Assert.Contains("p = float2(Rest(p.x), Rest(p.y));", body);
        Assert.Contains("return Cubed(Rest(Cubed(Rest(p.x * 419 + p.y * 577 + 1)) + p.x));", body);
        Assert.Contains("return Draw(p) / 1024;", body);
        Assert.DoesNotMatch(@"\b(sin|cos|tan|pow|exp|exp2|log|sqrt|frac)\s*\(", body);
        // no other place may decide something by the sine of a large number either
        Assert.DoesNotContain("43758", Source);
        Assert.DoesNotContain("43758", Encoding.Latin1.GetString(File.ReadAllBytes(Path.Combine(Folder.Real, "Content", "Cel.mgfx"))));
    }

    [Theory]
    [InlineData(0, 0, 1)]
    [InlineData(1, 0, 693)]
    [InlineData(0, 1, 1005)]
    [InlineData(7, 37, 22)]
    [InlineData(735, 16000, 724)]
    [InlineData(-3, 12, 330)]
    [InlineData(123456, -654321, 701)]
    [InlineData(1000000, 999999, 45)]
    public void A_draw_is_the_same_number_on_every_computer(int x, int y, int drawn)
    {
        Assert.Equal(drawn, Draw(x, y));
        Assert.Equal(drawn, Draw(x, y, times: true));
    }

    /// <summary>Every step stays a whole number that a float holds, so nothing is rounded: up to a million either way, which is far more than buildings, rooms and windows count.</summary>
    [Fact]
    public void Floats_draw_what_whole_numbers_draw()
    {
        var random = new Random(5);
        for (int i = 0; i < 200000; i++)
        {
            int x = i < 4000 ? i % 64 * 1019 - 32 * 1019 + i / 64 - 31 : random.Next(-1000000, 1000001), y = random.Next(-1000000, 1000001);      // first around the multiples of 1019
            long exact = Exact(x, y);
            Assert.True(Draw(x, y) == exact && Draw(x, y, times: true) == exact, $"{x}, {y}: {Draw(x, y)} and {Draw(x, y, times: true)}, but {exact}");
        }
    }

    /// <summary>The look of the night: as many windows lit as the hour asks for, every color as often as before, and no stripes or every second window along a wall.</summary>
    [Fact]
    public void Windows_are_lit_as_often_as_before_and_in_no_pattern()
    {
        // as NightColor calls it: the window's number in its building, the room along the wall and up, the building's number
        int lit = 0, all = 0, along = 0, up = 0, second = 0, pairs = 0;
        var colors = new int[4];
        bool Lit(int window, int x, int y, int building) => Draw(window + x * 7, building + y * 3) / 1024 < .58f;
        for (int building = 0; building < 400; building++)
            for (int x = 100; x < 110; x++)
                for (int y = 0; y < 8; y++)
                {
                    int number = building * 83 + 7;
                    bool on = Lit(3, x, y, number);
                    float b = Draw(number + y, 3 * 3 + x + 5) / 1024;
                    (lit, all) = (lit + (on ? 1 : 0), all + 1);
                    colors[b < .55f ? 0 : b < .75f ? 1 : b < .9f ? 2 : 3]++;
                    if (x < 108 && y < 6)
                    {
                        pairs++;
                        if (on == Lit(3, x + 1, y, number)) along++;
                        if (on == Lit(3, x, y + 1, number)) up++;
                        if (on == Lit(3, x + 2, y, number)) second++;
                    }
                }
        Assert.InRange(lit / (float)all, .57f, .59f);                       // 21:00 asks for .58
        Assert.InRange(colors[0] / (float)all, .53f, .57f);
        Assert.InRange(colors[1] / (float)all, .18f, .22f);
        Assert.InRange(colors[2] / (float)all, .13f, .17f);
        Assert.InRange(colors[3] / (float)all, .08f, .12f);
        // two windows that know nothing of each other agree in .58 * .58 + .42 * .42 = .513 of all cases
        foreach (int same in new[] { along, up, second }) Assert.InRange(same / (float)pairs, .49f, .535f);
    }
}
