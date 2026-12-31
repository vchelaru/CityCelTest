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

    [Fact]
    public void An_unknown_mix_is_a_mistake() => Assert.Contains("suburb", Assert.Throws<PlanException>(() => Build("homes=villa")).Message);
}
