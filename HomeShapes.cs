using CityGen;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics.PackedVector;

namespace CityCelTest;

/// <summary>
/// The models of streets of homes that have no file in Content/Models: a house without the wall around it and a narrow one without its garage, which are made
/// from the files of house and townhouse, and pieces of what stands at the edge of a garden, 1 m long, so that all walls of a town are copies of one model.
/// </summary>
static class HomeShapes
{
    public static bool Is(string piece) => Catalog.IsHomeShape(piece) || From(piece) != null;

    /// <summary>The model that one is made from, or null. The one for the distance, far_ and its name, is made from the far model of that one in the same way.</summary>
    public static string? From(string piece) => piece.StartsWith("far_") ? From(piece[4..]) is { } near ? "far_" + near : null : Catalog.Kind(piece) switch { "home" => "house" + piece[4..], "rowhome" => "townhouse", _ => null };

    public static (SolidVertex[], int[], Edge[], string[], int[]) Make(string piece, Palette palette)
    {
        if (From(piece) is not { } from) return Built(piece, palette);
        var file = new MeshFile(CityFiles.Model(from), palette);
        if (piece.StartsWith("far_")) piece = piece[4..];
        if (Catalog.Kind(piece) == "home")
        {
            float side = (float)Catalog.Width(piece) / 2 + .65f;
            bool Wall(Vector3 p) => p.Y < -2.3f || MathF.Abs(p.X) > side && p.Z < 1.6f;
            return Without(file, Wall, null, default);
        }
        // the window of the floor above again, where the shutter was
        bool In(Vector3 p, float x0, float x1, float y, float z0, float z1) => p.X > x0 && p.X < x1 && p.Y > y && p.Y < .001f && p.Z > z0 && p.Z < z1;
        return Without(file, p => In(p, -2.35f, .65f, -.12f, .1f, 2.5f), p => In(p, -1.86f, .86f, -.12f, 3.58f, 5.52f), new(0, 0, -2.85f));
    }

    /// <summary>A model without the triangles and lines that lie in one place, and with those of another place a second time.</summary>
    static (SolidVertex[], int[], Edge[], string[], int[]) Without(MeshFile file, Func<Vector3, bool> gone, Func<Vector3, bool>? twice, Vector3 moved)
    {
        var (corners, of, index, at) = (new List<SolidVertex>(), new List<int>(), new List<int>(), new Dictionary<(int, bool), int>());
        void Take(int i, bool second)
        {
            if (!at.TryGetValue((i, second), out int k))
            {
                at[(i, second)] = k = corners.Count;
                var c = file.Corners[i];
                if (second) c.Position += moved;
                corners.Add(c);
                of.Add(file.Of[i]);
            }
            index.Add(k);
        }
        for (int i = 0; i < file.Index.Length; i += 3)
        {
            var three = file.Index.AsSpan(i, 3);
            Vector3 a = file.Corners[three[0]].Position, b = file.Corners[three[1]].Position, c = file.Corners[three[2]].Position;
            if (!(gone(a) && gone(b) && gone(c))) foreach (int k in three) Take(k, false);
            if (twice != null && twice(a) && twice(b) && twice(c)) foreach (int k in three) Take(k, true);
        }
        var edges = file.Edges.Where(e => !(gone(e.A) && gone(e.B))).ToList();
        if (twice != null) edges.AddRange(file.Edges.Where(e => twice(e.A) && twice(e.B)).Select(e => e with { A = e.A + moved, B = e.B + moved }));
        return (corners.ToArray(), index.ToArray(), edges.OrderByDescending(e => e.Size).ToArray(), file.Materials, of.ToArray());
    }

    static (SolidVertex[], int[], Edge[], string[], int[]) Built(string piece, Palette palette)
    {
        var (corners, index, edges, names, of) = (new List<SolidVertex>(), new List<int>(), new List<Edge>(), new List<string>(), new List<int>());
        switch (piece)
        {
            case "edge_wall":
                Box(-.5f, -.09f, 0, .5f, .09f, 1.12f, "block", 1);
                Box(-.5f, -.14f, 1.12f, .5f, .14f, 1.22f, "concrete");
                foreach (float z in new[] { .4f, .76f }) foreach (int s in new[] { -1, 1 }) Line(new(-.5f, s * .092f, z), new(.5f, s * .092f, z), .5f);
                break;
            case "edge_hedge":
                // a rounded back with two bumps, as the bushes have them. Both ends are alike, so that the next meter goes on from it
                Hedge([(-.5f, 1.08f, .3f, 0), (-.2f, 1.21f, .36f, .02f), (.17f, 1.0f, .31f, -.03f), (.5f, 1.08f, .3f, 0)]);
                break;
            case "edge_fence":
                foreach (float x in new[] { -.375f, -.125f, .125f, .375f }) Box(x - .1f, -.03f, .08f, x + .1f, .03f, 1.1f, "wood", 1);
                Box(-.5f, .03f, .3f, .5f, .08f, .38f, "wood_dark");
                Box(-.5f, .03f, .85f, .5f, .08f, .93f, "wood_dark");
                break;
            case "edge_plaster":
                // around the garden of an old house: a stone foot, plaster and a small tiled roof
                Box(-.5f, -.16f, 0, .5f, .16f, .3f, "stone");
                Box(-.5f, -.11f, .3f, .5f, .11f, 1.75f, "white", 1);
                Roof(1.75f, .34f, .3f, "roof_gray");
                break;
            case "step":
                // the stone before the door of an old house, half as high as its floor
                Box(-.65f, -.18f, 0, .65f, .18f, .15f, "stone");
                break;
            case "carport":
                foreach (int x in new[] { -1, 1 }) foreach (int y in new[] { -1, 1 }) Box(x * 1.12f - .05f, y * 1.55f - .05f, 0, x * 1.12f + .05f, y * 1.55f + .05f, 2.12f, "pole");
                Box(-1.3f, -1.85f, 2.12f, 1.3f, 1.85f, 2.24f, "chrome");
                foreach (float y in new[] { -1.1f, -.37f, .37f, 1.1f }) Line(new(-1.3f, y, 2.242f), new(1.3f, y, 2.242f), .5f);
                break;
            default: throw new ArgumentException(piece);
        }
        return (corners.ToArray(), index.ToArray(), edges.OrderByDescending(e => e.Size).ToArray(), names.ToArray(), of.ToArray());

        void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 d, string color, byte paint = 0)
        {
            if (!names.Contains(color)) names.Add(color);
            var (light, mid, shade) = palette[color];
            if (paint != 0) mid.A = paint;                                       // the paint of a copy takes its place
            var n = new NormalizedShort4(new Vector4(Vector3.Normalize(Vector3.Cross(c - a, d - b)), 0));
            int o = corners.Count;
            foreach (var p in new[] { a, b, c, d }) { corners.Add(new() { Position = p, Normal = n, Light = light, Mid = mid, Shade = shade }); of.Add(names.IndexOf(color)); }
            index.AddRange([o, o + 1, o + 2, o, o + 2, o + 3]);
        }

