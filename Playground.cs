using System.Numerics;
using CityGen;

namespace CityCelTest;

/// <summary>
/// A place to try slopes, on the open land inside the ring of freeways: climbs of three steepnesses, a jump with a landing and one without,
/// a hill, a banked curve and an overpass, on level asphalt. South of them, and along the north edge, are bumps, stairs, a beam and the extreme
/// shapes: a big jump, a high platform, a half-pipe, a steep bank and a wall that throws the car up. Everything is made here, in meters from its own 0,0, where floats are finest.
/// No graphics: Faces and Edges say what to draw.
/// </summary>
public sealed class Playground
{
    /// <summary>Four corners, counterclockwise from outside. Lift: how much it is drawn in front of what it lies on. Round: the directions that light
    /// sees at the corners, where the shape is round and not flat.</summary>
    public readonly record struct Face(Vector3 A, Vector3 B, Vector3 C, Vector3 D, string Color, float Lift = 0, Vector3[]? Round = null);

    /// <summary>Its 0,0 in the city: far enough from every freeway that no fields, trees or hills are laid there.</summary>
    public static readonly Vector2 InCity = new(-80, 864);
    /// <summary>Where a click on the map puts the car: on the run-up, facing the big jump.</summary>
    public static readonly (Vector2 Position, float Heading) Start = (new(-60, 0), 0);
    static readonly Rect Pad = new(-75, -250, 185, 95);
    const double Rim = 3;                                        // width of the slope from the grass down to the asphalt

    public readonly Vector2 At;
    public readonly Terrain Terrain;
    readonly Layout _layout;
    readonly Layout.Section _shapes;                             // on the map
    public readonly List<Face> Faces = new();
    /// <summary>Outlines: a line, and the directions of the two faces that meet there.</summary>
    public readonly List<(Vector3 A, Vector3 B, Vector3 N0, Vector3 N1)> Edges = new();

    const string Top = "concrete", Wall = "block";
    const float Rail = .9f, RailHalf = .1f, Deck = .6f, Steepest = 65 * MathF.PI / 180;          // height and half width of a railing, thickness of a bridge, top of the half-pipe and of the wall

