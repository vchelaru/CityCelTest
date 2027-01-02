using System.Security.Cryptography;
using CityCelTest;
using CityGen;
using Online;
using Xunit;

/// <summary>What two computers should have the same of to play together, and how each hears what isn't.</summary>
public class SameWorldTests
{
    static readonly (string Name, string Text)[] Texts = [("city.txt", "hub Alpha\nroad Main\n"), ("land.txt", "plain 3 5\n")];
    static Same Of(int text = 1, int land = 1, int code = 1) => Same.Of(SHA256.HashData([(byte)text]), SHA256.HashData([(byte)land]), SHA256.HashData([(byte)code]));

    [Fact]
    public void Ends_of_lines_and_the_order_of_the_files_do_not_count()
    {
        var hash = SameWorld.Text(Texts);
        Assert.Equal(hash, SameWorld.Text(Texts.Reverse().Select(t => (t.Name, t.Text.Replace("\n", "\r\n")))));
        Assert.NotEqual(hash, SameWorld.Text([Texts[0], ("land.txt", "plain 3 6\n")]));
    }

    [Fact]
    public void The_land_counts_as_it_was_read_and_not_as_the_file_is_later()
    {
        var folder = Path.Combine(AppContext.BaseDirectory, "Content", "Land");
        byte[] Read(string name) => SHA256.HashData(File.ReadAllBytes(Path.Combine(folder, name + ".bin")));
        var region = RegionTests.Region;                                 // built from these files
        Assert.True(region.Freeways.Count > 5);
        Assert.All(region.Freeways.Select(f => "road_" + f.Plan.Name).Append("ravines"), n => Assert.Equal(Read(n), Kept.Used(n)));
        Assert.NotEqual(SameWorld.Land(region), SameWorld.Land(RegionTests.Fixed));             // which has no such roads
    }

    /// <summary>A merge of two branches that both changed the code of the land leaves the lines of both in hashes.txt, and none is of the merged code. The game then makes the land at every start, for half a minute.</summary>
    [Fact]
    public void The_lands_files_are_those_of_this_code()
    {
        string[] Lines(params string[] path) => File.ReadAllLines(Path.Combine([AppContext.BaseDirectory, .. path]));
        var region = RegionTests.Region;                                 // reads them, and writes those again that are out of date
        var names = region.Freeways.Select(f => "road_" + f.Plan.Name).Append("ravines").ToHashSet();
        var stale = Lines("Content", "Land", Kept.Hashes).Where(l => names.Contains(l.Split(' ')[0])).Except(Lines("committed", Kept.Hashes)).Select(l => l.Split(' ')[0]);
        Assert.True(!stale.Any(), $"Content/Land is not of this code: run `citycli check` and commit what it changes there. {string.Join(", ", stale)}");
    }

    [Fact]
    public void All_that_builds_towns_land_and_traffic_is_in_the_code()
    {
        string[] Names(Type of) => [.. SameWorld.Sources(of.Assembly).Select(s => s.Name)];
        Assert.Subset(Names(typeof(Region)).ToHashSet(), new HashSet<string> { "CityBuilder.cs", "Density.cs", "LandRoads.cs", "RegionBuilder.cs" });
        Assert.Subset(Names(typeof(Traffic.RoadMap)).ToHashSet(), new HashSet<string> { "RoadMap.cs", "Driving.cs" });
    }

    /// <summary>Builds from git differ all the time, mostly in nothing that matters.</summary>
    [Theory, InlineData(2, 1, 1, "text"), InlineData(1, 2, 1, "land"), InlineData(1, 1, 2, "code"), InlineData(1, 2, 2, "land,code")]
    public void Another_world_is_let_in_and_both_sides_hear_what_differs(int text, int land, int code, string differs)
    {
        var (host, guest, net, log) = (Of(), Of(text, land, code), new OnlineTests.Net(), new List<string>());
        var hosts = new Host(net.Wire(1), host, "") { Log = log.Add };
        var joins = OnlineTests.Join(net, hosts, 2, same: guest);
        for (; net.Now < 1; net.Now += 1 / 60.0) { hosts.Step(net.Now); joins.Step(net.Now); }
        Assert.True(joins.Joined);
        Assert.Equal(host, joins.HostHas);
        Assert.Equal(differs, guest.Differs(joins.HostHas!.Value));
        Assert.Equal(guest, hosts[1]!.Has);
        Assert.EndsWith($" differs={differs} here={host} there={guest}", Assert.Single(log));
        Assert.Matches("^text=[0-9a-f]{6},land=[0-9a-f]{6},code=[0-9a-f]{6}$", host.ToString());
    }
}
