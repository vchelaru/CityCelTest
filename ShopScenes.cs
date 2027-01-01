using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics.PackedVector;

namespace CityCelTest;

/// <summary>What is around the car in the shops, made of boxes and cylinders in the materials of materials.txt. The car stands at 0,0 and the camera at y -6.6. In the two rooms the wall behind the car is at y 3.6.</summary>
static class ShopScenes
{
    static readonly string[] Paints = ["red", "orange", "yellow", "wall_cream", "green", "teal", "blue", "indigo", "pink", "white"];

    /// <summary>shop: one of StoryBook.Opened.</summary>
    public static Batch[] Make(string shop, ToGraphics graphics, Palette palette)
    {
        if (shop == "gas_station") return Station(graphics, palette);
        var s = new Shape(palette);
        var (wall, low, line) = shop switch { "paint_shop" => ("wall_mint", "wall_blue", "roof_blue"), "mod_shop" => ("white", "indigo", "yellow"), _ => ("wall_cream", "wall_brick", "roof_brown") };
        Room(s, wall, low, line);
        if (shop == "paint_shop") Paint(s); else if (shop == "mod_shop") Mods(s); else Repairs(s);
        return [new(s.Model(graphics), [new Copy(Vector4.Zero)], true)];
    }

    /// <summary>The wall across the way into the derby's bowl: along x, with its foot at 0, in the colors of the bank's rim and foot.</summary>
    public static CelModel Gate(ToGraphics graphics, Palette palette, float length, float high, float thick)
    {
        const int stripes = 6;
        const float band = .6f, foot = .25f;
        var s = new Shape(palette);
        s.Box(0, 0, 0, length, thick, high - band, "concrete");
        s.Box(0, 0, 0, length + .02f, thick + .04f, foot, "yellow", false);
        for (int i = 0; i < stripes; i++) s.Box((i + .5f - stripes / 2f) * length / stripes, 0, high - band, length / stripes, thick + .02f, band, i % 2 == 0 ? "red" : "white", false);
        return s.Model(graphics);
    }

    const float Back = 3.6f;

    /// <summary>The floor with its bay, the wall with a window, and lamps.</summary>
    static void Room(Shape s, string wall, string low, string line)
    {
        const float high = 14;
        s.Box(0, -4, -.2f, 40, 24, .2f, "concrete", false);
        foreach (float x in new[] { -2.55f, 2.55f }) s.Box(x, -.3f, 0, .09f, 4.6f, .006f, "yellow", false);
        s.Box(0, 2, 0, 5.19f, .09f, .006f, "yellow", false);
        s.Box(0, Back + .1f, 0, 40, .2f, high, wall, false);
        s.Box(0, Back - .02f, 0, 40, .06f, 1, low);
        s.Box(0, Back - .03f, 1, 40, .08f, .08f, line);
        foreach (float x in new[] { -7.2f, -2.5f, 2.6f, 7.4f }) s.Box(x, Back - .1f, 0, .22f, .22f, high, "roof_gray");
        for (int i = 0; i < 4; i++) for (int k = 0; k < 2; k++) s.Box(-6.35f + i * .95f, Back - .02f, 1.55f + k * .75f, .88f, .05f, .68f, "glass");
        foreach (float x in new[] { -4.6f, 0, 4.8f })
        {
            s.Box(x, 2.2f, 3.35f, 2.2f, .28f, .1f, "roof_gray");
            s.Box(x, 2.2f, 3.29f, 2, .16f, .06f, "white");
        }
    }

