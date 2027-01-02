using CityCelTest;
using Microsoft.Xna.Framework;
using Xunit;

namespace CityCli.Tests;

public class OcclusionTests
{
    static CelModel Load(string name) => new(null, Path.Combine(Folder.Real, "Content", "Models", "City", name + ".mesh"), Folder.Materials);
    static Matrix View(Vector3 eye, Vector3 at) => Matrix.CreateLookAt(eye, at, Vector3.UnitZ) * Matrix.CreatePerspectiveFieldOfView(1, 16 / 9f, .3f, 5000);

    /// <summary>In reverse the mirror's low picture and the main one are drawn in each frame, and each made its lists anew: 190 KB of garbage a frame.</summary>
    [Fact]
    public void Two_pictures_of_different_heights_in_turn_need_no_new_memory()
    {
        var hidden = new Occlusion();
        var eye = new Vector3(0, -30, 2);
        Matrix main = View(eye, Vector3.Zero), mirror = Matrix.CreateLookAt(eye, Vector3.Zero, Vector3.UnitZ) * Matrix.CreatePerspectiveFieldOfView(.4f, 3.6f, .3f, 5000);
        hidden.Begin(main, eye, 16 / 9f);
        hidden.Begin(mirror, eye, 3.6f);
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int frame = 0; frame < 10; frame++)
        {
            hidden.Begin(mirror, eye, 3.6f);
            hidden.Begin(main, eye, 16 / 9f);
        }
        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    [Theory]
    [InlineData("office_120x10a")]
    [InlineData("zakkyo_56x5")]
    [InlineData("machiya_64")]
    public void Only_what_no_line_of_sight_reaches_is_hidden(string name)
    {
        var model = Load(name);
        var hidden = new Occlusion();
        var random = new Random(1);
        float size = model.Box.Max.Length();
        float Any(float far) => (random.NextSingle() * 2 - 1) * far;
        int found = 0;
        for (int look = 0; look < 60; look++)
        {
            float turn = random.NextSingle() * 6.28f;
            var building = new Copy(new Vector4(Any(5), Any(5), 0, turn), Vector4.Zero, 0);
            float around = random.NextSingle() * 6.28f, away = size * (1.2f + random.NextSingle() * 3);
            var eye = new Vector3(MathF.Cos(around) * away, MathF.Sin(around) * away, 1 + random.NextSingle() * size);
            var view = View(eye, new(Any(size / 2), Any(size / 2), size / 3));
            var picture = new BoundingFrustum(view);
            hidden.Begin(view, eye, 16 / 9f);
            hidden.Add(model.Walls, building);
            for (int n = 0; n < 100; n++)
            {
                var half = new Vector3(.2f + random.NextSingle() * 3);
                var place = new Vector3(Any(size * 2), Any(size * 2), random.NextSingle() * size);
                if (!hidden.Hides(new(-half, half), new Copy(new Vector4(place, 0), Vector4.Zero, 0))) continue;
                for (int k = 0; k < 8; k++)
                {
                    var corner = place + half * new Vector3((k & 1) * 2 - 1, (k & 2) - 1, (k & 4) / 2 - 1);
                    if (picture.Contains(corner) != ContainmentType.Contains) continue;
                    found++;
                    Assert.True(Blocked(model, building, eye, corner), $"{name}, view {look}, box {n}");
                }
            }
        }
        Assert.InRange(found, 1000, 48000);
    }

    /// <summary>Trees have sizes of their own. The top of a high one over a roof would be missing if the box were too small. The same steps as Grown and Stand in Cel.fx.</summary>
    [Theory]
    [InlineData("woods_1")]
    [InlineData("woods_2")]
    [InlineData("cedars")]
    public void The_box_around_a_tree_holds_it_at_every_size(string name)
    {
        var model = Load(name);
        var (east, north) = (.6f, -.5f);
        var batch = new Batch(model, [new Copy(default, Copy.Leaning(east, north))], true, part: true, trees: true);
        foreach (int size in Enumerable.Range(1, 15))
            foreach (float turn in new[] { 0, 1f, 2.5f, 4 })
            {
                var copy = new Copy(new Vector4(0, 0, 0, turn), Copy.Leaning(east, north, size * 0x11111));
                var (middle, half) = batch.Around(copy);
                float high = .4f + .27f * ((size - 1) / 3), wide = (.45f + .6f * high) * (.9f + .16f * ((size - 1) % 3)), c = MathF.Cos(turn), s = MathF.Sin(turn);
                for (int i = 0; i < model.Corners.Length; i++)
                {
                    var p = model.Corners[i].Position;
                    Vector2 trunk = new(model.Middles[i].X, model.Middles[i].Y), at = trunk + (new Vector2(p.X, p.Y) - trunk) * wide;
                    float up = p.Z * (p.Z > 0 ? high : 1) + (trunk.X * c - trunk.Y * s) * east + (trunk.X * s + trunk.Y * c) * north;
                    var off = new Vector3(at.X * c - at.Y * s, at.X * s + at.Y * c, up) - middle;
                    Assert.True(MathF.Abs(off.X) <= half.X && MathF.Abs(off.Y) <= half.Y && MathF.Abs(off.Z) <= half.Z, $"{name} size {size}: {off} of {half}");
                }
            }
    }

    /// <summary>Does the line from the eye to a point go through a face of the model?</summary>
    static bool Blocked(CelModel model, in Copy copy, Vector3 eye, Vector3 to)
    {
        var turn = copy.Turn;
        turn.Translation = new(copy.Place.X, copy.Place.Y, copy.Place.Z);
        var back = Matrix.Invert(turn);
        Vector3 a = Vector3.Transform(eye, back), way = Vector3.Transform(to, back) - a;
        for (int t = 0; t < model.Triangles; t++)
        {
            Vector3 p = model.Corners[model.Corner(t)].Position, e = model.Corners[model.Corner(t, 1)].Position - p, f = model.Corners[model.Corner(t, 2)].Position - p;
            var h = Vector3.Cross(way, f);
            float det = Vector3.Dot(e, h);
            if (MathF.Abs(det) < 1e-9f) continue;
            var s = a - p;
            float u = Vector3.Dot(s, h) / det;
            var q = Vector3.Cross(s, e);
            float v = Vector3.Dot(way, q) / det, along = Vector3.Dot(f, q) / det;
            if (u >= -1e-4f && v >= -1e-4f && u + v <= 1.0002f && along > 0 && along < 1) return true;
        }
        return false;
    }
}
