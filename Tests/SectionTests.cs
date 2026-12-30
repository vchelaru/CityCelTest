using CityCelTest;
using CityGen;
using Traffic;
using Xunit;

/// <summary>Towns with a file for each section: an edit of one leaves the others as they are.</summary>
public class SectionTests
{
    // west and east of a street that they share, whose crossings have a street of each across from the other
    const string Hub = """
        hub Alpha A at 0,0 seed=2
        road Main main -140,0 -> 140,0
        road Naka street 0,0 -> 6,60 -> 0,130 -> 0,190
        area shopping -20,-40 -> 20,60
        """;
    const string West = """
        road Nishi street -130,0 -> -130,130
        road Yoko street -130,130 -> 0,130
        road Michi lane -130,60 -> -60,75 -> 6,60
        area oldtown -150,20 -> -20,100
        lot on Nishi at 40 west = konbini
        """;
    const string East = """
        road Higashi street 130,0 -> 130,130
        road Kita street 0,130 -> 60,140 -> 130,130
        road Komichi lane 6,60 -> 70,50 -> 130,65
        area oldtown 100,20 -> 150,100
        trees Higashi cherry from=20 to=100
        """;
    static (string, string)[] Files(string west, string east) => new[] { ("towns/Alpha/west.txt", west), ("towns/Alpha/east.txt", east) }.Where(f => f.Item2 != "").ToArray();
    static Layout Build(string west, string east) => RegionBuilder.Build(RegionPlan.Parse(Hub, Files(west, east))).Hubs[0];

    /// <summary>All that belongs to the streets of a section: buildings with their signs, parked cars, poles, lights, trees, wires and paint.</summary>
    static List<string> On(Layout town, string section, int side = 0) => town.Sections
        .Where(s => section != "" && (s.On?.Road.Section == section || town.Stretches.Exists(t => t.Road.Section == section && s.Title == $"road {t.Road.Name}")) || section == "" && s.On is { } on && on.Road.Name == "Naka" && on.Side == side)
        .Select(s => $"{s.Title}: {string.Join(" | ", s.Pieces.Select(p => FormattableString.Invariant($"{p.Name} {p.X:0.00},{p.Y:0.00} {p.Turn} {string.Join(' ', p.Paint)}")))} {s.Marks.Count} {s.Wires.Count} {s.Strips.Count}").ToList();

    public static TheoryData<string> Edits => new()
    {
        "",                                                                                                      // the whole file is gone
        West.Replace("oldtown", "downtown"),                                                                     // offices, which are twice as deep
        West.Replace("area oldtown -150,20 -> -20,100", "area shopping -150,20 -> -20,140\narea plaza -100,10 -> -60,50"),
        West.Replace("-60,75", "-70,50"),                                                                        // a bent street that runs elsewhere
        West.Replace("road Yoko street -130,130 -> 0,130", "road Yoko main -130,130 -> -60,120 -> 0,130"),       // wider and bent, across from Kita
        West + "\nroad Shin street -70,0 -> -70,130\nlandmark shrine on Yoko at -40 north\nlot on Nishi at 90 west = office\ntrees Nishi zelkova",
        West + "\ncenter -130,60 dense=10 reach=90",                                                              // its streets thin out, and the others don't
        West.Replace("100\nlot", "100 built=.3\nlot"),
    };

    [Theory]
    [MemberData(nameof(Edits))]
    public void An_edit_in_one_section_changes_nothing_in_another(string west)
    {
        var (was, now) = (Build(West, East), Build(west, East));
        Assert.NotEqual(On(was, "west"), On(now, "west"));
        Assert.Equal(On(was, "east"), On(now, "east"));
        Assert.True(On(was, "east").Count > 40);
        if (!west.Contains("built=")) Assert.Equal(On(was, "", -1), On(now, "", -1));                    // and the side of the shared street that lies there
    }

    /// <summary>The same the other way around: the section whose streets are built first.</summary>
    [Fact]
    public void It_does_not_matter_which_section_comes_first()
    {
        var (was, now) = (Build(West, East), Build(West, East.Replace("oldtown", "downtown").Replace("70,50", "60,80") + "\nroad Shin street 70,0 -> 70,55"));
        Assert.NotEqual(On(was, "east"), On(now, "east"));
        Assert.Equal(On(was, "west"), On(now, "west"));
    }

