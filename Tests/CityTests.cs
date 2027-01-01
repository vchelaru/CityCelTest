using CityGen;
using Xunit;

public class CityTests
{
    // the first hub of the fixed plan, as a plan of its own
    static readonly string PlanText = string.Join('\n', RegionTests.FixedText.Split('\n').SkipWhile(l => !l.StartsWith("hub ")).Skip(1).TakeWhile(l => !l.StartsWith("hub ")));
    static Layout Build(string text) => CityBuilder.Build(Plan.Parse(text));

    [Fact]
    public void Same_plan_gives_the_same_bytes() => Assert.Equal(Build(PlanText).ToText(), Build(PlanText).ToText());

    /// <summary>Sections that differ, matched by title.</summary>
    static List<Layout.Section> Changed(Layout before, Layout after)
    {
        static string Text(Layout.Section s) => string.Join('\n', s.Pieces.Select(p => $"{p.Name} {p.X:F2} {p.Y:F2} {p.Z:F2} {p.Turn} {string.Join(',', p.Paint)}"))
            + string.Join('\n', s.Marks) + string.Join('\n', s.Wires);
        var old = before.Sections.ToDictionary(s => s.Title, Text);
        var now = after.Sections.ToDictionary(s => s.Title, Text);
        return after.Sections.Where(s => !old.TryGetValue(s.Title, out var t) || t != now[s.Title])
            .Concat(before.Sections.Where(s => !now.ContainsKey(s.Title))).ToList();
    }

    static readonly string[] Citywide = { "trees behind the lots" };          // one section for the whole city, checked piece by piece

    [Fact]
    public void An_override_changes_only_lots_beside_it()
    {
        var before = Build(PlanText);
        var after = Build(PlanText + "\nlot on Higashi at 40 east = apartment\n");
        var changed = Changed(before, after);
        Assert.NotEmpty(changed);
        Assert.All(changed.Where(s => !Citywide.Contains(s.Title)), s => Assert.StartsWith("lot Higashi/east/", s.Title));
        Assert.All(changed.Where(s => !Citywide.Contains(s.Title)).SelectMany(s => s.Pieces), p => Assert.InRange(p.Y, 40 - 25, 40 + 25));
        TreesAwayFrom(before, after, (x, y) => x > 185 && Math.Abs(y - 40) < 30);
    }

    [Fact]
    public void A_new_road_changes_only_what_is_around_it()
    {
        var before = Build(PlanText);
        var after = Build(PlanText + "\nroad Yuzu lane 158,0 -> 158,56\n");
        // the road itself, and the two roads it meets, but on those only near x = 158
        bool Near(Piece p) => Math.Abs(p.X - 158) < 45 && p.Y is > -25 and < 75;
        var same = before.Pieces.Where(p => !Near(p)).ToHashSet(new SamePiece());
        same.SymmetricExceptWith(after.Pieces.Where(p => !Near(p)));
        Assert.Empty(same);
        Assert.Contains(after.Pieces, p => Near(p) && !before.Pieces.Contains(p, new SamePiece()));
    }

    static void TreesAwayFrom(Layout before, Layout after, Func<double, double, bool> near)
    {
        var a = before.Pieces.Where(p => !near(p.X, p.Y)).ToHashSet(new SamePiece());
        Assert.True(a.SetEquals(after.Pieces.Where(p => !near(p.X, p.Y))));
    }

    sealed class SamePiece : IEqualityComparer<Piece>
    {
        static string Key(Piece? p) => $"{p!.Name} {p.X:F2} {p.Y:F2} {p.Z:F2} {p.Turn} {string.Join(',', p.Paint)}";
        public bool Equals(Piece? a, Piece? b) => Key(a) == Key(b);
        public int GetHashCode(Piece p) => Key(p).GetHashCode();
    }

    public static TheoryData<string> Hubs => new(RegionTests.Region.Plan.Hubs.Where(h => h.Pad == null).Select(h => h.Name));
    static Layout Hub(string name) => RegionTests.Region.Hubs[RegionTests.Region.Plan.Hubs.FindIndex(h => h.Name == name)];

    [Theory, MemberData(nameof(Hubs))]
    public void No_building_overlaps_another_or_a_road(string hub)
    {
        var layout = Hub(hub);
        var buildings = layout.Pieces.Where(p => Catalog.IsBuilding(p.Name)).Select(p => (p.Name, Land: p.ToPlot(Catalog.Footprint(p.Name)))).ToList();
        var roads = layout.Lands("road", "walk").ToList();
        Assert.True(buildings.Count > (hub == "Shima" ? 1 : 40), $"{buildings.Count} buildings");
        // a large town has millions of pairs: words only for the one that is wrong, and the boxes around them once
        var (around, roadsAround) = (buildings.Select(b => b.Land.Around).ToArray(), roads.Select(r => r.Around).ToArray());
        for (int i = 0; i < buildings.Count; i++)
        {
            for (int j = 0; j < i; j++)
                if (around[i].Overlaps(around[j], .001) && buildings[i].Land.Overlaps(buildings[j].Land, .001)) Assert.Fail($"{buildings[i]} overlaps {buildings[j]}");
            for (int j = 0; j < roads.Count; j++)
                if (around[i].Overlaps(roadsAround[j], .001) && buildings[i].Land.Overlaps(roads[j], .001)) Assert.Fail($"{buildings[i]} stands on {roads[j]}");
        }
    }

    [Fact]
    public void Every_building_faces_a_road() => Assert.Empty(CityCelTest.CityChecks.Faceless(RegionTests.Region));
}
