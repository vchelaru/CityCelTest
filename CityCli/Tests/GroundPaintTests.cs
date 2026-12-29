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

    /// <summary>A beach: its sand is painted and knows how far the water is, and water and rock are left as they are.</summary>
    [Fact]
    public void Grass_and_sand_are_marked_and_water_and_rock_are_not()
    {
        CityFiles.FindRoot();
        var region = CityFiles.Read(CityFiles.CityTexts(), new Playground(Playground.InCity), new Countryside(Countryside.InCity));
        var tiles = new LandTiles(region);
        var palette = new Palette(Path.Combine(Folder.Real, "Content", "Models", "City", "palette.txt"));
        var city = new CityMesh(region, palette);
        var corners = Enumerable.Range(0, tiles.Count).Where(i => tiles.At(i).Contains(4380, -2700) || tiles.At(i).Contains(4200, -2700))
            .SelectMany(i => city.Tile(null, tiles[i])).Where(m => m != null).SelectMany(m => m!.Corners).ToArray();
        SolidVertex[] Of(string color) => corners.Where(c => c.Mid.PackedValue << 8 == palette[color].Mid.PackedValue << 8).ToArray();
        Assert.NotEmpty(Of("water"));
        Assert.DoesNotContain(Of("water"), c => GroundPaint.Is(c.Mid));
        Assert.DoesNotContain(corners, c => GroundPaint.Is(c.Mid) && c.Mid.PackedValue << 8 == palette["rock"].Mid.PackedValue << 8);
        var sand = Of("sand");
        Assert.NotEmpty(sand);
        Assert.All(sand, c => Assert.True(GroundPaint.Is(c.Mid)));
        var shore = sand.Select(c => c.Normal.ToVector4().W * GroundPaint.Shore).ToArray();
        Assert.True(shore.Min() < 2 && shore.Max() > 20, $"{shore.Min()} to {shore.Max()} m");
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
