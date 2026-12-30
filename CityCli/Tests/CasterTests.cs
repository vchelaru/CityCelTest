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
        int points = 0, behind = 0, behindLeft = 0, left = 0, all = 0;
        for (int look = 0; look < 200; look++)
        {
            var eye = new Vector3(Any(200), Any(200), 1 + random.NextSingle() * 20);
            var ahead = new Vector3(Any(1), Any(1), Any(.2f));
            var view = Matrix.CreateLookAt(eye, eye + ahead, Vector3.UnitZ);
            var picture = new BoundingFrustum(view * Matrix.CreatePerspectiveFieldOfView(.9f, 16 / 9f, .3f, 5000));
            var sun = Vector3.Normalize(new Vector3(Any(1), Any(1), .1f + random.NextSingle()));
            var light = CelRenderer.LightSpace(sun);
            var ends = new Vector3[8];
            picture.GetCorners(ends);
            ends[3] = eye;
            var sides = new List<Vector4>();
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
                // beside the view, where the beams lead farther away from it
                var beyond = new[] { picture.Left, picture.Right, picture.Top, picture.Bottom }.Where(p => Vector3.Dot(p.Normal, sun) < 0).Select(p => (Vector3.Dot(p.Normal, at) + p.D) / (radius + 40 * cascades[^1].W)).DefaultIfEmpty(0).Max();
                if (beyond > 1)
                {
                    behind++;
                    if (Enumerable.Range(0, cascades.Length).All(c => !CelRenderer.Casts(ball, radius, cascades, c, sides))) behindLeft++;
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
                // a slope takes the depth of a few texels beside the point: up to 1 / .15 m deeper for each meter
                float texel = cascades[pick].W, aside = 3 * texel;
                var deeper = Vector3.Transform(at, light) + new Vector3(Vector2.Normalize(new(beside.X, beside.Y)) * (aside + radius * .99f), aside / .15f / CelRenderer.DepthRange);
                Assert.True(CelRenderer.Casts(deeper, radius, cascades, pick, sides), $"look {look}, point {n}, cascade {pick}, on a slope");
            }
        }
        Assert.True(points > 1000, $"{points} points");
        Assert.True(behind > 1000 && behindLeft == behind, $"{behindLeft} of {behind} beyond the view are left out");
        Assert.InRange(left, all / 2, all);
    }
}
