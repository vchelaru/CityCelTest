using CityCelTest;
using CityGen;
using Microsoft.Xna.Framework;
using Xunit;
using Flat = System.Numerics.Vector2;

namespace CityCli.Tests;

public class LargeWorldTests
{
    [Fact]
    public void The_camera_finds_every_building_in_its_way()
    {
        using var f = new Folder();
        City.Open();
        var region = City.Build();
        var world = new World(region);
        var walls = region.All.SelectMany(l => l.Pieces).Where(p => Catalog.IsBuilding(p.Name)).Select(p => p.ToWorld(Catalog.Walls(p.Name))).ToArray();
        var random = new Random(1);
        int stopped = 0;
        for (int n = 0; n < 2000; n++)
        {
            var by = walls[random.Next(walls.Length)];
            var a = new Flat((float)by.X0 + random.Next(-30, 30), (float)by.Y0 + random.Next(-30, 30));
            var b = a + new Flat(random.Next(-90, 90), random.Next(-90, 90));
            float sight = world.Sight(a, b, .45f), all = walls.Min(w => Until(a, b, w.Grow(.45)));
            Assert.True(MathF.Abs(sight - all) < .001f, $"line {n}: {sight}, and {all} with every building");
            if (sight is > 0 and < 1) stopped++;
        }
        Assert.InRange(stopped, 500, 2000);
    }

    /// <summary>The share of the way from a to b that is outside a building.</summary>
    static float Until(Flat a, Flat b, Rect r)
    {
        double from = 0, to = 1;
        foreach (var (p, v, low, high) in new[] { (a.X, b.X - a.X, r.X0, r.X1), (a.Y, b.Y - a.Y, r.Y0, r.Y1) })
        {
            if (v == 0) { if (p <= low || p >= high) return 1; continue; }
            double s = (low - p) / v, t = (high - p) / v;
            (from, to) = (Math.Max(from, Math.Min(s, t)), Math.Min(to, Math.Max(s, t)));
        }
        return from < to ? (float)from : 1;
    }

    [Fact]
    public void A_square_that_is_passed_over_holds_nothing_outside_its_ball()
    {
        var random = new Random(1);
        var model = new CelModel(null, Path.Combine(Folder.Real, "Content", "Models", "City", "zakkyo_56x5.mesh"));
        var batch = new Batch(model, Enumerable.Range(0, 3000).Select(_ => new Vector4(random.Next(-3000, 3000), random.Next(-3000, 3000), random.Next(50), random.NextSingle() * 6)).ToArray(), true);
        Assert.InRange(batch.Blocks.Length, 40, 81);
        Holds(batch);
    }

    static void Holds(Batch batch)
    {
        int next = 0;
        foreach (var block in batch.Blocks)
        {
            Assert.Equal(next, block.Start);
            next += block.Count;
            foreach (var group in batch.Groups[block.Start..next])
                for (int i = group.Start; i < group.Start + group.Count; i++)
                    Assert.True(Vector3.Distance(batch.Centers[i], block.Center) + batch.Radius <= block.Radius + .01f);
        }
        Assert.Equal(batch.Groups.Length, next);
        Assert.Equal(batch.Places.Length, batch.Groups.Sum(g => g.Count));
    }

    [Fact]
    public void A_batch_made_from_those_of_two_areas_has_all_their_copies_where_they_were()
    {
        var random = new Random(2);
        var model = new CelModel(null, Path.Combine(Folder.Real, "Content", "Models", "City", "zakkyo_56x5.mesh"));
        Batch Part(Flat from, int count) => new(model, Enumerable.Range(0, count).Select(_ => new Copy(new Vector4(random.Next(-900, 900), random.Next(-900, 900), 0, random.NextSingle() * 6))).ToArray(), true, part: true) { From = from };
        Batch near = Part(new(4096, 0), 300), far = Part(new(12288, -8192), 5), all = new(new[] { near, far }, near.From);
        Holds(all);
        Assert.Equal(305, all.Places.Length);
        Assert.Equal(near.Places.Concat(far.Places.Select(c => c.By(new(8192, -8192, 0)))), all.Places);
    }
}