        void Line(Vector3 a, Vector3 b, float width) => edges.Add(new(a, b, Vector3.UnitZ, Vector3.UnitZ, 1, width, 1, 0));

        // without a foot, which nobody sees. Lines only along it, since the next meter goes on where it ends
        void Box(float x0, float y0, float z0, float x1, float y1, float z1, string color, byte paint = 0, bool ink = true)
        {
            Vector3 P(int x, int y, int z) => new(x == 0 ? x0 : x1, y == 0 ? y0 : y1, z == 0 ? z0 : z1);
            Face(P(0, 0, 0), P(1, 0, 0), P(1, 0, 1), P(0, 0, 1), color, paint);
            Face(P(1, 0, 0), P(1, 1, 0), P(1, 1, 1), P(1, 0, 1), color, paint);
            Face(P(1, 1, 0), P(0, 1, 0), P(0, 1, 1), P(1, 1, 1), color, paint);
            Face(P(0, 1, 0), P(0, 0, 0), P(0, 0, 1), P(0, 1, 1), color, paint);
            Face(P(0, 0, 1), P(1, 0, 1), P(1, 1, 1), P(0, 1, 1), color, paint);
            if (z0 > .5f) Face(P(0, 1, 0), P(1, 1, 0), P(1, 0, 0), P(0, 0, 0), color, paint);
            if (!ink) return;
            for (int y = 0; y < 2; y++) Line(P(0, y, 1), P(1, y, 1), 1);
            if (piece == "carport" || x1 - x0 < .5f) foreach (int x in new[] { 0, 1 }) for (int y = 0; y < 2; y++) Line(P(x, y, 0), P(x, y, 1), .7f);
            if (piece == "carport") foreach (int x in new[] { 0, 1 }) Line(P(x, 0, 1), P(x, 1, 1), 1);
        }

        // rings: where along it, how high, half as wide, and how far its middle lies to one side. No flat faces: the light goes around it
        void Hedge((float X, float High, float Half, float Aside)[] rings)
        {
            names.Add("leaf");
            var (light, mid, shade) = palette["leaf"];
            (float Y, float Z)[] ring = [(-.8f, 0), (-1, .42f), (-.7f, .85f), (0, 1), (.7f, .85f), (1, .42f), (.8f, 0)];
            Vector3 At(int i, int k) => new(rings[i].X, rings[i].Aside + ring[k].Y * rings[i].Half, ring[k].Z * rings[i].High);
            Vector3 Out(int k) => Vector3.Normalize(new(0, ring[k].Y, MathF.Max(ring[k].Z - .42f, -.06f) * 1.6f));
            for (int i = 0; i < rings.Length; i++)
                for (int k = 0; k < ring.Length; k++) { corners.Add(new() { Position = At(i, k), Normal = new(new Vector4(Out(k), 0)), Light = light, Mid = mid, Shade = shade }); of.Add(0); }
            for (int i = 0; i + 1 < rings.Length; i++)
                for (int k = 0; k + 1 < ring.Length; k++)
                {
                    int o = i * ring.Length + k;
                    index.AddRange([o, o + ring.Length + 1, o + 1, o, o + ring.Length, o + ring.Length + 1]);
                    // ink only where it is seen against something else
                    if (k > 0) edges.Add(new(At(i, k), At(i + 1, k), Vector3.Normalize(Out(k - 1) + Out(k)), Vector3.Normalize(Out(k) + Out(k + 1)), 0, 1, 1, 0));
                }
        }

        void Roof(float z, float half, float high, string color)
        {
            Vector3 A(int x, int y) => new(x * .5f, y * half, z);
            Vector3 left = new(-.5f, 0, z + high), right = new(.5f, 0, z + high);
            Face(A(-1, -1), A(1, -1), right, left, color);
            Face(A(1, 1), A(-1, 1), left, right, color);
            Face(A(-1, 1), A(1, 1), A(1, -1), A(-1, -1), color);
            foreach (var (a, b, c) in new[] { (A(1, -1), A(1, 1), right), (A(-1, 1), A(-1, -1), left) }) Face(a, b, c, c, color);
            Line(A(-1, -1), A(1, -1), 1);
            Line(A(-1, 1), A(1, 1), 1);
            Line(left, right, 1);
        }
    }
}
