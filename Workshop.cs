using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics.PackedVector;

namespace CityCelTest;

/// <summary>The room of the paint shop, made of boxes and cylinders in the materials of materials.txt. The car stands at 0,0, and the camera sees the wall behind it, at y 3.6.</summary>
static class Workshop
{
    static readonly string[] Paints = ["red", "orange", "yellow", "wall_cream", "green", "teal", "blue", "indigo", "pink", "white"];

    public static CelModel Make(ToGraphics graphics, Palette palette)
    {
        var s = new Shape(palette);
        // the floor, with a painted bay
        s.Box(0, -4, -.2f, 40, 24, .2f, "concrete", false);
        foreach (float x in new[] { -2.55f, 2.55f }) s.Box(x, -.3f, 0, .09f, 4.6f, .006f, "yellow", false);
        s.Box(0, 2, 0, 5.19f, .09f, .006f, "yellow", false);
        // the wall: its lower part, a line and the beams
        const float back = 3.6f, high = 14;
        s.Box(0, back + .1f, 0, 40, .2f, high, "wall_mint", false);
        s.Box(0, back - .02f, 0, 40, .06f, 1, "wall_blue");
        s.Box(0, back - .03f, 1, 40, .08f, .08f, "roof_blue");
        foreach (float x in new[] { -7.2f, -2.5f, 2.6f, 7.4f }) s.Box(x, back - .1f, 0, .22f, .22f, high, "roof_gray");
        // a window with small panes
        for (int i = 0; i < 4; i++) for (int k = 0; k < 2; k++) s.Box(-6.35f + i * .95f, back - .02f, 1.55f + k * .75f, .88f, .05f, .68f, "glass");
        // the shelf with the paint
        const float left = -2.1f, wide = 4.3f;
        foreach (float x in new[] { left, left + wide }) s.Box(x, back - .35f, 0, .07f, .5f, 2.75f, "gray");
        for (int row = 0; row < 3; row++)
        {
            float z = .55f + row * .8f;
            s.Box(left + wide / 2, back - .35f, z, wide, .5f, .05f, "wood");
            for (int i = 0; i < 11; i++)
            {
                if ((i * 7 + row * 5) % 9 == 0) continue;                       // gaps
                float x = left + .28f + i * .375f, tall = (i + row) % 4 == 0 ? .3f : .38f;
                s.Cylinder(new(x, back - .4f, z + .05f), .14f, tall, Paints[(i * 3 + row * 4) % Paints.Length], "chrome", sides: 18);
                s.Cylinder(new(x, back - .4f, z + .05f + tall), .15f, .03f, "chrome", "hub", sides: 18);
            }
        }
        // a board with tools above a red chest
        s.Box(4.55f, back - .06f, 1.45f, 2.7f, .06f, 1.35f, "wood");
        for (int i = 0; i < 6; i++)
        {
            s.Box(3.5f + i * .27f, back - .12f, 1.75f, .06f, .05f, .55f + i % 3 * .1f, i % 2 == 0 ? "chrome" : "red");
            s.Box(3.5f + i * .27f, back - .12f, 1.68f, .13f, .05f, .12f, "chrome");
        }
        s.Cylinder(new(5.45f, back - .14f, 2.2f), .28f, .06f, "black", "black", 'y');
        s.Cylinder(new(5.45f, back - .16f, 2.2f), .17f, .04f, "wood", "wood", 'y');
        s.Box(4.4f, back - .5f, 0, 1.6f, .65f, 1.05f, "vermilion");
        for (int i = 0; i < 4; i++)
        {
            s.Box(4.4f, back - .84f, .1f + i * .23f, 1.45f, .04f, .19f, "red");
            s.Box(4.4f, back - .88f, .2f + i * .23f, .5f, .04f, .04f, "chrome");
        }
        // tires, a compressor and two drums
        for (int i = 0; i < 4; i++) s.Cylinder(new(-4.2f + i % 2 * .05f, 2.6f, i * .24f), .42f, .23f, "tire", "tyre");
        s.Cylinder(new(-4.15f, 2.6f, .96f), .22f, .01f, "hub", "hub");
        s.Cylinder(new(-6.2f, 2.4f, .5f), .33f, 1.3f, "blue", "blue", 'x');
        s.Box(-5.55f, 2.4f, .83f, .5f, .4f, .32f, "gray");
        foreach (float x in new[] { -6, -5.1f }) s.Box(x, 2.4f, 0, .1f, .5f, .3f, "black");
        s.Cylinder(new(6.5f, 2.5f, 0), .36f, 1, "teal", "gray");
        s.Cylinder(new(7.2f, 2.8f, 0), .36f, 1, "vermilion", "gray");
        // a lamp on a stand
        s.Cylinder(new(-3.15f, .9f, 0), .3f, .05f, "gray", "gray");
        s.Cylinder(new(-3.15f, .9f, .05f), .035f, 1.75f, "chrome", "chrome");
        s.Box(-3.15f, .82f, 1.7f, .75f, .16f, .3f, "yellow");
        s.Box(-3.15f, .735f, 1.75f, .63f, .02f, .2f, "white");
        // and those that hang above
        foreach (float x in new[] { -4.6f, 0, 4.8f })
        {
            s.Box(x, 2.2f, 3.35f, 2.2f, .28f, .1f, "roof_gray");
            s.Box(x, 2.2f, 3.29f, 2, .16f, .06f, "white");
        }
        return s.Model(graphics);
    }

