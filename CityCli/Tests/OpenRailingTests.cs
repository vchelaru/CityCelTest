using System.Numerics;
using CityCli.Tests;
using CityCelTest;
using CityGen;
using Xunit;

/// <summary>On the bridge of a slow country road one looks out over the water between the bars, where another road has a wall.</summary>
public class OpenRailingTests
{
    [Theory]
    [InlineData("Kojima", .6, .95)]
    [InlineData("Kita", 0, 0)]
    public void Water_shows_through_the_railing_of_a_slow_road(string road, double least, double most)
    {
        var region = TunnelMouthTests.Real.Value;
        var f = region.Freeways.Single(f => f.Plan.Name == road);
        double start = Enumerable.Range(0, (int)f.Line.Length - 20).First(s => Enumerable.Range(0, 20).All(k => f.Over!.Kind(s + k) == "bridge")) + 4;
        Vector3 At(double s, double off, double up) => f.Line.At(s, off) is var (x, y) ? new((float)x, (float)y, (float)(f.Z(s) + up)) : default;
        var near = new TunnelMouthTests.Around(At(start, 0, 0), 60);
        foreach (var m in new CityMesh(region, Folder.Materials).Alongside(null)) if (m != null) near.Add(m);
        // level lines of sight across the road's edge, from .3 to .9 m up
        var looks = from i in Enumerable.Range(0, 40) from up in Enumerable.Range(3, 7) select near.Shades(At(start + i * .25, f.HalfAt(start) - .5, up * .1), At(start, 9, 0) - At(start, 0, 0), .01f);
        Assert.InRange(looks.Average(hidden => hidden ? 0.0 : 1), least, most);
    }
}