    public Playground(Vector2 at)
    {
        At = at;
        Terrain = new Terrain(at);
        var land = Pad.Grow(Rim);
        _layout = new Layout { Bounds = land, Start = (Start.Position.X, Start.Position.Y, Start.Heading) };
        var marks = _layout.Add("asphalt").Marks;
        _shapes = _layout.Add("shapes");
        marks.Add(new("road", land));
        marks.Add(new("dash", new(-70, -.08, 17, .08)));
        marks.Add(new("dash", new(-70, -16.08, -11, -15.92)));
        foreach (double x in new[] { -28.0, -19.6 }) marks.Add(new("line", new(x - .08, -88, x + .08, -6)));               // the road under the bridge
        marks.Add(new("dash", new(-23.88, -88, -23.72, -6)));

        Edge();
        Straight(new(18, 0), 0, 8, "orange", false, 5, (10, 16));                                            // the jump
        Straight(new(36, 0), 0, 11, "orange", true, 2, (5, 22), (4, 0), (12.8f, -9), (2, 0));                  // its landing
        Straight(new(-10, -16), 0, 7, "yellow", false, 3, (6, 10));                                            // a small one onto level ground
        Climb(16, 8, "green");
        Climb(27, 14, "yellow");
        Climb(38, 20, "red");
        Overpass(new(-60, -45), 9);
        Bank(new(120, 30), 30, 10, 18);
        Hill(new(110, -50), 24, 4);

        // along the north edge
        Stairs(new(-20, 62), 8);
        Straight(new(-40, 80), 0, 2.2f, "blue", true, 2, (6, 12), (26, 0), (6, -12), (2, 0));                  // the beam
        Wave(new(140, 82), 14, "red", 8 * MathF.Sin(Steepest), .25f, x => 8 - MathF.Sqrt(64 - x * x));          // the wall: a piece of a circle

        // the south field, in rows from west to east
        Row(-108, -56);
        Wave(new(-50, -108), 8, "green", 24, .1f, x => .025f * (1 - MathF.Cos(x * MathF.Tau)));                  // a washboard
        for (int i = 0; i < 3; i++)
        {
            float high = new[] { .06f, .1f, .15f }[i];
            Wave(new(-10 + i * 10, -108), 8, "yellow", 1.6f, .1f, x => high * (1 - MathF.Cos(x / 1.6f * MathF.Tau)) / 2);
        }
        Wave(new(40, -108), 8, "green", 48, .5f, x => .35f * (1 - MathF.Cos(x / 8 * MathF.Tau)));              // rollers

        Row(-125, -46);
        // Under one side's wheels. Any higher, and their sides would stop the body of the car
        Straight(new(-40, -123.9f), 0, 1.6f, "yellow", false, 1, (3.3f, 10));
        Straight(new(-8, -126.1f), 0, 1.6f, "yellow", true, 1, (3.3f, 10), (12, 0), (3.3f, -10), (1, 0));
        Wave(new(40, -125), 8, "blue", 36, .5f, x => 1 - MathF.Cos(x / 36 * MathF.Tau));                       // a crest: the car is light over it from 65 km/h
        Twist(new(108, -125), 12, 5, 3);

        Row(-145, 20);
        Straight(new(25, -145), 0, 10, "red", false, 6, (8, 12), (12, 24));                                    // the big jump
        Straight(new(67, -145), 0, 13, "red", true, 4, (9, 24), (10, 0), (22, -11), (4, 0));                   // its landing

        Row(-168, -66);
        Straight(new(-62, -168), 0, 10, "vermilion", false, 3, (40, 15), (30, 0));                             // a high platform, that ends in a drop
        Straight(new(80, -168), 0, 10, "red", true, 2, (9, 37), (6, 0), (9, -37), (3, 0));                     // too steep to climb without speed

        HalfPipe(new(-50, -203), 70, 4, 7);
        Row(-237, 125);
        Bank(new(130, -220), 17, 10, 35);                                                                    // comes back into the half-pipe

        void Row(double y, double to) => marks.Add(new("dash", new(-70, y - .08, to, y + .08)));
    }

    /// <summary>Puts it into a city, as one more place on the land.</summary>
    public Region AddTo(Region region)
    {
        region.Plan.Hubs.Add(new Plan { Name = "Playground", Title = "練習場", X = At.X, Y = At.Y });
        region.Hubs.Add(_layout.Moved(At.X, At.Y));
        return region;
    }

    /// <summary>All around, from the asphalt up to the grass, which lies as high as a curb.</summary>
    void Edge()
    {
        var r = Pad.Grow(Rim);
        var inner = new Vector3[] { new((float)Pad.X0, (float)Pad.Y0, 0), new((float)Pad.X1, (float)Pad.Y0, 0), new((float)Pad.X1, (float)Pad.Y1, 0), new((float)Pad.X0, (float)Pad.Y1, 0) };
        var outer = new Vector3[] { new((float)r.X0, (float)r.Y0, GroundMap.Curb), new((float)r.X1, (float)r.Y0, GroundMap.Curb), new((float)r.X1, (float)r.Y1, GroundMap.Curb), new((float)r.X0, (float)r.Y1, GroundMap.Curb) };
        const int parts = 20;
        for (int side = 0; side < 4; side++)
            for (int i = 0; i < parts; i++)
            {
                Vector3 On(Vector3[] c, int k) => k == parts ? c[(side + 1) % 4] : Vector3.Lerp(c[side], c[(side + 1) % 4], (float)k / parts);
                Vector3 a = On(outer, i), b = On(outer, i + 1), c = On(inner, i + 1), d = On(inner, i);
                Terrain.Surface(a, b, c, d);
                Faces.Add(new(a, b, c, d, Top, .01f));
            }
    }

    void Climb(float y, float degrees, string color)
    {
        float length = 3 / MathF.Tan(degrees * MathF.PI / 180);
        Straight(new(-20, y), 0, 8, color, true, 2, (length, degrees), (10, 0), (length, -degrees), (2, 0));
    }

