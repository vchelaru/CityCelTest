using CityCelTest;
using CityGen;
using Xunit;

/// <summary>A road along the foot of a mountain, over the ravines that come down from it.</summary>
public class RavineTests
{
    const string Towns = """
        hub Home H at 0,0
        road Main main -60,0 -> 60,0
        hub Yard Y at 0,1600
        road Gate main -60,0 -> 60,0
        freeway Path P Home.Main west -> Yard.Gate west
        """;
    const string Ground = """
        coast 9000,-9000 9000,9000
        plain 3 30
        ravines 900 260 110
        range Ridge x -1600,-2500,700,1500 -1600,4000,700,1500
        town Home x 0,0 45 -100,-60 100,60
        town Yard x 0,1600 45 -100,-60 100,60
        road Path x country 7 -60,0 within=60 -700,200 -960,600 -960,1000 -700,1400 -> -60,1600
        """;
    static readonly Lazy<Region> Region = new(() =>
    {
        var plan = RegionPlan.Parse(Towns);
        plan.Land = new Landscape(new Land(Ground));
        return RegionBuilder.Build(plan);
    });

    [Fact]
    public void A_road_crosses_a_shallow_ravine_on_a_bank_and_a_deep_one_on_a_bridge()
    {
        var (road, land, ground) = (Region.Value.Freeways.Single(), Region.Value.Plan.Land!.Land, new LandGround(Region.Value));
        int banks = 0, bridges = 0;
        for (double s = 0; s < road.Line.Length; s++)
        {
            var (x, y) = road.Line.At(s);
            if (land.Ground(x, y, true) is var (z, water) && water <= z) continue;
            double drop = road.Z(s) - ground.Natural(x, y).Z;
            if (drop < 5) { banks++; Assert.Equal("", road.Over!.Kind(s)); }
            if (drop > 7) { bridges++; Assert.Equal("bridge", road.Over!.Kind(s)); }
        }
        Assert.True(banks > 0 && bridges > 0, $"{banks} m over shallow ones, {bridges} m over deep ones");
        Assert.Empty(CityChecks.OverNothing(Region.Value));
    }

    [Fact]
    public void A_pipe_leads_through_the_bank_with_its_mouth_at_the_foot()
    {
        var (road, ground) = (Region.Value.Freeways.Single(), new LandGround(Region.Value));
        var mouths = Region.Value.Land.Sections.Single(s => s.Title == "pipes under Path").Pieces;
        Assert.NotEmpty(mouths);
        foreach (var p in mouths)
        {
            Assert.True(road.Line.Locate(p.X, p.Y, out double s, out double off));
            Assert.True(Math.Abs(off) >= road.Half + Landscape.Verge - .01, $"{p} is {off:0.0} m from the middle of the road");
            Assert.InRange(ground.At(p.X, p.Y).Z - p.Base!.Value, 0, .4);
            var (dx, dy) = Piece.Rotate(0, -1, p.Turn);
            var way = road.Line.Way(s);
            Assert.True((dy * way.X - dx * way.Y) * Math.Sign(off) > .99, $"{p} doesn't face away from the road");
        }
    }
}
