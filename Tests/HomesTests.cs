using CityGen;
using Xunit;

/// <summary>The word homes= of an area: each home draws its distance, its edge and the place of its car. On made-up ground.</summary>
public class HomesTests
{
    /// <summary>Four streets with about 170 homes, one of them bent.</summary>
    static Layout Build(string words) => CityBuilder.Build(Plan.Parse($"""
        hub Alpha A at 0,0 seed=4
        road Main street 0,-250 -> 0,250
        road Side lane 0,0 -> 90,12 -> 240,0
        road Back lane 0,120 -> 250,120
        road Down lane 0,-120 -> 250,-120
        area houses -60,-300 -> 300,300 apartment=0 {words}
        """));
    static readonly Lazy<Layout> Suburb = new(() => Build("homes=suburb"));

    static List<Layout.Section> Homes(Layout town) => town.Sections.Where(s => s.Title.StartsWith("lot ") && s.Pieces.Exists(p => Catalog.IsBuilding(p.Name))).ToList();
    static Piece House(Layout.Section s) => s.Pieces.Find(p => Catalog.IsBuilding(p.Name))!;
    static string Edge(Layout.Section s) => s.Pieces.Find(p => p.Name.StartsWith("edge_"))?.Name ?? "";
    static string Car(Layout.Section s) => House(s).Name == "townhouse" ? "garage" : s.Pieces.Exists(p => p.Name == "carport") ? "roof" : s.Marks.Exists(m => m.Kind == "pave_concrete") ? "corner" : "";
    /// <summary>From the middle of the road to the walls of the house.</summary>
    static double Back(Layout.Section s)
    {
        var (road, side) = s.On!.Value;
        double at = (s.Along.From + s.Along.To) / 2;
        var ((x0, y0), (x1, y1)) = (road.At(at, 0), road.At(at, side));
        return House(s).ToPlot(Catalog.Walls(House(s).Name)).Corners.Min(c => (c.X - x0) * (x1 - x0) + (c.Y - y0) * (y1 - y0)) - road.Front;
    }

    [Fact]
    public void Few_homes_have_a_garage_and_half_have_no_car()
    {
        var homes = Homes(Suburb.Value);
        double Share(string car) => homes.Count(h => Car(h) == car) / (double)homes.Count;
        Assert.True(homes.Count > 100, $"{homes.Count} homes");
        Assert.InRange(Share(""), .4, .6);
        Assert.InRange(Share("corner"), .2, .4);
        Assert.InRange(Share("roof"), .02, .15);
        Assert.InRange(Share("garage"), .05, .2);
        Assert.All(Homes(Build("")), h => Assert.DoesNotContain(h.Pieces, p => p.Name.StartsWith("edge_")));
    }

    [Fact]
    public void Neighbors_differ_in_distance_and_edge()
    {
        var rows = Homes(Suburb.Value).GroupBy(h => h.On!.Value).Select(r => r.OrderBy(h => h.Along.From).ToList());
        var pairs = rows.SelectMany(r => r.Zip(r.Skip(1))).Where(p => p.Second.Along.From - p.First.Along.To < 1).ToList();
        Assert.True(pairs.Count > 80);
        Assert.True(pairs.Count(p => Edge(p.First) != "" && Edge(p.First) == Edge(p.Second)) <= pairs.Count / 20);
        Assert.True(pairs.Count(p => Math.Abs(Back(p.First) - Back(p.Second)) < .5) <= pairs.Count / 5, $"{pairs.Count(p => Math.Abs(Back(p.First) - Back(p.Second)) < .5)} of {pairs.Count} stand as far back as the one before");
    }

    /// <summary>Also where a car stands under a roof, or a house shows its side.</summary>
    [Fact]
    public void Nothing_of_a_home_stands_in_another_one_or_on_the_street()
    {
        var town = Suburb.Value;
        var roads = town.Lands("road").Concat(town.Lands("walk")).ToList();
        foreach (var h in Homes(town))
        {
            var solid = h.Pieces.Where(p => !p.Name.StartsWith("edge_")).SelectMany(p => p.Solids().Select(s => (p.Name, Land: s))).ToList();
            for (int i = 0; i < solid.Count; i++)
                for (int k = 0; k < i; k++)
                    if (solid[i].Name != solid[k].Name) Assert.False(solid[i].Land.Overlaps(solid[k].Land, .01), $"{h.Title}: {solid[i].Name} in {solid[k].Name}");
            foreach (var (name, land) in h.Pieces.SelectMany(p => p.Solids().Select(s => (p.Name, s)))) Assert.False(roads.Exists(r => r.Overlaps(land, .02)), $"{h.Title}: {name} on the street");
        }
        var houses = Homes(town).Select(h => House(h).ToPlot(Catalog.Walls(House(h).Name))).ToList();
        for (int i = 0; i < houses.Count; i++) for (int k = 0; k < i; k++) Assert.False(houses[i].Overlaps(houses[k], .01));
    }

    [Fact]
    public void Old_houses_stand_uneven_and_leave_a_garden_open_now_and_then()
    {
        var town = CityBuilder.Build(Plan.Parse("""
            hub Alpha A at 0,0 seed=4 varied
            road Main street 0,-250 -> 0,250
            area oldtown -60,-300 -> 60,300 homes=old
            """));
        Assert.True(Homes(town).Select(h => Math.Round(Back(h), 1)).Distinct().Count() > 6);
        Assert.Contains(town.Sections, s => s.Title.StartsWith("lot ") && s.Pieces.Exists(p => p.Name == "edge_plaster") && !s.Pieces.Exists(p => Catalog.IsBuilding(p.Name)));
    }

