using System.Numerics;
using CarPhysics;
using CityCelTest;
using CityGen;
using Traffic;
using Xunit;

/// <summary>A road over the land with one lane each way that begins at the end of a street and leads to an empty pad, on a small level land.</summary>
public class StreetRoadTests
{
    const string Towns = """
        hub Home H at 0,0
        road Main main -100,0 -> 100,0
        road Lane street 0,0 -> 20,50 -> 100,80
        hub Yard Y at 700,300 pad=-60,-60,60,60
        road Gate street -60,0 -> -10,0
        freeway Path P Home.Lane ahead -> Yard.Gate west
        """;
    static string Ground(string lanes) => $"""
        coast 9000,-9000 9000,9000
        plain 3 30
        ravines 3000 1500 1500
        town Home x 0,0 12 -150,-60 150,130
        town Yard x 700,300 12 -70,-70 70,70
        road Path x country 6 {lanes} 100,80 -> 640,300
        """;
    static RegionPlan Plan(string lanes = "lane=3.3")
    {
        var plan = RegionPlan.Parse(Towns);
        plan.Land = new Landscape(new Land(Ground(lanes)));
        return plan;
    }
    static readonly Region Region = RegionBuilder.Build(Plan());
    static readonly World World = new(Region);
    static Freeway Path => Region.Freeways.Single();

    [Fact]
    public void It_is_as_wide_as_the_street_where_it_begins()
    {
        Assert.Equal(Region.Plan.Hubs[0].Roads.Single(r => r.Name == "Lane").Half, Path.HalfAt(0), 3);
        Assert.Equal(Path.Half, Path.HalfAt(Path.Line.Length / 2), 3);
        Assert.Equal(Path.Lane(0, 0), Path.Lane(1, 0));
    }

    /// <summary>From the street over the whole road onto the pad.</summary>
    [Fact]
    public void Its_surface_has_no_step()
    {
        foreach (double side in new[] { -1.6, 0, 1.6 })
        {
            float? last = null;
            void On(double x, double y)
            {
                var g = World.GroundAt(new((float)x, (float)y), 40);
                Assert.Equal(Surface.Road, g.Surface);
                if (last is { } z) Assert.True(Math.Abs(g.Height - z) < .03f, $"{z} to {g.Height} at {x:0.0},{y:0.0}, {side} aside");
                last = g.Height;
            }
            var lane = Path.Plan.From;
            for (double u = lane.Road.B - 20; u <= lane.Road.B + FreewayShape.Mouth; u += .2) { var (x, y) = lane.Road.At(u, side); On(x, y); }
            for (double s = .1; s < Path.Line.Length; s += .2) { var (x, y) = Path.Line.At(s, side); On(x, y); }
            for (double x = 640 - FreewayShape.Mouth; x < 690; x += .2) On(x, 300 + side);
        }
    }

    /// <summary>The tops of a road near a low bridge are cut round, but not where it begins at a town.</summary>
    [Fact]
    public void It_begins_as_high_as_the_town_also_when_a_low_bridge_follows()
    {
        var plan = RegionPlan.Parse(Towns);
        plan.Land = new Landscape(new Land(Ground("lane=3.3").Replace("150,130", "150,130 slope=30").Replace("road Path", "river Low x 10-14 200,-900,1,20 200,900,.5,20\nroad Path")));
        var region = RegionBuilder.Build(plan);
        var path = region.Freeways.Single();
        Assert.Contains(Enumerable.Range(0, (int)path.Line.Length), s => path.Over!.Kind(s) == "bridge");
        Assert.Equal(region.Hubs[0].Rise, path.Z(0), .01);
        Assert.Equal(region.Hubs[1].Rise, path.Z(path.Line.Length), .01);
    }

    [Fact]
    public void What_stands_alone_is_on_the_ground_and_has_room()
    {
        var plan = RegionPlan.Parse(Towns);
        plan.Land = new Landscape(new Land(Ground("lane=3.3") + "\nstands farm 400,60 90\nstands grove 400,330\nstands torii 520,60 270\nstands shrine 300,-60 70\nstands hamlet 420,-60 170\nstands tree 520,-60"));
        var region = RegionBuilder.Build(plan);
        var land = plan.Land.Land;
        foreach (var s in land.Stands)
        {
            var pieces = region.Land.Sections.Single(o => o.Title.StartsWith(s.What + " at")).Pieces;
            Assert.All(pieces, p => Assert.InRange(p.Base!.Value - land.Height(p.X, p.Y), -.3, .2));
            Assert.All(pieces, p => Assert.True(new LandGround(region).InYard(p.X, p.Y), p.Name));
        }
        Assert.Contains("can't stand", Assert.Throws<FormatException>(() => new Land(Ground("lane=3.3") + "\nstands pagoda 0,0")).Message);
    }

