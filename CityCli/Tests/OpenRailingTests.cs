using System.Numerics;
using CityCli.Tests;
using CityCelTest;
using CityGen;
using Xunit;

/// <summary>The bridge of a slow country road, on a small land: one looks out over the water between the bars, where another road has a wall.</summary>
public class OpenRailingTests
{
    static double Seen(string lanes)
    {
        var plan = RegionPlan.Parse("""
            hub Home H at 0,0
            road Main main -60,0 -> 60,0
            hub Away A at 900,0
            road Gate main -60,0 -> 60,0
            freeway Path P Home.Main east -> Away.Gate west
            """);
        plan.Land = new Landscape(new Land($"""
            coast 9000,-9000 9000,9000
            plain 3 30
            ravines 3000 1500 1500
            town Home x 0,0 12 -90,-60 90,60
            town Away x 900,0 12 -90,-60 90,60
            road Path x country 6 {lanes} 60,0 300,0 bridge 600,0 -> 840,0
            """));
        var region = RegionBuilder.Build(plan);
        var f = region.Freeways.Single();
        double middle = f.Line.Length / 2;
        Assert.Equal("bridge", f.Over!.Kind(middle));
        Vector3 At(double s, double off, double up) => f.Line.At(s, off) is var (x, y) ? new((float)x, (float)y, (float)(f.Z(s) + up)) : default;
        var near = new TunnelMouthTests.Around(At(middle, 0, 0), 60);
        foreach (var m in new CityMesh(region, Folder.Materials).Alongside(null)) if (m != null) near.Add(m);
        // level lines of sight across the road's edge, from .3 to .9 m up
        var looks = from s in Enumerable.Range(0, 40) from up in Enumerable.Range(3, 7) select near.Shades(At(middle + s * .25, f.HalfAt(middle) - .5, up * .1), At(middle, 9, 0) - At(middle, 0, 0), .01f);
        return looks.Average(hidden => hidden ? 0.0 : 1);
    }

    [Fact]
    public void Water_shows_through_the_railing_of_a_slow_road() => Assert.InRange(Seen("lane=3.3"), .6, .95);

    [Fact]
    public void A_road_with_two_lanes_each_way_has_a_wall() => Assert.Equal(0, Seen("lanes=2"));
}
