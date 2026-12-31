using System.Numerics;
using CarPhysics;
using CityCelTest;
using CityGen;
using Xunit;
using Xunit.Abstractions;

/// <summary>The ways in from the roads over the land to the farms, hamlets, teahouses and shrines beside them.</summary>
public class TrackTests(ITestOutputHelper output)
{
    /// <summary>A road along the foot of a mountain: the land falls away on one side and climbs on the other.</summary>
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
        ravines 3000 1500 1500
        range Ridge x -1600,-2500,350,1500 -1600,4000,350,1500
        town Home x 0,0 45 -100,-60 100,60
        town Yard x 0,1600 45 -100,-60 100,60
        road Path x country 7 -60,0 within=60 -700,200 -960,600 -960,1000 -700,1400 -> -60,1600
        """;
    static Region On(string stands)
    {
        var plan = RegionPlan.Parse(Towns);
        plan.Land = new Landscape(new Land(Ground + stands));
        return RegionBuilder.Build(plan);
    }
    static readonly Lazy<Region> Bare = new(() => On(""));
    static readonly Lazy<Region> Hill = new(() => On(string.Concat(new[] { "farm", "teahouse", "hamlet", "shrine" }.SelectMany((what, i) => new[] { "left", "right" }.Select((side, k) => $"\nstands {what} on Path at {300 + i * 300 + k * 120} {side}"))) + "\nstands farm on Path at 1140 right\nstands teahouse on Path at 150 left\nstands farm on Path at 1930 left\nstands farm on Path at 2150 right\nstands farm -1100,700 90\nstands farm -1080,1000 90\nstands farm -800,800 270\nstands farm -560,240 20"));
    static readonly string[] Need = ["farm", "hamlet", "teahouse", "shrine"];

    static Track? Of(Region region, Land.Stand s) => region.Tracks.Find(t => t.Line.At(t.Line.Length) is var (x, y) && (new Spot(x, y) - s.At).Length < 10);

    [Fact]
    public void Everything_beside_a_road_where_people_come_has_a_way_in()
    {
        var region = RegionTests.Region;
        Assert.Empty(region.Stands.Where(s => Need.Contains(s.What) && Of(region, s) == null).Select(s => $"{s.What} {s.At}"));
        Assert.Equal(region.Stands.Count(s => Need.Contains(s.What)), region.Tracks.Count);
        Assert.Equal(region.Tracks.Count, region.Land.Tracks.Count);
    }

    /// <summary>On the ground that a car drives on.</summary>
    [Fact]
    public void No_track_is_steeper_than_1_in_8_or_blocked()
    {
        foreach (var region in new[] { RegionTests.Region, Hill.Value })
        {
            var world = new World(region);
            Assert.NotEmpty(region.Tracks);
            foreach (var t in region.Tracks)
            {
                float? last = null;
                for (double s = t.Road.HalfAt(t.S); s <= t.Line.Length; s += .5)
                {
                    var (x, y) = t.Line.At(s);
                    var p = new Vector2((float)x, (float)y);
                    float z = world.GroundAt(p).Height;
                    // over a meter: the strip beside the road falls a little
                    if (last is { } before) Assert.True(Math.Abs(z - before) < .5f / 8 + .02f, $"{t.Road.Plan.Name} at {t.S:0}: {before:0.00} to {z:0.00}, {s:0.0} m along it");
                    last = z;
                    foreach (int side in new[] { -1, 0, 1 })
                    {
                        var (bx, by) = t.Line.At(s, side * .7);
                        Assert.True(world.PushOut(new((float)bx, (float)by), .7f, z) == Vector2.Zero, $"something stands on the track from {t.Road.Plan.Name} at {t.S:0}, {s:0.0} m along it: {string.Join(", ", region.Land.Pieces.Where(o => o.Solids().Any(r => r.Beside(x, y) < 2)).Select(o => o.Name))} {t.Road.Line.Distance(x, y, 30):0.0} m from the road");
                    }
                }
            }
        }
    }

    [Fact]
    public void A_rail_has_a_gap_at_a_track_and_goes_on_beside_it()
    {
        static bool Rail(Region r, double s, int side) => r.Land.Rails.Any(o => o.Kind == "rail" && o.Off0 * side > 0 && o.S0 <= s && o.S1 >= s);
        int gaps = 0;
        foreach (var t in Hill.Value.Tracks)
        {
            Assert.DoesNotContain(new[] { -2, 0, 2 }, d => Rail(Hill.Value, t.S + d, t.Side));
            if (Rail(Bare.Value, t.S, t.Side) && (Rail(Hill.Value, t.S - 12, t.Side) || Rail(Hill.Value, t.S + 12, t.Side))) gaps++;
        }
        output.WriteLine($"{gaps} gaps, {Hill.Value.Tracks.Count} tracks");
        Assert.True(gaps > 0);
    }

    /// <summary>From the road to the yard, and backward out onto the road again.</summary>
    [Theory]
    [InlineData("kei")]
    [InlineData("van")]
    public void A_car_drives_in_and_out_again(string name)
    {
        var values = CarValues.Parse(Recording.Read("cars", name + ".txt"));
        var rules = Handling.Parse(Recording.Read("handling.txt"));
        foreach (var region in new[] { RegionTests.Region, Hill.Value })
        {
            var world = new World(region);
            foreach (var t in region.Tracks)
            {
                var hit = new CityChecks.Watched(world);
                var car = new Car(values, world, rules);
                var (x, y) = t.Line.At(.5);
                var way = t.Line.Way(0);
                car.Place(new((float)x, (float)y), MathF.Atan2((float)way.Y, (float)way.X));
                car.Struck = _ => hit.Trouble ??= $"hits something {Along(t, car):0} m along the track";
                string where = $"{name}, from {t.Road.Plan.Name} at {t.S:0}, {t.Line.Length:0} m:";
                float time = 0;
                foreach (int on in new[] { 1, -1 })
                {
                    for (; ; time += (float)Car.Step)
                    {
                        double s = Along(t, car), goal = on > 0 ? t.Line.Length - 1.5 : 1.5;
                        if ((goal - s) * on < 0) break;
                        var at = car.Latest.InWorld;
                        var (gx, gy) = t.Line.At(Math.Clamp(s + on * 3, 0, t.Line.Length));
                        float turn = MathF.IEEERemainder(MathF.Atan2((float)gy - at.Y, (float)gx - at.X) - car.Latest.Heading + (on < 0 ? MathF.PI : 0), MathF.Tau);
                        float speed = car.Latest.Speed, wanted = on * 2.5f;
                        car.Advance(new(Math.Clamp((wanted - speed) * .8f, -1, 1), Math.Clamp(turn * 2.2f * on, -1, 1), true), Car.Step);
                        Assert.True(hit.Trouble == null, $"{where} {hit.Trouble}");
                        Assert.True(time < 20 + t.Line.Length, $"{where} gets stuck {s:0} m along it, going {(on > 0 ? "in" : "out")}, {speed:0.0} m/s");
                    }
                }
            }
        }
    }
    static double Along(Track t, Car car) => t.Line.Near(car.Latest.InWorld.X, car.Latest.InWorld.Y, Math.Clamp(t.Line.Locate(car.Latest.InWorld.X, car.Latest.InWorld.Y, out double s, out _) ? s : t.Line.Length, 0, t.Line.Length));

    [Fact]
    public void Nothing_grows_on_a_track()
    {
        var ground = new LandGround(RegionTests.Region);
        foreach (var t in RegionTests.Region.Tracks)
            for (double s = t.From; s < t.Line.Length; s++)
                foreach (double off in new[] { -2, 0, 2 }) if (t.Line.At(s, off) is var (x, y)) Assert.True(ground.InYard(x, y));
    }

    /// <summary>From 25 m before it on the road one sees the mouth, 6 m beside the road: no tree of a grove and no plant of the land between.</summary>
    [Fact]
    public void Nothing_hides_the_mouth_from_the_road()
    {
        var region = RegionTests.Region;
        var ground = new LandGround(region);
        var trees = region.Land.Pieces.Where(p => Catalog.Kind(p.Name) == "tree").ToArray();
        foreach (var t in region.Tracks)
            foreach (int way in new[] { -1, 1 })
                for (double u = .15; u <= 1; u += .05)
                {
                    var (x, y) = t.Road.Line.At(t.S + way * 25 * (1 - u), t.Side * (t.Road.HalfAt(t.S) * .5 + (t.Road.HalfAt(t.S) * .5 + 6) * u));
                    Assert.DoesNotContain(trees, p => (new Spot(p.X, p.Y) - new Spot(x, y)).Length < 2);
                    if (ground.Road(x, y).Beside > Landscape.Verge) Assert.True(ground.InYard(x, y), $"a plant can hide the track from {t.Road.Plan.Name} at {t.S:0}");
                }
    }

    /// <summary>Its wide mouth lies as the road does there, which climbs: neither side is a step. The ground's squares of 1 m leave some cm.</summary>
    [Fact]
    public void The_mouth_meets_the_strip_beside_the_road_without_a_step()
    {
        foreach (var region in new[] { RegionTests.Region, Hill.Value })
        {
            var world = new World(region);
            foreach (var t in region.Tracks)
                foreach (double along in new[] { -4, -2, 0, 2, 4 })
                {
                    double s = t.S + along, edge = t.Road.HalfAt(s) + Landscape.Verge;
                    float At(double off) { var (x, y) = t.Road.Line.At(s, t.Side * off); return world.GroundAt(new((float)x, (float)y)).Height; }
                    Assert.True(Math.Abs(At(edge - .02) - At(edge + .05)) < .15f, $"{t.Road.Plan.Name} at {s:0}: {At(edge - .02):0.00} and {At(edge + .05):0.00}");
                }
        }
    }
}
