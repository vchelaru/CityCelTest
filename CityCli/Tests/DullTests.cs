using System.Numerics;
using CityGen;
using Xunit;

namespace CityCli.Tests;

/// <summary>Where a drive shows nothing new, on made-up ways at 10 m/s.</summary>
public class DullTests
{
    static List<Dull.Place> East(int meters) => Enumerable.Range(0, meters / 5 + 1).Select(i => new Dull.Place(i * .5f, new(i * 5, 0), 0, 0)).ToList();
    static Sight House(string model, float x, float y = 12) => new(model, new(x, y, 0), 7, 70);
    static Dull With(IReadOnlyList<Sight> sights, Func<Vector2, string?>? water = null, Func<Vector2, float>? ground = null, params (Plot, float)[] walls) => new(sights, walls, ground ?? (_ => 0), water ?? (_ => null));

    [Fact]
    public void The_longest_stretch_is_the_one_without_anything_new()
    {
        // a house at 100 m, the same model at 400, another one at 700
        var all = With([House("a", 100), House("a", 400), House("b", 700)]).Find(East(800));
        Assert.Equal("b", all[0].Then);
        Assert.InRange(all[0].Seconds, 58, 62);                    // from 30 to 630 m: the second "a" is nothing new
        Assert.Equal("a", With([House("a", 100), House("a", 900)]).Find(East(1000))[0].Then);          // after more than a minute it is again
    }

    [Fact]
    public void Only_what_can_be_seen_counts()
    {
        string First(Dull d) => string.Join(' ', d.Find(East(300)).Where(s => s.Then != "").Select(s => s.Then));
        var house = House("a", 200);
        Assert.Equal("a", First(With([house])));
        Assert.Equal("", First(With([House("a", 200, 90)])));       // too far beside the road
        Assert.Equal("", First(With([house], null, null, (new Plot(new(-2, -11, 2, 60), 185, 13, 1, 0), 30))));                          // behind a tower
        Assert.Equal("a", First(With([house], null, null, (new Plot(new(-2, -11, 2, 60), 185, 13, 1, 0), 1))));                          // over a wall
        Assert.Equal("", First(With([house], null, p => p.Y > 6 && p.Y < 10 ? 20 : 0)));                 // behind a hill along the road
        Assert.Equal("the lake", First(With([], p => p.X > 150 && p.Y > 20 ? "the lake" : null)));       // once, though it goes on for the whole way
    }

    [Fact]
    public void In_a_town_crossings_ordered_lots_and_landmarks_are_new()
    {
        Catalog.Use([]);
        var region = RegionBuilder.Build(RegionPlan.Parse("""
            hub Alpha A at 0,0
            road Main main 0,0 -> 200,0
            road Side street 100,0 -> 100,80
            road East street 200,0 -> 200,80
            lot on Main at 40 north = konbini
            landmark shrine on Main at 150 north
            """));
        var dull = Dull.Of(region, _ => 0, _ => 7);
        var seen = Enumerable.Range(0, 40).SelectMany(i => dull.InView(new(0, new(i * 5, 2), 0, 0))).ToHashSet();
        Assert.Contains("the konbini ordered on Alpha Main at 40", seen);
        Assert.Contains("Alpha shrine", seen);
        Assert.Contains("the crossing of Alpha Main and Side", seen);
        Assert.DoesNotContain("the crossing of Alpha Main and East", seen);          // a corner
    }

    /// <summary>At 40 km/h, 11 m/s. A crossing halfway changes nothing, and a landmark there does.</summary>
    [Fact]
    public void A_long_street_is_boring_in_a_town_until_something_stands_beside_it()
    {
        const string plan = "hub Alpha A at 0,0\nroad Main main 0,0 -> 400,0\nroad Side street 200,0 -> 200,80\n";
        var hub = RegionPlan.Parse(plan).Hubs[0];
        var crossing = new Sight("the crossing of Alpha Main and Side", new(200, 0, 0), .5f, Dull.Crossing);
        var boring = With([crossing]).Streets(hub);
        Assert.Equal("Main", Assert.Single(boring).Road.Name);
        Assert.InRange(boring[0].Seconds, 34, 37);
        // it is new from 70 m before it on: 12 s are too few, and 24 s follow
        Assert.InRange(With([crossing, House("shrine", 200)]).Streets(hub).Single().Seconds, 22, 26);
        Assert.Empty(With([House("a", 120), House("b", 240), House("c", 330), House("d", 60)]).Streets(hub));
    }

    /// <summary>A tower on Main, and two streets that lead toward it from the south. A high konbini stands between it and East.</summary>
    [Fact]
    public void A_landmark_is_seen_from_the_street_without_a_house_in_the_way()
    {
        Catalog.Use([]);
        var region = RegionBuilder.Build(RegionPlan.Parse("""
            hub Alpha A at 500,300
            road Main main 0,0 -> 200,0
            road West street 60,-150 -> 60,0
            road East street 140,-150 -> 140,0
            landmark radiotower on Main at 100 north
            lot on Main at 115 south = konbini
            """));
        var hub = region.Plan.Hubs[0];
        var dull = Dull.Of(region, _ => 0, name => Catalog.Kind(name) switch { "radiotower" => 40, "konbini" => 60, _ => 3 });
        var views = Sees.Of(dull, hub, hub.Roads, _ => 0, Sees.Find(dull, hub, "radiotower"));
        Sees.View Of(string road, string way) => views.Single(v => v.Road.Name == road && v.Way == way);
        Assert.InRange(Of("West", "north").Seen, 90, 140);          // from close by it is too far to the side
        Assert.Null(Of("West", "north").By);
        Assert.InRange(Of("East", "north").Seen, 0, 50);
        Assert.Equal("the konbini of line 6", Of("East", "north").By);
        Assert.Equal((0, null), (Of("West", "south").Seen, Of("West", "south").By));
        Assert.Contains("\"Alpha radiotower\"", Assert.Throws<CliError>(() => Sees.Find(dull, hub, "castle")).Message);
    }
}
