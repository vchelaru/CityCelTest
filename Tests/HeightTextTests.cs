using CityCelTest;
using Xunit;

/// <summary>The dial of the height in the plane.</summary>
public class HeightTextTests
{
    [Theory]
    [InlineData(0, 0, "0000"), InlineData(120, 86.4f, "0120"), InlineData(499.9f, 359.928f, "0499"), InlineData(500, 0, "0500"), InlineData(640, 100.8f, "0640"), InlineData(2350, 252, "2350")]
    [InlineData(4000, 0, "4000"), InlineData(-.6f, 0, "0000"), InlineData(12345, 248.4f, "9999")]
    public void The_needle_goes_around_once_in_500_m_and_the_digits_show_all_of_it(float height, float degrees, string digits)
    {
        Assert.Equal(degrees, HeightText.Needle(height), .01f);
        Assert.Equal(digits, string.Concat(Enumerable.Range(0, 4).Select(i => HeightText.Digit(HeightText.Shown(height), i))));
    }

    [Fact]
    public void The_needle_passes_the_0_without_a_jump()
    {
        for (float h = 499; h < 501; h += .1f)
            Assert.Equal(.072f, ((HeightText.Needle(h + .1f) - HeightText.Needle(h)) % 360 + 360) % 360, .01f);
    }
}
