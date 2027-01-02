using System.Numerics;
using CityCelTest;
using CityGen;
using Stories;
using Xunit;

public class SpotMeshTests
{
    static readonly World World = new(RegionTests.Region);
    static readonly Plan Hub = RegionTests.Region.Plan.Hubs.Find(h => h.Name == "Tenjin")!;
    static readonly Vector2 Tenjin = new((float)Hub.X, (float)Hub.Y);
    static readonly float Rise = (float)Hub.Rise;

    static SpotMesh Make(Vector2 at, float radius, bool deck = false)
    {
        var mesh = new SpotMesh(World, StoryBook.Parse([("t", $"talk t\nA: Hi\nspot s\nplace x\nradius {radius}\nstarts t{(deck ? "\ndeck" : "")}")], _ => at).Spots[0], radius);          // as it says: how it fits a road is in SpotFitTests
        foreach (bool _ in mesh.Steps()) { }
        return mesh;
    }

    /// <summary>The squares on the ground, by their lowest and highest corners in x and y.</summary>
    static Vector4[][] Squares(SpotMesh mesh) => mesh.Vertices.Chunk(4).Where(q => q[0].W < 0).ToArray();

    static float Height(Vector4[] q, Vector2 p)
    {
        float u = (p.X - q[0].X) / (q[2].X - q[0].X), v = (p.Y - q[0].Y) / (q[2].Y - q[0].Y);
        return u > v ? q[0].Z + (q[1].Z - q[0].Z) * u + (q[2].Z - q[1].Z) * v : q[0].Z + (q[2].Z - q[3].Z) * u + (q[3].Z - q[0].Z) * v;      // its two triangles
    }

    /// <summary>x, y from the middle of Tenjin, radius, about how high it is there, and the least that the ground rises and falls in the circle.</summary>
    [Theory]
    [InlineData(-180, -165, 6, 1.6, .3, true)]           // up the deck of Kosoku
    [InlineData(150, -90, 6, 10.2, 0, true)]             // on the bridge
    [InlineData(150, -90, 6, 1, 0, false)]               // on the road below it
    [InlineData(0, -50, 14, 5.7, 1.5, false)]            // on the avenue, up the hill, with sidewalks
    [InlineData(-120, -185, 12, 1, .5, false)]           // a crossing at the foot of a hill
    [InlineData(-240, 190, 20, 12, 2, false)]
    public void It_lies_on_the_ground_everywhere(float x, float y, float radius, float height, float rises, bool deck)
    {
        var at = Tenjin + new Vector2(x, y);
        var mesh = Make(at, radius, deck);
        var squares = Squares(mesh);
        var around = (World)World.From(at);
        Assert.Equal(height + Rise, mesh.Floor(Vector2.Zero)!.Value, .8f);
        var heights = squares.SelectMany(q => q).Select(v => v.Z).ToArray();
        Assert.True(heights.Max() - heights.Min() >= rises, $"{heights.Min()} to {heights.Max()}");
        int covered = 0, all = 0;
        for (float px = -radius; px <= radius; px += .173f)
            for (float py = -radius; py <= radius; py += .173f)
            {
                var p = new Vector2(px, py);
                if (p.Length() > radius) continue;
                all++;
                if (squares.FirstOrDefault(q => px >= q[0].X && px <= q[2].X && py >= q[0].Y && py <= q[2].Y) is not { } on) continue;
                covered++;
                float z = Height(on, p), ground = around.GroundAt(p, z + .3f).Height;
                // right at a curb it stands upright
                float[] near = new Vector2[] { new(.05f, 0), new(-.05f, 0), new(0, .05f), new(0, -.05f) }.Select(d => around.GroundAt(p + d, z + .3f).Height).ToArray();
                if (near.Max() - near.Min() > .05f) continue;
                Assert.True(MathF.Abs(z - ground) < .03f, $"{z - ground:0.000} m above the ground at {p}");
            }
        Assert.True(covered > all * (deck ? .5f : .97f), $"{covered} of {all}");
    }

    [Fact]
    public void The_rim_stands_on_it_at_the_radius()
    {
        var mesh = Make(Tenjin + new Vector2(0, -50), 14);
        var rim = mesh.Vertices.Where(v => v.W >= 0).ToArray();
        Assert.True(rim.Length > 300);
        Assert.All(rim, v => Assert.Equal(14, new Vector2(v.X, v.Y).Length(), .01f));
        Assert.All(rim, v => Assert.Equal(mesh.Floor(new(v.X, v.Y))!.Value + v.W * SpotMesh.Rise, v.Z, .001f));
    }

    [Fact]
    public void It_ends_where_a_deck_ends_and_at_water()
    {
        Assert.All(Squares(Make(Tenjin + new Vector2(150, -90), 12, true)).SelectMany(q => q), v => Assert.InRange(v.Z - Rise, 8, 12));
        var canal = Make(Tenjin + new Vector2(0, -235), 12);
        Assert.DoesNotContain(Squares(canal), q => MathF.Abs(q[0].X) > 11 && MathF.Abs(q[0].Y) < 3);
        Assert.Contains(Squares(canal), q => MathF.Abs(q[0].X) < 1 && MathF.Abs(q[0].Y) < 3);
    }
}
