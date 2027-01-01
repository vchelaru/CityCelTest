using CityCelTest;
using Xunit;

/// <summary>The line above the round map that says how far it is to the destination.</summary>
public class DistanceTextTests
{
    [Theory]
    [InlineData(0, "0 m"), InlineData(4.9f, "0 m"), InlineData(14, "10 m"), InlineData(16, "20 m"), InlineData(850, "850 m"), InlineData(854.9f, "850 m"), InlineData(994, "990 m")]
    [InlineData(996, "1.0 km"), InlineData(1000, "1.0 km"), InlineData(1049, "1.0 km"), InlineData(1051, "1.1 km"), InlineData(2400, "2.4 km"), InlineData(2449, "2.4 km"), InlineData(9960, "10.0 km")]
    [InlineData(123456, "123.5 km"), InlineData(-3, "0 m")]
    public void Meters_below_a_kilometer_in_tens_and_kilometers_with_one_decimal_from_there_on(float meters, string text) => Assert.Equal(text, DistanceText.Of(meters));

    /// <summary>At 50 km/h a step of 10 m takes most of a second, and one of 100 m seven of them.</summary>
    [Fact]
    public void The_text_changes_once_in_10_m_below_a_kilometer_and_once_in_100_m_above()
    {
        int changes = 0, last = -1;
        for (float m = 3000; m >= 1000; m -= .25f) if (DistanceText.Shown(m) is var s && s != last) (last, changes) = (s, changes + 1);
        Assert.Equal(21, changes);
        for (float m = 999.75f; m >= 0; m -= .25f) if (DistanceText.Shown(m) is var s && s != last) (last, changes) = (s, changes + 1);
        Assert.Equal(21 + 100, changes);
    }
}