    /// <summary>A shelf full of paint, a board with tools, and what sprays it on.</summary>
    static void Paint(Shape s)
    {
        // the shelf with the paint
        const float left = -2.1f, wide = 4.3f;
        foreach (float x in new[] { left, left + wide }) s.Box(x, Back - .35f, 0, .07f, .5f, 2.75f, "gray");
        for (int row = 0; row < 3; row++)
        {
            float z = .55f + row * .8f;
            s.Box(left + wide / 2, Back - .35f, z, wide, .5f, .05f, "wood");
            for (int i = 0; i < 11; i++)
            {
                if ((i * 7 + row * 5) % 9 == 0) continue;                       // gaps
                float x = left + .28f + i * .375f, tall = (i + row) % 4 == 0 ? .3f : .38f;
                s.Cylinder(new(x, Back - .4f, z + .05f), .14f, tall, Paints[(i * 3 + row * 4) % Paints.Length], "chrome", sides: 18);
                s.Cylinder(new(x, Back - .4f, z + .05f + tall), .15f, .03f, "chrome", "hub", sides: 18);
            }
        }
        // a board with tools above a red chest
        s.Box(4.55f, Back - .06f, 1.45f, 2.7f, .06f, 1.35f, "wood");
        for (int i = 0; i < 6; i++)
        {
            s.Box(3.5f + i * .27f, Back - .12f, 1.75f, .06f, .05f, .55f + i % 3 * .1f, i % 2 == 0 ? "chrome" : "red");
            s.Box(3.5f + i * .27f, Back - .12f, 1.68f, .13f, .05f, .12f, "chrome");
        }
        s.Cylinder(new(5.45f, Back - .14f, 2.2f), .28f, .06f, "black", "black", 'y');
        s.Cylinder(new(5.45f, Back - .16f, 2.2f), .17f, .04f, "wood", "wood", 'y');
        s.Box(4.4f, Back - .5f, 0, 1.6f, .65f, 1.05f, "vermilion");
        for (int i = 0; i < 4; i++)
        {
            s.Box(4.4f, Back - .84f, .1f + i * .23f, 1.45f, .04f, .19f, "red");
            s.Box(4.4f, Back - .88f, .2f + i * .23f, .5f, .04f, .04f, "chrome");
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
    }

    /// <summary>A lift behind the car, a wall of tools, and tires.</summary>
    static void Repairs(Shape s)
    {
        // a lift with two posts
        foreach (float x in new[] { -2.15f, 2.05f })
        {
            s.Box(x, 2.2f, 0, .7f, .6f, .06f, "gray");
            s.Box(x, 2.3f, .06f, .36f, .3f, 3.1f, "blue");
            s.Box(x, 2.12f, .5f, .46f, .1f, .5f, "yellow");
            s.Box(x + (x < 0 ? .5f : -.5f), 2, .55f, .9f, .14f, .12f, "yellow");
        }
        s.Box(-.05f, 2.3f, 3.16f, 4.6f, .24f, .18f, "blue");
        // tools on the wall between the posts
        s.Box(-.05f, Back - .06f, 1.3f, 3.5f, .06f, 1.45f, "wood");
        for (int i = 0; i < 9; i++)
        {
            float x = -1.55f + i * .37f, tall = .85f - i % 5 * .12f;
            s.Box(x, Back - .12f, 2.6f - tall, .07f, .05f, tall, i % 3 == 0 ? "red" : i % 3 == 1 ? "chrome" : "blue");
            s.Box(x, Back - .12f, 2.5f - tall, .16f, .05f, .14f, "chrome");
        }
        // the bench below it
        s.Box(-.05f, Back - .42f, .82f, 3.7f, .7f, .08f, "wood");
        foreach (float x in new[] { -1.8f, 1.7f }) s.Box(x, Back - .42f, 0, .12f, .6f, .82f, "gray");
        s.Box(-1.1f, Back - .5f, .9f, .6f, .34f, .3f, "vermilion");
        s.Box(-1.1f, Back - .5f, 1.2f, .3f, .05f, .05f, "chrome");
        s.Cylinder(new(.9f, Back - .5f, .9f), .12f, .28f, "yellow", "gray", sides: 18);
        s.Cylinder(new(1.25f, Back - .45f, .9f), .1f, .22f, "teal", "gray", sides: 18);
        // racks with tires on the left and on the right
        foreach (float x in new[] { -4.6f, 4.75f })
        {
            foreach (float side in new[] { -1.15f, 1.15f }) s.Box(x + side, Back - .5f, 0, .07f, .6f, 2.5f, "gray");
            for (int row = 0; row < 2; row++)
            {
                s.Box(x, Back - .7f, .35f + row * 1.1f, 2.3f, .06f, .06f, "gray");
                s.Box(x, Back - .3f, .35f + row * 1.1f, 2.3f, .06f, .06f, "gray");
                for (int i = 0; i < 7; i++) s.Cylinder(new(x - 1.02f + i * .3f, Back - .5f, .83f + row * 1.1f), .42f, .22f, "tire", "tyre", 'x');
            }
        }
        // the red chest, a jack and an oil drum
        s.Box(-3.3f, 1.3f, .12f, .8f, .5f, .85f, "red");
        for (int i = 0; i < 4; i++) s.Box(-3.3f, 1.03f, .18f + i * .2f, .68f, .03f, .03f, "chrome");
        foreach (float x in new[] { -3.6f, -3 }) s.Cylinder(new(x, 1.3f, .06f), .06f, .06f, "black", "black", 'x', 12);
        s.Cylinder(new(3.3f, 1.9f, 0), .33f, .95f, "blue", "gray");
        s.Box(3.3f, 1.9f, .96f, .3f, .3f, .05f, "yellow");
    }

    /// <summary>Bars on the wall behind the car, wheels on racks, and a bench to weld on.</summary>
    static void Mods(Shape s)
    {
        // the board with the bars, in three colors
        s.Box(0, Back - .06f, 1.25f, 4.6f, .06f, 1.5f, "gray");
        for (int i = 0; i < 3; i++)
        {
            float x = -1.5f + i * 1.5f, y = Back - .2f;
            string paint = i == 0 ? "chrome" : i == 1 ? "yellow" : "vermilion";
            foreach (float z in new[] { 1.5f, 2.1f }) s.Cylinder(new(x - .62f, y, z), .055f, 1.24f, paint, paint, 'x', 14);
            foreach (float side in new[] { -.57f, .57f }) s.Cylinder(new(x + side, y, 1.5f), .055f, .6f, paint, paint, sides: 14);
            foreach (float side in new[] { -.22f, .22f })
            {
                s.Cylinder(new(x + side, y - .07f, 1.4f), .055f, 1.05f, paint, paint, sides: 14);
                s.Box(x + side, y - .14f, 1.65f, .13f, .08f, .3f, "black");
            }
            s.Cylinder(new(x - .25f, y - .07f, 2.45f), .055f, .5f, paint, paint, 'x', 14);
        }
        // the bench below them
        s.Box(0, Back - .42f, .78f, 4.2f, .7f, .08f, "wood");
        foreach (float x in new[] { -2, 2f }) s.Box(x, Back - .42f, 0, .12f, .6f, .78f, "gray");
        // wheels on the left and on the right, their hubs to the front
        foreach (float x in new[] { -4.7f, 4.85f })
        {
            foreach (float side in new[] { -1.15f, 1.15f }) s.Box(x + side, Back - .4f, 0, .07f, .6f, 2.7f, "gray");
            for (int row = 0; row < 3; row++)
            {
                s.Box(x, Back - .4f, .25f + row * .85f, 2.3f, .5f, .05f, "gray");
                for (int i = 0; i < 3; i++)
                {
                    s.Cylinder(new(x - .74f + i * .74f, Back - .62f, .65f + row * .85f), .34f, .3f, "tire", "tyre", 'y');
                    s.Cylinder(new(x - .74f + i * .74f, Back - .64f, .65f + row * .85f), .2f, .03f, "hub", "hub", 'y');
                }
            }
        }
        // the chest for the tools, and the two bottles of the welder
        s.Box(-3.2f, 1.5f, .08f, .8f, .5f, .9f, "yellow");
        for (int i = 0; i < 4; i++) s.Box(-3.2f, 1.23f, .16f + i * .21f, .68f, .03f, .03f, "chrome");
        for (int i = 0; i < 2; i++)
        {
            s.Cylinder(new(3.1f + i * .36f, 1.9f, .05f), .15f, 1.15f, i == 0 ? "red" : "blue", "gray", sides: 18);
            s.Cylinder(new(3.1f + i * .36f, 1.9f, 1.2f), .05f, .15f, "chrome", "chrome", sides: 12);
        }
    }

    /// <summary>In front of the pumps: the gas station as it stands in the town, with trees behind it.</summary>
    static Batch[] Station(ToGraphics graphics, Palette palette)
    {
        // the camera looks at the car from the side, and so the station stands at a slant behind it
        const float turn = -.62f;
        Copy At(float x, float y, float more = 0, Vector4 paint = default)
        {
            var (sin, cos) = MathF.SinCos(turn);
            (x, y) = (x + .6f, y + 9.3f);                                // from the middle of its front wall
            return new(new(x * cos - y * sin, x * sin + y * cos, 0, turn + more), paint);
        }
        var s = new Shape(palette);
        s.Box(0, 4, -.2f, 60, 34, .2f, "sidewalk", false);
        s.Box(0, 60, -.25f, 400, 400, .2f, "grass", false);
        s.Box(0, -20, -.19f, 60, 13.8f, .2f, "road", false);
        var trees = new[] { (-19f, 13f), (-13, 15.5f), (-7, 14), (0, 16), (6.5f, 14), (12.5f, 15.5f), (19, 13), (17, 5), (25, 9), (-26, 10), (31, 16), (-33, 15), (-29, 4), (-37, 7), (-24, 17), (-42, 12), (-31, 21), (-48, 5), (-40, 20) };
        return
        [
            new(s.Model(graphics), [At(0, 0)], true),
            new(new CelModel(graphics, CityFiles.Model("gasstand"), palette), [At(0, 0)], true),
            new(new CelModel(graphics, CityFiles.Model("tree_1_7"), palette), [.. trees.Where((_, i) => i % 2 == 0).Select((t, i) => At(t.Item1, t.Item2, i))], true),
            new(new CelModel(graphics, CityFiles.Model("tree_2_7"), palette), [.. trees.Where((_, i) => i % 2 == 1).Select((t, i) => At(t.Item1, t.Item2, i))], true),
        ];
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
