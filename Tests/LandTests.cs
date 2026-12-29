using CityGen;
using Xunit;


/// <summary>The land made from a description, on a small one: a range, a river from it to the sea, a town and a road over the river.</summary>
public class LandTests
{
    static readonly Lazy<Land> Small = new(() => new Land("""
        coast 5000,-6600 5000,8600
        plain 3 30
        ravines 3000 1500 1500
        range Ridge x -4000,-3000,600,2500 -4000,3000,600,2500
        river Water x 6-40 -3500,0,400,0 -2000,0,60,40 0,0,12,300 5000,0,0,500
        town Home x 1000,1500 25 -100,-100 100,100
        road Over x country 6 1000,1500 within=600 -> 1000,-1500
        road Up x mountain 9 0,1500 within=1500 -> -3300,1500
        """));

    [Fact]
    public void ARiverRunsDownAndLiesLowest()
    {
        var land = Small.Value;
        double before = 1e9;
        foreach (var n in land.Rivers.Single(r => r.Name == "Water").Nodes.Where(n => n.At.X < 4900))
        {
            double z = land.Height(n.At.X, n.At.Y);
            Assert.True(z <= before + 2, $"{z} after {before} at {n.At}");
            Assert.True(z < land.Height(n.At.X, n.At.Y + 700) + .5, $"{z} at {n.At}, beside it {land.Height(n.At.X, n.At.Y + 700)}: {land.Why(n.At.X, n.At.Y + 700)}");
            before = z;
        }
    }

    [Fact]
    public void ATownIsLevel()
    {
        foreach (var (x, y) in new[] { (900, 1400), (1100, 1600), (1000, 1500) }) Assert.Equal(25, Small.Value.Height(x, y), 1.0);
    }

    [Fact]
    public void ARoadCrossesARiverOnABridge()
    {
        var road = Road("Over");
        foreach (var p in road.Points) if (Small.Value.Ground(p.At.X, p.At.Y, true) is var (z, water) && water > z) Assert.Equal("bridge", p.Kind);
        Assert.InRange(road.In("bridge"), 5, 200);
    }

    [Fact]
    public void ARoadClimbsNoSteeperThanItMay()
    {
        var road = Road("Up");
        Assert.True(road.Climb.Up > 150);
        Assert.InRange(road.Steepest, 0, .1);
    }

    static LandRoad Road(string name) => LandRoads.Find(Small.Value, Small.Value.Roads.Single(r => r.Name == name));
}
