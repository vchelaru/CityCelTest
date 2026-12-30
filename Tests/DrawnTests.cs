using CityGen;
using Xunit;

/// <summary>What drawn.txt is for: streets can change, and the buildings away from the new corners stay.</summary>
public class DrawnTests
{
    static Layout Build(string hub, Drawn? drawn)
    {
        var plan = RegionPlan.Parse(hub).Hubs[0];
        plan.Drawn = drawn;
        return CityBuilder.Build(plan);
    }

    /// <summary>Each lot with its place and everything on it.</summary>
    static List<(string Road, int Side, double From, double To, string Look)> Lots(Layout hub) => hub.Sections.Where(s => s.On != null && s.Landmark == null)
        .Select(s => (s.On!.Value.Road.Name, s.On.Value.Side, s.Along.From, s.Along.To, string.Join('|', s.Pieces.Select(p => FormattableString.Invariant($"{p.Name} {p.X:0.0} {p.Y:0.0} {string.Join(',', p.Paint)}"))))).ToList();

    /// <summary>The lots that were there before and are not any more: their road and their middle.</summary>
    static List<(string Road, double At)> Gone(Layout was, Layout now) => Lots(was).Where(l => !Lots(now).Exists(n => n.Road == l.Road && n.Side == l.Side && n.Look == l.Look)).Select(l => (l.Road, (l.From + l.To) / 2)).ToList();

    static string Hub(string name) => "hub " + RegionTests.FixedText.Split("\nhub ").Single(h => h.StartsWith(name + " ")).Split("\nfreeway ")[0];

    [Theory]
    [InlineData("Sakura")]
    [InlineData("Minato")]
    [InlineData("Shinto")]
    [InlineData("Teramachi")]
    [InlineData("Midori")]
    public void A_town_whose_streets_did_not_change_is_as_it_was(string town) => Assert.Equal(Build(Hub(town), null).ToText(), Build(Hub(town), RegionTests.Drawn).ToText());

    /// <summary>All towns of city.txt, also while their streets change: where a stretch still begins and ends as it did, its lots are the same.</summary>
    [Fact]
    public void Every_stretch_that_is_as_it_was_keeps_its_lots()
    {
        int same = 0;
        foreach (var hub in RegionPlan.Parse(RegionTests.Text, RegionTests.Sections).Hubs)
        {
            hub.Drawn = null;
            var before = CityBuilder.Build(hub);
            hub.Drawn = RegionTests.Drawn;
            var after = CityBuilder.Build(hub);
            var zones = hub.Areas.Select(a => a.Zone).Append(new("houses")).Distinct().ToList();
            bool AsItWas(Stretch t) => before.Stretches.Contains(t) && zones.Where(z => z.Type == t.Area).SelectMany(z => RegionTests.Drawn.Along(hub.Name, t.Road.Name, CityBuilder.SideName(t.Road, t.Side), z)).Any(l => Math.Abs(l.A - t.A) < .01 && Math.Abs(l.B - t.B) < .01);
            foreach (var t in after.Stretches.Where(AsItWas))
            {
                var on = (Layout l) => Lots(l).Where(x => x.Road == t.Road.Name && x.Side == t.Side && x.From > t.A - .1 && x.To < t.B + .1);
                Assert.Equal(on(before), on(after));
                same++;
            }
        }
        Assert.True(same > 200, $"only {same}: does drawn.txt still fit the towns?");
    }

    static readonly string Longer = Hub("Sakura").Replace("-> 31,106", "-> 31,150\nroad NishiN street 0,106 -> 0,150\nroad HigashiN street 190,106 -> 190,150");

    [Fact]
    public void New_side_streets_change_only_the_lots_at_their_corners()
    {
        var gone = Gone(Build(Hub("Sakura"), RegionTests.Drawn), Build(Longer, RegionTests.Drawn));
        Assert.NotEmpty(gone);
        Assert.All(gone, g => Assert.True(g.Road switch
        {
            "Kita" => new[] { 0.0, 31, 190 }.Any(corner => Math.Abs(g.At - corner) < 20),
            "Nishi" or "Higashi" => g.At > 95,                                  // where they are longer now
            _ => false,
        }, $"{g.Road} at {g.At:0}"));
    }

    [Fact]
    public void No_lot_is_left_half_empty_at_a_new_corner()
    {
        foreach (var s in Build(Longer, RegionTests.Drawn).Sections.Where(s => s.Order == null && s.Landmark == null && s.On?.Road.Name == "Kita" && s.Pieces.Exists(p => Catalog.IsBuilding(p.Name))))
            Assert.True(s.Along.To - s.Along.From - Catalog.Width(s.Pieces.First(p => Catalog.IsBuilding(p.Name)).Name) < 4, $"{s.Title}: {s.Along}");
    }

    [Theory]
    [InlineData("400,0", "150,0 -> 150,60")]
    [InlineData("150,40 -> 400,0", "150,40 -> 150,100")]                         // one that bends
    public void A_street_that_is_not_in_the_file_keeps_its_lots_too_when_another_joins_it(string rest, string side)
    {
        string plan = $"hub New N at 0,0\nroad Long street 0,0 -> {rest}\nroad End street 0,0 -> 0,-60";
        var gone = Gone(Build(plan, RegionTests.Drawn), Build($"{plan}\nroad Side street {side}", RegionTests.Drawn));
        Assert.NotEmpty(gone);
        Assert.All(gone, g => Assert.True(g.Road == "Long" && Math.Abs(g.At - 150) < 20, $"{g.Road} at {g.At:0}"));
    }
}
