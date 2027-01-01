using CityGen;
using Xunit;

/// <summary>A stretch of a street that is too short for any building: what closes it. On made-up ground.</summary>
public class GapTests
{
    /// <summary>Streets of Shinto's market, where six machines stood in a row, and of Watase's shrine town, where one stood in a house.</summary>
    const string MarketPlan = """
        hub Alpha A at 0,0 seed=3
        road Ichiba main 90,-205 -> 660,-205
        road Uogashi street 90,-280 -> 660,-280
        road Aomono street 90,-325 -> 730,-325
        road Kanda_ura street 235,-205 -> 235,-325
        road Tonya_ura street 430,-205 -> 430,-325
        area harbor 128,-440 -> 640,-130 warehouse=6 workshop=5 yard=2 kurashop=1.5
        """;
    static readonly Layout Market = CityBuilder.Build(Plan.Parse(MarketPlan));
    const string ShrinePlan = """
        hub Beta B at 0,0 seed=5
        road Matsuya old -138,333 -> 1,400
        road Sarugaku old -132,515 -> -97,434 -> -93,420 -> -81,360
        road Ebisu old -161,493 -> -130,416 -> -125,403 -> -109,347
        road Kyobashi old -139,438 -> -103,452
        road Taiko old -119,385 -> -87,394
        area houses -165,312 -> -78,496 homes=samurai bukeyashiki=4 mushiko=1.2 kura=.7 tsumairi=.8 hiraya=.8 house=0 machiya=0 apartment=0 townhouse=0
        area oldtown -165,290 -> 310,625 homes=old built=.93 hiraya=2 mushiko=2 tsumairi=2 sangai=1.4 machiya=1.2 kurashop=.7 kura=.5 townhouse=0
        """;
    /// <summary>With these seeds a house of Taiko stands where a stretch of Ebisu is too short for one.</summary>
    static readonly Layout[] Shrines = new[] { 2, 7, 36, 38 }.Select(seed => CityBuilder.Build(Plan.Parse(ShrinePlan.Replace("seed=5", $"seed={seed}")))).ToArray();

    static IEnumerable<Layout.Section> Gaps(Layout town) => town.Sections.Where(s => s.Title.StartsWith("gap "));

    static readonly Layout[] Markets = Enumerable.Range(1, 8).Select(seed => CityBuilder.Build(Plan.Parse(MarketPlan.Replace("seed=3", $"seed={seed}")))).ToArray();
    static int Count(Layout.Section s, string kind) => s.Pieces.Count(p => Catalog.Kind(p.Name) == kind);

    [Fact]
    public void No_gap_has_more_than_one_vending_machine_and_none_where_the_street_has_no_sidewalk()
    {
        var gaps = Markets.SelectMany(Gaps).ToArray();
        Assert.True(gaps.Length >= 24, $"{gaps.Length} gaps");
        Assert.All(gaps.Concat(Shrines.SelectMany(Gaps)), s => Assert.True(Count(s, "vending") <= 1, $"{s.Title}: {Count(s, "vending")} machines"));
        Assert.Contains(gaps, s => Count(s, "vending") == 1);
        Assert.All(Shrines.SelectMany(Gaps), s => Assert.Equal(0, Count(s, "vending")));
    }

    [Fact]
    public void Nothing_of_a_gap_stands_in_a_house_or_in_anything_else()
    {
        foreach (var town in Markets.Concat(Shrines))
        {
            var others = town.Sections.SelectMany(s => s.Pieces.SelectMany(p => p.Solids().Select(land => (s, p, land)))).ToArray();
            foreach (var gap in Gaps(town))
                foreach (var piece in gap.Pieces)
                    foreach (var land in piece.Solids())
                        Assert.DoesNotContain(others, o => o.s != gap && Math.Abs(o.p.X - piece.X) < 40 && Math.Abs(o.p.Y - piece.Y) < 40 && o.land.Overlaps(land));
        }
    }

    /// <summary>With a wall, a fence or a hedge of one kind and without a hole, but for the machine in it, and with a tree behind it.</summary>
    [Fact]
    public void A_gap_in_a_row_of_houses_is_closed_and_not_left_open()
    {
        var gaps = Markets.SelectMany(Gaps).ToArray();
        var closed = gaps.Where(s => Count(s, "edge") >= 5).ToArray();
        Assert.True(closed.Length > gaps.Length * 3 / 4, $"{closed.Length} of {gaps.Length}");
        Assert.All(closed, s =>
        {
            var wall = s.Pieces.Where(p => Catalog.Kind(p.Name) == "edge").ToArray();
            Assert.Single(wall.Select(p => p.Name).Distinct());
            // as the pieces are put, one after the other
            var steps = wall.Zip(wall.Skip(1), (a, b) => Math.Abs(a.X - b.X) + Math.Abs(a.Y - b.Y)).ToArray();
            Assert.All(steps, step => Assert.True(step < (Count(s, "vending") == 1 ? 3.3 : 1.01), $"{s.Title}: a hole of {step:0.0} m"));
            Assert.Equal(1, Count(s, "tree"));
        });
        // a stretch by itself in the open, such as the corner of a field, has no piece of wall
        Assert.Contains(gaps, s => Count(s, "edge") == 0);
    }

    [Fact]
    public void Long_gaps_are_not_all_the_same()
    {
        var gaps = Markets.SelectMany(Gaps).Where(s => Count(s, "edge") >= 5).ToArray();
        Assert.Contains(gaps, s => Count(s, "shopbench") == 1 && Count(s, "planter") == 2);
        Assert.Contains(gaps, s => Count(s, "flowers") + Count(s, "shrub") >= 3);
        Assert.Contains(gaps, s => s.Pieces.TrueForAll(p => Catalog.Kind(p.Name) is "edge" or "tree"));
        foreach (string edge in new[] { "edge_wall", "edge_fence", "edge_hedge" }) Assert.Contains(gaps, s => s.Pieces.Exists(p => p.Name == edge));
    }
}
