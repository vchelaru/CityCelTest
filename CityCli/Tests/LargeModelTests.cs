using CityCelTest;
using CityGen;
using Microsoft.Xna.Framework;
using Xunit;

namespace CityCli.Tests;

/// <summary>A model as large as the ground of a town is passed over in large pieces. The answers are those of looking at each triangle.</summary>
public class LargeModelTests
{
    static CelModel Ground(Countryside country) =>
        new CityMesh(new Region { Plan = new(), Land = new Layout { Bounds = new(0, 0, 1, 1) } }, new Palette(Path.Combine(Folder.Real, "Content", "Models", "City", "palette.txt"))).Country(null, country).First(m => m != null)!;

    [Fact]
    public void Shade_and_the_closest_surface_are_the_same_as_from_every_triangle()
    {
        var country = new Countryside(default);
        var ground = Ground(country);
        Assert.True(ground.Triangles > 20000, $"{ground.Triangles} triangles are not many");
        var random = new Random(1);
        var points = country.Tracks[0].Points;
        var lens = Matrix.CreatePerspectiveFieldOfView(.75f, 16 / 9f, CelRenderer.Near, 8000);
        int blocked = 0, close = 0;
        for (int n = 0; n < 120; n++)
        {
            var p = points[random.Next(points.Length)];
            var copy = new Copy(new Vector4(n % 7, n % 5, 0, 0));
            var eye = new Vector3(p.X + n % 7, p.Y + n % 5, country.Height(p) + random.NextSingle() * 6 - 1);
            var way = Vector3.Normalize(new(random.NextSingle() * 2 - 1, random.NextSingle() * 2 - 1, random.NextSingle() * .4f - .2f));
            bool all = ground.Hit(copy, eye, way) < float.PositiveInfinity;
            Assert.Equal(all, ground.Blocks(copy, eye, way));
            if (all) blocked++;
            var view = Matrix.CreateLookAt(eye, eye + way, Vector3.UnitZ) * lens;
            float nearest = OldCulling.Closest(ground, copy, eye, view, 4);
            Assert.Equal(nearest, ground.Closest(copy, eye, view, 4));
            if (nearest < 4) close++;
        }
        Assert.InRange(blocked, 20, 100);
        Assert.InRange(close, 20, 119);
    }
}
