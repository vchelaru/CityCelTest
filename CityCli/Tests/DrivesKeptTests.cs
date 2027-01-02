using System.Reflection;
using CityCli;
using CityCli.Tests;
using CityCelTest;
using CityGen;
using Xunit;

/// <summary>The roads that check doesn't drive again: one that a change can touch has to be driven.</summary>
public class DrivesKeptTests
{
    /// <summary>A file that a drive calls or a thing that it reads of a region: whoever adds one is told here to add it to DrivesKept.</summary>
    [Fact]
    public void All_that_a_drive_follows_from_is_in_its_hash()
    {
        const BindingFlags all = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
        var made = new Sources([typeof(World).Assembly, typeof(Land).Assembly, typeof(CarPhysics.Car).Assembly], [.. typeof(World).GetConstructors(all), .. typeof(CityChecks).GetMethods(all).Where(m => m.Name == "Drive")]);
        var files = made.Files.ToDictionary(f => Path.GetFileName(f.Key), f => f.Value);
        string[] hashed = [.. LandKept.Ours, .. LandKept.Towns, .. DrivesKept.Ours, .. DrivesKept.Checks, .. DrivesKept.Towns, .. DrivesKept.Physics];
        // the car menu has a level ground of its own, on which no road lies
        Assert.StartsWith("Level.", files["CarMenu.cs"]);
        files.Remove("CarMenu.cs");
        Assert.True(files.Keys.All(hashed.Contains), "not in the lists of DrivesKept: " + string.Join("; ", files.Where(f => !hashed.Contains(f.Key))));
        var constants = made.Constants.Where(c => !c.StartsWith("CarPictures.") && !c.Contains("Panels") && !Array.Exists(LandKept.Constants, k => k.Name == c) && !hashed.Contains(c.Split('.')[0] + ".cs"));
        Assert.True(!constants.Any(), "constants of files that are not in the lists: " + string.Join("; ", constants));

        // DrivesKept.Near and LandKept.From write the values of these, or what follows from them. No drive asks for the sea
        string[] types = ["Region", "RegionPlan", "Plan", "Layout", "Layout+Section", "Freeway", "FreewayPlan", "FreewayEnd", "Road", "TownMouth"],
            written = ["Region.Freeways", "Region.Ground", "Region.Hubs", "Region.Land", "Region.Mouths", "Region.Plan", "Region.Stands", "Region.Ways", "RegionPlan.Hubs", "RegionPlan.Land", "RegionPlan.Seas", "Plan.Centers", "Plan.Name", "Plan.Pad",
                "Layout.Bounds", "Layout.Canals", "Layout.Decks", "Layout.Fences", "Layout.Marks", "Layout.Pieces", "Layout.Piers", "Layout.Platforms", "Layout.Rails", "Layout.Relief", "Layout.Rise", "Layout.Sections", "Layout.Start", "Layout.Strips",
                "Layout+Section.Landmark", "Layout+Section.Marks", "Layout+Section.Pieces", "Layout+Section.Rails", "Layout+Section.Strips", "Layout+Section.Title",
                "Freeway.Lanes", "Freeway.Line", "Freeway.Narrow", "Freeway.Over", "Freeway.Plan", "Freeway.Rail", "FreewayPlan.From", "FreewayPlan.Line", "FreewayPlan.Name", "FreewayPlan.To", "FreewayEnd.Hub", "FreewayEnd.Road", "Road.Class", "Road.Half", "TownMouth.Area", "TownMouth.Z"];
        var read = made.Read.Where(r => types.Contains(r.Key.Split('.')[0]) && !written.Contains(r.Key));
        Assert.True(!read.Any(), "not in DrivesKept.Near: " + string.Join("; ", read));
        Assert.Contains("Region.Freeways", made.Read.Keys);
    }

    // a third road between two towns of its own, one with a main street that goes on far from it
    internal const string Towns = LandKeptTests.Towns + """
        hub Sumire x at 1500,0
        road Nagai main 0,0 -> 0,600
        road Yoko street 0,300 -> 80,300
        hub Tsuki x at 1500,-900
        road Mae main 0,0 -> 0,-120
        freeway Naga x Sumire.Nagai south -> Tsuki.Mae north

        """;
    internal const string Lands = LandKeptTests.Lands + """

        town Sumire x 1500,0 25 -120,-20 120,700
        town Tsuki x 1500,-900 25 -120,-200 120,20
        road Naga x country 6 1500,0 -> 1500,-900
        """;
    static readonly string[] Car = ["handling", "car"];

