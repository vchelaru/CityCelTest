using CityCelTest;
using CityGen;
using Microsoft.Xna.Framework;
using Xunit;
using Flat = System.Numerics.Vector2;

namespace CityCli.Tests;

public class GroundPaintTests
{
    /// <summary>The shaders count from a point near the car, which moves on as one drives. The patches stay where they are, also 200 km from 0,0.</summary>
    [Fact]
    public void Patches_stay_in_place_when_the_origin_moves()
    {
        foreach (var from in new Flat[] { default, new(200000, -150000) })
            for (int use = 0; use < 4; use++)
            {
                (float U, float V) At(Flat origin)
                {
                    var a = GroundPaint.At(use, origin);
                    var p = from + new Flat(300, 200) - origin;
                    return (p.X * a.X + p.Y * a.Y + a.Z, p.Y * a.X - p.X * a.Y + a.W);
                }
                var (one, two) = (At(from), At(from + new Flat(512, -256)));
                foreach (float d in new[] { one.U - two.U, one.V - two.V }) Assert.True(Math.Abs(d - MathF.Round(d)) < 1e-4, $"use {use} at {from}: {d}");
            }
    }

    /// <summary>The water moves on slowly forever: also after hours nothing on it jumps, when a picture begins again or the point that the shaders count from moves on.</summary>
    [Fact]
    public void Water_never_jumps()
    {
        static float Apart(float a, float b, float turn) => Math.Abs(MathF.IEEERemainder(a - b, turn));
        for (double time = 0; time < 9000; time += 1 / 3.0)
        {
            var (a, b) = (GroundPaint.Tides(time), GroundPaint.Tides(time + .02));
            Assert.True(Apart(a.X, b.X, 1) < 1e-3 && new[] { a.Y - b.Y, a.Z - b.Z, a.W - b.W }.All(d => Apart(d, 0, MathF.Tau) < .03), $"at {time} s: {a}, {b}");
            for (int use = 0; use < 3; use++)
            {
                var (c, d) = (GroundPaint.Moved(use, new(5000, 3000), time), GroundPaint.Moved(use, new(5000, 3000), time + .02));
                Assert.True(Apart(c.Z, d.Z, 1) < 1e-3 && Apart(c.W, d.W, 1) < 1e-3, $"use {use} at {time} s: {c}, {d}");
            }
        }
        // as OnWater in Cel.fx
        float[] slim = [1.9f, 1.4f, 1.6f];
        foreach (var from in new Flat[] { default, new(200000, -150000) })
            for (int use = 0; use < 3; use++)
            {
                (float U, float V) At(Flat origin)
                {
                    var a = GroundPaint.Moved(use, origin, 1234.5);
                    var p = from + new Flat(300, 200) - origin;
                    return (p.X * a.X + p.Y * a.Y + a.Z, (p.Y * a.X - p.X * a.Y) * slim[use] + a.W);
                }
                var (one, two) = (At(from), At(from + new Flat(512, -256)));
                Assert.True(Apart(one.U, two.U, 1) < 1e-4 && Apart(one.V, two.V, 1) < 1e-4, $"use {use} at {from}: {one}, {two}");
            }
    }

