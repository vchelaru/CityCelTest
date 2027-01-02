using CityGen;
using Xunit;

/// <summary>A railway over the land, on the rail world of rail_world.txt: a loop through three towns, over a river and past a hill.</summary>
public class LandRailwayTests
{
    static string Text(string file) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "Tests", file));
    static readonly string Plan = Text("rail_world.txt"), Ground = Text("rail_world_land.txt");
    static (Region? Region, IReadOnlyList<Mistake> Mistakes) Make(string plan) => (PlanCheck.Run(plan, null, out var region, land: new Landscape(new Land(Ground))) is var m ? region : null, m);
    static readonly Lazy<Region> World = new(() => Make(Plan) is { Region: { } r } ? r : throw new InvalidOperationException(string.Join("\n", Make(Plan).Mistakes)));
    static RailLine Loop => World.Value.Rails.Single();

    [Fact]
    public void A_train_can_go_all_the_way_around()
    {
        Assert.Empty(Make(Plan).Mistakes);
        Assert.Empty(RailCheck.Run(World.Value));
        // it is a real world: a tunnel, two bridges, both roads and two parts of two tracks
        Assert.Contains(Kinds(Loop), k => k == "tunnel");
        Assert.True(Kinds(Loop).Count(k => k == "bridge") >= 2);
        Assert.Equal(3, Loop.Towns.Count);
        Assert.Equal(2, Loop.Doubles.Count);
        Assert.NotEmpty(Loop.Meets);
    }

    static List<string> Kinds(RailLine r) { var k = new List<string> { "" }; for (double s = 0; s < r.Length; s += 2) if (r.Over.Kind(s) != k[^1]) k.Add(r.Over.Kind(s)); return k; }

    /// <summary>Each kind of break is put into a track that is fine, and the check has to name it, at its place.</summary>
    [Theory]
    [InlineData("gap"), InlineData("kink"), InlineData("step"), InlineData("edge"), InlineData("water"), InlineData("ground"), InlineData("building")]
    public void A_track_that_a_train_can_not_drive_is_told(string sort)
    {
        var region = World.Value;
        var track = RailCheck.Track(region, Loop, 1);
        int at = sort switch
        {
            "water" => Array.FindIndex(track, p => p.Kind == "bridge" && region.Plan.Land!.Land.Shaped(p.X, p.Y).Bank < -2),
            "ground" => Array.FindIndex(track, p => p.Kind == "tunnel"),
            "building" => Array.FindIndex(track, p => p.S > Loop.Towns[0].To + 100),
            _ => Array.FindIndex(track, p => p.S > Loop.Towns[0].To + 200 && p.Kind == "" && Math.Abs(Loop.Bend(p.S)) < 1e-4 && Math.Abs(Loop.Over.At(p.S).Slope) < .001),
        };
        Assert.True(at > 0);
        var way = Loop.Line.Way(track[at].S);
        string says = sort;
        switch (sort)
        {
            case "gap": for (int i = at; i < at + 200; i++) track[i] = track[i] with { X = track[i].X + way.X * .3, Y = track[i].Y + way.Y * .3 }; break;
            case "kink": for (int i = at; i < at + 200; i++) track[i] = track[i] with { X = track[i].X - way.Y * .03 * (i - at), Y = track[i].Y + way.X * .03 * (i - at) }; break;
            case "step": for (int i = at; i < at + 200; i++) track[i] = track[i] with { Z = track[i].Z + .2 }; break;
            case "edge": for (int i = at; i < at + 200; i++) track[i] = track[i] with { Z = track[i].Z + .02 * (i - at) }; break;
            case "water": track[at] = track[at] with { Z = region.Plan.Land!.Land.Shaped(track[at].X, track[at].Y).Water - 1 }; break;
            case "ground": for (int i = at; track[i].Kind == "tunnel"; i++) track[i] = track[i] with { Kind = "" }; break;
            case "building":
                region = Make(Plan).Region!;
                region.Land.Add("in the way").Pieces.Add(new Piece("machiya_74", track[at].X, track[at].Y, 0, 0, ["wall_cream", "roof_gray"]));
                says = "machiya_74";
                break;
        }
        var told = RailCheck.Run(region, Loop.Plan, track).ToList();
        Assert.Contains(told, m => m.ToString().Contains(says) && System.Text.RegularExpressions.Regex.Match(m.ToString(), @"\((\d+) m along it") is { Success: true } s && Math.Abs(int.Parse(s.Groups[1].Value) - track[at].S) < (sort == "ground" ? 60 : 12));
    }

    /// <summary>The end of a bridge may lie in a high bank, where the ground is dug out under it. Farther from the water it may not.</summary>
    [Theory]
    [InlineData(6, 9, false), InlineData(20, 1000, true)]
    public void A_bridge_ends_in_the_bank(double least, double most, bool told)
    {
        var region = World.Value;
        var track = RailCheck.Track(region, Loop, 1);
        var land = region.Plan.Land!.Land;
        int at = Array.FindIndex(track, p => !region.Hubs.Exists(h => h.Bounds.Contains(p.X, p.Y)) && p.Kind != "tunnel" && land.Shaped(p.X, p.Y).Bank is var bank && bank >= least && bank < most);
        Assert.True(at > 0);
        track[at] = track[at] with { Kind = "bridge", Z = land.Shaped(track[at].X, track[at].Y).Z - 2 };
        Assert.Equal(told, RailCheck.Run(region, Loop.Plan, track).Any(m => m.ToString().Contains("is a bridge that lies 2 m deep in the ground")));
    }

    /// <summary>A railway goes through below a road at an angle, so its cut begins beside the road before the bridge does. A guard rail stands there.</summary>
    [Fact]
    public void A_cut_beside_a_road_has_a_guard_rail()
    {
        var region = World.Value;
        var ground = new LandGround(region);
        int cuts = 0;
        foreach (var m in Loop.Meets.Where(m => m.How == "under"))
            foreach (int side in new[] { -1, 1 })
                for (double s = m.At - 50; s < m.At + 50; s++)
                {
                    if (m.Road.Over!.Kind(s) != "") continue;
                    var (x, y) = m.Road.Line.At(s, side * (m.Road.HalfAt(s) + 4.5));
                    if (ground.At(x, y).Z > m.Road.Z(s) - 1.8) continue;
                    cuts++;
                    Assert.True(region.Land.Rails.Any(r => r.Line == m.Road.Line && r.Kind != "barrier" && r.S0 <= s && s <= r.S1 && r.Off0 > 0 == side > 0), $"{m.Road.Plan.Name} at {s:0}, side {side}: no rail");
                }
        Assert.True(cuts > 0);
    }

    /// <summary>The limits of the plan hold by how the line is made: bends, grades, and how round a change of grade is. In a town it is as high and as level as the town.</summary>
    [Fact]
    public void The_line_keeps_to_its_limits()
    {
        var r = Loop;
        for (double s = 0; s < r.Length; s += 2)
        {
            if (!r.Towns.Exists(t => s > t.From - 8 && s < t.To + 8)) Assert.True(Math.Abs(r.Bend(s)) < 1.03 / r.Plan.Radius, $"a radius of {1 / Math.Abs(r.Bend(s)):0} m at {s}");
            var (z, slope) = r.Over.At(s);
            Assert.True(Math.Abs(slope) <= r.Plan.Grade * 1.005, $"{slope * 1000:0.0} per mille at {s}");
            Assert.True(Math.Abs(r.Over.At(Math.Min(s + 10, r.Length)).Slope - slope) < 10 / RailRules.Round * 1.3, $"an edge at {s}");
            foreach (var t in r.Towns) if (s >= t.From && s <= t.To) Assert.Equal(World.Value.Hubs[t.Hub].Rise, z, .001);
        }
    }

    /// <summary>Two tracks lie as far apart as two trains need, and come together in turnouts that a train can drive.</summary>
    [Fact]
    public void Two_tracks_part_and_join_again()
    {
        foreach (var (from, to) in Loop.Doubles)
        {
            var ((ax, ay, _), (bx, by, _)) = (Loop.At((from + to) / 2, 1), Loop.At((from + to) / 2, -1));
            Assert.Equal(RailRules.Apart, Math.Sqrt((ax - bx) * (ax - bx) + (ay - by) * (ay - by)), .001);
            foreach (double end in new[] { from, to }) Assert.Equal(Loop.At(end, 1), Loop.At(end, -1));
        }
        Assert.Equal(500, Loop.Doubles[0].To - Loop.Doubles[0].From, .5);
    }

    /// <summary>Also two ends, points of the open land, and what the plan asks for between them.</summary>
    [Fact]
    public void A_line_can_end_and_can_lead_over_points_of_the_land()
    {
        string plan = Plan[..Plan.IndexOf("rails Kanjo")];
        var (region, mistakes) = Make(plan + "rails Hama 浜線 freight Hiru -> 2600,700 -> double bridge 3200,800 -> 3900,600\n");
        Assert.Empty(mistakes);
        Assert.Empty(RailCheck.Run(region!));
        var r = region!.Rails.Single();
        Assert.False(r.Plan.Loop);
        Assert.Contains("bridge", Kinds(r));
        Assert.Equal((3900, 600), (Math.Round(r.At(r.Length, 1).X), Math.Round(r.At(r.Length, 1).Y)));
        Assert.Single(r.Doubles);
    }

    /// <summary>A mistake names its line, and says what to change.</summary>
    [Theory]
    [InlineData("Asa -> Nowhere", "there is no hub 'Nowhere'")]
    [InlineData("radius=300 Asa", "needs two places or more")]
    [InlineData("Asa -> double", "no place follows")]
    [InlineData("Asa -> Hiru -> Yoru -> Hiru", "it passes Hiru twice")]
    [InlineData("grade=100 Asa -> Hiru", "needs a number from 5 to 60")]
    [InlineData("Asa -> double=3000 Hiru", "too short for two tracks of 3000 m")]
    [InlineData("grade=5 Asa -> 930,-450", "can't climb")]
    [InlineData("radius=1000 Asa -> Hiru", "finds no way")]
    public void A_mistake_names_its_line(string places, string says)
    {
        string plan = Plan[..Plan.IndexOf("rails Kanjo")];
        var told = Make(plan + $"rails Kanjo 環状線 both {places}\n").Mistakes;
        Assert.Contains(told, m => m.ToString().Contains(says) && m.Line.Line == plan.Split('\n').Length);
    }

    /// <summary>Everyone who plays together has the same rails, also where a computer rounds the last bits otherwise.</summary>
    [Fact]
    public void The_line_is_the_same_each_time()
    {
        var again = Make(Plan).Region!.Rails.Single();
        Assert.Equal(Loop.Length, again.Length);
        for (double s = 0; s < Loop.Length; s += 50) Assert.Equal(Loop.At(s, 1), again.At(s, 1));
    }
}
