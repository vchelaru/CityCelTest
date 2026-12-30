using CityCelTest;
using Microsoft.Xna.Framework;
using Xunit;

namespace CityCli.Tests;

public class FarMapsTests
{
    static readonly Batch[] City = [];
    static FarMaps.World World(double hour = 14, int shade = 1) => new(CelRenderer.LightSpace(Daylight.SunPath.Light(hour)), default, City, shade, false);

    /// <summary>The eye and the four far corners.</summary>
    static Vector3[] View(Vector3 eye, float turn, float up = 0)
    {
        var ahead = new Vector3(MathF.Cos(turn) * MathF.Cos(up), MathF.Sin(turn) * MathF.Cos(up), MathF.Sin(up));
        var ends = new Vector3[8];
        new BoundingFrustum(Matrix.CreateLookAt(eye, eye + ahead, Vector3.UnitZ) * Matrix.CreatePerspectiveFieldOfView(.75f, 16 / 9f, .3f, 20000)).GetCorners(ends);
        ends[3] = eye;
        return ends[3..];
    }

    static string Drawn(FarMaps maps, FarMaps.World world, Vector3[] view, float near = 0)
    {
        Vector4[] cascades = [default, new(near, 0, 1 / 70f, .03f), new(near, 1, 1 / 217f, .1f), new(near, 2, 1 / 702f, .3f)];
        var old = new bool[4];
        maps.Choose(world, view, cascades, old);
        Assert.False(old[0] || old[1]);
        return (old[2] ? "" : "2") + (old[3] ? "" : "3");
    }

    [Fact]
    public void Each_frame_draws_one_far_map_and_both_after_a_change()
    {
        var maps = new FarMaps();
        var eye = new Vector3(0, 0, 2);
        Assert.Equal("23", Drawn(maps, World(), View(eye, 0)));
        var turns = Enumerable.Range(1, 6).Select(i => Drawn(maps, World(), View(eye + new Vector3(i, 0, 0), i * .01f), i)).ToArray();
        Assert.All(turns, t => Assert.Single(t));
        Assert.All(turns.Zip(turns.Skip(1)), t => Assert.NotEqual(t.First, t.Second));
        Assert.Equal("23", Drawn(maps, World(), View(eye + new Vector3(500, 0, 0), .06f), 500));      // a jump
        Assert.Equal("23", Drawn(maps, World(), View(eye + new Vector3(500, 0, 0), 1), 500));         // a fast turn
        Assert.Equal("23", Drawn(maps, World(17), View(eye + new Vector3(500, 0, 0), 1), 500));       // the sun
        Assert.Equal("23", Drawn(maps, World(17, 2), View(eye + new Vector3(500, 0, 0), 1), 500));    // the shade of hills
        Assert.Equal("23", Drawn(maps, World(17, 2) with { Batches = new Batch[1] }, View(eye + new Vector3(500, 0, 0), 1), 500));       // the city around
    }

    /// <summary>A map that was drawn a frame ago has everything that this frame needs of it.</summary>
    [Fact]
    public void A_kept_map_holds_what_throws_a_shadow_into_the_picture()
    {
        var random = new Random(3);
        float Any(float far) => (random.NextSingle() * 2 - 1) * far;
        int kept = 0, casters = 0, extra = 0, narrow = 0;
        for (int look = 0; look < 400; look++)
        {
            var eye = new Vector3(Any(200), Any(200), 1 + random.NextSingle() * 30);
            float turn = Any(3), up = Any(.2f);
            Vector3[] was = View(eye, turn, up), now = View(eye + new Vector3(Any(2), Any(2), Any(.5f)), turn + Any(.05f), up + Any(.02f)), wide = new Vector3[5];
            FarMaps.Widen(was, wide);
            Assert.True(FarMaps.Holds(wide, was));
            if (!FarMaps.Holds(wide, now)) continue;
            kept++;
            var light = CelRenderer.LightSpace(Vector3.Normalize(new Vector3(Any(1), Any(1), .1f + random.NextSingle())));
            List<Vector4> wideSides = [], sides = [], before = [];
            CelRenderer.Outline(wide, light, wideSides);
            CelRenderer.Outline(now, light, sides);
            CelRenderer.Outline(was, light, before);
            Vector4 Square(float width, float ahead) { var at = Vector3.Transform(eye + (was[1] + was[3] - 2 * eye) / 40000 * ahead, light); return new(at.X, at.Y, 1 / width, width / 2048); }
            Vector4[] drawn = [Square(15, 5), Square(70, 25), Square(217, 80), Square(702, 260)], read = [.. drawn];
            read[1] += new Vector4(Any(FarMaps.Moves), Any(FarMaps.Moves), 0, 0);
            for (int n = 0; n < 300; n++)
            {
                float far = MathF.Pow(random.NextSingle(), 2) * 600, radius = .3f + random.NextSingle() * 15;
                var ball = Vector3.Transform(eye + new Vector3(Any(far), Any(far), Any(far * .3f)), light);
                for (int c = 2; c < 4; c++)
                {
                    // map 3 leaves out what is inside of map 1, map 2 too
                    bool needs = CelRenderer.Casts(ball, radius, read, c, sides), has = CelRenderer.Casts(ball, radius, drawn, c, wideSides, FarMaps.Moves);
                    if (needs) { casters++; Assert.True(has, $"look {look}, ball {n}, map {c}"); if (!CelRenderer.Casts(ball, radius, drawn, c, before)) narrow++; }
                    else if (has) extra++;
                }
            }
        }
        Assert.True(kept > 100 && casters > 20000 && narrow > 20 && extra < casters / 2, $"{kept} kept, {casters} casters, {narrow} only in the wider view, {extra} more than needed");
    }

    /// <summary>Emptying one map once emptied all of them, and the kept one had no shadows.</summary>
    [Fact]
    public void Shadows_far_away_are_the_same_whether_the_far_maps_take_turns_or_not()
    {
        using var f = new Folder(Folder.Plan[..Folder.Plan.IndexOf("hub Beta")]);
        var (text, code) = f.Draw("far-turns");
        Assert.True(code == 0, text);
        var shots = text.Split('\n').Select(l => l.Split(' ').Select(int.Parse).ToArray()).ToArray();
        Assert.All(shots, s => Assert.True(s[0] < 20, text));
        Assert.Contains(shots, s => s[1] < s[2] * .95);
    }
}
