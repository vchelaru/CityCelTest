using System.Numerics;
using CarPhysics;
using CityCelTest;
using CityGen;
using Xunit;
using Xunit.Abstractions;

/// <summary>A road that lies on open land: the land comes to its edge. It lay in a ditch with sides as steep as a wall, and threw a car into the air that drove across it (mark 98).</summary>
public class FlushLandTests(ITestOutputHelper say)
{
    const string Towns = """
        hub Home H at 0,0
        road Main main -60,0 -> 60,0
        hub Yard Y at -1400,0
        heights x -60 110
        heights y -60 0 0
        heights y 20 0 0
        heights y 60 3 3
        road Gate main -60,0 -> 60,0
        road Side street 90,-60 -> 90,-30
        freeway Path P Home.Main west -> Yard.Gate east
        """;
    const string Ground = """
        coast 9000,-9000 9000,9000
        plain 3 30
        ravines 3000 1500 1500
        town Home x 0,0 25 -100,-60 100,60
        town Yard x -1400,0 25 -100,-60 100,60
        road Path x country 7 lanes=1 -60,0 within=60 -700,40 -> -1340,0
        stands wayside on Path at 400 left
        stands wayside on Path at 700 right
        """;
    static readonly Lazy<(Region Region, World World)> Made = new(() =>
    {
        var plan = RegionPlan.Parse(Towns);
        plan.Land = new Landscape(new Land(Ground));
        var region = RegionBuilder.Build(plan);
        return (region, new World(region));
    });

    /// <summary>The places of the road where the land on both sides is at most half a meter higher or lower, away from the towns.</summary>
    static IEnumerable<double> OnTheLand()
    {
        var (road, ground) = (Made.Value.Region.Freeways.Single(), new LandGround(Made.Value.Region));
        for (double s = 200; s < road.Line.Length - 200; s += 5)
            if (road.Over!.Kind(s) == "" && new[] { -12, -6, 6, 12 }.All(off => road.Line.At(s, off) is var (x, y) && Math.Abs(ground.Natural(x, y).Z - road.Z(s)) < .5)) yield return s;
    }

    [Fact]
    public void The_land_comes_to_the_edge_of_a_road_without_a_step()
    {
        var (road, world) = (Made.Value.Region.Freeways.Single(), Made.Value.World);
        var places = OnTheLand().ToList();
        Assert.True(places.Count > 20, $"{places.Count} places");
        const double step = .5, most = .15;
        foreach (double s in places)
            for (double off = -20; off < 20; off += .1)
            {
                float At(double off) => road.Line.At(s, off) is var (x, y) ? world.GroundAt(new Vector2((float)x, (float)y)).Height : 0;
                double up = Math.Abs(At(off + step) - At(off)) / step;
                Assert.True(up < most, $"at {s:0}, {off:0.0} m from the middle, the ground climbs {up * 100:0} in 100");
            }
    }

    /// <summary>The ground of a town is a curb higher than its roads. Beside a road that comes in, the strip climbs to it, in the town and outside, and no edge is left along the town's border (mark 100).</summary>
    [Fact]
    public void Beside_a_road_the_ground_of_a_town_goes_on_outside()
    {
        var (region, world) = Made.Value;
        var road = region.Freeways.Single();
        float At(double x, double y) => world.GroundAt(new Vector2((float)x, (float)y)).Height;
        int inside = 0, border = 0;
        foreach (var b in region.Hubs.Select(h => h.Bounds))
        {
            for (double s = .5; s < road.Line.Length; s++)
                for (double off = -12; off < 12; off += .1)
                {
                    var ((x0, y0), (x1, y1)) = (road.Line.At(s, off), road.Line.At(s, off + .3));
                    if (!b.Contains(x0, y0) || !b.Contains(x1, y1)) continue;
                    inside++;
                    Assert.True(Math.Abs(At(x0, y0) - At(x1, y1)) < .06, $"in the town at {s:0}, {off:0.0} m from the middle: {At(x0, y0):0.00} and {At(x1, y1):0.00}");
                }
            foreach (double x in new[] { b.X0, b.X1 })
                for (double y = b.Y0 + .5; y < b.Y1; y += .5)
                {
                    if (road.Line.Distance(x, y, 15) >= 15) continue;
                    border++;
                    Assert.True(Math.Abs(At(x - .3, y) - At(x + .3, y)) < .06, $"at the border {x:0},{y:0.0}: {At(x - .3, y):0.00} and {At(x + .3, y):0.00}");
                }
        }
        Assert.NotNull(region.Hubs[1].Relief);
        Assert.True(inside > 300 && border > 50, $"{inside} places in the towns, {border} at their borders");
    }

    [Theory]
    [InlineData(40)]
    [InlineData(80)]
    public void A_car_crosses_the_road_without_a_hard_bump(float kmh)
    {
        var (road, world) = (Made.Value.Region.Freeways.Single(), Made.Value.World);
        var places = OnTheLand().ToList();
        double s = places[places.Count / 2];
        var ((x, y), way) = (road.Line.At(s), road.Line.Way(s));
        var (middle, across) = (new Vector2((float)x, (float)y), new Vector2((float)-way.Y, (float)way.X));
        var car = new Car(CarValues.Parse(Recording.Read("cars", "kei.txt")), world, Handling.Parse(Recording.Read("handling.txt")));
        var from = middle - across * 170;
        car.Place(from, MathF.Atan2(across.Y, across.X), world.GroundAt(from).Height);
        float off = -170, jolt = 0, fastest = 0;
        for (int step = 0; off < 20 && step < 120 * 40; step++)
        {
            float rising = car.Motion.Rising;
            car.Advance(new(Math.Clamp((kmh / 3.6f - car.Latest.Speed) * .8f, -1, 1), 0), Car.Step);
            off = Vector2.Dot(car.Latest.InWorld - middle, across);
            if (off < -12) continue;
            (jolt, fastest) = (Math.Max(jolt, MathF.Abs(car.Motion.Rising - rising) / (float)Car.Step / 9.81f), Math.Max(fastest, car.Latest.Speed * 3.6f));
        }
        say.WriteLine($"{jolt:0.0} g at {fastest:0} km/h");
        Assert.True(off >= 20, "it never arrived");
        Assert.True(jolt < 4, $"{jolt:0.0} g at {fastest:0} km/h");
    }

    /// <summary>A small shrine right beside the road stands on the ground as it is there, not as high as the land was without the road.</summary>
    [Fact]
    public void What_stands_beside_the_road_stands_on_the_ground()
    {
        var (region, world) = Made.Value;
        var pieces = region.Land.Sections.Where(s => s.Title.StartsWith("wayside at")).SelectMany(s => s.Pieces).ToList();
        Assert.True(pieces.Count == 8, $"{pieces.Count} things");
        Assert.All(pieces, p => Assert.True(p.Base!.Value < world.GroundAt(new Vector2((float)p.X, (float)p.Y)).Height + .05, $"{p.Name} hangs {p.Base.Value - world.GroundAt(new Vector2((float)p.X, (float)p.Y)).Height:0.00} m over the ground"));
    }
}
