using CityGen;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CityCelTest;

/// <summary>The land under the roads of the map that M opens: steps of height with light from the northwest, the sea, the lakes and the rivers.</summary>
static class MapRelief
{
    static readonly (float From, Color Color)[] Steps =
    {
        (-1000, new(150, 210, 118)), (45, new(124, 192, 104)), (130, new(102, 174, 97)), (270, new(92, 156, 90)), (450, new(124, 160, 92)), (680, new(160, 166, 106)), (950, new(188, 174, 128)), (1300, new(212, 202, 174)), (1600, new(246, 244, 236)),
    };
    static readonly Color Shallow = new(132, 208, 236), Coast = new(40, 84, 128), River = new(74, 158, 222);
    public static readonly Color Sea = new(92, 174, 226);

    /// <summary>The size of the picture for a window: in a large one it is coarser, so that the map still opens at once.</summary>
    public static Point Size(Point window)
    {
        const float most = 1_500_000;
        float part = Math.Min(MathF.Sqrt(most / ((float)window.X * window.Y)), 1);
        return new((int)(window.X * part), (int)(window.Y * part));
    }

    /// <summary>One pixel for each of the picture. Past the north and the south end of the land its hills go on, as in a mirror, and get lower. seen: without the water that lies under a town.</summary>
    public static Color[] Paint(HillShade land, MapView view, Point size, MapWater? seen = null) => Making(land, view, size, seen).Last()!;

    /// <summary>The same in short steps, see Beside.</summary>
    public static IEnumerable<Color[]?> Making(HillShade land, MapView view, Point size, MapWater? seen = null)
    {
        var (width, height) = (size.X, size.Y);
        float each = (float)(1 / view.Scale / land.Step);                              // squares of the land for each pixel
        float left = (float)((view.X0 - land.X0) / land.Step), top = (float)((view.Y1 - land.Y0) / land.Step), last = land.Ny - 1.001f;
        // the height of each pixel, and one more row and column for the slopes
        int w = width + 1;
        bool smooth = each < .5f;                                                      // from close by the squares would show
        var (z, sea) = (new float[w * (height + 1)], new float[w * (height + 1)]);
        for (int j = 0; j <= height; j++)
        {
            if (j % 32 == 31) yield return null;
            float v = top - (j + .5f) * each, end = Math.Clamp(v, 0, last), past = Math.Abs(v - end) * (float)land.Step;
            float t = 1 - Math.Min(past / 4000, 1), high = t * t * (3 - 2 * t);
            var heights = new Row(land.Heights, land.Nx, Math.Clamp(2 * end - v, 0, last), smooth);
            var water = new Row(seen?.Shore ?? land.Water, land.Nx, end, smooth);
            float bay = MathF.Sin(past / 900) * 9 + MathF.Sin(past / 370) * 3;           // the coast there isn't straight
            for (int i = 0; i < w; i++)
            {
                float u = left + (i + .5f) * each;
                z[j * w + i] = heights.At(Math.Clamp(u, 0, land.Nx - 1.001f)) * high;
                sea[j * w + i] = water.At(Math.Clamp(past > 0 ? u + bay : u, 0, land.Nx - 1.001f));
            }
        }
        float slope = 1 / (each * (float)land.Step);
        var pixels = new Color[width * height];
        for (int j = 0; j < height; j++)
        {
            if (j % 32 == 31) yield return null;
            for (int i = 0; i < width; i++)
            {
                int at = j * w + i;
                float shore = sea[at], here = z[at];
                if (shore < 0)
                {
                    float edge = Math.Abs(shore - sea[at + 1]) + Math.Abs(shore - sea[at + w]) + 1e-4f;
                    pixels[j * width + i] = shore > -1.2f * edge ? Coast : shore > -4 ? Shallow : Sea;
                    continue;
                }
                float dx = z[at + 1] - here, dy = z[at + w] - here;
                int k = 0;
                while (k + 1 < Steps.Length && here >= Steps[k + 1].From) k++;
                var color = Steps[k].Color;
                // softens the edge of a step over a pixel
                if (k > 0 && (here - Steps[k].From) / (Math.Abs(dx) + Math.Abs(dy) + .01f) + .5f is < 1 and var part) color = Color.Lerp(Steps[k - 1].Color, color, part);
                // a slope down to the southeast is dark, one up to it bright
                float lit = (dx + dy) * slope;
                if (lit < -.18f) color = Color.Lerp(color, new Color(44, 88, 88), Math.Min((-lit - .18f) * 12, 1) * (lit < -.45f ? .32f : .2f));
                else if (lit > .22f) color = Color.Lerp(color, new Color(255, 250, 200), Math.Min((lit - .22f) * 12, 1) * .18f);
                pixels[j * width + i] = color;
            }
        }
        yield return pixels;
    }

