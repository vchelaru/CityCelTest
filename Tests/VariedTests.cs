using CityGen;
using Xunit;

/// <summary>The word varied on a hub line: no house beside its like and none with a twin nearby. On made-up ground.</summary>
public class VariedTests
{
    const string Streets = """

        road Main street 0,-180 -> 10,0 -> 0,180
        road Side street 10,0 -> 90,12 -> 200,0
        road Back street 200,0 -> 206,-90
        area oldtown -40,-200 -> 240,200 machiya=2 kura=2 tsumairi=2 hiraya=2 mushiko=1 sangai=1 ryokan=.6
        center 0,0 dense=250 reach=600
        """;
    static Layout Build(string words, string more = "", string streets = Streets) => CityBuilder.Build(Plan.Parse("hub Alpha A at 0,0 seed=4 " + words + streets + "\n" + more));

    static List<(Piece House, Layout.Section Lot)> Houses(Layout town) => town.Sections.Where(s => s.Title.StartsWith("lot ")).Select(s => (s.Pieces.Find(p => Catalog.IsBuilding(p.Name))!, s)).Where(h => h.Item1 != null).ToList();
    static string Look(Piece p) => $"{p.Name} {string.Join(' ', p.Paint)}";

    static int Twins(Layout town)
    {
        var all = town.Pieces.Where(p => Catalog.IsBuilding(p.Name)).ToList();
        return all.Count(a => all.Exists(b => b != a && Look(a) == Look(b) && Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y)) <= 60));
    }
    static List<string> Pairs(Layout town) => Houses(town).GroupBy(h => h.Lot.On!.Value).SelectMany(row => row.OrderBy(h => h.Lot.Along.From).ToList() is var l ? l.Zip(l.Skip(1)) : [])
        .Where(p => p.Second.Lot.Along.From - p.First.Lot.Along.To < 1 && Catalog.Kind(p.First.House.Name) == Catalog.Kind(p.Second.House.Name)).Select(p => p.Second.Lot.Title).ToList();
    /// <summary>What stands on each lot.</summary>
    static HashSet<string> All(Layout town) => Houses(town).Select(h => $"{h.Lot.Title} {Look(h.House)}").ToHashSet();

    [Fact]
    public void No_house_stands_beside_its_like_or_near_its_twin()
    {
        var (plain, varied) = (Build(""), Build("varied"));
        Assert.True(Pairs(plain).Count > 5 && Twins(plain) > 5, $"{Pairs(plain).Count} pairs, {Twins(plain)} twins");
        Assert.Empty(Pairs(varied));
        Assert.Equal(0, Twins(varied));
        Assert.True(Houses(varied).Count >= Houses(plain).Count);
    }

    /// <summary>Houses 15 m wide, where the area has no other one as wide.</summary>
    [Fact]
    public void Narrow_houses_take_the_place_of_a_wide_one_beside_its_like()
    {
        var wide = Streets.Replace("machiya=2 kura=2 tsumairi=2 hiraya=2 mushiko=1 sangai=1 ryokan=.6", "bukeyashiki=8 machiya=1 tsumairi=1 sangai=1 hiraya=1 kura=0");
        Assert.NotEmpty(Pairs(Build("", "", wide)));
        Assert.Empty(Pairs(Build("varied", "", wide)));
    }

    [Fact]
    public void Ordered_lots_stay_as_they_are()
    {
        const string lots = "lot on Main at 100 left = machiya\nlot on Main at 109 left = machiya\nlot on Main at 100 right = kura\nlot on Side at 60 left = tsumairi wall=stone roof=black";
        string[] Ordered(string words) => Build(words, lots).Sections.Where(s => s.Order != null).Select(s => $"{s.Title} {Look(s.Pieces[0])}").ToArray();
        Assert.Equal(4, Ordered("").Length);
        Assert.Equal(Ordered(""), Ordered("varied walls=black roofs=black"));
    }

    /// <summary>One new order changes some lots by itself. Being varied, no more than a few others change with them, and none far away.</summary>
    [Fact]
    public void A_small_change_of_the_plan_moves_few_houses()
    {
        const string lot = "lot on Main at 120 left = kurashop";
        int Changed(string words) => All(Build(words, lot)).Except(All(Build(words))).Count();
        Assert.True(Changed("varied") <= Changed("") + 8, $"{Changed("varied")} houses, and {Changed("")} without the word");
        Assert.Equal(All(Build("varied")), All(Build("varied")));
    }

    [Fact]
    public void The_plan_says_which_colors_a_town_and_an_area_allow()
    {
        var town = Build("varied walls=white,wood,stone roofs=black,roof_gray", "", Streets.Replace("\narea", "\narea oldtown 25,-20 -> 170,40 walls=wood_dark,white\narea"));
        foreach (var (p, lot) in Houses(town).Where(h => h.House.Paint.Length == 2 && !h.House.Name.StartsWith("apartment")))
        {
            Assert.Contains(p.Paint[0], lot.On!.Value.Road.Name == "Side" && lot.Along.From > 20 && lot.Along.To < 150 ? ["wood_dark", "white"] : new[] { "white", "wood", "stone", "wood_dark" });
            Assert.Contains(p.Paint[1], new[] { "black", "roof_gray" });
        }
        Assert.Contains(Houses(town), h => h.House.Paint.Contains("wood_dark"));
        Assert.Contains(Houses(Build("")), h => h.House.Paint.Contains("wall_cream"));
        var wrong = PlanCheck.Run("hub Alpha A at 0,0 walls=white,plaid" + Streets.Replace(" ryokan=.6", " roofs=tartan"), new HashSet<string> { "white" }, out _);
        Assert.Equal(["plaid", "tartan"], wrong.Select(m => m.Message.Split('\'')[1]));
    }
}
