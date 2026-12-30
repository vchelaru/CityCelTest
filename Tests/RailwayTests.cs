using System.Numerics;
using CarPhysics;
using CityCelTest;
using CityGen;
using Traffic;
using Xunit;

/// <summary>A railway past a station, and the streets that run over it.</summary>
public class RailwayTests
{
    /// <summary>A straight street and one that bends, both over the rails.</summary>
    const string Streets = "hub Eki 駅 at 0,0\nroad Hon main -60,0 -> 260,0\nroad Tate street 40,0 -> 40,-130\nroad Mage street 160,0 -> 163,-40 -> 180,-80 -> 170,-130\nroad Ura street 40,-130 -> 170,-130\n";
    const string Rails = "railway -60,-50 -> station -> 260,-50";
    static readonly Region Region = RegionBuilder.Build(RegionPlan.Parse(Streets + "landmark station on Hon at 100 south\n" + Rails));
    static readonly Layout Town = Region.Hubs[0];
    static readonly World Ground = new(Region);

    [Fact]
    public void Streets_that_meet_the_rails_get_a_level_crossing()
    {
        Assert.Empty(PlanCheck.Run(Streets + "landmark station on Hon at 100 south\n" + Rails, null, out _));
        Assert.Equal(["Mage", "Tate"], Town.LevelCrossings.Select(c => c.Road.Name).Order());
        foreach (var s in Town.Sections.Where(s => s.Title.StartsWith("level crossing")))
            Assert.Equal((2, 2), (s.Pieces.Count(p => p.Name == "railsignal"), s.Pieces.Count(p => p.Name == "railgate")));
        // the train stands on the rails
        var train = Town.Pieces.Single(p => p.Name == "train");
        Assert.True(new GroundMap(Town).IsBed(train.X, train.Y));
        Assert.DoesNotContain(Town.Pieces, p => p.Name == "track");
    }

    [Theory]
    [InlineData("landmark shrine on Hon at 100 south\n" + Rails, "this hub has none")]
    [InlineData("landmark station on Hon at 100 south\nrailway 60,-120 -> station -> 270,-50", "bends too tightly")]
    [InlineData("railway 20,-20 -> 60,-110", "at an angle of 24 degrees")]
    [InlineData("railway -60,-8 -> 100,-14 -> 270,-20", "from where Hon meets it")]
    [InlineData("railway -60,-60 -> 45,-60", "the railway ends on Tate")]
    [InlineData("road Oku street 100,0 -> 100,-60\nrailway -60,-60 -> 270,-60", "Oku ends on the railway")]
    [InlineData("railway -60,-9 -> 30,-9", "too close beside Hon")]
    [InlineData("railway -900,-60 -> 270,-60", "leaves the town")]
    [InlineData("heights x 0 200\nheights y -130 0 0\nheights y 0 0 0\nrailway -20,-60 -> 220,-60", "only runs on level ground")]
    public void Check_says_plainly_where_rails_cannot_run(string lines, string says)
    {
        var mistakes = PlanCheck.Run(Streets + lines, null, out _);
        Assert.True(mistakes.Any(m => m.Message.Contains(says)), string.Join("\n", mistakes.Select(m => m.Message)));
    }

    /// <summary>Both ways over both crossings in a lane at 40 km/h, on the wheels all the time and past every post.</summary>
    [Fact]
    public void A_car_drives_over_the_rails_without_a_bump()
    {
        foreach (var c in Town.LevelCrossings)
            foreach (int way in new[] { -1, 1 })
            {
                var car = new Car(TinyTown.Read("kei"), Ground, TinyTown.Rules);
                float lane = (float)(c.Road.Vertical ? way : -way) * 1.6f;
                Vector2 Spot(double u) { var (x, y) = c.Road.At(u, lane); return new((float)x, (float)y); }
                double at = c.U - way * 14;
                var ahead = Spot(at + way) - Spot(at);
                car.Place(Spot(at), MathF.Atan2(ahead.Y, ahead.X), 0);
                for (int i = 0; i < 120 * 6 && way * (at - c.U) < 14; i++)
                {
                    c.Road.Locate(car.Latest.InWorld.X, car.Latest.InWorld.Y, out at, out _);
                    var to = Spot(at + way * 6) - car.Latest.InWorld;
                    float turn = MathF.IEEERemainder(MathF.Atan2(to.Y, to.X) - car.Latest.Heading, MathF.Tau);
                    car.Advance(new(car.Latest.Speed < 11.1f ? 1 : 0, Math.Clamp(turn * 2, -1, 1)), Car.Step);
                    Assert.InRange(car.Latest.Height, -.03f, .03f);
                    Assert.Equal(0, car.Knocked);
                }
                Assert.True(way * (at - c.U) >= 14, $"{c.Road.Name}: stood {at - c.U:0.0} m from the rails");
            }
    }