    /// <summary>The roads that would be driven again.</summary>
    static string Open(string folder, Region region, string[]? car = null)
    {
        var kept = new DrivesKept(folder, region, car ?? Car);
        return string.Join(' ', region.Freeways.Where(f => !kept.Has(f)).Select(f => f.Plan.Name).Order());
    }

    /// <summary>It drives nothing: which roads would be driven is all that is asked.</summary>
    [Fact]
    public void A_change_drives_the_roads_again_that_it_can_touch()
    {
        using var f = new Folder();
        City.Open();
        var folder = Path.Combine(f.Root, "out", "driven");
        var region = LandKeptTests.Read(Towns, Lands);
        Assert.Equal("Hidari Migi Naga", Open(folder, region));
        var kept = new DrivesKept(folder, region, Car);
        foreach (var road in region.Freeways) if (!kept.Has(road)) kept.Keep(road);
        Assert.Equal("", Open(folder, LandKeptTests.Read(Towns, Lands)));

        // in a town: only what is near the end of the road counts
        string In(string line) => Open(folder, LandKeptTests.Read(Towns.Replace("hub Tsuki", line + "\nhub Tsuki"), Lands));
        Assert.Equal("", In("lot on Nagai at 560 east = konbini"));
        Assert.Equal("Naga", In("lot on Nagai at 40 east = konbini"));
        // the land and the car count for each road
        Assert.Equal("Hidari Migi Naga", Open(folder, LandKeptTests.Read(Towns, Lands.Replace("plain 3 30", "plain 3 31"))));
        Assert.Equal("Hidari Migi Naga", Open(folder, region, ["handling", "another car"]));
        Assert.Equal("Hidari Migi Naga", Open(folder, region, ["another handling", "car"]));
        // and something that is put on a road over the land
        var there = region.Freeways.First(r => r.Plan.Name == "Naga").Line.At(400);
        region.Land.Sections[0].Pieces.Add(new Piece("vending", there.X, there.Y, 0, 0));
        Assert.Equal("Naga", Open(folder, region));
    }

    /// <summary>That each of the files is in the hash of the land, LandKeptTests shows.</summary>
    [Fact]
    public void A_change_of_the_code_drives_all_roads_again()
    {
        using var f = new Folder();
        City.Open();
        var folder = Path.Combine(f.Root, "out", "driven");
        var region = LandKeptTests.Read(LandKeptTests.Towns, LandKeptTests.Lands);
        var sources = DrivesKept.Sources.Value;
        Assert.DoesNotContain(SameWorld.Sources(typeof(World).Assembly), s => DrivesKept.Checks.Contains(s.Name));        // or nobody plays together with another version of the checks
        foreach (var part in new[] { "class Tank", "class Car", "class Terrain", "class Tour", "class TownEdge", "class CityChecks", "class LandTile" }) Assert.Contains(sources, s => s.Contains(part));
        var kept = new DrivesKept(folder, region, Car);
        foreach (var road in region.Freeways) if (!kept.Has(road)) kept.Keep(road);
        var other = new DrivesKept(folder, region, Car, [.. sources.SkipLast(1), sources[^1] + " "]);
        Assert.All(region.Freeways, r => Assert.True(kept.Has(r) && !other.Has(r)));
    }

    internal sealed class Noted(params string[] has) : CityChecks.IDriven
    {
        public readonly List<string> Now = [];
        public bool Has(Freeway road) => has.Contains(road.Plan.Name);
        public void Keep(Freeway road) => Now.Add(road.Plan.Name);
    }

    /// <summary>With real drives: what check says about a road never comes from a file.</summary>
    [Fact]
    public void A_road_with_trouble_is_driven_every_time_and_a_known_one_never()
    {
        using var f = new Folder();
        City.Open();
        var region = City.Build();
        Mistake[] Drive(Noted known) => CityChecks.Drive(region, new World(region), City.Car().Values, City.Car().Handling, known).ToArray();
        Noted free = new(), blocked = new();
        Assert.Empty(Drive(free));
        Assert.Equal(["Link"], free.Now);
        var road = region.Freeways[0];
        for (double off = -9; off <= 9; off += 1) { var (x, y) = road.Line.At(150, off); region.Land.Sections[0].Pieces.Add(new Piece("vending", x, y, 0, 0)); }
        Assert.Contains("hits something", Assert.Single(Drive(blocked)).Message);
        Assert.Empty(blocked.Now);
        Assert.Empty(Drive(new("Link")));
    }
}
