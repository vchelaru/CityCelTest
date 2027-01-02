using CityCelTest;
using CityGen;
using Xunit;

/// <summary>What the railway of rail_world.txt makes of the ground, and how a car feels it.</summary>
public class RailBedTests
{
    static string Text(string file) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "Tests", file));
    static readonly Lazy<Region> World = new(() => PlanCheck.Run(Text("rail_world.txt"), null, out var region, land: new Landscape(new Land(Text("rail_world_land.txt")))) is { Count: 0 } ? region! : throw new InvalidOperationException());
    static RailLine Loop => World.Value.Rails.Single();
    static IEnumerable<double> Outside(double step) => World.Value.Open(Loop).SelectMany(o => Enumerable.Range(0, (int)((o.To - o.From - 2) / step) + 1).Select(i => o.From + 1 + i * step));

    [Fact]
    public void The_ground_lies_below_its_bed_and_over_its_tunnel()
    {
        var ground = new LandGround(World.Value);
        foreach (double s in Outside(7))
            foreach (int side in new[] { -1, 0, 1 })
            {
                var (x, y) = Loop.Line.At(s, side * Loop.Bed.HalfAt(s));
                double z = Loop.Over.At(s).Z, land = ground.At(x, y).Z;
                string where = $"{s:0} m, {Loop.Over.Kind(s)}: rails at {z:0.00}, ground at {land:0.00}";
                if (Loop.Over.Kind(s) == "tunnel") Assert.True(land > z + Landscape.Room, where);
                else if (Loop.Over.Kind(s) == "bridge") Assert.True(land < z, where);
                // a bank holds it up, and a cut leaves it free
                else Assert.True(land < z && (land > z - 2.5 || Loop.Over.Kind(s - 20) != "" || Loop.Over.Kind(s + 20) != ""), where);
            }
    }

    /// <summary>On the ground, on bridges and in the tunnel, where the car's ground has to be that of the rails and not of the hill.</summary>
    [Fact]
    public void A_car_can_drive_along_it()
    {
        var ways = new LandWays(World.Value);
        foreach (double s in Outside(3))
            foreach (int track in new[] { -1, 1 })
            {
                var (x, y, z) = Loop.At(s, track);
                var on = ways.At(x, y, (float)z + 1);
                Assert.True(on is { } p && Math.Abs(p.Height - z) < .02, $"{s:0} m: rails at {z:0.00}, and the car at {on?.Height:0.00}");
            }
        // a street over the land is no railway
        Assert.All(Outside(50).Where(s => !Loop.Meets.Exists(m => Math.Abs(m.S - s) < 40) && Loop.Over.Kind(s) != "tunnel"), s => Assert.Null(ways.Street(Loop.Line.At(s).X, Loop.Line.At(s).Y)));
    }

    [Fact]
    public void A_road_over_it_has_a_bridge()
    {
        var ways = new LandWays(World.Value);
        var meets = Loop.Meets.Where(m => m.How == "under").ToList();
        Assert.NotEmpty(meets);
        foreach (var m in meets)
        {
            Assert.Contains(m.Road, World.Value.Freeways);
            Assert.Equal("bridge", m.Road.Over!.Kind(m.At));
            var (x, y) = m.Road.Line.At(m.At);
            Assert.Equal(m.Road.Z(m.At), ways.At(x, y)!.Value.Height, .05);
            Assert.Equal(Loop.Over.At(m.S).Z, ways.At(x, y, (float)Loop.Over.At(m.S).Z + 2)!.Value.Height, .05);
            // it begins and ends on ground that is not cut
            foreach (int way in new[] { -1, 1 })
            {
                double at = m.At;
                while (m.Road.Over.Kind(at) == "bridge") at += way * .5;
                Assert.InRange(Math.Abs(at - m.At), 5, 40);
                foreach (int side in new[] { -1, 1 })
                    Assert.InRange(new LandGround(World.Value).At(m.Road.Line.At(at + way, side * m.Road.HalfAt(at)).X, m.Road.Line.At(at + way, side * m.Road.HalfAt(at)).Y).Z, m.Road.Z(at) - 2, m.Road.Z(at));
            }
        }
    }

    [Fact]
    public void No_railing_of_a_town_stands_on_it_and_no_bed_is_missing_there()
    {
        foreach (var t in Loop.Towns)
        {
            var hub = World.Value.Hubs[t.Hub];
            Assert.NotEmpty(hub.Fences);
            foreach (var f in hub.Fences)
                for (double k = 0; k <= 1; k += .01)
                    Assert.True(Loop.Line.Distance(f.X0 + (f.X1 - f.X0) * k, f.Y0 + (f.Y1 - f.Y0) * k, 5) > Railway.Half, $"a railing at {f.X0:0},{f.Y0:0}");
            var ground = new GroundMap(hub);
            for (double s = t.From - 30; s < t.To + 30; s += 1)
                if (Loop.Line.At(Loop.Within(s)) is var (x, y) && hub.Bounds.Contains(x, y)) Assert.True(ground.IsLow(x, y), $"no bed at {x:0},{y:0}");
        }
    }
}