    static Region Bending(string stands, string through = "330,60 360,190")
    {
        var plan = RegionPlan.Parse(Towns);
        plan.Land = new Landscape(new Land(Ground("lane=3.3").Replace("-> 640,300", $"{through} -> 640,300") + stands));
        return RegionBuilder.Build(plan);
    }

    /// <summary>In the tightest bend of the road, on its inside and its outside.</summary>
    [Fact]
    public void What_stands_beside_a_road_faces_it_and_is_clear_of_it()
    {
        double bend = Math.Round(Bending("").Freeways.Single().Line.Tightest().S);
        string[] whats = ["farm", "hamlet", "teahouse", "wayside", "shrine", "grove", "tree", "torii"];
        var region = Bending(string.Concat(whats.SelectMany(w => new[] { "left", "right" }.Select(side => FormattableString.Invariant($"\nstands {w} on Path at {bend} {side}")))));
        var road = region.Freeways.Single();
        Assert.True(road.Line.Tightest().Radius < 80, $"{road.Line.Tightest()}");
        Assert.Equal(whats.Length * 2, region.Stands.Count);
        foreach (var s in region.Stands)
        {
            var (x, y) = road.Line.At(bend);
            var (dx, dy) = Piece.Rotate(0, -1, s.Turn);
            var to = (new Spot(x, y) - s.At).Unit;
            Assert.True(dx * to.X + dy * to.Y > .999, $"{s} looks to {dx:0.00},{dy:0.00}, the road is at {to.X:0.00},{to.Y:0.00}");
            Assert.True(road.Line.Locate(s.At.X, s.At.Y, out _, out double off, 60) == false || off * s.Side > 0, $"{s} is on the other side");
            // its yard touches the strip beside the road and is not farther off than a bend asks for
            double beside = road.Line.Distance(s.At.X, s.At.Y, 60) - road.Half - Landscape.Verge - s.Yard;
            Assert.InRange(beside, -.3, .8);
        }
        Assert.Empty(CityChecks.Reaching(region));
    }

    /// <summary>Between the two arms of a road that turns back, the closest place to one arm may be too near to the other.</summary>
    [Fact]
    public void It_moves_away_from_its_road_until_the_other_arm_is_clear_too()
    {
        var region = Bending("\nstands castle on Path at 150 left\nstands castle on Path at 250 left\nstands castle on Path at 350 right", "within=60 420,60 440,110 300,150 330,230");
        var road = region.Freeways.Single();
        double room = road.Half + Landscape.Verge + 60;
        Assert.All(region.Stands, s =>
        {
            var (x, y) = road.Line.At(s.S);
            Assert.True((new Spot(x, y) - s.At).Length > room + 1, $"{s} did not move");
            Assert.True(road.Line.Distance(s.At.X, s.At.Y, 70) > room - .3, $"{s} is too near");
        });
    }

    [Fact]
    public void Check_names_what_reaches_into_a_road_or_a_town()
    {
        var region = Bending("\nstands farm 700,350\nstands wayside 330,64\nstands tree 200,-300");
        var wrong = CityChecks.Reaching(region).ToList();
        Assert.Equal(2, wrong.Count);
        Assert.Equal("land.txt", wrong[0].Line.File);
        Assert.Contains("the farm at 700,350 reaches into Yard", wrong[0].Message);
        Assert.Contains("the wayside at 330,64 reaches into Path", wrong[1].Message);
        Assert.Equal(wrong[0].Line.Line + 1, wrong[1].Line.Line);
    }

    [Fact]
    public void Past_the_end_of_its_road_it_is_left_out_and_check_tells()
    {
        var region = Bending("\nstands farm on Path at 5000 left");
        Assert.Empty(region.Stands);
        Assert.Contains("m long", Assert.Single(CityChecks.Dropped(region)).Message);
    }

    [Theory]
    [InlineData("stands farm on Nowhere at 100 left", "no road Nowhere")]
    [InlineData("stands farm on Path at 100", "at <m> <left|right>")]
    [InlineData("stands farm on Path at 100 north", "at <m> <left|right>")]
    [InlineData("stands farm on Path at far left", "at <m> <left|right>")]
    public void A_line_that_is_wrong_says_how_it_should_be(string line, string says) =>
        Assert.Contains(says, Assert.Throws<FormatException>(() => new Land(Ground("lane=3.3") + "\n" + line)).Message);

