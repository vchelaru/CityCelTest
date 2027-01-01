using System.Numerics;
using CityCelTest;
using CityGen;
using Xunit;

/// <summary>What "citycli talk --places" says of each place, in the town of tiny_town.txt with three places in it.</summary>
public class PlaceFactsTests
{
    [Fact]
    public void A_place_has_its_section_street_and_building_and_says_when_nothing_is_built_there_or_its_stop_is_taken()
    {
        var plan = RegionPlan.Parse(TinyTown.Text.Replace("landmark station on Omote at 32 south", "landmark station on Omote at 32 south\nplace trains on Omote at 32 south\nplace corner on Nishi at 60 east\nplace walled on Naka at 30 west"));
        var region = RegionBuilder.Build(plan);
        var world = new World(region);
        var walled = StoryPlaces.Named(plan.Hubs[0]).Single(p => p.Name == "walled").Stop;
        world.Wall = (walled - new Vector2(3, 0), walled + new Vector2(3, 0), .2f, 100);
        var all = PlaceFacts.Of(region, world, TinyTown.Read("kei"), "Machi");
        Assert.Equal(["trains", "corner", "walled"], all.Select(p => p.Place.Name));
        Assert.Equal(("Machi", "", "city.txt", "Omote", 32.0, "south", "station", (string?)null), (all[0].Town, all[0].Section, all[0].File, all[0].Street, all[0].At, all[0].Side, all[0].Building, all[0].Blocked));
        Assert.Null(all[1].Building);                                   // the street Yoko begins there
        Assert.NotNull(all[2].Building);
        Assert.Equal("something solid stands in the stop", all[2].Blocked);
        Assert.True(all[2].Away > 1 && all[0].Away < 1, $"{all[2].Away} {all[0].Away}");
        Assert.Empty(PlaceFacts.Of(region, world, TinyTown.Read("kei"), "Machi", "north"));
    }

    [Fact]
    public void A_farm_and_a_yard_that_the_plan_orders_are_what_is_built_at_a_place_before_their_open_middle()
    {
        var plan = RegionPlan.Parse(TinyTown.Text.Replace("landmark station on Omote at 32 south", "landmark station on Omote at 32 south\nlot on Kita centered at 40 north = farm\nplace farm on Kita at 40 north\nlot on Kita centered at 95 north = yard\nplace scrap on Kita at 95 north"));
        var region = RegionBuilder.Build(plan);
        var all = PlaceFacts.Of(region, new World(region), TinyTown.Read("kei"), "Machi");
        Assert.Equal([("farm", "farm"), ("scrap", "yard")], all.Select(p => (p.Place.Name, p.Building)));      // the house and the storehouse of a farm stand beside its middle, and a yard has containers only
    }
}
