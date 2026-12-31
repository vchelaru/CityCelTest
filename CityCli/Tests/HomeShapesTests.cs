using CityCelTest;
using Microsoft.Xna.Framework;
using Xunit;

namespace CityCli.Tests;

/// <summary>The models of homes that are made from others when the game starts.</summary>
public class HomeShapesTests
{
    static MeshFile Load(string name) { CityFiles.FindRoot(); return new(CityFiles.Model(name), new Palette(CityFiles.Materials)); }

    [Theory, InlineData("74"), InlineData("86")]
    public void A_home_is_a_house_without_its_wall(string size)
    {
        var (house, home) = (Load("house_" + size), Load("home_" + size));
        Assert.True(house.Box.Min.Y < -2.5f);
        Assert.InRange(home.Box.Min.Y, -1.3f, -1);
        Assert.Equal(house.Box.Max.Z, home.Box.Max.Z);
        Assert.DoesNotContain(home.Edges, e => e.A.Y < -1.3f);
        Assert.DoesNotContain(home.Index, i => home.Materials[home.Of[i]] == "block");
    }

    [Fact]
    public void A_narrow_home_has_a_window_where_the_shutter_was()
    {
        bool Shutter(MeshFile f) => f.Index.Any(i => f.Materials[f.Of[i]] == "block");
        bool Window(MeshFile f) => f.Index.Any(i => f.Materials[f.Of[i]] == "glassdark" && f.Corners[i].Position is { Y: < 0, Z: < 2.6f, X: > -2 and < 1 });
        var (town, row) = (Load("townhouse"), Load("rowhome"));
        Assert.True(Shutter(town) && !Window(town));
        Assert.True(!Shutter(row) && Window(row));
        Assert.Equal(town.Box.Max, row.Box.Max);
    }

    [Theory, InlineData("edge_wall"), InlineData("edge_hedge"), InlineData("edge_fence"), InlineData("edge_plaster")]
    public void A_meter_of_an_edge_ends_where_the_next_begins_and_looks_out_of_itself(string name)
    {
        var f = Load(name);
        Assert.Equal((-.5f, .5f), (f.Box.Min.X, f.Box.Max.X));
        for (int i = 0; i < f.Index.Length; i += 3)
        {
            var (a, b, c) = (f.Corners[f.Index[i]], f.Corners[f.Index[i + 1]], f.Corners[f.Index[i + 2]]);
            var n = Vector3.Cross(b.Position - a.Position, c.Position - a.Position);
            if (n.LengthSquared() < 1e-9f) continue;
            var told = a.Normal.ToVector4();
            Assert.True(Vector3.Dot(n, new(told.X, told.Y, told.Z)) > 0);
        }
    }
}
