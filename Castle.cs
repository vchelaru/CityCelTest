using CityGen;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics.PackedVector;

namespace CityCelTest;

/// <summary>The castle on the hill of land.txt ("stands castle"): a stone base and white floors that get smaller, each with its roof. It is made here and has no file in Content/Models.</summary>
static class Castle
{
    public static bool Is(string piece) => Catalog.Kind(piece) == "castle";

    public static (SolidVertex[], int[], Edge[], string[], int[]) Make(Palette palette)
    {
        var (corners, index, edges, names, of) = (new List<SolidVertex>(), new List<int>(), new List<Edge>(), new List<string>(), new List<int>());
        Shape((a, b, c, d, color) =>
        {
            if (!names.Contains(color)) names.Add(color);
            var (light, mid, shade) = palette[color];
            var n = new NormalizedShort4(new Vector4(Vector3.Normalize(Vector3.Cross(c - a, d - b)), 0));
            int o = corners.Count;
            foreach (var p in new[] { a, b, c, d }) { corners.Add(new() { Position = p * Scale, Normal = n, Light = light, Mid = mid, Shade = shade }); of.Add(names.IndexOf(color)); }
            index.AddRange([o, o + 1, o + 2, o, o + 2, o + 3]);
        }, (a, b, width, size) => edges.Add(new(a * Scale, b * Scale, Vector3.UnitZ, Vector3.UnitZ, 1, width, size * Scale, 0)));
        return (corners.ToArray(), index.ToArray(), edges.OrderByDescending(e => e.Size).ToArray(), names.ToArray(), of.ToArray());
    }

    /// <summary>How much larger than a real one: it shows over the roofs from 800 m away.</summary>
    public const float Scale = 2f;

    /// <summary>From the middle of its foot. Its long side faces south. face: four corners counterclockwise and a material. ink: a line with its width and the size of what it belongs to.</summary>
    public static void Shape(Action<Vector3, Vector3, Vector3, Vector3, string> face, Action<Vector3, Vector3, float, float> ink)
    {
        Tier(0, 24, 19, 15, "stone", .8f);
        float z = 15;
        foreach (var (l, w, h) in new[] { (17f, 13f, 6f), (13.5f, 10.5f, 5.5f), (10.5f, 8f, 5f), (7.5f, 5.8f, 4.6f), (5f, 4f, 4.2f) })
        {
            Tier(z, l, w, h, "white", 1);
            // a dark row of boards at the foot of every floor, and windows above it
            Band(z, l, w, 0, h * .3f, "wood_dark");
            Windows(z + h * .42f, l, w, h * .3f);
            Roof(z + h, l + 2.4f, w + 2.4f, 2.6f, l * .78f, w * .7f);
            z += h + 1.4f;
        }
        // the ridge of the topmost roof, with a golden fish at each end
        float top = z - 1.4f + 2.6f;
        Block(new(0, 0, top), 4.2f, .5f, .7f, "black");
        foreach (int s in new[] { -1, 1 }) Block(new(s * 3.7f, 0, top + .7f), .35f, .35f, 1.5f, "yellow");

        void Tier(float at, float l, float w, float h, string color, float narrow)
        {
            Vector3 P(int x, int y, int up) => new(l * x * (up == 1 ? narrow : 1), w * y * (up == 1 ? narrow : 1), at + h * up);
            foreach (var (a, b) in Sides)
            {
                face(P(a.X, a.Y, 0), P(b.X, b.Y, 0), P(b.X, b.Y, 1), P(a.X, a.Y, 1), color);
                ink(P(a.X, a.Y, 0), P(a.X, a.Y, 1), 1, l);
            }
            face(P(-1, -1, 1), P(1, -1, 1), P(1, 1, 1), P(-1, 1, 1), color);
        }

        void Band(float at, float l, float w, float from, float to, string color)
        {
            Vector3 P(int x, int y, float up) => new((l + .12f) * x, (w + .12f) * y, at + up);
            foreach (var (a, b) in Sides) face(P(a.X, a.Y, from), P(b.X, b.Y, from), P(b.X, b.Y, to), P(a.X, a.Y, to), color);
        }

        void Windows(float at, float l, float w, float h)
        {
            foreach (var (a, b) in Sides)
            {
                Vector3 from = new((l + .08f) * a.X, (w + .08f) * a.Y, at), to = new((l + .08f) * b.X, (w + .08f) * b.Y, at), way = Vector3.Normalize(to - from);
                float length = Vector3.Distance(from, to);
                int n = Math.Max((int)(length / 3.6f), 2);
                for (int i = 0; i < n; i++)
                {
                    var c = from + way * (length * (i + .5f) / n);
                    face(c - way * .55f, c + way * .55f, c + way * .55f + Vector3.UnitZ * h, c - way * .55f + Vector3.UnitZ * h, "glassdark");
                }
            }
        }

        void Roof(float at, float l, float w, float h, float l1, float w1)
        {
            Vector3 P(int x, int y, bool up) => new((up ? l1 : l) * x, (up ? w1 : w) * y, at + (up ? h : 0));
            foreach (var (a, b) in Sides)
            {
                face(P(a.X, a.Y, false), P(b.X, b.Y, false), P(b.X, b.Y, true), P(a.X, a.Y, true), "black");
                ink(P(a.X, a.Y, false), P(b.X, b.Y, false), 1.3f, l * 2);
                ink(P(a.X, a.Y, false), P(a.X, a.Y, true), 1.1f, l * 2);
            }
            face(P(-1, -1, true), P(1, -1, true), P(1, 1, true), P(-1, 1, true), "black");
            face(P(-1, 1, false), P(1, 1, false), P(1, -1, false), P(-1, -1, false), "black");
        }

        void Block(Vector3 at, float l, float w, float h, string color)
        {
            Vector3 P(int x, int y, int up) => at + new Vector3(l * x, w * y, h * up);
            foreach (var (a, b) in Sides) face(P(a.X, a.Y, 0), P(b.X, b.Y, 0), P(b.X, b.Y, 1), P(a.X, a.Y, 1), color);
            face(P(-1, -1, 1), P(1, -1, 1), P(1, 1, 1), P(-1, 1, 1), color);
        }
    }

    static readonly ((int X, int Y) A, (int X, int Y) B)[] Sides = [((-1, -1), (1, -1)), ((1, -1), (1, 1)), ((1, 1), (-1, 1)), ((-1, 1), (-1, -1))];
}
