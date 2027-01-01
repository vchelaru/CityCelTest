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

    /// <summary>
    /// Sines and powers differ in their last bits from one computer to another. The files of the land are committed: each computer wrote them anew with a few other bytes,
    /// and with another hash where a town's end lies there.
    /// </summary>
    [Fact]
    public void A_road_is_the_same_on_a_computer_that_rounds_otherwise()
    {
        (Spot, double, string)[] Points(double bit)
        {
            var plan = Small.Value.Roads.Single(r => r.Name == "Over");
            Spot a = new(1000.123456 + bit, 1500.345678 - bit), b = new(1000.765432 - bit, -1500.123456);
            return new Landscape(Small.Value).Road(plan with { Through = [(a, "", 0), (new(a.X + 70 * Math.Cos(.6) + bit, a.Y - 70 * Math.Sin(.6)), "straight", 0), (new(b.X, b.Y + 70 - bit), "", 600), (b, "straight", 0)] }).Points;
        }
        var points = Points(0);
        Assert.InRange(points.Length, 290, 400);
        Assert.Equal(points, Points(1e-11));
        Assert.Equal(points, Points(-1e-11));
        // 70 m out of a town are 7 steps, though they are a little more in steps of .1 mm. 8 move all points beside it by 2 m
        Assert.Equal(10, (points[1].Item1 - points[0].Item1).Length, .001);
    }

    [Fact]
    public void ATownIsLevel()
    {
        foreach (var (x, y) in new[] { (900, 1400), (1100, 1600), (1000, 1500) }) Assert.Equal(25, Small.Value.Height(x, y), 1.0);
    }

    /// <summary>Two towns 100 m apart, less than their slopes reach: a corner that the other one lifts would be a step where a road begins.</summary>
    [Fact]
    public void ATownStaysLevelBesideAHigherOne()
    {
        var land = new Land("""
            coast 5000,-6600 5000,8600
            plain 3 8
            ravines 3000 1500 1500
            town Low x 0,0 6 -100,-100 100,100
            town High x 300,0 10 -100,-100 100,100
            """);
        for (double y = -99; y < 100; y += 18)
            for (double x = -99; x < 100; x += 18)
            {
                Assert.Equal(6, land.Height(x, y), .001);
                Assert.Equal(10, land.Height(300 + x, y), .001);
            }
        // and no step between them
        for (double x = 90; x < 210; x++) Assert.InRange(land.Height(x + 1, 0) - land.Height(x, 0), -.15, .15);
    }

    /// <summary>In 170 m the land around a town goes over to its height, or in as many as slope= says. Sakura's would have lifted the river beside it.</summary>
    [Fact]
    public void ATownChangesTheLandNoFartherThanItsSlope()
    {
        const string land = "coast 5000,-6600 5000,8600\nplain 3 30\nravines 3000 1500 1500\nrange Ridge x -4000,-3000,600,2500 -4000,3000,600,2500\n", home = "town Home x 1000,1500 45 -100,-100 100,100";
        Land alone = new(land), wide = new(land + home), steep = new(land + home + " slope=80");
        double By(Land l, double m) => Math.Abs(l.Height(1100 + m, 1500) - alone.Height(1100 + m, 1500));
        Assert.True(By(wide, 90) > 1 && By(steep, 20) > 5, $"{By(wide, 90)} {By(steep, 20)}");
        Assert.Equal(0, By(steep, 81), .001);
        Assert.Equal(0, By(wide, 171), .001);
    }

    [Fact]
    public void AMistakeInTheSlopeOfATownIsNamed() => Assert.Contains("'steep=80' is not slope=<m>", Assert.ThrowsAny<Exception>(() => new Land("coast 5000,-6600 5000,8600\ntown Home x 1000,1500 25 -100,-100 100,100 steep=80")).Message);

    /// <summary>Its level ground goes from -100,-100 to 100,100 around its 0,0.</summary>
    [Fact]
    public void AStreetThatLeavesTheLevelGroundOfItsTownIsFound()
    {
        var plan = RegionPlan.Parse("""
            hub Home H at 1000,1500
            road Main main 0,0 -> 90,0
            road Long street 50,0 -> 50,310
            road Edge street -99,0 -> -99,50
            road Back street 0,-100 -> 0,100
            """);
        plan.Land = new Landscape(Small.Value);
        var found = CityCelTest.CityChecks.OffLevel(plan).ToList();
        Assert.Equal([3, 4], found.Select(m => m.Line));
        Assert.StartsWith("Long runs 210 m past the level ground of Home in the north.", found[0].Message);
        Assert.Contains("'town Home' of land.txt", found[0].Message);
        Assert.StartsWith("Edge runs 4.9 m past the level ground of Home in the west.", found[1].Message);
    }

    /// <summary>The town lies above a plain, and a river begins 90 m from its level ground.</summary>
    [Theory]
    [InlineData("", 1)]
    [InlineData(" slope=60", 0)]
    public void ARiverThatTheSlopeOfATownLiftsIsFound(string slope, int count)
    {
        var plan = RegionPlan.Parse("hub Home H at 1000,1500\nroad Main main 0,0 -> 90,0");
        plan.Land = new Landscape(new Land("coast 5000,-6600 5000,8600\nplain 3 30\nravines 3000 1500 1500\nrange Ridge x -4000,-3000,600,2500 -4000,3000,600,2500\n"
            + "river Water x 10-20 950,1310,24,40 5000,1310,0,60\ntown Home x 1000,1500 50 -100,-100 100,100" + slope));
        var found = CityCelTest.CityChecks.Lifted(plan).ToList();
        Assert.Equal(count, found.Count);
        Assert.All(found, m => Assert.Matches("^the river Water stands .* in Home: .* with slope=[0-9]+ or less in the line 'town Home' of land.txt", m.Message));
    }

    /// <summary>Rivers along the side of a mountain stood up to 4 m over the ground on their lower side, held by a bank.</summary>
    [Fact]
    public void ARiverAlongASlopeLiesLowerThanBothSides()
    {
        var plan = RegionPlan.Parse("hub Home H at 1000,1500\nroad Main main 0,0 -> 90,0");
        plan.Land = new Landscape(new Land("coast 5000,-6600 5000,8600\nplain 3 30\nravines 3000 1500 1500\nrange Ridge x -4000,-3000,900,2500 -4000,3000,900,2500\n"
            + "river Water x 10-20 -3000,-1500,420,10 -2900,0,380,10 -2800,1500,340,10 5000,1500,0,60"));
        Assert.NotEmpty(CityCelTest.CityChecks.Raised(plan));
        plan.Land.Pass([]);
        Assert.Empty(CityCelTest.CityChecks.Raised(plan));
        var levels = plan.Land.Land.Streams.Single().Points.Select(p => p.Level).ToArray();
        Assert.All(levels.Zip(levels.Skip(1)), l => Assert.True(l.Second <= l.First + 1e-6));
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
