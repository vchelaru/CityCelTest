using CityGen;
using Xunit;

/// <summary>Towns that thin out from a center line, on made-up ground.</summary>
public class DensityTests
{
    const string Roads = """
        hub Alpha A at 0,0 seed=3
        road Main street 0,-900 -> 10,0 -> 0,900
        road Side street 10,0 -> 200,20 -> 420,0
        road Far street 0,-700 -> 90,-690
        """;
    static Layout Build(string more = "\ncenter 0,0 dense=120 reach=600") => CityBuilder.Build(Plan.Parse(Roads + more));
    static readonly Layout Town = Build();

    static bool IsLot(Layout.Section s) => s.Title.StartsWith("lot ") && !s.Title.StartsWith("lot farm");
    /// <summary>The share of both sides of Main that has houses, from one distance to another.</summary>
    static double Built(Layout town, double from, double to) => town.Sections.Where(s => IsLot(s) && s.On!.Value.Road.Name == "Main" && Math.Abs((s.Along.From + s.Along.To) / 2 - Middle(town)) is var far && far >= from && far < to)
        .Sum(s => s.Along.To - s.Along.From) / (4 * (to - from));
    static double Middle(Layout town) => town.Stretches[0].Road.B / 2;

    [Fact]
    public void Houses_stand_closed_in_the_middle_and_none_do_far_out()
    {
        Assert.InRange(Built(Town, 20, 110), .9, 1.05);
        Assert.InRange(Built(Town, 250, 480), .15, .7);
        Assert.Equal(0, Built(Town, 780, 900));
        Assert.True(Built(Build("\n"), 780, 900) > .9);
    }

    [Fact]
    public void Gaps_are_wide_or_have_a_garden()
    {
        foreach (var row in Town.Sections.Where(IsLot).GroupBy(s => (s.On!.Value.Road, s.On.Value.Side)))
        {
            var lots = row.OrderBy(s => s.Along.From).ToList();
            foreach (var (a, b) in lots.Zip(lots.Skip(1)))
            {
                double gap = b.Along.From - a.Along.To;
                if (gap is < 1 or > 12.5) continue;
                bool garden = Town.Sections.Exists(s => s.Title.StartsWith("garden ") && s.Title.Contains($"/{Math.Round(a.Along.To)} beside")), street = Town.Stretches.Exists(t => t.Road == row.Key.Road && t.Side == row.Key.Side && t.A >= a.Along.To - 1 && t.A <= b.Along.From + 1);
                Assert.True(garden || street, $"{a.Title} {a.Along} and {b.Title}: {gap}");
            }
        }
        Assert.Contains(Town.Sections, s => s.Title.EndsWith(" beside"));
    }

    [Fact]
    public void Farms_stand_between_fields_at_the_edge()
    {
        var farms = Enumerable.Range(1, 6).SelectMany(seed => CityBuilder.Build(Plan.Parse(Roads.Replace("seed=3", $"seed={seed}") + "\ncenter 0,0 dense=120 reach=600")).Sections).Where(s => s.Title.StartsWith("lot farm")).ToList();
        Assert.NotEmpty(farms);
        Assert.All(farms, f => Assert.True(Math.Abs(f.Pieces[0].Y) > 300));
        Assert.All(farms, f => Assert.Contains(f.Pieces, p => p.Name == "kura"));
    }