    // ------------------------------------------------------------ shapes
    /// <summary>Height along a row of slopes, every half meter. Each slope bends into the next over some meters.</summary>
    static List<(float Along, float Z)> Profile(float bend, params (float Length, float Degrees)[] slopes)
    {
        const float step = .5f;
        var points = new List<(float, float)> { (0, 0) };
        float along = 0, z = 0, before = 0;
        foreach (var (length, degrees) in slopes)
        {
            float slope = MathF.Tan(degrees * MathF.PI / 180);
            int n = (int)MathF.Ceiling(length / step);
            for (int i = 0; i < n; i++)
            {
                float a = length * i / n, b = length * (i + 1) / n;
                z += (At(a) + At(b)) / 2 * (b - a);
                points.Add((along + b, MathF.Abs(z) < .002f ? 0 : z));
            }
            float At(float s) => before + (slope - before) * Math.Min(s / bend, 1);
            along += length;
            before = slope;
        }
        return points;
    }

    /// <summary>A straight ramp that begins at the middle of its foot. down: it comes back to the ground instead of ending in the air.</summary>
    void Straight(Vector2 foot, float heading, float width, string color, bool down, float bend, params (float, float)[] slopes)
    {
        var ahead = new Vector2(MathF.Cos(heading), MathF.Sin(heading));
        var left = new Vector2(-ahead.Y, ahead.X) * (width / 2);
        var profile = Profile(bend, slopes);
        if (down) while (profile.Count > 2 && profile[^2].Z <= .002f) profile.RemoveAt(profile.Count - 1);
        Ribbon(profile.Select(p => (new Vector3(foot + ahead * p.Along + left, p.Z), new Vector3(foot + ahead * p.Along - left, p.Z))).ToList(), color);
    }

    /// <summary>As Straight, eastward and with any heights. step: between two of them.</summary>
    void Wave(Vector2 foot, float width, string color, float length, float step, Func<float, float> high)
    {
        int n = (int)MathF.Round(length / step);
        Ribbon(Enumerable.Range(0, n + 1).Select(i =>
        {
            float x = length * i / n, z = high(x);
            return (new Vector3(foot.X + x, foot.Y + width / 2, z < .001f ? 0 : z), new Vector3(foot.X + x, foot.Y - width / 2, z < .001f ? 0 : z));
        }).ToList(), color);
    }

    /// <summary>Steps up, each higher than the one before it, and equal ones down again.</summary>
    void Stairs(Vector2 foot, float width)
    {
        var points = new List<(Vector3, Vector3)>();
        float x = foot.X, z = 0;
        void To(float toX, float toZ)
        {
            (x, z) = (toX, toZ);
            points.Add((new(x, foot.Y + width / 2, z), new(x, foot.Y - width / 2, z)));
        }
        To(x, 0);
        foreach (float up in new[] { .08f, .11f, .14f, .17f, .2f, .23f }) { To(x, z + up); To(x + 2.5f, z); }
        To(x + 4, z);
        float down = z / 6;
        for (int i = 5; i >= 0; i--) { To(x, down * i); if (i > 0) To(x + 1.2f, z); }
        Ribbon(points, "orange");
    }

    /// <summary>A ramp whose left edge rises ever more and whose right edge stays low: it throws the car up and rolls it to the right. In short pieces, as each is two flat triangles.</summary>
    void Twist(Vector2 foot, float length, float width, float high) =>
        Ribbon(Enumerable.Range(0, 97).Select(i =>
        {
            float t = i / 96f, x = foot.X + length * t;
            return (new Vector3(x, foot.Y + width / 2, high * t * t), new Vector3(x, foot.Y - width / 2, .3f * t * t));
        }).ToList(), "vermilion");

