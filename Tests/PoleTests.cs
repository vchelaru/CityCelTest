using CityGen;
using Xunit;

/// <summary>The poles along narrow streets and the wires between them, where a deck crosses.</summary>
public class PoleTests
{
    const string Town = """
        hub Alpha A at 0,0 seed=4
        road Kita main -100,100 -> 100,100
        road Minami main -100,-100 -> 100,-100
        road Nishi street -100,-100 -> -100,100
        road Higashi street 100,-100 -> 100,100
        road Neko alley 0,-100 -> 0,100
        """;

    /// <summary>The places of the poles along the alley, and the wires there.</summary>
    static (double[] Poles, Wire[] Wires) Alley(string deck)
    {
        var plan = Plan.Parse(Town + "\n" + deck);
        Assert.Equal(deck == "" ? 0 : 1, plan.Decks.Count);
        var layout = CityBuilder.Build(plan);
        return (layout.Pieces.Where(p => p.Name.StartsWith("pole_") && Math.Abs(p.X) < 10).Select(p => p.Y).Order().ToArray(), layout.Wires.Where(w => Math.Abs(w.X0) < 10).ToArray());
    }

    [Theory]
    [InlineData(12, 1)]                                          // one pole stood in its lane
    [InlineData(4, 0)]                                           // so narrow that only a wire went through it
    public void No_pole_and_no_wire_goes_through_a_low_deck(double width, int gone)
    {
        var (open, wires) = Alley("");
        var (poles, left) = Alley($"deck Kosoku {width} -100,0,0 -> 0,0,6 -> 100,0,0");
        double edge = width / 2 + Deck.Parapet;
        Assert.DoesNotContain(poles, y => Math.Abs(y) < edge);
        Assert.DoesNotContain(left, w => Math.Min(w.Y0, w.Y1) < edge && Math.Max(w.Y0, w.Y1) > -edge);
        // all others stay where they were
        Assert.Equal(gone, open.Length - poles.Length);
        Assert.Subset(open.ToHashSet(), poles.ToHashSet());
        Assert.Equal(gone + 1, wires.Length - left.Length);
        Assert.Subset(wires.ToHashSet(), left.ToHashSet());
    }

    [Fact]
    public void Under_a_deck_higher_than_their_tops_the_poles_stay()
    {
        var (open, wires) = Alley("");
        var (poles, left) = Alley("deck Kosoku 12 -100,0,0 -> 0,0,14 -> 100,0,0");
        Assert.Equal(open, poles);
        Assert.Equal(wires, left);
    }
}
