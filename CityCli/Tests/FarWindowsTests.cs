using CityCelTest;
using CityGen;
using Microsoft.Xna.Framework;
using Xunit;

namespace CityCli.Tests;

/// <summary>The lights of a town far away, as points.</summary>
public class FarWindowsTests
{
    /// <summary>
    /// The points were made only for the kinds of buildings that the game had loaded by then, so a game that began in a large town drew forty times the points
    /// of one that began in a village, and the night looked different.
    /// </summary>
    [Fact]
    public void A_town_has_the_same_points_whatever_was_loaded_before()
    {
        var region = RegionBuilder.Build(RegionPlan.Parse(File.ReadAllText(Path.Combine(Folder.Real, "Tests", "tiny_town.txt"))));
        var (plan, hub) = region.Plan.Hubs.Zip(region.Hubs).First(h => h.Second.Pieces.Any(p => Catalog.IsBuilding(p.Name)));
        string[] kinds = hub.Pieces.Where(p => Catalog.IsBuilding(p.Name)).Select(p => p.Name).Distinct().ToArray();
        Assert.True(kinds.Length > 1, "one kind of building only");
        (Vector3, Color, Vector4)[] After(IEnumerable<string> loaded)
        {
            foreach (string kind in kinds) NightPaint.Rooms.TryRemove(kind, out _);
            foreach (string kind in loaded) NightPaint.Tag(kind, new MeshFile(CityFiles.Model(kind), Folder.Materials));
            var points = new List<LightVertex>();
            FarWindows.Find(plan, hub, default, points, Folder.Materials);
            return points.Select(p => (p.At, p.Color, p.Info)).ToArray();
        }
        var none = After([]);
        Assert.Equal(After(kinds), none);
        Assert.Equal(After(kinds.Take(1)), none);
        Assert.Contains(none, p => p.Item3.Z == .62f);            // windows among them
    }

    static List<LightVertex> Points(int windows)
    {
        var luck = new Random(3);
        var points = new List<LightVertex>();
        for (int i = 0; i < windows + 2; i++)
            for (int corner = 0; corner < 4; corner++) points.Add(new() { At = new(i, 0, 0), Info = new(corner, 0, .62f, i % (windows / 2) == 7 ? 2 : (float)luck.NextDouble() * .98f) });
        return points;
    }

    /// <summary>From Tenjin at dusk all points of six towns were drawn, 0.69 M triangles, of which the shader left a twentieth with a pixel.</summary>
    [Theory]
    [InlineData(300)]
    [InlineData(2500)]
    [InlineData(5000)]
    [InlineData(7900)]
    public void A_far_town_draws_the_points_that_its_distance_leaves_and_no_others(float far)
    {
        var points = Points(1000);
        float[] numbers = FarWindows.Sort(points);
        int seen = FarWindows.Seen(numbers, far);
        Assert.Equal(points.Count / 4, numbers.Length);
        // as DotVS: with a halo always, a window while its number is below what the distance keeps
        for (int i = 0; i < numbers.Length; i++)
            Assert.Equal(points[i * 4].Info.W >= 1.5f || points[i * 4].Info.W < FarWindows.Keep(far), i < seen);
        for (int i = 0; i < points.Count; i++) Assert.Equal(points[i / 4 * 4].At, points[i].At);       // the four corners of a point stay together
        if (far >= 5000) Assert.InRange(seen, 3, numbers.Length / 10);
        if (far <= 300) Assert.Equal(numbers.Length, seen);
    }

    /// <summary>The shader and the game count in the same way: who changes one changes the other.</summary>
    [Fact]
    public void The_shader_keeps_what_the_game_draws()
    {
        Assert.Contains("float keep = saturate(.55 * pow(1800 / dist, 2.1)) + .004;", File.ReadAllText(Path.Combine(Folder.Real, "Content", "Cel.fx")));
        Assert.Equal(.55f * MathF.Pow(1800 / 5000f, 2.1f) + .004f, FarWindows.Keep(5000), 5);
        Assert.Equal(1.004f, FarWindows.Keep(0), 5);
    }
}
