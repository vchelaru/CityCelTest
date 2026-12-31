using CityCelTest;
using CityGen;
using Microsoft.Xna.Framework;
using Xunit;

namespace CityCli.Tests;

public class DrawTests
{
    [Fact]
    public void The_ground_of_the_countryside_takes_few_draws_and_no_tile_in_view_is_missing()
    {
        var country = new Countryside(default);
        var region = new Region { Plan = new(), Land = new Layout { Bounds = new(0, 0, 1, 1) } };
        var city = new CityMesh(region, Folder.Materials);
        var ground = new Batch(city.Country(null, country).First(m => m != null)!, new[] { Vector4.Zero }, false);
        var projection = Matrix.CreatePerspectiveFieldOfView(.75f, 16 / 9f, CelRenderer.Near, 8000);
        int most = 0;
        foreach (var from in country.Tracks[0].Points.Where((_, i) => i % 40 == 0))
            for (int way = 0; way < 360; way += 30)
            {
                var eye = new Vector3(from.X, from.Y, country.Height(from) + 2);
                var ahead = Vector3.TransformNormal(Vector3.UnitX, Matrix.CreateRotationZ(MathHelper.ToRadians(way)));
                var view = new BoundingFrustum(Matrix.CreateLookAt(eye, eye + ahead, Vector3.UnitZ) * projection);
                ground.FindRuns(view, eye, Vector3.Zero, 900, 2.5f);
                most = Math.Max(most, ground.Runs.Count);
                foreach (var s in ground.Model.Sections.Where(s => view.Contains(new BoundingSphere(s.Center, s.Radius)) != ContainmentType.Disjoint))
                    Assert.Single(ground.Runs, r => r.First <= s.First && s.First + s.Count <= r.First + r.Count);
            }
        Assert.InRange(most, 5, 25);                                // 245 when every tile is a draw
    }

    /// <summary>Tiles in view that don't follow each other were a draw each, 27 of 392 at Yatsuda north. A hidden tile has finer ground on it, which the rough one would cut through.</summary>
    [Fact]
    public void Runs_of_tiles_are_joined_over_small_gaps_but_never_over_a_hidden_tile()
    {
        var country = new Countryside(default);
        var region = new Region { Plan = new(), Land = new Layout { Bounds = new(0, 0, 1, 1) } };
        var city = new CityMesh(region, Folder.Materials);
        var ground = new Batch(city.Country(null, country).First(m => m != null)!, new[] { Vector4.Zero }, false);
        var sections = ground.Model.Sections;
        var projection = Matrix.CreatePerspectiveFieldOfView(.75f, 16 / 9f, CelRenderer.Near, 8000);
        var from = country.Tracks[0].Points[0];
        var eye = new Vector3(from.X, from.Y, country.Height(from) + 2);
        int most = 0;
        for (int way = 0; way < 360; way += 30)
        {
            var ahead = Vector3.TransformNormal(Vector3.UnitX, Matrix.CreateRotationZ(MathHelper.ToRadians(way)));
            var view = new BoundingFrustum(Matrix.CreateLookAt(eye, eye + ahead, Vector3.UnitZ) * projection);
            ground.Hidden = null;
            ground.FindRuns(view, eye, Vector3.Zero, 900, 2.5f);
            int open = ground.Runs.Count;
            most = Math.Max(most, open);
            Assert.All(ground.Runs, r => Assert.True(r.First >= 0 && r.First + r.Count <= ground.Model.Triangles));
            // every tile inside a run, drawn or passed over
            ground.Hidden = Array.ConvertAll(sections, s => ground.Runs.Any(r => r.First < s.First && s.First + s.Count < r.First + r.Count));
            int inside = ground.Hidden.Count(h => h);
            ground.FindRuns(view, eye, Vector3.Zero, 900, 2.5f);
            for (int i = 0; i < sections.Length; i++)
                if (ground.Hidden[i]) Assert.DoesNotContain(ground.Runs, r => r.First < sections[i].First + sections[i].Count && sections[i].First < r.First + r.Count);
            Assert.True(inside == 0 || ground.Runs.Count > open);
        }
        Assert.InRange(most, 1, 10);                                // 7, and 20 without joining
    }

    [Fact]
    public void Everything_that_lets_the_glass_show_through_comes_after_the_solids()
    {
        // solids are drawn without blending, so a reflection among them would be a white bar
        var car = new CelModel(null, Path.Combine(Folder.Real, "Content", "Models", "City", "carbody.mesh"), Folder.Materials);
        Assert.InRange(car.Reflections, 1, car.Triangles - 1);
        Assert.Equal(car.Reflections, car.TrianglesFrom(0));
        Assert.Equal(car.Triangles - car.Reflections, car.ReflectionsFrom(0));
        for (int t = 0; t < car.Triangles; t++) Assert.Equal(t >= car.Reflections, car.Corners[car.Corner(t)].Shade is { R: 255, G: 255, B: 255 });
    }
}