    [Fact]
    public void The_castle_is_dug_into_its_hill_and_stops_cars()
    {
        var plan = RegionPlan.Parse(Towns);
        plan.Land = new Landscape(new Land(Ground("lane=3.3") + "\nstands castle 400,330"));
        var region = RegionBuilder.Build(plan);
        var castle = region.Land.Sections.SelectMany(s => s.Pieces).Single(p => p.Name == "castle");
        foreach (var (x, y) in new[] { (-48, -38), (48, -38), (48, 38), (-48, 38) }) Assert.True(castle.Base < plan.Land.Land.Height(400 + x, 330 + y));
        Assert.NotEmpty(Catalog.Solids("castle"));
    }

    [Fact]
    public void Two_lanes_each_way_need_a_main_road()
    {
        Assert.Contains(PlanCheck.Run(Towns, null, out _, land: new(new Land(Ground("lanes=2")))), m => m.Message.Contains("Home.Lane is a street"));
    }

    [Fact]
    public void A_freeway_without_a_land_needs_a_main_road() =>
        Assert.Contains(PlanCheck.Run(Towns, null, out _), m => m.Message.Contains("Home.Lane is a street"));

    /// <summary>
    /// The road from Lane passes over the north end of Up. What the plan asks for there is not in the town, or only in part, and check says so. The city still loads, or an old recording
    /// couldn't be read. Only a lot with a building stops it.
    /// </summary>
    [Theory]
    [InlineData("landmark shrine on Up at {0} west", "the shrine")]
    [InlineData("landmark radiotower on Up at {0} west", "the radiotower")]
    [InlineData("lot on Up at {0} west = konbini", "this konbini")]
    [InlineData("lot on Up at {0} west = yard", "this yard")]
    [InlineData("footbridge Up at {0}", "this footbridge")]
    public void What_the_plan_puts_on_a_road_over_the_land_is_a_mistake(string line, string what)
    {
        (IReadOnlyList<Mistake> Loading, Region? Region) At(int at) => (PlanCheck.Run(Towns.Replace("hub Yard", $"road Far street 100,0 -> 170,0\nroad Up street 170,0 -> 170,140\n{string.Format(line, at)}\nhub Yard"), null, out var region,
            land: new(new Land(Ground("lane=3.3").Replace("-150,-60 150,130", "-150,-60 230,190")))), region);
        var (loading, region) = At(80);
        Assert.Equal(what == "this konbini", loading.Count > 0);
        var wrong = Assert.Single(region == null ? loading : CityChecks.Dropped(region));
        Assert.Equal(6, wrong.Line.Line);
        Assert.Contains(what, wrong.Message);
        (loading, region) = At(120);
        Assert.Empty(loading);
        Assert.Empty(CityChecks.Dropped(region!));
    }

    [Fact]
    public void An_empty_pad_has_only_its_asphalt()
    {
        Assert.Empty(Region.Hubs[1].Pieces);
        Assert.Equal("road", Region.Hubs[1].Marks.Single().Kind);
    }

    /// <summary>The fields of an open town lie over its whole ground, a rectangle around its streets. Another street that reaches farther makes that larger than the end of the first.</summary>
    [Fact]
    public void A_road_that_begins_inside_the_ground_of_an_open_town_is_found()
    {
        Region With(string more)
        {
            var plan = RegionPlan.Parse(Towns.Replace("hub Home H at 0,0\n", "hub Home H at 0,0\ncenter 0,0 dense=20 reach=60\n" + more));
            plan.Land = new Landscape(new Land(Ground("lane=3.3")));
            return RegionBuilder.Build(plan);
        }
        Assert.Empty(CityChecks.Buried(With("")));
        Assert.Contains("over the ground of Home, which covers it: lead Lane on to the edge", CityChecks.Buried(With("road Far street 100,0 -> 160,0\nroad Up street 160,0 -> 160,125\n")).Single().Message);
    }

    /// <summary>Slowly over the road and back: each way has one lane, which leads on into the one of the street.</summary>
    [Fact]
    public void Traffic_drives_both_ways_in_one_lane()
    {
        var map = new RoadMap(Region);
        var net = map.Freeway(0);
        Assert.Equal(2, net.Enter.Count);
        Assert.Equal(2, net.Links.Count(l => l.Leaves != null));
        Assert.All(net.Links, l => Assert.InRange(l.Fastest * 3.6f, 10, 40.1f));
        // from any lane of either place to any other
        var all = Enumerable.Range(0, map.Hubs).Select(map.Hub).Append(net).SelectMany(n => n.Links).ToHashSet();
        foreach (var from in net.Links)
        {
            var seen = new HashSet<Link> { from };
            var open = new Queue<Link>(seen);
            while (open.TryDequeue(out var l)) foreach (var o in l.Leaves == null ? l.Next : [map.Over(l)]) if (seen.Add(o)) open.Enqueue(o);
            Assert.Equal(all.Count, seen.Count);
        }
    }
}