    /// <summary>What a section puts on a shared street, or joins to it, changes it there and not all along.</summary>
    [Theory]
    [InlineData("lot on Main at -60 north = konbini")]
    [InlineData("road Shin street -60,0 -> -60,50")]
    public void A_shared_street_changes_only_next_to_the_edit(string line)
    {
        var (was, now) = (Build(West, East), Build(West + "\n" + line, East));
        List<(double From, double To, string Look)> Row(Layout l) => l.Sections.Where(s => s.On?.Road.Name == "Main" && s.Order == null).Select(s => (s.Along.From, s.Along.To, string.Join('|', s.Pieces))).ToList();
        var changed = Row(was).Except(Row(now)).ToList();
        Assert.InRange(changed.Count, 1, 5);
        Assert.All(changed, c => Assert.InRange((c.From + c.To) / 2, -85, -35));
    }

    /// <summary>It counts for the streets of its own section and for shared ones.</summary>
    [Fact]
    public void An_area_that_reaches_into_another_section_changes_nothing_there() =>
        Assert.Equal(On(Build(West, East), "east"), On(Build(West + "\narea downtown 20,20 -> 150,150", East), "east"));

    /// <summary>With no shared street between them, the houses of two sections stand back to back. The section that comes first by its name has the land.</summary>
    [Fact]
    public void Back_to_back_the_first_section_keeps_its_houses()
    {
        const string ura = "\nroad Ura street 40,-60 -> 130,-60";
        var (was, now) = (Build(West, East + ura), Build(West + "\nroad Oku main 40,-87 -> 130,-87", East + ura));
        Assert.Equal(On(was, "east"), On(now, "east"));
        Assert.True(On(now, "west").Count > On(was, "west").Count);
    }

    [Fact]
    public void Traffic_goes_straight_on_from_one_section_into_the_other()
    {
        var region = RegionBuilder.Build(RegionPlan.Parse(Hub, Files(West, East)));
        var links = new RoadMap(region).Hub(0).Links;
        Assert.Contains(links, l => l.Road == "Yoko" && l.Next.SelectMany(t => t.Next.Prepend(t)).Any(n => n.Road == "Kita"));
        Assert.Empty(CityChecks.Unreachable(region, new World(region)));
    }

    [Theory]
    [InlineData("road Kado street -40,0 -> -40,40\nlot on Kado at 10 east = castle", "towns/Alpha/west.txt:2: 'castle' is not one of")]
    [InlineData("\n\nroad Kado street -40,20 -> 60,20\n", "towns/Alpha/west.txt:3: Kado meets Komichi of east at ")]      // over the shared street, into the other section
    [InlineData("road Kita street -40,0 -> -40,40", "towns/Alpha/west.txt:1: there are two roads named 'Kita' in this hub: the other is in line 2 of towns/Alpha/east.txt")]
    [InlineData("road Main street -40,0 -> -40,40", "towns/Alpha/west.txt:1: there are two roads named 'Main' in this hub: the other is in line 2 of city.txt")]
    [InlineData("lot on Kita at 40 left = ramen", "towns/Alpha/west.txt:1: there is no road 'Kita' above this line in west or below the hub Alpha in city.txt. Its roads: Main, Naka")]
    [InlineData("canal 0,0 -> 20,20 1", "towns/Alpha/west.txt:1: 'canal' is about more than one section: write it in city.txt")]
    [InlineData("trees Main cherry deep=8", "towns/Alpha/west.txt:1: deep moves all houses along Main, which the sections share: write it in city.txt")]
    [InlineData("landmark shrine on Main at -200 north", "towns/Alpha/west.txt:1: Main runs from -140 to 140")]
    public void Mistakes_name_the_file_and_the_line(string west, string says)
    {
        // a street that goes over into the other section, where Komichi comes near
        string east = says.Contains("Komichi") ? "road Komichi street 50,0 -> 50,60" : East;
        var found = PlanCheck.Run(Hub, null, out _, sections: Files(west, east));
        Assert.Contains(found, m => $"{m}".StartsWith(says));
    }

    [Theory]
    [InlineData("towns/Alfa/west.txt")]
    [InlineData("towns/west.txt")]
    public void A_file_that_belongs_to_no_hub_is_a_mistake(string file) =>
        Assert.StartsWith($"{file}: a section is a file towns/<hub>/<section>.txt. Hubs: Alpha", $"{Assert.Single(PlanCheck.Run(Hub, null, out _, sections: [(file, West)]))}");
}