    /// <summary>One line from west to east between two rows of corners.</summary>
    readonly struct Row(float[] of, int nx, float v, bool smooth)
    {
        readonly int _at = (int)v * nx;
        readonly float _t = v - (int)v;
        public float At(float u)
        {
            if (smooth) return Smooth(u);
            int i = _at + (int)u;
            float s = u - (int)u;
            return (of[i] * (1 - s) + of[i + 1] * s) * (1 - _t) + (of[i + nx] * (1 - s) + of[i + nx + 1] * s) * _t;
        }

        static float Line(float[] of, int at, float a, float b, float c) => of[at - 1] * a + of[at] * b + of[at + 1] * c;

        /// <summary>From the nine corners around it, so that slopes have no edges either.</summary>
        float Smooth(float u)
        {
            int i = Math.Clamp((int)(u + .5f), 1, nx - 2), j = Math.Clamp((int)(v + .5f), 1, of.Length / nx - 2) * nx;
            float s = Math.Clamp(u + .5f - i, 0, 1), t = Math.Clamp(v + .5f - j / nx, 0, 1);
            float a = (1 - s) * (1 - s) / 2, b = .5f + s * (1 - s), c = s * s / 2;
            return Line(of, j - nx + i, a, b, c) * (1 - t) * (1 - t) / 2 + Line(of, j + i, a, b, c) * (.5f + t * (1 - t)) + Line(of, j + nx + i, a, b, c) * t * t / 2;
        }
    }

    /// <summary>The way of every river and stream with a name, and half its width there.</summary>
    public static IEnumerable<(Spot At, double Half)[]> Courses(Land land)
    {
        foreach (var s in land.Streams)
        {
            var course = s.Points.Where((_, i) => i % 2 == 0).Select(p => (p.At, p.Half)).ToList();
            var (end, half) = course[^1];
            // it is known only as far as the land. Past that it goes on as it was planned
            if (!land.Bounds.Grow(-40).Contains(end.X, end.Y) && land.Rivers.Find(r => r.Name == s.Name) is { } plan)
                course.AddRange(plan.Nodes.Skip(Array.IndexOf(plan.Nodes, plan.Nodes.MinBy(n => (n.At - end).Length)) + 1).Select(n => (n.At, half)));
            yield return course.ToArray();
        }
    }

    /// <summary>stroke: draws a line of a width in pixels.</summary>
    public static void Rivers(Action<Vector2, Vector2, float, Color> stroke, Land land, MapView view, float unit, MapWater seen)
    {
        foreach (var course in Courses(land))
            for (int i = 0; i + 1 < course.Length; i++)
            {
                var ((from, half), to) = (course[i], course[i + 1].At);
                if (seen.Covers((from + to) * .5)) continue;
                Vector2 a = view.ToPicture(from.X, from.Y), b = view.ToPicture(to.X, to.Y);
                float wide = Math.Max((float)(half * 2 * view.Scale), Math.Clamp((float)half / 6, .8f, 2.4f) * unit);
                var more = a == b ? default : Vector2.Normalize(b - a) * Math.Max(.4f * unit, wide * .25f);
                stroke(a - more, b + more, wide, River);
            }
    }
}
