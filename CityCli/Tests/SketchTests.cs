using Xunit;

namespace CityCli.Tests;

/// <summary>citycli sketch, on the smallest town that shows it.</summary>
public class SketchTests
{
    const string Small = """
        town Furu oldtown 0,0 -> 480,420
        arrives Omote 0,150 west
        arrives Ote 480,260 east
        arrives Yama 260,420 north
        shrine 230,200
        river 0,60 -> 200,40 -> 480,90
        """;

    /// <summary>The first plan that number 3 grows here has a mistake, so this shows that such a plan is left out. It takes some seconds, since it grows several and builds them.</summary>
    [Fact]
    public void A_written_sketch_passes_the_check_of_a_town()
    {
        using var f = new Folder();
        f.Write("oki.txt", """
            town Oki city 0,0 -> 700,620
            arrives Nishi 0,250 west
            arrives Higashi 700,350 east
            arrives Kita 300,620 north
            """);
        Assert.Equal(0, f.Run("sketch", "oki.txt", "--seed", "3", "--to", "plan.txt").Code);
        Assert.Contains("no mistakes in the town itself", f.Run("check", "Oki", "--town-only", "--plan", "plan.txt").Text);
    }

    [Fact]
    public void The_same_number_gives_the_same_sketch_with_all_roads_that_arrive_and_no_file_is_overwritten()
    {
        using var f = new Folder();
        f.Write("furu.txt", Small);
        string Written(string to) => f.Run("sketch", "furu.txt", "--seed", "2", "--to", to).Code == 0 ? File.ReadAllText(Path.Combine(f.Root, to)) : "";
        var text = Written("plan.txt");
        foreach (var road in new[] { "Omote", "Ote", "Yama" }) Assert.Contains($"road {road} ", text);
        Assert.Equal(text, Written("again.txt"));
        Assert.Contains("is there already", f.Refuses("sketch", "furu.txt", "--seed", "2", "--to", "plan.txt"));
    }

    const string Grown = """
        town Oka grown -420,-360 -> 420,360
        rail -420,260 -> 0,270 -> 420,260
        way Kaido old -400,-120 -> -150,-60 -> 60,-90 -> 400,40
        way Senro street -380,120 -> 20,180 => 390,140
        way Eki street 20,180 -> 60,-90 -> -20,-330
        quarter old -200,-120
        quarter station 40,80
        quarter homes 230,-120
        quarter homes -200,60
        center 40,20 420
        gap pond 120,-320 -> 260,-320 -> 260,-230 -> 120,-230
        also landmark station on Senro at 300 left
        """;

    [Fact]
    public void A_grown_city_keeps_its_first_roads_and_leaves_its_gap_empty()
    {
        using var f = new Folder();
        f.Write("oka.txt", Grown);
        var (text, code) = f.Run("sketch", "oka.txt", "--to", "plan.txt");
        Assert.True(code == 0, text);
        var plan = CityGen.RegionPlan.Parse(File.ReadAllText(Path.Combine(f.Root, "plan.txt"))).Hubs[0];
        foreach (var road in new[] { "Kaido", "Eki", "Senro" }) Assert.Contains(plan.Roads, r => r.Name == road);
        Assert.True(plan.Roads.Count > 8, $"{plan.Roads.Count} streets");
        Assert.Contains(plan.Landmarks, l => l.Type == "station");
        foreach (var r in plan.Roads)
            for (double u = r.A; u <= r.B; u += 5)
                Assert.False(r.At(u, 0) is var (x, y) && x is > 120 and < 260 && y is > -320 and < -230, $"{r.Name} runs into the gap");
    }

    [Fact]
    public void A_grown_city_says_which_road_finds_no_line()
    {
        using var f = new Folder();
        // it turns back on itself
        f.Write("oka.txt", Grown.Replace("20,180 => 390,140", "20,180 -> -370,140"));
        Assert.Contains("Senro finds no line", f.Refuses("sketch", "oka.txt", "--to", "plan.txt"));
    }

    [Fact]
    public void Sketches_are_drawn_beside_a_town_of_the_city()
    {
        using var f = new Folder();
        f.Write("furu.txt", Small);
        var (text, code) = f.Draw("sketch", "furu.txt", "--count", "2", "--beside", "Alpha");
        Assert.True(code == 0 && f.Has("out", "sketch.png"), text);
        Assert.Contains("sketch 2: ", text);
    }

    [Theory]
    [InlineData("furu.txt:1: write it as: town <name>", "town Furu village 0,0 -> 480,420")]
    [InlineData("it needs two or more lines that begin with arrives", "town Furu oldtown 0,0 -> 480,420\narrives Omote 0,150 west")]
    [InlineData("a grown city needs two or more lines that begin with way", "town Furu grown 0,0 -> 480,420\nway Omote old 0,150 -> 400,150")]
    [InlineData("furu.txt:2: 'lake' is not one of", "town Furu oldtown 0,0 -> 480,420\nlake 0,0")]
    public void A_wrong_file_says_what_to_change(string says, string file)
    {
        using var f = new Folder();
        f.Write("furu.txt", file);
        Assert.Contains(says, f.Refuses("sketch", "furu.txt"));
    }
}
