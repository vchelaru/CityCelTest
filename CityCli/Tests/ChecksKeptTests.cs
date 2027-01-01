using System.Reflection;
using CityCli;
using CityCli.Tests;
using CityCelTest;
using CityGen;
using Traffic;
using Xunit;

/// <summary>The towns and roads that check doesn't look at again: what it says has to be the same as if it did.</summary>
public class ChecksKeptTests
{
    /// <summary>A file that a check calls: whoever adds one is told here to add it to ChecksKept.</summary>
    [Fact]
    public void All_that_the_checks_follow_from_is_in_their_hash()
    {
        const BindingFlags all = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
        string[] checks = ["Faceless", "Blocked", "Standing", "Jumps", "Uneven", "Escapes", "Joined", "ShortRows", "OverNothing", "Banks"];
        Assert.All(checks, c => Assert.Contains(typeof(CityChecks).GetMethods(all), m => m.Name == c));
        var made = new Sources([typeof(World).Assembly, typeof(Land).Assembly, typeof(CarPhysics.Car).Assembly, typeof(RoadMap).Assembly],
            [.. typeof(World).GetConstructors(all), .. typeof(CityChecks).GetMethods(all).Where(m => checks.Contains(m.Name)), .. typeof(StreetChecks).GetMethods(all).Where(m => m.Name == "Trucks")]);
        var texts = ChecksKept.Sources.Value.Concat(DrivesKept.Sources.Value).Select(s => s.Replace("\r", "").TrimStart('\ufeff')).ToHashSet();
        // the car menu has a level ground of its own, and when something ran is in no answer
        var missing = made.Files.Where(f => Path.GetFileName(f.Key) is not ("CarMenu.cs" or "Took.cs") && !texts.Contains(File.ReadAllText(f.Key).Replace("\r", "").TrimStart('\ufeff')));
        Assert.True(!missing.Any(), "not in the lists of ChecksKept: " + string.Join("; ", missing));
        Assert.Contains(made.Files.Keys, f => f.EndsWith("Spread.cs"));
    }

    const string Lot = "lot on Nagai at 560 east = konbini\n";
    static readonly string Towns = DrivesKeptTests.Towns.Replace("hub Tsuki", Lot + "hub Tsuki");

    /// <summary>What check would look at again.</summary>
    static string Open(string folder, string towns, string? lands = null, string land = "land") => Open(new ChecksKept(folder, Read(towns, lands), () => land), Read(towns, lands));
    static Region Read(string towns, string? lands = null) => LandKeptTests.Read(towns, lands ?? DrivesKeptTests.Lands);
    static string Open(ChecksKept kept, Region region)
    {
        var open = kept.Open(new(region));
        return string.Join(' ', region.Plan.Hubs.Where((_, i) => open.Hubs[i]).Select(h => h.Name).Concat(region.Freeways.Where((_, i) => open.Roads[i]).Select(f => f.Plan.Name)).Concat(open.Land ? ["land"] : []).Order(StringComparer.Ordinal));
    }

    /// <summary>It checks nothing: what would be looked at is all that is asked.</summary>
    [Fact]
    public void A_change_looks_again_at_the_towns_and_roads_that_it_can_touch()
    {
        using var f = new Folder();
        City.Open();
        var folder = Path.Combine(f.Root, "out", "checked");
        const string all = "Hidari Kaede Migi Momiji Naga Sumire Tsuki land";
        var region = Read(Towns);
        Assert.Equal(all, Open(folder, Towns));
        var kept = new ChecksKept(folder, region, () => "land");
        kept.Keep(kept.Open(new(region)));
        Assert.Equal("", Open(folder, Towns));
        // lines that only moved down in their file are the same town
        Assert.Equal("", Open(folder, "# a comment\n" + Towns));

        // one lot, far from the road that leads out
        Assert.Equal("Sumire", Open(folder, Towns.Replace(Lot, Lot.Replace("560", "500"))));
        Assert.Equal("Sumire", Open(folder, Towns.Replace(Lot, Lot.Replace("konbini", "ramen"))));
        Assert.Equal("Naga Sumire", Open(folder, Towns.Replace(Lot, Lot.Replace("560", "40"))));
        // a street, which cuts the sidewalk of the one that leads out
        Assert.Equal("Naga Sumire", Open(folder, Towns.Replace("0,300 -> 80,300", "0,500 -> 80,500")));
        // the land, a road on it or the code
        Assert.Equal(all, Open(folder, Towns, land: "another land"));
        Assert.Equal(all, Open(new ChecksKept(folder, region, () => "land", ["another check"]), region));
        // what is put on a road over the land, and what leaves its town
        var there = region.Freeways.First(r => r.Plan.Name == "Naga").Line.At(400);
        region.Land.Sections[0].Pieces.Add(new Piece("vending", there.X, there.Y, 0, 0));
        Assert.Equal("Naga", Open(new ChecksKept(folder, region, () => "land"), region));
        // what stands on the land right beside a town
        region = Read(Towns);
        var beside = region.Hubs[region.Plan.Hubs.FindIndex(h => h.Name == "Sumire")].Bounds;
        region.Land.Sections[0].Pieces.Add(new Piece("vending", beside.X1 + 1, beside.Y1 + 1, 0, 0));
        Assert.Equal("Sumire", Open(new ChecksKept(folder, region, () => "land"), region));
    }

