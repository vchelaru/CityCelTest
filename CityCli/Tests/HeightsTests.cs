using CityGen;
using Xunit;

namespace CityCli.Tests;

/// <summary>Tall buildings beside open land, and buildings higher than their road allows, in a made-up town of three streets.</summary>
public class HeightsTests
{
    /// <summary>Shops from 0 to 100 m with a street behind the main road and a lane off it, then a park, then open land.</summary>
    static readonly Lazy<Heights.Found> Town = new(() =>
    {
        Catalog.Use([]);
        var region = RegionBuilder.Build(RegionPlan.Parse("""
            hub Alpha A at 1000,2000
            road Main main 0,0 -> 300,0
            road Back street 0,40 -> 300,40
            road Lane lane 50,40 -> 50,100
            area shopping 0,-60 -> 100,100
            area park 100,-60 -> 200,100
            area houses 200,-60 -> 300,100 built=0
            lot on Main at 50 north = zakkyo floors=6
            lot on Main at 96 north = zakkyo floors=6
            lot on Main at 250 north = zakkyo floors=6
            lot on Lane at 70 east = zakkyo floors=6
            lot on Back at 30 south = zakkyo floors=5
            """));
        return Heights.Find(region, 0, null, (_, _) => null);
    });
    static string? Line(List<string> lines, string lot) => lines.Find(l => l.StartsWith($"  {lot} ("));

    [Fact]
    public void A_tall_building_with_open_land_beside_it_is_named_with_the_open_sides()
    {
        var line = Line(Town.Value.Beside, "Main at 250 north");
        Assert.NotNull(line);
        Assert.Contains("zakkyo, 6 floors, open to the", line);
        Assert.Contains("east: ", line);
        Assert.Contains("west: ", line);
        Assert.DoesNotContain("park", line);
    }

    [Fact]
    public void One_with_buildings_on_every_side_is_not()
    {
        Assert.Null(Line(Town.Value.Beside, "Main at 50 north"));           // its row, that across the main road, and the backs of the houses of the street behind
        Assert.Null(Line(Town.Value.Beside, "Back at 30 south"));
    }

    [Fact]
    public void A_park_is_named_as_a_park()
    {
        Assert.Contains("open to the east: park", Line(Town.Value.Beside, "Main at 96 north"));
    }

    [Fact]
    public void Six_floors_are_too_many_on_a_lane_and_not_on_a_main_road()
    {
        Assert.Contains("zakkyo, 6 floors on a lane, which allows 3", Line(Town.Value.High, "Lane at 70 east"));
        Assert.Null(Line(Town.Value.High, "Main at 50 north"));
        Assert.Null(Line(Town.Value.High, "Back at 30 south"));             // five on a street
        Assert.Equal(3, Heights.Most("old"));
        Assert.Equal(5, Heights.Most("street"));
        Assert.Equal(10, Heights.Most("main"));
    }

    [Fact]
    public void Floors_come_from_the_name_of_a_model_or_the_line_of_its_type()
    {
        Catalog.Use([BuildingType.Parse("spire", "width 8\ndepth 10\nfloors 12")]);
        Assert.Equal((5, 9, 4, 12, 0), (Catalog.Floors("zakkyo_56x5"), Catalog.Floors("office_120x9a"), Catalog.Floors("apartment_120x4"), Catalog.Floors("spire"), Catalog.Floors("house_74")));
        Catalog.Use([]);
    }

    [Fact]
    public void The_lists_begin_with_their_counts()
    {
        var text = Heights.Text(new(["  a"], [], 7, "1 field", ""), false);
        Assert.Equal("1 of 7 buildings over 3 floors stand beside open land (1 field), and 0 are higher than their road allows", text.Count);
        Assert.EndsWith("\n  a", text.Beside);
        Assert.Equal("", text.High);
        Assert.Contains("the town's edge", Town.Value.Open);
        Assert.Contains(" park", Town.Value.Open);
        Assert.Contains("a lane", Town.Value.Roads);
    }
}