    static Layout Old(string words) => CityBuilder.Build(Plan.Parse($"""
        hub Alpha A at 0,0 seed=4 varied
        road Main old 0,-250 -> 0,250
        road Side old 0,0 -> 240,0
        road Hoso narrow 0,120 -> 120,120
        area oldtown -60,-300 -> 300,300 {words}
        """));
    static List<Layout.Section> Lots(Layout town) => town.Sections.Where(s => s.Title.StartsWith("lot ")).ToList();

    /// <summary>Some lots of craftsmen are a yard with a shed or a gap with a car, and most vehicles there are small trucks. Others are a house.</summary>
    [Fact]
    public void Craftsmen_have_yards_with_sheds_and_small_trucks()
    {
        var lots = Lots(Old("homes=craft"));
        double Share(string piece) => lots.Count(l => l.Pieces.Exists(p => p.Name == piece)) / (double)lots.Count;
        Assert.True(lots.Count > 100, $"{lots.Count} lots");
        Assert.InRange(Share("shed"), .06, .2);
        Assert.InRange(Share("truck"), .04, .2);
        Assert.InRange(Share("car"), .02, .15);
        Assert.InRange(lots.Count(l => l.Pieces.Exists(p => Catalog.IsBuilding(p.Name))) / (double)lots.Count, .65, .9);
    }

    /// <summary>Behind walls and hedges, and no car anywhere.</summary>
    [Fact]
    public void Samurai_live_far_back_behind_a_wall_or_a_hedge_and_leave_whole_lots_as_gardens()
    {
        var lots = Lots(Old("homes=samurai kura=0"));
        Assert.True(lots.Count > 80, $"{lots.Count} lots");
        Assert.DoesNotContain(lots, l => l.Pieces.Exists(p => p.Name is "car" or "truck"));
        Assert.All(lots, l => Assert.NotEqual("", Edge(l)));
        var homes = lots.Where(l => l.Pieces.Exists(p => Catalog.IsBuilding(p.Name))).ToList();
        Assert.All(homes, h => Assert.InRange(Back(h), 3, 5.3));
        Assert.InRange(1 - homes.Count / (double)lots.Count, .1, .4);
        Assert.Contains(lots, l => Edge(l) == "edge_hedge");
        Assert.Contains(lots, l => Edge(l) == "edge_plaster");
    }

    /// <summary>Slabs over the gutter and the stone step lie where the model has its door.</summary>
    [Fact]
    public void Slabs_and_steps_lie_before_the_door()
    {
        int slabs = 0, steps = 0;
        foreach (var s in Old("homes=craft").Sections.Where(s => s.Title.StartsWith("lot ")))
        {
            if (s.Pieces.Find(p => Catalog.IsBuilding(p.Name) && Catalog.Door(p.Name) != 0) is not { Name: not null } house) continue;
            double door = Catalog.Door(house.Name);
            bool north = s.On!.Road.Name != "Side";                                     // along y
            bool Before(double x, double y) => Math.Abs(Math.Abs(north ? y - house.Y : x - house.X) - door) < .1;
            var over = s.Marks.Where(m => m.Kind == "slab").ToList();
            if (over.Count > 0)
            {
                slabs++;
                Assert.True(Before(over.Average(m => (m.Area.X0 + m.Area.X1) / 2), over.Average(m => (m.Area.Y0 + m.Area.Y1) / 2)), $"{s.Title}: slabs beside the door of {house.Name}");
            }
            foreach (var p in s.Pieces.Where(p => p.Name == "step"))
            {
                steps++;
                Assert.True(Before(p.X, p.Y), $"{s.Title}: the step beside the door of {house.Name}");
            }
        }
        Assert.True(slabs > 5 && steps > 2, $"{slabs} with slabs, {steps} steps");
    }

    /// <summary>They stand in the line of the walls, where nothing else gives light: no shops, no street lamps.</summary>
    [Fact]
    public void Samurai_have_a_stone_lantern_about_every_30_m()
    {
        // without a landmark, which could have its own
        var town = Old("homes=samurai kura=0");
        var all = town.Pieces.Where(p => p.Name == "lantern").ToList();
        double Far(Piece a, Piece b) => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));
        Assert.True(all.Count > 15, $"{all.Count} lanterns");
        Assert.All(all, a => Assert.True(all.Where(b => b != a).Min(b => Far(a, b)) is > 17 and < 45));
        Assert.DoesNotContain(Old("homes=craft").Pieces, p => p.Name == "lantern");
    }

    /// <summary>No lawn lies open beside a lane, except at its mouths, where cars turn.</summary>
    [Fact]
    public void A_wall_or_a_hedge_goes_on_where_no_house_stands_at_a_narrow_lane()
    {
        // the first lots lie along Main, and those of Hoso begin behind them
        var town = Old("built=.4");
        var edges = town.Sections.Where(s => s.Title.StartsWith("edge Hoso/")).SelectMany(s => s.Pieces).ToList();
        Assert.True(edges.Count > 10, $"{edges.Count} pieces");
        Assert.All(edges, e => Assert.InRange(Math.Abs(e.Y - 120), 1.8, 2.1));
        Assert.All(edges, e => Assert.True(e.X > 6));
        Assert.DoesNotContain(town.Sections, s => s.Title.StartsWith("edge Side/"));
    }

    [Fact]
    public void An_unknown_mix_is_a_mistake() => Assert.Contains("suburb", Assert.Throws<PlanException>(() => Build("homes=villa")).Message);
}
