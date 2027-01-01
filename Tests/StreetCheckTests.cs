using System.Text.RegularExpressions;
using CityCelTest;
using CityGen;
using Xunit;

/// <summary>What "citycli check --town-only" says about streets, on plans of a few lines.</summary>
public class StreetCheckTests
{
    /// <summary>A town far away, where the roads out of the plan go to.</summary>
    const string Away = """
        hub Away B at 5000,0
        road One main 0,0 -> 100,0
        road Two main 0,60 -> 100,60
        road Three main 0,120 -> 100,120
        """;

    /// <summary>The roads that lead out at the ends of Curve and Side.</summary>
    const string Out = """
        freeway F1 f Alpha.Curve back -> Away.One west
        freeway F2 f Alpha.Curve ahead -> Away.Two west
        freeway F3 f Alpha.Side back -> Away.Three west
        """;

    static List<string> Check(string streets)
    {
        var known = PlanCheck.Town("Alpha", $"hub Alpha A at 0,0\n{streets}\n{Away}\n{Out}", null, out var alone);
        return CityChecks.Town(alone!, null, known).Select(m => m.ToString()).ToList();
    }

    /// <summary>A truck that turns from the bent Curve into Side runs over the corner.</summary>
    const string Streets = """
        road Curve main -159,-90 -> -50,-12 -> 0,0 -> 50,-12 -> 159,-70
        road Side main 107,119 -> 0,0
        """;

    [Fact]
    public void All_that_is_wrong_with_the_streets_is_told_at_once_with_what_would_work()
    {
        // Lean comes in too flat, trucks can't turn into Side, and Near and Next meet Curve too close together
        const string more = "\nroad Lean street 200,-20 -> 104,-40\nroad Near street -90,60 -> -90,-41\nroad Next street -104,60 -> -104,-51";
        var wrong = Check(Streets + more);
        string flat = Assert.Single(wrong, m => m.StartsWith("city.txt:4: Lean meets Curve at ") && m.Contains(" degrees"));
        string truck = Assert.Single(wrong, m => m.Contains("a delivery truck"));
        Assert.StartsWith("city.txt:2: a delivery truck that turns from Curve into Side drives over the sidewalk at -6,5 in Alpha", truck);
        Assert.Contains(wrong, m => m.StartsWith("city.txt:2: Next and Near meet Curve in Alpha 16.5 m apart"));

        // what it proposes works
        string Point(string message) => Regex.Match(message, @"with (-?\d+,-?\d+) as the point of").Groups[1].Value;
        var better = Check(Streets.Replace("119 -> 0,0", $"119 -> {Point(truck)} -> 0,0") + more.Replace("-20 -> 104,-40", $"-20 -> {Point(flat)} -> 104,-40"));
        Assert.DoesNotContain(better, m => m.Contains(" degrees") || m.Contains("a delivery truck"));
    }

    /// <summary>Side ends at the old road Uo, between two main roads that lead out of the town.</summary>
    static List<string> Across(string lot)
    {
        var known = PlanCheck.Town("Alpha", $"""
            hub Alpha A at 0,0
            road West main -100,-200 -> -100,120
            road East main 100,-200 -> 100,120
            road Uo old -100,0 -> 100,0
            road Low street -100,-119 -> 100,-119
            road Side street 0,-119 -> 0,0
            {lot}
            {Away}
            freeway F1 f Alpha.West north -> Away.One west
            freeway F2 f Alpha.East north -> Away.Two west
            freeway F3 f Alpha.West south -> Away.Three west
            """, null, out var alone);
        return CityChecks.Town(alone!, null, known).Select(m => m.ToString()).ToList();
    }

    [Fact]
    public void What_a_truck_touches_is_named_with_its_lot_and_the_point()
    {
        // crates of fruit stand on the road there
        string truck = Assert.Single(Across("lot on Uo centered at 4 north = zakkyo shop=fruit"), m => m.Contains("a delivery truck"));
        Assert.StartsWith("city.txt:6: a delivery truck that turns from Side into Uo touches something at 3,3 in Alpha, the shop of Uo at 4 north: ", truck);
    }

    /// <summary>A shop that the town chose by itself has its goods on the road elsewhere, but not across from Side.</summary>
    [Fact]
    public void Across_from_the_end_of_a_street_no_goods_stand_on_a_road_without_sidewalks()
    {
        var (across, elsewhere) = (0, 0);
        foreach (int seed in Enumerable.Range(1, 12))
        {
            var town = RegionBuilder.Build(RegionPlan.Parse($"hub Alpha A at 0,0 seed={seed}\nroad Uo old -100,0 -> 100,0\nroad Side street 0,-119 -> 0,0\narea shopping -110,-20 -> 110,20 zakkyo=1 pencil=0 ramen=0 konbini=0 apartment=0 adhouse=0")).Hubs[0];
            foreach (var s in town.Sections.Where(s => s.On is var (road, side) && road.Name == "Uo" && side > 0 && s.Pieces.Exists(p => p.Name.StartsWith("shop_") && p.Solids().Any())))
                if (s.Along.From < 3 && s.Along.To > -3) across++;
                else elsewhere++;
        }
        Assert.Equal(0, across);
        Assert.InRange(elsewhere, 20, 1000);
    }