    /// <summary>Eastward, open at both ends: level in the middle, and on both sides a piece of a circle up to the steepest slope. foot: the middle of its west end.</summary>
    void HalfPipe(Vector2 foot, float length, float level, float radius)
    {
        const int parts = 14, pieces = 35;
        // across, from the left edge to the right one: place, height and the direction that light sees
        var across = Enumerable.Range(-parts, 2 * parts + 1).Select(i =>
        {
            var (s, c) = MathF.SinCos(Steepest * i / parts);
            return (Y: foot.Y - MathF.Sign(i) * level - radius * s, Z: radius * (1 - c), Up: new Vector3(0, s, c));
        }).ToList();
        across.Insert(parts, across[parts] with { Y = foot.Y + level });
        across[parts + 1] = across[parts + 1] with { Y = foot.Y - level };
        Vector3 At(int i, int k) => new(foot.X + length * k / pieces, across[i].Y, across[i].Z);
        for (int k = 0; k < pieces; k++)
        {
            for (int i = 0; i + 1 < across.Count; i++)
            {
                if (i == parts) continue;                                                                  // the asphalt itself
                Vector3 a = At(i + 1, k), b = At(i + 1, k + 1), c = At(i, k + 1), d = At(i, k);
                Terrain.Surface(a, b, c, d);
                Faces.Add(new(a, b, c, d, Top, .01f, new[] { across[i + 1].Up, across[i + 1].Up, across[i].Up, across[i].Up }));
                if (k == 0) Outside(d, a);
                if (k == pieces - 1) Outside(b, c);
            }
            foreach (var (i, side) in new[] { (0, 1), (across.Count - 1, -1) })
            {
                Vector3 a = At(i, side > 0 ? k + 1 : k), b = At(i, side > 0 ? k : k + 1), inner = new(0, across[i == 0 ? 1 : i - 1].Y - across[i].Y, across[i == 0 ? 1 : i - 1].Z - across[i].Z);
                Outside(a, b);
                inner = Vector3.Normalize(inner) * .35f;
                Faces.Add(side > 0 ? new(b + inner, a + inner, a, b, "blue", .03f) : new(a, b, b + inner, a + inner, "blue", .03f));
            }
            if (k > 0)
                for (int i = 0; i + 1 < across.Count; i++)
                    if (i != parts)
                    {
                        var x = Vector3.UnitX * .06f;
                        Faces.Add(new(At(i + 1, k) - x, At(i + 1, k) + x, At(i, k) + x, At(i, k) - x, "paint", .03f));
                    }
        }
        Show("blue", At(0, 0), At(parts, pieces));
        Show("blue", At(parts + 1, 0), At(across.Count - 1, pieces));

        // a and b: an upper edge, with the outside to the right
        void Outside(Vector3 a, Vector3 b)
        {
            Vector3 c = a with { Z = 0 }, d = b with { Z = 0 };
            var n = Up(c, d, b, a);
            Faces.Add(new(c, d, b, a, Wall));
            Edges.Add((a, b, Vector3.UnitZ, n));
            Terrain.Side(a, b);
        }
    }

