using CityGen;
using Xunit;

/// <summary>What a car pushes away, such as a parked car or a vending machine, never stands in another one: a touch would push both. On made-up ground.</summary>
public class GiveWayTests
{
    static string[] Doubled(Layout town)
    {
        var all = town.Sections.SelectMany(s => s.Pieces.Where(p => Catalog.GivesWay(p.Name)).Select(p => (s.Title, Piece: p))).ToArray();
        return all.SelectMany((a, i) => all.Take(i).Where(b => Math.Abs(a.Piece.X - b.Piece.X) < 8 && Math.Abs(a.Piece.Y - b.Piece.Y) < 8 && a.Piece.Solids().Any(s => b.Piece.Solids().Any(t => s.Overlaps(t))))
            .Select(b => $"the {a.Piece.Name} of {a.Title} in the {b.Piece.Name} of {b.Title}")).ToArray();
    }

    /// <summary>The last house of one street is not deep, and behind its back lies the yard of the other street with a truck. Two streets of Watase, where this was found.</summary>
    [Fact]
    public void The_machines_at_an_angled_corner_keep_out_of_the_yard_behind_their_lot()
    {
        const string mix = "homes=craft built=.93 okeya=1.6 kajiya=1.1 tateguya=1.5 tsumairi=1.6 hiraya=1.4 machiya=1 mushiko=.8 sangai=.8 kurashop=.3 kura=.3";
        var town = CityBuilder.Build(Plan.Parse($"""
            hub Alpha A at 0,0 seed=5
            road Nishi_Hiyoshi old -529,-654 -> -450,-592 -> -440,-582 -> -389,-527 -> -379,-518 -> -294,-453
            road Nishi_Motomachi old -450,-437 -> -364,-505
            area oldtown -580,-670 -> -360,-400 {mix}
            area oldtown -360,-670 -> -345,-409 {mix}
            """));
        Assert.Contains(town.Sections, s => s.Title == "lot Nishi_Motomachi/left/90" && s.Pieces.Exists(p => p.Name == "truck"));
        Assert.Contains(town.Sections, s => s.Title == "corner Nishi_Hiyoshi/left/226");
        // with the pass of the next test left out, so that it is the corner that looks
        Assert.DoesNotContain(town.Sections.Find(s => s.Title == "corner Nishi_Hiyoshi/left/226")!.Pieces, p => p.Name.StartsWith("vending_"));
        Assert.Empty(Doubled(town));
        // a corner with room behind it still gets its machines
        Assert.Contains(town.Sections, s => s.Title.StartsWith("corner ") && s.Pieces.Exists(p => p.Name.StartsWith("vending_")));
    }

    /// <summary>Whoever puts them: a lot, a corner, a stretch that is too short for a house, the curb.</summary>
    [Fact]
    public void Of_two_in_the_same_place_the_later_one_gives_way()
    {
        var town = new Layout { Bounds = new(0, 0, 100, 100) };
        var (first, second) = (town.Add("gap A/left/5"), town.Add("gap B/right/49"));
        first.Pieces.AddRange([new("vending_red", 10, 10, 0, 254), new("car", 30, 10, 0, 90, "teal"), new("lantern", 50, 10, 0, 0)]);
        // across the first machine, beside it, in the car, and in what no car pushes away
        second.Pieces.AddRange([new("vending_red", 10.8, 10.3, 0, 164), new("vending_blue", 12.5, 10, 0, 254), new("truck", 30.5, 11, 0, 0), new("vending_blue", 50, 10, 0, 0)]);
        Assert.Equal(2, Doubled(town).Length);

        CityBuilder.GiveWay(town);
        Assert.Empty(Doubled(town));
        Assert.Equal(3, first.Pieces.Count);
        Assert.Equal(["vending_blue", "vending_blue"], second.Pieces.Select(p => p.Name));
    }
}
