using System.Numerics;
using CarPhysics;
using CityCelTest;
using CityGen;
using Xunit;

/// <summary>The collision world in areas, of which only those around the car have to be there.</summary>
public class WorldAreaTests
{
    static readonly Playground Pad = new(Playground.InCity);
    static readonly Countryside Valley = new(Countryside.InCity);
    static readonly Region Region = Valley.AddTo(Pad.AddTo(RegionBuilder.Build(RegionPlan.Parse(RegionTests.Text))));
    static readonly WorldArea[] Areas = WorldArea.In(Region, Pad, Valley).ToArray();

    [Fact]
    public void A_spot_feels_the_same_when_only_the_areas_that_reach_it_are_there()
    {
        var all = new World(Areas);
        var random = new Random(3);
        int pushed = 0;
        for (int n = 0; n < 60000; n++)
        {
            // mostly around the ends of the towns, where areas meet
            var e = Region.Hubs[n % Region.Hubs.Count].Bounds.Grow(random.NextSingle() * 14);
            var p = new Vector2((float)(e.X0 + (e.X1 - e.X0) * random.NextDouble()), (float)(e.Y0 + (e.Y1 - e.Y0) * random.NextDouble()));
            if (n % 4 != 0) p = random.Next(2) == 0 ? p with { X = (float)(random.Next(2) == 0 ? e.X0 : e.X1) } : p with { Y = (float)(random.Next(2) == 0 ? e.Y0 : e.Y1) };
            var few = new World(Areas.Where(a => a.Reach.Contains(p.X, p.Y)));
            float height = random.NextSingle() * (n % 3 == 0 ? 14 : 1);
            var push = all.PushOut(p, .85f, height);
            if (push != Vector2.Zero) pushed++;
            Assert.Equal(all.GroundAt(p, height), few.GroundAt(p, height));
            Assert.Equal(push, few.PushOut(p, .85f, height));
        }
        Assert.InRange(pushed, 1000, 60000);
    }
}
