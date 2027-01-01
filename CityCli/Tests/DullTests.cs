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
        Assert.Contains("Alpha shrine on Main at 150", seen);
        Assert.Contains("the crossing of Alpha Main and Side", seen);
        Assert.DoesNotContain("the crossing of Alpha Main and East", seen);          // a corner
    }

    /// <summary>At 40 km/h, 11 m/s. A crossing halfway is new from 60 m before it on, and a crossing of two other streets is not.</summary>
    [Fact]
    public void A_long_street_is_boring_in_a_town_until_something_stands_beside_it()
    {
        const string plan = "hub Alpha A at 0,0\nroad Main main 0,0 -> 400,0\nroad Side street 200,0 -> 200,80\n";
        var hub = RegionPlan.Parse(plan).Hubs[0];
        var crossing = new Sight("the crossing of Alpha Main and Side", new(200, 0, 0), .5f, Dull.Crossing);
        var boring = With([]).Streets(hub);
        Assert.Equal("Main", Assert.Single(boring).Road.Name);
        Assert.InRange(boring[0].Seconds, 34, 37);
        // 12 s before it are too few, and 24 s follow
        boring = With([crossing]).Streets(hub);
        Assert.InRange(boring.Single().Seconds, 22, 26);
        Assert.Contains("after the crossing of Alpha Main and Side, until the drive ends", string.Join("\n", boring[0].Why));
        // the same one under the name that another street gave it
        Assert.InRange(With([crossing with { Kind = "the crossing of Alpha Side and Other" }]).Streets(hub).Single().Seconds, 22, 26);
        // one of a neighbor street, in view between the houses: no choice on this drive
        Assert.InRange(With([crossing with { At = new(200, 30, 0) }]).Streets(hub).Single().Seconds, 34, 37);
        Assert.Empty(With([House("a", 120), House("b", 240), House("c", 330), House("d", 60)]).Streets(hub));
    }

    /// <summary>A shrine that comes into view with the crossing, and a car park that is too low to count from the road.</summary>
    [Fact]
    public void A_boring_street_says_what_came_into_view_and_what_never_counted()
    {
        var hub = RegionPlan.Parse("hub Alpha A at 0,0\nroad Main main 0,0 -> 400,0\nroad Side street 200,0 -> 200,80\n").Hubs[0];
        var crossing = new Sight("the crossing of Alpha Main and Side", new(200, 0, 0), .5f, Dull.Crossing, Single: true);
        var park = new Sight("the carpark ordered on Alpha Main at 300", new(300, 12, 0), .2f, 2, Single: true);
        var boring = With([crossing, House("a", 60), House("shrine", 210), House("torii", 210), House("a", 330), park]).Streets(hub).Single();
        var (why, all) = (string.Join("\n", boring.Why), string.Join("\n", boring.All));
        Assert.Contains("Main from 0 to 400 at 40 km/h", why);
        Assert.Contains("after the crossing of Alpha Main and Side and 2 more at the same moment, which count as one, until the drive ends. Not new: 1 model seen in the 60 s before", why);
        Assert.Equal(5, boring.Why.Length);                        // both ways
        Assert.Contains("3 new at the same moment, which count as one: the crossing of Alpha Main and Side, shrine on Main at 210 north, torii on Main at 210 north", all);
        Assert.Contains("is not new because the same was in view in the 60 s before: a on Main at 330 north", all);
        Assert.Contains("never in view: the carpark ordered on Alpha Main at 300, 0.2 m high, so that it counts from 2 m on, and the drive comes no closer than", why);
    }

    /// <summary>Homes on the north side, and a tower at the east end that is new only to who drives toward it.</summary>
    [Fact]
    public void A_boring_street_is_explained_both_ways()
    {
        var hub = RegionPlan.Parse("hub Alpha A at 0,0\nroad Main main 0,0 -> 400,0\n").Hubs[0];
        var boring = With([House("a", 60), House("a", 200), House("a", 340), new Sight("tower", new(395, 12, 0), 30, 300)]).Streets(hub).Single();
        Assert.StartsWith("Main from 400 to 0 at 40 km/h", boring.Why[0]);          // the worse way first
        Assert.Contains("until the drive ends", boring.Why[1]);
        Assert.Contains(boring.Why, l => l.StartsWith("Main from 0 to 400 at 40 km/h"));
        Assert.Contains(boring.Why, l => l.Contains("after tower on Main at 395 north, until the drive ends"));
        Assert.Contains(boring.All, l => l.StartsWith("Main from 0 to 400 at 40 km/h"));
        // a way without a dull stretch gets one line: three towers beyond the east end, each in view from closer
        var east = With([new Sight("t1", new(450, 0, 0), 40, 400), new Sight("t2", new(450, 0, 0), 25, 250), new Sight("t3", new(450, 0, 0), 12, 120)]).Streets(hub).Single();
        Assert.Contains("Main from 0 to 400: something new at least every 15 s", east.Why);
    }

    [Fact]
    public void A_second_landmark_of_one_type_is_new_and_a_row_of_the_same_homes_is_not()
    {
        Catalog.Use([]);
        var region = RegionBuilder.Build(RegionPlan.Parse("""
            hub Alpha A at 0,0
            road Main main 0,0 -> 400,0
            landmark shrine on Main at 100 north
            landmark shrine on Main at 300 north
            """));
        var shrines = Dull.Of(region, _ => 0, _ => 7).Comes(East(400)).Where(c => c.Kind.Contains(" shrine on ")).ToList();
        Assert.Equal(["Alpha shrine on Main at 100", "Alpha shrine on Main at 300"], shrines.Select(c => c.Kind));
        Assert.All(shrines, c => Assert.True(c.New));

        var homes = With(Enumerable.Range(1, 12).Select(i => House("home_86", i * 30)).ToList()).Comes(East(400));
        Assert.Equal(1, homes.Count(c => c.New));
        Assert.Equal("home_86 on Main at 30 north", Dull.Lot(region.Plan.Hubs[0], homes[0].What!) is var lot ? $"{homes[0].Kind} {lot}" : "");
    }

    [Fact]
    public void Lists_of_an_earlier_review_of_the_town_go_when_the_plan_is_newer()
    {
        var folder = Directory.CreateTempSubdirectory().FullName;
        foreach (var f in new[] { "Alpha_wrong.txt", "Alpha_west_wrong.txt", "Alpha_east_wrong.txt", "Beta_wrong.txt" }) File.WriteAllText(Path.Combine(folder, f), "");
        var now = File.GetLastWriteTimeUtc(Path.Combine(folder, "Alpha_wrong.txt"));
        Assert.Empty(Commands.ReviewCommand.Stale(folder, "Alpha", "Alpha_east", now.AddMinutes(-1)));
        Assert.Equal(["Alpha_west_wrong.txt", "Alpha_wrong.txt"], Commands.ReviewCommand.Stale(folder, "Alpha", "Alpha_east", now.AddMinutes(1)).Select(Path.GetFileName).Order());
        Directory.Delete(folder, true);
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
        Assert.Contains("\"Alpha radiotower on Main at 100\"", Assert.Throws<CliError>(() => Sees.Find(dull, hub, "castle")).Message);
    }
}