    /// <summary>A road through pairs of points, left and right. It is solid down to the ground, but for the part between open, which is a bridge.</summary>
    void Ribbon(List<(Vector3 L, Vector3 R)> p, string color, Func<int, bool>? open = null)
    {
        open ??= _ => false;
        float since = 0;
        for (int i = 0; i + 1 < p.Count; i++)
        {
            var (l0, r0) = p[i];
            var (l1, r1) = p[i + 1];
            Terrain.Surface(r0, r1, l1, l0);
            if (i % 3 == 0) Show(color, l0, r0, p[Math.Min(i + 3, p.Count - 1)].L, p[Math.Min(i + 3, p.Count - 1)].R);
            // drawn as flat faces: narrow ones where the road twists, to lie less than 1 cm from the round surface that carries the car
            int strips = Math.Max((int)MathF.Ceiling(MathF.Abs(l0.Z - l1.Z + r1.Z - r0.Z) / 4 / .01f), 1);
            for (int k = 0; k < strips; k++)
            {
                float from = (float)k / strips, to = (k + 1f) / strips;
                Faces.Add(new(Vector3.Lerp(r0, l0, from), Vector3.Lerp(r1, l1, from), Vector3.Lerp(r1, l1, to), Vector3.Lerp(r0, l0, to), Top, .01f));
            }
            var up = Up(r0, r1, l1, l0);
            // a colored stripe along both edges, and a thin line across every 2 m, closer together where it is seen from below
            Vector3 a0 = Vector3.Normalize(l0 - r0), a1 = Vector3.Normalize(l1 - r1);
            Faces.Add(new(r0, r1, r1 + a1 * .35f, r0 + a0 * .35f, color, .03f));
            Faces.Add(new(l0 - a0 * .35f, l1 - a1 * .35f, l1, l0, color, .03f));
            since += Vector3.Distance((l0 + r0) / 2, (l1 + r1) / 2);
            if (since >= 1.99f)
            {
                since = 0;
                Vector3 back = Vector3.Normalize(l0 + r0 - l1 - r1) * .12f, x = r1 + a1 * .35f, y = l1 - a1 * .35f;
                Faces.Add(new(x + back, x, y, y + back, "paint", .03f));
            }

            bool bridge = open(i);
            Side(r0, r1, up, bridge);
            Side(l1, l0, up, bridge);
            if (bridge)
            {
                var d = -Vector3.UnitZ * Deck;
                Faces.Add(new(l0 + d, l1 + d, r1 + d, r0 + d, Wall));
            }
            // where solid ground ends below a bridge
            if (!bridge && i + 2 < p.Count && open(i + 1)) End(r1, l1, Deck);
            if (bridge && !open(i + 1)) End(l1, r1, Deck);
        }
        End(p[0].L, p[0].R, 0);
        End(p[^1].R, p[^1].L, 0);

        // a and b: an upper edge, with the outside to the right
        void Side(Vector3 a, Vector3 b, Vector3 up, bool bridge)
        {
            if (a.Z <= 0 && b.Z <= 0 || a.X == b.X && a.Y == b.Y) return;                               // nothing there, or a step up
            Vector3 c = Bottom(a), d = Bottom(b);
            var n = Up(c, d, b, a);
            Faces.Add(new(c, d, b, a, Wall));
            Edges.Add((a, b, up, n));
            if (bridge) Edges.Add((c, d, n, -Vector3.UnitZ)); else Terrain.Side(a, b);
            Vector3 Bottom(Vector3 v) => v with { Z = bridge ? v.Z - Deck : 0 };
        }

        void End(Vector3 a, Vector3 b, float below)
        {
            if (a.Z <= .01f && b.Z <= .01f) return;
            Vector3 lower = Vector3.UnitZ * below, c = a with { Z = 0 }, d = b with { Z = 0 };
            var n = Up(c, d, b, a);
            Faces.Add(new(c, d, b - lower, a - lower, Wall));
            Edges.Add((a - lower, b - lower, below > 0 ? n : Vector3.UnitZ, n));
            foreach (var v in new[] { a, b }) if (v.Z > .05f) Edges.Add((v with { Z = 0 }, v - lower, n, n));
            Terrain.Side(a, b);
        }
    }

    /// <summary>On the map: the land around these points, in a color.</summary>
    void Show(string color, params Vector3[] p) => _shapes.Marks.Add(new("ramp_" + color, new(p.Min(v => v.X), p.Min(v => v.Y), p.Max(v => v.X), p.Max(v => v.Y))));

    static Vector3 Up(Vector3 a, Vector3 b, Vector3 c, Vector3 d) => Vector3.Normalize(Vector3.Cross(c - a, d - b));

    void Overpass(Vector2 foot, float width)
    {
        const float degrees = 11, high = 4.6f, deck = 24;
        float length = high / MathF.Tan(degrees * MathF.PI / 180);
        var profile = Profile(2, (length, degrees), (deck, 0), (length, -degrees), (2, 0));
        while (profile[^2].Z <= .002f) profile.RemoveAt(profile.Count - 1);
        var points = profile.Select(p => (L: new Vector3(foot.X + p.Along, foot.Y + width / 2, p.Z), R: new Vector3(foot.X + p.Along, foot.Y - width / 2, p.Z))).ToList();
        float middle = foot.X + length + deck / 2;
        Ribbon(points, "blue", i => i + 1 < points.Count && MathF.Abs((points[i].L.X + points[i + 1].L.X) / 2 - middle) < 8);
        for (int i = 0; i + 1 < points.Count; i++)
            if (points[i].L.Z > 1 && points[i + 1].L.Z > 1)
            {
                bool first = points[i - 1].L.Z <= 1, last = points[i + 2].L.Z <= 1;
                Beam(points[i].L - Vector3.UnitY * .12f, points[i + 1].L - Vector3.UnitY * .12f, first, last);
                Beam(points[i].R + Vector3.UnitY * .12f, points[i + 1].R + Vector3.UnitY * .12f, first, last);
            }
    }

