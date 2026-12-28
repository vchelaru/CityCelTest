using CityCelTest;
using Microsoft.Xna.Framework;
using Xunit;

namespace CityCli.Tests;

public class OcclusionTests
{
    static CelModel Load(string name) => new(null, Path.Combine(Folder.Real, "Content", "Models", "City", name + ".mesh"));
    static Matrix View(Vector3 eye, Vector3 at) => Matrix.CreateLookAt(eye, at, Vector3.UnitZ) * Matrix.CreatePerspectiveFieldOfView(1, 16 / 9f, .3f, 5000);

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
