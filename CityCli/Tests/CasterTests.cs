using CityCelTest;
using Microsoft.Xna.Framework;
using Xunit;

namespace CityCli.Tests;

public class CasterTests
{
    [Fact]
    public void What_stands_between_the_sun_and_a_point_in_view_is_in_the_cascade_of_that_point()
    {
        var random = new Random(1);
        float Any(float far) => (random.NextSingle() * 2 - 1) * far;
        int points = 0, left = 0, all = 0;
        for (int look = 0; look < 200; look++)
        {
            var eye = new Vector3(Any(200), Any(200), 1 + random.NextSingle() * 20);
            var ahead = new Vector3(Any(1), Any(1), Any(.2f));
            var view = Matrix.CreateLookAt(eye, eye + ahead, Vector3.UnitZ);
            var picture = new BoundingFrustum(view * Matrix.CreatePerspectiveFieldOfView(.9f, 16 / 9f, .3f, 5000));
            var sun = Vector3.Normalize(new Vector3(Any(1), Any(1), .1f + random.NextSingle()));
            var light = Matrix.CreateLookAt(sun * 600, Vector3.Zero, Vector3.UnitZ);
            var ends = new Vector3[8];
            picture.GetCorners(ends);
            ends[3] = eye;
            var sides = new List<Vector3>();
            CelRenderer.Outline(ends.AsSpan(3), light, sides);
            var cascades = new Vector4[CelRenderer.CascadeCount];
            for (int c = 0; c < cascades.Length; c++)
            {
                float width = new[] { 30, 90, 300, 1000 }[c];
                var middle = Vector3.Transform(eye + Vector3.Normalize(ahead) * width * .4f, light);
                cascades[c] = new(middle.X, middle.Y, 1 / width, width / 2048);
            }
            for (int n = 0; n < 200; n++)
            {
                float far = MathF.Pow(random.NextSingle(), 3) * 500, radius = .3f + random.NextSingle() * 20;
                var at = eye + new Vector3(Any(far), Any(far), Any(far * .3f));
                var ball = Vector3.Transform(at, light);
                for (int c = 0; c < cascades.Length; c++)
                {
                    all++;
                    if (!CelRenderer.Casts(ball, radius, cascades, c, sides)) left++;
                }
                if (picture.Contains(at) != ContainmentType.Contains) continue;
                // as Sunlight in Cel.fx picks it
                int pick = Array.FindIndex(cascades, c => MathF.Max(MathF.Abs(ball.X - c.X), MathF.Abs(ball.Y - c.Y)) * c.Z <= .49f);
                if (pick == 2 && Vector3.Distance(at, eye) >= 250) pick = 3;
                if (pick < 0) continue;
                points++;
                var beside = new Vector3(Any(1), Any(1), 0);
                var caster = Vector3.Transform(at + sun * random.NextSingle() * 100, light) + Vector3.Normalize(beside) * radius * .99f;
                Assert.True(CelRenderer.Casts(caster, radius, cascades, pick, sides), $"look {look}, point {n}, cascade {pick}");
            }
        }
        Assert.True(points > 1000, $"{points} points");
        Assert.InRange(left, all / 2, all);
    }
}