    [Fact]
    public void Traffic_lights_40_m_apart_are_named_and_those_80_m_apart_are_not()
    {
        static string[] Lights(int east) => [.. StreetChecks.CloseLights(RegionPlan.Parse($"hub Alpha A at 0,0\nroad Main main -150,0 -> 200,0\nroad West main 0,-100 -> 0,100\nroad East main {east},-100 -> {east},100").Hubs[0]).Select(m => m.ToString())];
        Assert.StartsWith("city.txt:2: Main has traffic lights at West and East, only 40 m apart", Assert.Single(Lights(40)));
        Assert.Empty(Lights(80));
    }

    [Fact]
    public void A_row_of_trees_with_a_gap_is_named_with_its_meters_and_the_reason()
    {
        var plan = RegionPlan.Parse("""
            hub Home H at 0,0
            road Main main -60,0 -> 60,0
            hub Yard Y at 0,900
            road Gate main -60,0 -> 60,0
            freeway Path P Home.Main west -> Yard.Gate west
            """);
        plan.Land = new Landscape(new Land("""
            coast 9000,-9000 9000,9000
            plain 3 30
            ravines 900 260 110
            range Ridge x -3600,-2500,700,1500 -3600,4000,700,1500
            town Home x 0,0 45 -100,-60 100,60
            town Yard x 0,900 45 -100,-60 100,60
            road Path x country 7 -60,0 within=60 -400,100 -500,450 -400,800 -> -60,900
            trees Path ginkgo from=40 to=160
            stands hamlet on Path at 100 left
            """));
        // the row on the right is whole
        var wrong = CityChecks.ShortRows(RegionBuilder.Build(plan)).Select(m => m.ToString()).ToList();
        Assert.True(wrong.Count == 1, string.Join("\n", wrong) + " are not one");
        Assert.Matches(@"^land\.txt.*: trees Path ginkgo: none stand on the left from 77 to 116, because something else of land\.txt stands there\.", wrong[0]);
    }

    static TownShape Shape(string roads) => TownShape.Of(RegionPlan.Parse("hub Alpha A at 0,0\n" + roads).Hubs[0]);

    [Fact]
    public void A_grid_with_long_straight_streets_is_named_with_its_worst_streets()
    {
        var grid = Shape("road One main 0,0 -> 600,0\nroad Two street 0,100 -> 450,100\nroad Three street 0,0 -> 0,100\nroad Four street 600,0 -> 600,240\nroad Five street 400,0 -> 400,240");
        Assert.Equal((1, 1050.0 / 1630), (Math.Round(grid.Grid, 3), grid.Straight));
        Assert.Equal(.5, grid.Forks);                                          // Five begins at One and crosses Two; the others meet at corners
        var wrong = grid.Warnings().Select(w => w.ToString()).ToArray();
        Assert.StartsWith("city.txt:1: Alpha is a grid: 100% of its streets run at 0 degrees or square to that, most of all One (600 m), Two (450 m), ", wrong[0]);
        Assert.StartsWith("city.txt:2: One runs straight for 600 m, from 0 to 600.", wrong[1]);
        Assert.StartsWith("city.txt:3: Two runs straight for 450 m", wrong[2]);
        Assert.Equal(3, wrong.Length);

        // as long, in streets at many angles that bend after 200 m
        var grown = Shape("road One main 0,0 -> 200,0 -> 390,60 -> 560,170\nroad Two street 0,300 -> 190,350 -> 350,460 -> 460,620\nroad Three street 700,0 -> 800,170 -> 840,360 -> 820,540\nroad Four street 0,700 -> 130,850 -> 210,1030");
        Assert.True(grown.Length > TownShape.Limits.Least && !grown.Warnings().Any(), string.Join("\n", grown.Warnings()) + grown.Line);
    }

    /// <summary>Who drives on it sees one straight line, whatever the names are.</summary>
    [Fact]
    public void A_straight_street_that_goes_on_under_another_name_is_one_long_run()
    {
        var run = Shape("""
            road First street 0,0 -> 200,0
            road Second street 200,0 -> 400,0
            road Side street 200,0 -> 200,150
            """).Longest!;
        Assert.Equal(400, run.Long, 1.0);
        Assert.Contains("Second", run.Name + run.Beside);
    }

    [Fact]
    public void A_road_overhead_that_follows_a_street_is_named_and_one_that_crosses_it_is_not()
    {
        const string streets = "road One main 0,0 -> 600,0\nroad Side street 0,-100 -> 0,100\nroad Far street 0,900 -> 0,1700\n";
        var along = Shape(streets + "deck Kosoku 8 10,12,0 -> 100,12,6 -> 500,12,6 -> 590,12,3");
        Assert.InRange(along.Mirrored!.Value, .99, 1.01);
        var wrong = along.Warnings().Select(w => w.ToString()).ToArray();
        Assert.Contains(wrong, w => w.StartsWith("city.txt:5: Kosoku follows the streets below it, One for 580 m from 0"));
        // its foot meets the street at its end head on
        Assert.Contains(wrong, w => w.StartsWith("city.txt:5: Kosoku comes down onto Side like a side street, at its beginning"));

        var across = Shape(streets + "deck Kosoku 8 300,-300,6 -> 300,300,6");
        Assert.Equal(0, across.Mirrored);
        Assert.DoesNotContain(across.Warnings(), w => w.Message.StartsWith("Kosoku"));
    }
}