    /// <summary>A piece of a concrete railing.</summary>
    void Beam(Vector3 a, Vector3 b, bool first, bool last)
    {
        Terrain.Railing(a, b, Rail, RailHalf);
        var way = Vector3.Normalize(b - a);
        Vector3 side = Vector3.Normalize(new Vector3(-way.Y, way.X, 0)) * RailHalf, up = Vector3.UnitZ * Rail;
        Faces.Add(new(b + side, a + side, a + side + up, b + side + up, "white"));
        Faces.Add(new(a - side, b - side, b - side + up, a - side + up, "white"));
        Faces.Add(new(a - side + up, b - side + up, b + side + up, a + side + up, "white"));
        foreach (var s in new[] { side, -side })
        {
            Edges.Add((a + s + up, b + s + up, Vector3.UnitZ, Vector3.Normalize(s)));
            Edges.Add((a + s, b + s, Vector3.Normalize(s), Vector3.Normalize(s)));
        }
        if (first) Cap(a + side, a - side, -way);
        if (last) Cap(b - side, b + side, way);
        void Cap(Vector3 c, Vector3 d, Vector3 n)
        {
            Faces.Add(new(c, d, d + up, c + up, "white"));
            foreach (var (e, f) in new[] { (c, c + up), (d, d + up), (c + up, d + up) }) Edges.Add((e, f, n, n));
        }
    }

    /// <summary>Half a circle to the left, from heading east to heading west. The bank grows over the first eighth of a circle and goes back over the last.</summary>
    void Bank(Vector2 middle, float radius, float width, float degrees)
    {
        var points = new List<(Vector3, Vector3)>();
        for (int i = 0; i <= 72; i++)
        {
            float a = (-90 + i * 2.5f) * MathF.PI / 180, ease = Math.Clamp(Math.Min(i, 72 - i) / 18f, 0, 1);
            var way = new Vector2(MathF.Cos(a), MathF.Sin(a));
            float high = width * MathF.Tan(degrees * MathF.PI / 180) * ease * ease * (3 - 2 * ease);
            points.Add((new(middle + way * (radius - width / 2), 0), new(middle + way * (radius + width / 2), high)));
        }
        Ribbon(points, "vermilion");
    }

    /// <summary>A round hill, steepest half way up, with a line around it for every meter of height.</summary>
    void Hill(Vector2 middle, float radius, float high)
    {
        const int rings = 24, sides = 48;
        float High(float r) => high * (1 + MathF.Cos(MathF.PI * Math.Min(r / radius, 1))) / 2;
        Vector3 At(float r, int side)
        {
            float a = side * MathF.Tau / sides;
            return new(middle.X + r * MathF.Cos(a), middle.Y + r * MathF.Sin(a), High(r));
        }
        Vector3 Out(float r, int side)
        {
            float a = side * MathF.Tau / sides, slope = -high * MathF.PI / radius / 2 * MathF.Sin(MathF.PI * r / radius);
            return Vector3.Normalize(new(-slope * MathF.Cos(a), -slope * MathF.Sin(a), 1));
        }
        for (int s = 0; s < sides / 4; s++) Show("field", At(radius, s), At(radius, s + sides / 2));
        for (int k = 0; k < rings; k++)
            for (int s = 0; s < sides; s++)
            {
                float inner = radius * k / rings, outer = radius * (k + 1) / rings;
                Vector3 a = At(inner, s), b = At(outer, s), c = At(outer, s + 1), d = At(inner, s + 1);
                Terrain.Surface(a, b, c, d);
                Faces.Add(new(a, b, c, d, "field", .01f, new[] { Out(inner, s), Out(outer, s), Out(outer, s + 1), Out(inner, s + 1) }));
            }
        for (float z = high - .5f; z > 0; z -= 1)
        {
            float r = radius * MathF.Acos(2 * z / high - 1) / MathF.PI;
            for (int s = 0; s < sides; s++) Faces.Add(new(At(r - .1f, s), At(r + .1f, s), At(r + .1f, s + 1), At(r - .1f, s + 1), "paint", .04f));
        }
    }
}
