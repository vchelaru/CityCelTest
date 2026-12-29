using System.Numerics;
using CityCelTest;
using CityGen;
using Xunit;

/// <summary>The regions of the world, built when somebody asks.</summary>
public class WorldSourceTests
{
    static readonly (string, string)[] Texts = Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "buildings"), "*.txt").Select(f => ("buildings/" + Path.GetFileName(f), File.ReadAllText(f))).Prepend(("city.txt", TinyTown.Text)).ToArray();
    static CitySource Two(Vector2 at) => new(Texts, new Playground(Playground.InCity), new Countryside(Countryside.InCity), Vector2.Zero, at);

    [Fact]
    public async Task The_towns_of_a_region_are_the_same_wherever_it_stands()
    {
        var at = new Vector2(8192, -4096);
        var source = Two(at);
        Region here = (await source.Ask(0)).Region, there = (await source.Ask(1)).Region;
        // the open land is another one, as its fields and woods follow a grid of the whole world
        Assert.Equal(here.Hubs.Sum(l => l.Pieces.Count()), there.Hubs.Sum(l => l.Pieces.Count()));
        foreach (var (a, b) in here.Hubs.SelectMany(l => l.Pieces).Zip(there.Hubs.SelectMany(l => l.Pieces)))
        {
            Assert.Equal((a.Name, a.Turn), (b.Name, b.Turn));
            Assert.True(Math.Abs(a.X + at.X - b.X) < .001 && Math.Abs(a.Y + at.Y - b.Y) < .001, $"{a} and {b}");
        }
        Assert.Equal(here.Freeways.Count, there.Freeways.Count);
        // and what is known before it is built is right
        var (plan, land) = source.Regions[1];
        Assert.Equal(there.Plan.Hubs.Select(h => (h.Name, h.X, h.Y)), plan.Hubs.Select(h => (h.Name, h.X, h.Y)));
        foreach (var hub in there.Hubs) Assert.True(land.Contains(hub.Bounds.X0, hub.Bounds.Y0) && land.Contains(hub.Bounds.X1, hub.Bounds.Y1));
    }

    /// <summary>H changes the building types, which must not happen in the middle of a region.</summary>
    [Fact]
    public void Nothing_is_being_built_after_a_rest()
    {
        var source = Two(new(8192, 0));
        Task<BuiltRegion>? asked = null;
        var roads = new Traffic.RoadMap(source.Regions, i => { asked = source.Ask(i); return source.AskRegion(i); });
        roads.Near(8192 - 4000, 0, 1, new());                                   // near enough to begin with the second region
        Assert.False(asked!.IsCompleted);
        source.Rest();
        Assert.True(asked.IsCompleted);
    }

    /// <summary>In a browser one thread does it all, a little in every frame.</summary>
    [Fact]
    public async Task One_thread_makes_the_same_region_and_roads_step_by_step()
    {
        var at = new Vector2(8192, -4096);
        string Text(BuiltRegion built, Traffic.RoadMap roads)
        {
            var text = new System.Text.StringBuilder();
            foreach (var s in built.Region.All.SelectMany(l => l.Sections))
            {
                foreach (var p in s.Pieces) text.AppendLine($"{p.Name} {p.X} {p.Y} {p.Z} {p.Turn} {string.Join(',', p.Paint)}");
                foreach (var m in s.Marks) text.AppendLine($"{m.Kind} {m.Area}");
            }
            var ground = built.Country!.Ground;
            for (int i = -190; i < 190; i += 3) for (int k = -190; k < 190; k += 3) text.AppendLine($"{ground.At(at.X + Countryside.InCity.X + i, at.Y + Countryside.InCity.Y + k)}");
            for (int i = roads.Hubs / 2; i < roads.Hubs; i++) foreach (var l in roads.Hub(i).Links) text.AppendLine($"{l.Network.Name} {l.Number} {l.Kind} {l.X} {l.Y} {l.Length} {string.Join(',', l.Next.Select(n => n.Number))}");
            return text.ToString();
        }
        var source = Two(at);
        string expected = Text(await source.Ask(1), new(source.Regions, source.AskRegion));
        string made = await Alone.Run(() =>
        {
            var source = Two(at);
            var roads = new Traffic.RoadMap(source.Regions, source.AskRegion);
            var land = source.Regions[1].Land;
            roads.Near(land.X1 + 2500, land.Y0, 1, new());             // near enough to begin
            var task = source.Ask(1);
            int steps = 0;
            for (; Beside.Step(); steps++) if (steps == 100) Assert.False(task.IsCompleted);
            Assert.True(steps > 1000, $"{steps} steps");
            return Text(task.Result, roads);
        });
        Assert.Equal(expected.Split('\n'), made.Split('\n'));
    }

    [Fact]
    public void A_region_is_built_once_while_somebody_has_it()
    {
        var source = Two(new(8192, 0));
        var first = source.Ask(1);
        Assert.Same(first, source.Ask(1));
        Assert.NotSame(first, source.Ask(0));
    }
}
