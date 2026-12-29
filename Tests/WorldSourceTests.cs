using System.Numerics;
using CityCelTest;
using CityGen;
using Xunit;

/// <summary>The regions of the world, built when somebody asks.</summary>
public class WorldSourceTests
{
    static readonly (string, string)[] Texts = Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "buildings"), "*.txt").Select(f => (Path.GetFileName(f), File.ReadAllText(f))).Prepend(("city.txt", RegionTests.Text)).ToArray();
    static CitySource Two(Vector2 at) => new(Texts, new Playground(Playground.InCity), new Countryside(Countryside.InCity), Vector2.Zero, at);

    [Fact]
    public async Task The_towns_of_a_region_are_the_same_wherever_it_stands()
    {
        var at = new Vector2(8192, -4096);
        var source = Two(at);
        Region here = (await source.Ask(0)).Region, there = (await source.Ask(1)).Region;
        // the open land is another one, as its fields and woods follow a grid of the whole world
        Assert.Equal(here.Hubs.Sum(l => l.Pieces.Count()), there.Hubs.Sum(l => l.Pieces.Count()));
        foreach (var (a, b) in here.Hubs.SelectMany(l => l.Pieces).Zip(there.Hubs.SelectMany(l => l.Pieces)))
        {
            Assert.Equal((a.Name, a.Turn), (b.Name, b.Turn));
            Assert.True(Math.Abs(a.X + at.X - b.X) < .001 && Math.Abs(a.Y + at.Y - b.Y) < .001, $"{a} and {b}");
        }
        Assert.Equal(here.Freeways.Count, there.Freeways.Count);
        // and what is known before it is built is right
        var (plan, land) = source.Regions[1];
        Assert.Equal(there.Plan.Hubs.Select(h => (h.Name, h.X, h.Y)), plan.Hubs.Select(h => (h.Name, h.X, h.Y)));
        foreach (var hub in there.Hubs) Assert.True(land.Contains(hub.Bounds.X0, hub.Bounds.Y0) && land.Contains(hub.Bounds.X1, hub.Bounds.Y1));
    }

    /// <summary>H changes the building types, which must not happen in the middle of a region.</summary>
    [Fact]
    public void Nothing_is_being_built_after_a_rest()
    {
        var source = Two(new(8192, 0));
        Task<BuiltRegion>? asked = null;
        var roads = new Traffic.RoadMap(source.Regions, async i => (await (asked = source.Ask(i))).Region);
        roads.Near(8192 - 4000, 0, 1, new());                                   // near enough to begin with the second region
        Assert.False(asked!.IsCompleted);
        source.Rest();
        Assert.True(asked.IsCompleted);
    }

    [Fact]
    public void A_region_is_built_once_while_somebody_has_it()
    {
        var source = Two(new(8192, 0));
        var first = source.Ask(1);
        Assert.Same(first, source.Ask(1));
        Assert.NotSame(first, source.Ask(0));
    }
}
