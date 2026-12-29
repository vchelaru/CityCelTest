using System.Numerics;
using CityCelTest;
using Daylight;
using Xunit;

/// <summary>The shade that mountains throw, on made-up land of a few lines.</summary>
public class HillShadeTests
{
    const int N = 160;
    const double Step = 32;

    /// <summary>A square of land around 0,0.</summary>
    static HillShade Land(Func<double, double, double> height) =>
        new(-N * Step / 2, -N * Step / 2, Step, N + 1, Enumerable.Range(0, (N + 1) * (N + 1)).Select(i => (float)height((i % (N + 1) - N / 2) * Step, (i / (N + 1) - N / 2) * Step)).ToArray());

    /// <summary>A round mountain, 300 m high and 600 m wide to each side.</summary>
    static double Mountain(double x, double y) => Math.Max(300 - Math.Sqrt(x * x + y * y) / 2, 0);

    [Theory]
    [InlineData(6.5)]
    [InlineData(7.5)]
    [InlineData(12)]
    [InlineData(16.5)]
    [InlineData(17.5)]
    [InlineData(18.2)]
    public void A_place_is_in_the_shade_when_a_mountain_hides_the_sun_from_it(double hour)
    {
        var sun = SunPath.Disc(hour);
        var shade = Land(Mountain).Of(sun);
        int dark = 0;
        for (double x = -2400; x <= 2400; x += 57)
            for (double y = -2400; y <= 2400; y += 57)
                foreach (float up in new[] { 0, 60 })
                {
                    if (Math.Sqrt(x * x + y * y) < 700) continue;     // beside it, where no light and shade of its own matters
                    // how far over the mountain the sun is seen from there: the least on the whole way
                    double free = 1e9;
                    for (double s = 0; s < 4000; s += 8) free = Math.Min(free, up + sun.Z * s - Mountain(x + sun.X * s, y + sun.Y * s));
                    bool now = up < shade.At(x, y);
                    if (free < -14) { Assert.True(now, $"{x},{y},{up} is lit, {free} m"); dark++; }
                    if (free > 0) Assert.False(now, $"{x},{y},{up} is dark, {free} m");
                }
        if (Math.Abs(hour - 12) > 5) Assert.True(dark > 20, $"{dark}");
    }

    /// <summary>The user sees every tooth on the ground. The shade of an even slope ends in an even line, whatever way the corners of the land lie to it.</summary>
    [Fact]
    public void The_border_of_the_shade_has_no_teeth()
    {
        // a long ridge that runs askew to the corners, and drops evenly along its way
        var sun = SunPath.Disc(17.3);
        var shade = Land((x, y) => Math.Max(200 + (y + x * .3) * .05 - Math.Abs(x + 1200 - y * .3) * .5, 0)).Of(sun);
        double Border(double y)
        {
            double a = -900, b = 2400;
            Assert.True(shade.At(a, y) > 0 && shade.At(b, y) < 0);
            while (b - a > .01) { double m = (a + b) / 2; if (shade.At(m, y) > 0) a = m; else b = m; }
            return a;
        }
        var at = Enumerable.Range(0, 200).Select(i => Border(-400 + i * 4)).ToArray();
        double most = Enumerable.Range(8, at.Length - 16).Max(i => Math.Abs(at[i] - (at[i - 8] + at[i + 8]) / 2)), corner = Enumerable.Range(2, at.Length - 4).Max(i => Math.Abs(at[i] - (at[i - 2] + at[i + 2]) / 2));
        Assert.True(most < 1.5 && corner < .25, $"{most} m off a straight line over 32 m, and {corner} m over 8 m");         // .97 and .11. As plain slopes between the corners of the land: 8.4 and 2.2
    }

    [Fact]
    public void Fields_and_low_rises_stay_in_the_sun_until_it_sets()
    {
        var shade = Land((x, y) => 4 * Math.Sin(x / 300) * Math.Cos(y / 250)).Of(SunPath.Disc(18.2));
        for (double x = -2000; x < 2000; x += 41) for (double y = -2000; y < 2000; y += 41) Assert.True(shade.At(x, y) < 4 * Math.Sin(x / 300) * Math.Cos(y / 250));
    }

    /// <summary>Between two times that are worked out, the shade goes evenly from one to the other. That has to be close to what it would be.</summary>
    [Fact]
    public void Between_two_times_the_shade_is_where_it_belongs()
    {
        var land = Land(Mountain);
        for (int n = 824; n < 912; n += 12)                           // 16:29 to 18:14
        {
            HillShade.Reach from = land.Of(SunPath.Disc(n * .02)), to = land.Of(SunPath.Disc((n + 1) * .02)), now = land.Of(SunPath.Disc((n + .5) * .02));
            for (double x = 300; x < 2300; x += 61)
                for (double y = -800; y < 1200; y += 61)
                    if (now.At(x, y) > -20) Assert.InRange((from.At(x, y) + to.At(x, y)) / 2 - now.At(x, y), -2.5, 2.5);
        }
    }

    [Fact]
    public void Its_steps_are_short() => Assert.True(Land(Mountain).Steps(SunPath.Disc(17)).Count() > 4);
}
