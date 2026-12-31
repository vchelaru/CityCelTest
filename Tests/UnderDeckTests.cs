using CityGen;
using Xunit;

/// <summary>What stands below an elevated road.</summary>
public class UnderDeckTests
{
    /// <summary>A tree of the gardens behind the houses came through the ramp in Shinto, where it is 2 m high.</summary>
    [Fact]
    public void No_tree_and_no_bush_comes_through_an_elevated_road()
    {
        var hub = RegionPlan.Parse("""
            hub Big B at 0,0
            center 0,60 dense=300 reach=600
            road West main 0,-100 -> 0,260
            road East main 300,-100 -> 300,260
            road South street 0,0 -> 300,0
            road North street 0,160 -> 300,160
            deck High 8.4 6,80,0 -> 100,80,5 -> 200,80,5 -> 294,80,0
            """).Hubs[0];
        var town = CityBuilder.Build(hub);
        var deck = town.Decks.Single();
        var through = town.Pieces.Where(p => p.Name.StartsWith("tree_") || p.Name.StartsWith("shrub")).Where(p =>
            deck.Line.Locate(p.X, p.Y, out double s, out double off) && Math.Abs(off) < deck.Half && deck.At(s).Z < (p.Name == "shrub" ? 1.2 : 6)).ToList();
        Assert.Empty(through.Select(p => $"{p.Name} at {p.X:0},{p.Y:0}"));
    }
}
