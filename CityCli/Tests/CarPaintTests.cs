using CarPhysics;
using CityCelTest;
using Damage;
using Microsoft.Xna.Framework;
using Xunit;

namespace CityCli.Tests;

/// <summary>A car that the player has painted, in one color for its body and another for its roof.</summary>
public class CarPaintTests
{
    static readonly Palette Colors = Folder.Materials;
    static readonly BentCar Small = Read("cars/kei.txt");
    static readonly Coat Coat = new(Colors["blue"], Colors["wall_cream"]);
    static BentCar Read(string file)
    {
        CityFiles.FindRoot();
        var values = CarValues.Parse(File.ReadAllText(Path.Combine(CityFiles.Root, file)));
        return new(CityFiles.Model(values.Body), values, Colors);
    }

    static Color Plain(Color c) => new(c.R, c.G, c.B);
    static Color[] Of(string material) => Colors[material] is var (a, b, c) ? [Plain(a), Plain(b), Plain(c)] : [];
    static Hit Side => new(new(0, .72f, .6f), new(0, -1, 0), 22, 9);
    static Hit Roof => new(new(0, .6f, 1.4f), new(0, -.7f, -.7f), 20, 9);

    [Fact]
    public void A_dented_car_keeps_both_of_its_colors()
    {
        var car = new CarDamage(Small.Body);
        car.Take(Side);
        car.Take(Roof);
        Assert.Contains(Small.Draw(car).Corners, c => Of("red").Contains(Plain(c.Mid)));
        var corners = Small.Draw(car, Coat).Corners;
        Assert.DoesNotContain(corners, c => Of("red").Contains(Plain(c.Mid)));
        float[] High(string material) => corners.Where(c => Plain(c.Mid) == Of(material)[1]).Select(c => c.Position.Z).ToArray();
        Assert.True(High("blue").Max() < 1.15f, $"the body's color reaches {High("blue").Max()} m");
        Assert.True(High("wall_cream").Min() > .7f, $"the roof's color begins at {High("wall_cream").Min()} m");
    }

    [Fact]
    public void Dents_reach_the_paint_of_the_roof_as_well()
    {
        var b = Small.Body;
        var stuff = Enumerable.Range(0, b.Triangles).Where(t => b.Rest[b.Corners[t * 3]].Z > 1.5f).Select(t => b.StuffOf[t]).ToHashSet();
        Assert.Contains(Stuff.Paint, stuff);
        Assert.DoesNotContain(Stuff.Other, stuff);
    }

    [Fact]
    public void What_falls_off_a_painted_car_has_its_colors()
    {
        var car = new CarDamage(Small.Body);
        for (int h = 0; h < 16; h++)
        {
            var (sin, cos) = MathF.SinCos(h * 2.4f);
            car.Take(new(new(cos * 1.5f, sin * .72f, .5f), new(-cos, -sin, 0), 24, h % 2 == 0 ? .2f : 9));
        }
        HashSet<Color> Drawn(Coat? coat) => car.Off.Where(p => p < CarDamage.Cap).SelectMany(p => Small.Piece(null, car, coat, p).Model.Corners).Select(c => Plain(c.Mid)).ToHashSet();
        Assert.Contains(Of("red")[1], Drawn(null));
        Assert.DoesNotContain(Of("red")[1], Drawn(Coat));
        Assert.Contains(Of("blue")[1], Drawn(Coat));
    }

    /// <summary>Traffic has one color, given for the whole car.</summary>
    [Fact]
    public void Another_car_has_its_color_on_the_roof_too()
    {
        var copy = Copy.Turned(default, System.Numerics.Quaternion.Identity, 5);
        Assert.Equal((5f, 5f), (copy.Paint.X, copy.Paint.Y));
    }
}