    /// <summary>Issue 68: a lot line orders the farm of the gaps, and a place that has no room 20 m deep gets the closest one that has.</summary>
    [Fact]
    public void A_lot_line_orders_a_farm_and_check_names_the_closest_place_with_room_behind()
    {
        // Rear runs 24 m behind Main from 0 to 100: houses fit before it, a farm doesn't
        const string town = "hub Alpha A at 0,0 seed=3\nroad Main street 0,0 -> 300,0\nroad Cross street 150,0 -> 150,120\nroad Rear street 0,24 -> 100,24\n";
        IReadOnlyList<Mistake> Farm(string line, out Layout.Section? farm)
        {
            var all = PlanCheck.Run(town + line, null, out var region);
            farm = region?.Hubs[0].Sections.SingleOrDefault(s => s.Order?.Type == "farm");
            return all.Where(m => m.Message.Contains("farm")).ToList();
        }
        foreach (string side in new[] { "north", "south" })
        {
            Assert.Empty(Farm($"lot on Main centered at 220 {side} = farm", out var farm));
            Assert.Equal((209, 231), (Math.Round(farm!.Along.From), Math.Round(farm.Along.To)));
            foreach (string part in new[] { "kura", "shed" }) Assert.Contains(farm.Pieces, p => p.Name == part);
            Assert.Contains(farm.Pieces, p => Catalog.IsHouse(p.Name) && p.Name != "kura");
            Assert.Contains(farm.Marks, m => m.Kind == "pave_sand");
            Assert.All(farm.Pieces, p => Assert.InRange(Math.Abs(p.Y), 3, 27));
            Assert.All(farm.Pieces, p => Assert.InRange(p.X, 209, 231));
        }
        var mistake = Assert.Single(Farm("lot on Main centered at 60 north = farm", out var none));
        Assert.Null(none);
        Assert.Matches(@"is 20 m deep, and Rear lies behind it there: the closest place for its middle is [\d.]+", mistake.Message);
        double near = double.Parse(System.Text.RegularExpressions.Regex.Match(mistake.Message, @"middle is ([\d.]+)").Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
        Assert.InRange(near, 100, 125);
        Assert.Empty(Farm(FormattableString.Invariant($"lot on Main centered at {near} north = farm"), out var moved));
        Assert.NotNull(moved);
        // the other way of ordering takes the lots that are there, and says it too
        Assert.Contains("is 20 m deep, and Rear lies behind it", Assert.Single(Farm("lot on Main at 60 north = farm", out _)).Message);
        Assert.Empty(Farm("lot on Main at 220 north = farm", out var taken));
        Assert.InRange(taken!.Along.To - taken.Along.From, 22, 30);
    }

    /// <summary>Fields, gardens, sheds and houses lie beside each other, and none on a road or a sidewalk.</summary>
    [Fact]
    public void Nothing_lies_over_anything_else()
    {
        var fields = Town.Marks.Where(m => m.Kind.StartsWith("field_")).Select(m => m.Plot).ToList();
        var solid = Town.Pieces.Where(p => Catalog.IsBuilding(p.Name) || p.Name == "shed").Select(p => p.ToPlot(p.Name == "shed" ? Catalog.Solids(p.Name)[0] : Catalog.Footprint(p.Name))).ToList();
        var roads = Town.Lands("road", "walk").ToList();
        Assert.True(fields.Count > 60 && solid.Count > 60);
        for (int i = 0; i < fields.Count; i++)
        {
            foreach (var r in roads.Concat(solid)) if (r.Overlaps(fields[i], .1)) Assert.Fail($"{fields[i]} and {r}");
            for (int j = 0; j < i; j++) if (fields[i].Overlaps(fields[j], .1)) Assert.Fail($"fields {fields[i]} and {fields[j]}");
        }
        for (int i = 0; i < solid.Count; i++)
        {
            Assert.DoesNotContain(roads, r => r.Overlaps(solid[i], .1));
            for (int j = 0; j < i; j++) if (solid[i].Overlaps(solid[j], .3)) Assert.Fail($"{solid[i]} and {solid[j]}");
        }
    }

    /// <summary>Rows, yards, fields and trees keep off a railway, and the train off the streets.</summary>
    [Fact]
    public void Nothing_that_fills_a_town_lies_on_its_rails()
    {
        var town = Build("\nlandmark station on Main at 700 right\nrailway 62,-800 -> 58,-640 -> 42,-420 -> station -> 45,-60\ncenter 0,0 dense=120 reach=600");
        var rails = town.Strips.Where(s => s.Kind is "ballast" or "deck").SelectMany(s => s.Plots()).ToList();
        var roads = town.Lands("road").ToList();
        Assert.NotEmpty(rails);
        Assert.NotEmpty(town.LevelCrossings);
        foreach (var p in town.Pieces)
            foreach (var solid in p.Solids())
                Assert.False((p.Name == "train" ? roads : rails).Exists(r => r.Overlaps(solid, .05)), $"{p}");
        foreach (var m in town.Marks.Where(m => m.Kind.StartsWith("field_") || m.Kind.StartsWith("pave_"))) Assert.False(rails.Exists(r => r.Overlaps(m.Plot, .05)), $"{m}");
    }

    [Fact]
    public void The_sidewalk_ends_where_the_houses_do()
    {
        var ground = new GroundMap(Town);
        bool Walk(double y) => ground.IsWalk(Town.Stretches[0].Road.At(y + Middle(Town), 4.5) is var (x, _) ? x : 0, y);
        Assert.True(Walk(60) && Walk(-690));                          // houses, and a crossing out in the fields
        Assert.False(Walk(860));
    }

    [Fact]
    public void No_two_cars_park_across_from_each_other()
    {
        int left = 0, right = 0;
        for (int seed = 1; seed <= 6; seed++)
        {
            var town = CityBuilder.Build(Plan.Parse(Roads.Replace("seed=3", $"seed={seed}") + "\ncenter 0,0 dense=400 reach=800"));
            var road = town.Stretches[0].Road;
            var cars = new List<(double U, int Side)>();
            foreach (var p in town.Pieces.Where(p => p.Name is "car" or "truck"))
                if (road.Locate(p.X, p.Y, out double u, out double off) && Math.Abs(off) < road.Half) cars.Add((u, Math.Sign(off)));
            foreach (var a in cars) Assert.DoesNotContain(cars, b => b.Side != a.Side && Math.Abs(b.U - a.U) < 8);
            left += cars.Count(c => c.Side < 0);
            right += cars.Count(c => c.Side > 0);
        }
        Assert.True(left > 10 && right > 10, $"{left} and {right} cars");
    }

    [Fact]
    public void Houses_farther_out_are_lower()
    {
        double Floors(double from, double to) => Build("\narea shopping -60,-900 -> 60,900\ncenter 0,0 dense=250 reach=900").Pieces.Where(p => p.Name.StartsWith("zakkyo_") && Math.Abs(p.Y) >= from && Math.Abs(p.Y) < to).Average(p => int.Parse(p.Name.Split('x')[1]));
        Assert.InRange(Floors(0, 120) - Floors(280, 420), .7, 5);
    }

    /// <summary>An area can be emptier than the rest, and it works without a center too.</summary>
    [Fact]
    public void An_area_can_be_partly_built()
    {
        double half = Built(Build("\narea houses -60,-900 -> 60,900 built=.5"), 60, 900);
        Assert.InRange(half, .3, .7);
    }

    [Fact]
    public void A_new_side_street_changes_only_the_lots_next_to_it()
    {
        List<(double At, string Look)> Lots(Layout l) => l.Sections.Where(s => IsLot(s) && s.On!.Value.Road.Name == "Main").Select(s => ((s.Along.From + s.Along.To) / 2, string.Join('|', s.Pieces.Select(p => $"{p.Name} {p.X:0} {p.Y:0} {string.Join(',', p.Paint)}")))).ToList();
        var now = Build("\nroad New street 4,300 -> 90,310\ncenter 0,0 dense=120 reach=600");
        var changed = Lots(Town).Except(Lots(now)).Concat(Lots(now).Except(Lots(Town))).ToList();
        Assert.NotEmpty(changed);
        Assert.All(changed, c => Assert.InRange(c.At - Middle(Town), 300 - 65, 300 + 65));
    }

    [Theory]
    [InlineData("center 0,0", "write it as: center <x,y> dense=<m> reach=<m> [trees=<0 to 1>]")]
    [InlineData("center 0,0 dense=10 reach=50 trees=3", "trees is a number from 0 to 1")]
    [InlineData("center 0,0 dense=200 reach=100", "reach is more than dense")]
    [InlineData("area houses 0,0 -> 9,9 built=2", "'built=2' is not built=number, from 0 to 1")]
    [InlineData("area park 0,0 -> 9,9 trees=2", "'trees=2' is not trees=number, from 0 to 1")]
    public void Mistakes_say_what_to_write(string line, string says) => Assert.Contains(PlanCheck.Run(Roads + "\n" + line, null, out _), m => $"{m}".Contains(says));

    /// <summary>The highest houses stand where the plan says, and get lower in all directions from there.</summary>
    [Fact]
    public void Houses_get_lower_away_from_the_highest_place()
    {
        var town = Build("\ncenter 0,0 dense=400 reach=900\nhighest 0,200 floors=9 reach=300\narea shopping -100,-600 -> 100,600 zakkyo=1");
        double Floors(double from, double to) => town.Sections.SelectMany(s => s.Pieces).Where(p => p.Name.StartsWith("zakkyo_") && p.Y >= from && p.Y < to).Average(p => int.Parse(p.Name.Split('x')[1]));
        Assert.True(Floors(150, 250) > Floors(300, 380) + 1.5);
        Assert.True(Floors(150, 250) > Floors(20, 100) + 1.5);
        Assert.Equal(2, Floors(-400, -150));
    }

    [Fact]
    public void A_town_can_ask_for_fewer_trees()
    {
        int Trees(string more) => Build($"\ncenter 0,0 dense=120 reach=600{more}").Sections.Sum(s => s.Pieces.Count(p => p.Name.StartsWith("tree_")));
        Assert.InRange((double)Trees(" trees=.5") / Trees(""), .35, .65);
    }

    /// <summary>A shrine in its wood, in a town with few trees. Away from the area, where no field of it ended, not one tree is another.</summary>
    [Fact]
    public void An_area_can_ask_for_its_own_trees()
    {
        (int Inside, string Outside) Trees(string more)
        {
            var trees = Build($"\ncenter 0,0 dense=120 reach=600 trees=.15\narea park 150,300 -> 250,420 built=0{more}").Sections.SelectMany(s => s.Pieces).Where(p => p.Name.StartsWith("tree_")).ToList();
            return (trees.Count(p => p.X is > 150 and < 250 && p.Y is > 300 and < 420), string.Join('|', trees.Where(p => p.X is < 90 or > 310 || p.Y is < 240 or > 480).Select(p => $"{p.Name} {p.X} {p.Y}")));
        }
        var (usual, wood, half, none) = (Trees(""), Trees(" trees=1"), Trees(" trees=.5"), Trees(" trees=0"));
        Assert.True(wood.Inside > 10 * usual.Inside && wood.Inside > 150, $"{usual.Inside} and {wood.Inside} trees");
        Assert.InRange((double)half.Inside / wood.Inside, .35, .65);
        Assert.Equal(0, none.Inside);
        Assert.Equal([usual.Outside, usual.Outside, usual.Outside], [wood.Outside, half.Outside, none.Outside]);
    }
}