    /// <summary>Whoever drives into a post on the sidewalk is stopped by it, and nothing solid reaches over the street.</summary>
    [Fact]
    public void Posts_are_solid_where_they_stand()
    {
        foreach (var post in Town.Pieces.Where(p => p.Name is "railsignal" or "railgate"))
        {
            var solid = post.Solids().Single().Around;
            Assert.NotEqual(Vector2.Zero, Ground.PushOut(new((float)(solid.X0 + solid.X1) / 2, (float)(solid.Y0 + solid.Y1) / 2), .3f));
        }
        foreach (var c in Town.LevelCrossings)
            for (double u = c.U - 12; u <= c.U + 12; u += .5)
                for (double off = .3 - c.Road.Half; off < c.Road.Half; off += .4)
                {
                    var (x, y) = c.Road.At(u, off);
                    Assert.Equal(Vector2.Zero, Ground.PushOut(new((float)x, (float)y), .2f));
                }
    }

    [Fact]
    public void Nothing_is_built_painted_or_parked_on_the_rails()
    {
        var rails = Town.Strips.Where(s => s.Kind is "ballast" or "deck").SelectMany(s => s.Plots()).ToArray();
        Assert.All(Town.Pieces.Where(p => p.Name != "train"), p => Assert.DoesNotContain(p.Solids(), s => rails.Any(r => r.Overlaps(s, .05))));
        foreach (var kind in new[] { "line", "dash" }) Assert.DoesNotContain(Town.Lands(kind), m => rails.Any(r => r.Overlaps(m, .01)));
    }

    /// <summary>With the street alone the traffic has a parking space at that place.</summary>
    [Theory]
    [InlineData("", true)]
    [InlineData("\nrailway 0,-63 -> 200,-63", false)]
    public void Traffic_does_not_park_on_a_crossing(string rails, bool parks)
    {
        var region = RegionBuilder.Build(RegionPlan.Parse("hub A A at 0,0\nroad Hon main 0,0 -> 200,0\nroad Tate street 40,0 -> 40,-130\nroad Yoko street 160,0 -> 160,-130\nroad Ura street 40,-130 -> 160,-130" + rails));
        var lanes = new RoadMap(region).Hub(0);
        Assert.NotEmpty(lanes.Spaces);
        Assert.Equal(parks, lanes.Spaces.Any(s => s.In.At(s.In.Length) is var p && Math.Abs(s.In.X + p.X - 40) < 6 && Math.Abs(s.In.Y + p.Y + 63) < 7));
    }

    /// <summary>The bed is as low as the road, where it crosses the sidewalks too, so that nothing steps up beside the rails.</summary>
    [Fact]
    public void The_whole_bed_lies_as_low_as_the_road()
    {
        foreach (var bed in Town.Strips.Where(s => s.Kind is "ballast" or "deck").SelectMany(s => s.Plots()).Select(p => p.Around))
            Assert.Equal(0, Ground.GroundAt(new((float)(bed.X0 + bed.X1) / 2, (float)(bed.Y0 + bed.Y1) / 2), 1).Height);
    }

    [Fact]
    public void Traffic_drives_over_the_rails()
    {
        var run = new TrafficRun(Region, Ground, TinyTown.Settings(12, 1), 100, -60);
        var over = new HashSet<string>();
        run.Run(240, _ => { foreach (var c in run.Cars.All) if (Town.LevelCrossings.Find(o => o.Road.At(o.U, 0) is var (x, y) && Math.Abs(x - c.X) + Math.Abs(y - c.Y) < 3) is { } on) over.Add(on.Road.Name); });
        Assert.Equal(2, over.Count);
        Assert.Empty(run.Off);
        Assert.Empty(run.Stands);
        Assert.Equal(0, run.Hits);
    }

    /// <summary>With a freeway the town is closed all around. Its railings stand beside the rails and behind their ends, and a car on the bed can't leave either.</summary>
    [Fact]
    public void Railings_of_a_town_with_a_freeway_leave_the_rails_free()
    {
        var region = RegionBuilder.Build(RegionPlan.Parse(Streets + "landmark station on Hon at 100 south\n" + Rails + "\nhub B B at 1500,0\nroad S main 0,0 -> 100,0\nroad T street 50,0 -> 50,60\nfreeway F F Eki.Hon east -> B.S west"));
        var town = region.Hubs[0];
        var bed = town.Lands("ballast", "deck").ToArray();
        Assert.Contains(town.Fences, f => f.Shut);
        Assert.Empty(town.Fences.Where(f => Enumerable.Range(0, 41).Any(k => Array.Exists(bed, b => b.Contains(f.X0 + (f.X1 - f.X0) * k / 40, f.Y0 + (f.Y1 - f.Y0) * k / 40)))));
        Assert.Empty(CityChecks.Escapes(region, new(region)));
    }

    /// <summary>A town further out in the land has its crossings there too.</summary>
    [Fact]
    public void Rails_move_with_their_town()
    {
        var there = RegionBuilder.Build(RegionPlan.Parse((Streets + "landmark station on Hon at 100 south\n" + Rails).Replace("at 0,0", "at 5000,-3000")));
        var (x, y) = Town.LevelCrossings[0].Road.At(Town.LevelCrossings[0].U, 0);
        var g = new World(there).GroundAt(new((float)x + 5000, (float)y - 3000 + 6), 1);
        Assert.True(new GroundMap(there.Hubs[0]).IsBed(x + 5000, y - 3000));
        Assert.True(g.Height < .2f);
    }
}
