using CityGen;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics.PackedVector;

namespace CityCelTest;

/// <summary>Models that the game makes itself and that have no file in Content/Models: the castle, the mouth of a pipe, the lamp under the roof of a platform, and those of HomeShapes.cs.</summary>
static class MadeHere
{
    /// <summary>face: four corners counterclockwise and a material. ink: a line with its width and the size of what it belongs to.</summary>
    delegate void Shapes(Action<Vector3, Vector3, Vector3, Vector3, string> face, Action<Vector3, Vector3, float, float> ink);

    public static (SolidVertex[], int[], Edge[], string[], int[]) Make(string piece, Palette palette)
    {
        if (HomeShapes.Is(piece)) return HomeShapes.Make(piece, palette);
        (Shapes shape, float scale) = Catalog.Kind(piece) == "castle" ? ((Shapes)Castle.Shape, Castle.Scale) : (Catalog.Kind(piece) == "rooflamp" ? RoofLamp : Culvert, 1);
        var (corners, index, edges, names, of) = (new List<SolidVertex>(), new List<int>(), new List<Edge>(), new List<string>(), new List<int>());
        shape((a, b, c, d, color) =>
        {
            if (!names.Contains(color)) names.Add(color);
            var (light, mid, shade) = palette[color];
            var n = new NormalizedShort4(new Vector4(Vector3.Normalize(Vector3.Cross(c - a, d - b)), 0));
            int o = corners.Count;
            foreach (var p in new[] { a, b, c, d }) { corners.Add(new() { Position = p * scale, Normal = n, Light = light, Mid = mid, Shade = shade }); of.Add(names.IndexOf(color)); }
            index.AddRange([o, o + 1, o + 2, o, o + 2, o + 3]);
        }, (a, b, width, size) => edges.Add(new(a * scale, b * scale, Vector3.UnitZ, Vector3.UnitZ, 1, width, size * scale, 0)));
        return (corners.ToArray(), index.ToArray(), edges.OrderByDescending(e => e.Size).ToArray(), names.ToArray(), of.ToArray());
    }

    /// <summary>A tube with its holder, along x, as high as it hangs over the floor below it: the light falls there.</summary>
    static void RoofLamp(Action<Vector3, Vector3, Vector3, Vector3, string> face, Action<Vector3, Vector3, float, float> ink)
    {
        void Box(Vector3 a, Vector3 b, string color)
        {
            Vector3 P(int x, int y, int z) => new(x == 0 ? a.X : b.X, y == 0 ? a.Y : b.Y, z == 0 ? a.Z : b.Z);
            face(P(0, 0, 0), P(1, 0, 0), P(1, 0, 1), P(0, 0, 1), color);
            face(P(1, 1, 0), P(0, 1, 0), P(0, 1, 1), P(1, 1, 1), color);
            face(P(1, 0, 0), P(1, 1, 0), P(1, 1, 1), P(1, 0, 1), color);
            face(P(0, 1, 0), P(0, 0, 0), P(0, 0, 1), P(0, 1, 1), color);
            face(P(0, 1, 0), P(1, 1, 0), P(1, 0, 0), P(0, 0, 0), color);
            face(P(0, 0, 1), P(1, 0, 1), P(1, 1, 1), P(0, 1, 1), color);
            foreach (int y in new[] { 0, 1 }) ink(P(0, y, 0), P(1, y, 0), .8f, 1);
        }
        float under = (float)(Platform.RoofFront + Platform.RoofBack) / 2;
        Box(new(-.6f, -.06f, under - .2f), new(.6f, .06f, under - .12f), "lamplight");
        Box(new(-.64f, -.09f, under - .12f), new(.64f, .09f, under + .06f), "white");
    }

    /// <summary>The mouth of the pipe that leads a ravine through the bank of a road: a concrete wall with a round hole. From the middle of its foot, its front to the south, the wall 1 m down into the ground.</summary>
    static void Culvert(Action<Vector3, Vector3, Vector3, Vector3, string> face, Action<Vector3, Vector3, float, float> ink)
    {
        const float half = 1.7f, high = 1.9f, thick = .35f, radius = .6f, middle = .85f;
        const int parts = 8;
        // around the hole, each side of the wall in strips from the edge of the hole to that of the wall
        Vector3 Hole(int i, float y) { float a = MathF.Tau * (i + .5f) / parts; return new(MathF.Cos(a) * radius, y, middle + MathF.Sin(a) * radius); }
        Vector3 Rim(int i)
        {
            float a = MathF.Tau * (i + .5f) / parts, x = MathF.Cos(a), z = MathF.Sin(a), far = Math.Min(half / Math.Max(MathF.Abs(x), 1e-3f), (z > 0 ? high - middle : middle + 1) / Math.Max(MathF.Abs(z), 1e-3f));
            return new(x * far, 0, middle + z * far);
        }
        for (int i = 0; i < parts; i++)
        {
            face(Hole(i + 1, 0), Hole(i, 0), Rim(i), Rim(i + 1), "concrete");
            face(Hole(i, 0), Hole(i + 1, 0), Hole(i + 1, .15f), Hole(i, .15f), "wall_gray");
            ink(Hole(i, 0), Hole(i + 1, 0), 1, 1.5f);
        }
        // the corners that the strips cut off
        foreach (int x in new[] { -1, 1 })
            foreach (float z in new[] { -1, high })
            {
                var near = Enumerable.Range(0, parts).Select(Rim).OrderBy(p => Vector3.Distance(p, new(x * half, 0, z))).Take(2).ToArray();
                var (a, b, c) = (near[0], near[1], new Vector3(x * half, 0, z));
                if (Vector3.Cross(b - a, c - a).Y > 0) (a, b) = (b, a);
                if (Vector3.Cross(b - a, c - a).Length() > .001f) face(a, b, c, c, "concrete");
            }
        // its dark end, as fans of four corners
        for (int i = 1; i + 2 < parts; i += 2) face(Hole(0, .15f), Hole(i, .15f), Hole(i + 1, .15f), Hole(i + 2, .15f), "black");
        face(new(-half, 0, high), new(half, 0, high), new(half, thick, high), new(-half, thick, high), "stone");
        face(new(half, 0, -1), new(half, thick, -1), new(half, thick, high), new(half, 0, high), "concrete");
        face(new(-half, thick, -1), new(-half, 0, -1), new(-half, 0, high), new(-half, thick, high), "concrete");
        face(new(half, thick, -1), new(-half, thick, -1), new(-half, thick, high), new(half, thick, high), "concrete");
        ink(new(-half, 0, high), new(half, 0, high), 1.2f, 4);
        foreach (int x in new[] { -1, 1 }) { ink(new(x * half, 0, 0), new(x * half, 0, high), 1.2f, 4); ink(new(x * half, 0, high), new(x * half, thick, high), 1, 2); }
    }
}