    /// <summary>A beach: its sand and its water are painted and know how far the shore is, and rock is left as it is.</summary>
    [Fact]
    public void Grass_sand_and_water_are_marked_and_rock_is_not()
    {
        CityFiles.FindRoot();
        var region = CityFiles.Read(CityFiles.CityTexts(), new Playground(Playground.InCity), new Countryside(Countryside.InCity));
        var tiles = new LandTiles(region);
        var palette = Folder.Materials;
        var city = new CityMesh(region, palette);
        var corners = Enumerable.Range(0, tiles.Count).Where(i => tiles.At(i).Contains(4380, -2700) || tiles.At(i).Contains(4200, -2700))
            .SelectMany(i => city.Tile(null, tiles[i])).Where(m => m != null).SelectMany(m => m!.Corners).ToArray();
        SolidVertex[] Of(string color) => corners.Where(c => c.Mid.PackedValue << 8 == palette[color].Mid.PackedValue << 8).ToArray();
        var water = Of("water");
        Assert.NotEmpty(water);
        Assert.All(water, c => Assert.True(GroundPaint.Is(c.Mid) && c.Normal.ToVector4().W <= 0));
        Assert.Contains(water, c => c.Normal.ToVector4().W == 0);
        Assert.Contains(water, c => c.Normal.ToVector4().W < -.9f);
        // rain falls on the surface of the lake beside it
        var (lake, (x, y)) = (region.Plan.Land!.Land.Lakes[0], (4060, -2400));
        var at = Enumerable.Range(0, tiles.Count).Select(i => tiles[i]).First(t => t.Land.Contains(x, y));
        Assert.Equal(lake.Z, at.WaterAt(x, y)!.Value.Height, .001);
        Assert.DoesNotContain(corners, c => GroundPaint.Is(c.Mid) && c.Mid.PackedValue << 8 == palette["rock"].Mid.PackedValue << 8);
        var sand = Of("sand");
        Assert.NotEmpty(sand);
        Assert.All(sand, c => Assert.True(GroundPaint.Is(c.Mid)));
        var shore = sand.Select(c => c.Normal.ToVector4().W * GroundPaint.Shore).ToArray();
        Assert.True(shore.Min() < 2 && shore.Max() > 20, $"{shore.Min()} to {shore.Max()} m");
    }

    /// <summary>What is painted on a river goes down it, from its first point to its last, without a corner of one triangle being in another repeat of the picture. Where it ends it has come to rest.</summary>
    [Fact]
    public void Rivers_flow_down_to_their_end()
    {
        CityFiles.FindRoot();
        var region = CityFiles.Read(CityFiles.CityTexts(), new Playground(Playground.InCity), new Countryside(Countryside.InCity));
        var land = region.Plan.Land!.Land;
        for (int s = 0; s < land.Streams.Count; s++)
        {
            var points = land.Streams[s].Points;
            double before = -1;
            for (int i = 1; i < points.Length - 1; i += 5)
            {
                var (along, left, flows) = land.Flow(s, points[i].At.X, points[i].At.Y);
                Assert.True(along > before && Math.Abs(left) < 1 && flows is >= 0 and <= 1, $"{land.Streams[s].Name} at {points[i].At}: {along} after {before}, {left}, {flows}");
                before = along;
            }
            Assert.Equal(0, land.Flow(s, points[^1].At.X, points[^1].At.Y).Flows);
        }
        Assert.Contains(land.Streams.Select((s, i) => land.Flow(i, s.Points[s.Points.Length / 2].At.X, s.Points[s.Points.Length / 2].At.Y)), f => f.Flows == 1);
        // one repeat is half of what the number can hold, so that a triangle over its end fits
        var tiles = new LandTiles(region);
        var city = new CityMesh(region, Folder.Materials);
        var river = Enumerable.Range(0, tiles.Count).Where(i => tiles.At(i).Contains(740, 1450)).SelectMany(i => city.Tile(null, tiles[i])).Where(m => m != null).SelectMany(m => m!.Corners)
            .Where(c => GroundPaint.Is(c.Mid) && c.Normal.ToVector4() is { W: < 0, Z: > .9f }).Select(c => c.Normal.ToVector4().X).ToArray();
        Assert.True(river.Length > 100 && river.Min() > -.1f && river.Max() < .6f, $"{river.Length}: {river.Min()} to {river.Max()}");
    }
}

[Collection("pictures")]
public class GroundPaintPictureTests
{
    /// <summary>The user drove past long stretches of grass in one flat color.</summary>
    [Fact]
    public void Open_grass_has_patches_by_day_and_at_dusk()
    {
        using var f = new Folder(Folder.Plan[..Folder.Plan.IndexOf("hub Beta")], here: false);
        var (text, code) = f.Draw("ground");
        Assert.True(code == 0, text);
        // how many colors cover 3% of the picture or more
        Assert.All(text.Split(' ').Select(int.Parse), n => Assert.True(n >= 3, text));
    }
}