    /// <summary>Boxes and cylinders with their outlines.</summary>
    sealed class Shape(Palette palette)
    {
        readonly List<SolidVertex> _corners = [];
        readonly List<Edge> _edges = [];

        /// <summary>Its normals say which side is the front.</summary>
        void Triangle(Vector3 a, Vector3 b, Vector3 c, Vector3 na, Vector3 nb, Vector3 nc, string material)
        {
            var (light, mid, shade) = palette[material];
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), na + nb + nc) < 0) (b, c, nb, nc) = (c, b, nc, nb);
            foreach (var (p, n) in new[] { (a, na), (b, nb), (c, nc) }) _corners.Add(new() { Position = p, Normal = new NormalizedShort4(new Vector4(n, 0)), Light = light, Mid = mid, Shade = shade });
        }

        void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n, string material)
        {
            Triangle(a, b, c, n, n, n, material);
            Triangle(a, c, d, n, n, n, material);
        }

        /// <summary>x, y, z: the middle of its lower side.</summary>
        public void Box(float x, float y, float z, float wide, float deep, float high, string material, bool lines = true)
        {
            Vector3 P(int i) => new(x + ((i & 1) == 0 ? -wide : wide) / 2, y + ((i & 2) == 0 ? -deep : deep) / 2, z + ((i & 4) == 0 ? 0 : high));
            Quad(P(0), P(1), P(5), P(4), -Vector3.UnitY, material);
            Quad(P(2), P(3), P(7), P(6), Vector3.UnitY, material);
            Quad(P(0), P(2), P(6), P(4), -Vector3.UnitX, material);
            Quad(P(1), P(3), P(7), P(5), Vector3.UnitX, material);
            Quad(P(4), P(5), P(7), P(6), Vector3.UnitZ, material);
            Quad(P(0), P(1), P(3), P(2), -Vector3.UnitZ, material);
            if (!lines) return;
            float[] by = [wide, deep, high];
            Array.Sort(by);
            float size = MathF.Sqrt(Math.Max(by[1], .02f) * by[2]);
            for (int a = 0; a < 8; a++)
                foreach (int bit in new[] { 1, 2, 4 })
                {
                    if ((a & bit) != 0) continue;
                    Vector3 Side(int k) => (k == 1 ? Vector3.UnitX : k == 2 ? Vector3.UnitY : Vector3.UnitZ) * ((a & k) == 0 ? -1 : 1);
                    var sides = new[] { 1, 2, 4 }.Where(k => k != bit).Select(Side).ToArray();
                    _edges.Add(new(P(a), P(a | bit), sides[0], sides[1], 1, 1, size, 0));
                }
        }

        /// <summary>Upright, or along x or y. at: the middle of its first end.</summary>
        public void Cylinder(Vector3 at, float radius, float high, string side, string top, char along = 'z', int sides = 28)
        {
            Vector3 Turned(Vector3 p) => along == 'z' ? p : along == 'y' ? new(p.X, p.Z, p.Y) : new(p.Z, p.X, p.Y);
            Vector3 Way(float i) => Turned(new(MathF.Cos(i * MathHelper.TwoPi / sides), MathF.Sin(i * MathHelper.TwoPi / sides), 0));
            var up = Turned(Vector3.UnitZ);
            var end = at + up * high;
            float size = MathF.Sqrt(2 * radius * Math.Max(high, .02f));
            for (int i = 0; i < sides; i++)
            {
                Vector3 a = Way(i), b = Way(i + 1);
                Triangle(at + a * radius, at + b * radius, end + b * radius, a, b, b, side);
                Triangle(at + a * radius, end + b * radius, end + a * radius, a, b, a, side);
                Triangle(end, end + a * radius, end + b * radius, up, up, up, top);
                Triangle(at, at + a * radius, at + b * radius, -up, -up, -up, side);
                _edges.Add(new(end + a * radius, end + b * radius, up, Way(i + .5f), 1, 1, size, 0));
                _edges.Add(new(at + a * radius, at + b * radius, -up, Way(i + .5f), 1, 1, size, 0));
                _edges.Add(new(at + a * radius, end + a * radius, Way(i - .5f), Way(i + .5f), 0, 1, size, 0));
            }
        }

        public CelModel Model(ToGraphics graphics) => new(graphics, [.. _corners], [.. Enumerable.Range(0, _corners.Count)], [.. _edges.OrderByDescending(e => e.Size)]);
    }
}