    /// <summary>The land and every road on it are in the hash that DrivesKept gives: a road that runs another way looks at everything again.</summary>
    [Fact]
    public void Another_land_is_another_hash()
    {
        using var f = new Folder();
        City.Open();
        string Land(string lands, string towns = "") => new DrivesKept("", Read(towns == "" ? Towns : towns, lands), ["", ""]).Land;
        var lands = DrivesKeptTests.Lands;
        string[] hashes = [Land(lands), Land(lands.Replace("plain 3 30", "plain 3 31")), Land(lands.Replace("420,600", "430,600")), Land(lands.Replace("0,900 32", "0,900 33"))];
        Assert.Equal(4, hashes.Distinct().Count());
        Assert.Equal(hashes[0], Land(lands, Towns.Replace(Lot, Lot.Replace("560", "500"))));
    }

    sealed class Counted(CityChecks.IKnown of) : CityChecks.IKnown
    {
        public CityChecks.Parts? Now;
        public CityChecks.Parts Open(RoadMap map) => Now = of.Open(map);
        public void Keep(CityChecks.Parts looked) => of.Keep(looked);
    }

    /// <summary>With real checks: one that went wrong is looked at every time, with the same words, and the others never again.</summary>
    [Fact]
    public void What_is_wrong_is_said_every_time_and_what_is_right_is_looked_at_once()
    {
        using var f = new Folder();
        City.Open();
        var folder = Path.Combine(f.Root, "out", "checked");
        var (values, handling) = City.Car();
        (string Said, string Looked) Check(Region region)
        {
            string Say(CityChecks.IKnown? known) => string.Join('\n', CityChecks.Run(region, values, handling, new DrivesKeptTests.Noted([.. region.Freeways.Select(r => r.Plan.Name)]), known));
            var (kept, now) = (Say(null), new Counted(new ChecksKept(folder, region, () => "land")));
            Assert.Equal(kept, Say(now));
            return (kept, string.Join(' ', region.Plan.Hubs.Where((_, i) => now.Now!.Hubs[i]).Select(h => h.Name).Concat(region.Freeways.Where((_, i) => now.Now!.Roads[i]).Select(r => r.Plan.Name))));
        }
        Region With(params (bool Town, double X, double Y)[] machines)
        {
            Assert.Empty(PlanCheck.Run(Folder.Plan, null, out var region));
            foreach (var (town, x, y) in machines) (town ? region!.Hubs[0] : region!.Land).Sections[0].Pieces.Add(new Piece("vending_red", x, y, 0, 0));
            return region!;
        }
        (string Said, string Looked) right = Check(With()), again = Check(With());
        Assert.Equal(("", "Alpha Beta Link"), right);
        Assert.Equal(("", ""), again);

        // machines across a street, and the next time they are still there
        for (int i = 0; i < 2; i++)
        {
            var (said, looked) = Check(With([.. Enumerable.Range(-3, 7).Select(k => (true, 160.0 + k, 110.0))]));
            Assert.Contains("Side in Alpha has no room for a car", said);
            Assert.Equal(i == 0 ? "Alpha Link" : "Alpha", looked);                 // the road begins 70 m from there
        }
        // one in a lane of the road between the towns
        var (x, y) = With().Freeways[0].Line.At(300, 6.2);
        for (int i = 0; i < 2; i++)
        {
            var (said, looked) = Check(With((false, x, y)));
            Assert.Contains("Link", said);
            Assert.Equal("Link", looked);
        }
        Assert.Equal(("", "Link"), Check(With()));
    }

    /// <summary>Part by part it never says that all is joined when it isn't.</summary>
    [Fact]
    public void A_road_that_is_cut_is_not_joined()
    {
        using var f = new Folder();
        City.Open();
        bool Joined(Region region, out List<Mistake> said)
        {
            var world = new World(region);
            said = CityChecks.Unreachable(region, world).ToList();
            return CityChecks.Joined(region, world, new(region));
        }
        static Region Read() { Assert.Empty(PlanCheck.Run(Folder.Plan, null, out var region)); return region!; }
        Assert.True(Joined(Read(), out var said));
        Assert.Empty(said);
        // a wall of machines across the road between the towns: each half is still joined to its town
        var region = Read();
        for (double off = -14; off <= 14; off += .8) { var (x, y) = region.Freeways[0].Line.At(300, off); region.Land.Sections[0].Pieces.Add(new Piece("vending_red", x, y, 0, 0)); }
        Assert.False(Joined(region, out said));
        Assert.Equal("no road leads from Alpha to Beta", Assert.Single(said).Message);
        // and across the only way to a street
        region = Read();
        for (double x = 155; x <= 165; x += .8) region.Hubs[0].Sections[0].Pieces.Add(new Piece("vending_red", x, 110, 0, 0));
        Assert.False(Joined(region, out said));
        Assert.Equal("Back in Alpha joins no road that leads to Alpha's Main", Assert.Single(said).Message);
    }
}
