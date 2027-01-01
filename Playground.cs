using System.Numerics;
using CityGen;

namespace CityCelTest;

/// <summary>
/// A place to try slopes, on the open land inside the ring of freeways: climbs of three steepnesses, a jump with a landing and one without,
/// a hill, a banked curve and an overpass, on level asphalt. South of them, and along the north edge, are bumps, stairs, a beam and the extreme
/// shapes: a big jump, a high platform, a half-pipe, a steep bank and a wall that throws the car up. Further north stand decks on three levels. Everything is made here, in meters from its own 0,0, where floats are finest.
/// No graphics: Faces and Edges say what to draw.
/// </summary>
public sealed class Playground
{
    /// <summary>Four corners, counterclockwise from outside. Lift: how much it is drawn in front of what it lies on. Round: the directions that light
    /// sees at the corners, where the shape is round and not flat.</summary>
    public readonly record struct Face(Vector3 A, Vector3 B, Vector3 C, Vector3 D, string Color, float Lift = 0, Vector3[]? Round = null);

    /// <summary>Its 0,0 in the city: far enough from every freeway that no fields, trees or hills are laid there.</summary>
    public static readonly Vector2 InCity = new(2450, -1850);
    /// <summary>Where a click on the map puts the car: on the run-up, facing the big jump.</summary>
    public static readonly (Vector2 Position, float Heading) Start = (new(-60, 0), 0);
    static readonly Rect Pad = new(-205, -250, 185, 225);
    /// <summary>m. Cars leave it fast, off the ramps and over its edge: around it nothing stands that stops one.</summary>
    public const double Free = 100;
    /// <summary>Is a place of the land on it or that close to it?</summary>
    public static bool Near(double x, double y) => Pad.Grow(Rim + Free).Contains(x - InCity.X, y - InCity.Y);
    /// <summary>Where the road from Sakura arrives, on the east side: the middle of it and half its width. city.txt has it as Playground.Iriguchi.</summary>
    const float Gate = -20, GateHalf = 3.5f;
    const double Rim = 3;                                        // width of the slope from the grass down to the asphalt

    public readonly Vector2 At;
    public readonly Terrain Terrain;
    Layout _layout = null!;
    Layout.Section _shapes = null!;                              // on the map
    public readonly List<Face> Faces = new();
    /// <summary>Outlines: a line, and the directions of the two faces that meet there.</summary>
    public readonly List<(Vector3 A, Vector3 B, Vector3 N0, Vector3 N1)> Edges = new();

    const string Top = "concrete", Wall = "block";
    const float Rail = .9f, RailHalf = .1f, Deck = .6f, Steepest = 65 * MathF.PI / 180;          // height and half width of a railing, thickness of a bridge, top of the half-pipe and of the wall

    public Playground(Vector2 at) : this(at, new Terrain(at)) { foreach (var _ in Make()) { } }
    Playground(Vector2 at, Terrain terrain) => (At, Terrain) = (at, terrain);

    /// <summary>The same in short steps, see Beside.</summary>
    public static IEnumerable<Playground?> Steps(Vector2 at)
    {
        var made = new Playground(at, new Terrain(at));
        foreach (var _ in made.Make()) yield return null;
        yield return made;
    }

    IEnumerable<object?> Make()
    {
        var land = Pad.Grow(Rim);
        _layout = new Layout { Levels = 3, Bounds = land, Start = (Start.Position.X, Start.Position.Y, Start.Heading) };
        var marks = _layout.Add("asphalt").Marks;
        _shapes = _layout.Add("shapes");
        marks.Add(new("road", land));
        marks.Add(new("dash", new(-70, -.08, 17, .08)));
        marks.Add(new("dash", new(-70, -16.08, -11, -15.92)));
        foreach (double x in new[] { -28.0, -19.6 }) marks.Add(new("line", new(x - .08, -88, x + .08, -6)));               // the road under the bridge
        marks.Add(new("dash", new(-23.88, -88, -23.72, -6)));

        marks.Add(new("dash", new(148, Gate - .07, Pad.X1 + Rim, Gate + .07)));                          // the road from Sakura, on to the open middle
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
        yield return null;

        // along the north edge
        Stairs(new(-20, 62), 8);
        Straight(new(-40, 80), 0, 2.2f, "blue", true, 2, (6, 12), (26, 0), (6, -12), (2, 0));                  // the beam
        Wave(new(140, 82), 14, "red", 8 * MathF.Sin(Steepest), .25f, x => 8 - MathF.Sqrt(64 - x * x));          // the wall: a piece of a circle
        yield return null;

        // the south field, in rows from west to east
        Row(-108, -56);
        Wave(new(-50, -108), 8, "green", 24, .1f, x => .025f * (1 - MathF.Cos(x * MathF.Tau)));                  // a washboard
        for (int i = 0; i < 3; i++)
        {
            float high = new[] { .06f, .1f, .15f }[i];
            Wave(new(-10 + i * 10, -108), 8, "yellow", 1.6f, .1f, x => high * (1 - MathF.Cos(x / 1.6f * MathF.Tau)) / 2);
        }
        Wave(new(40, -108), 8, "green", 48, .5f, x => .35f * (1 - MathF.Cos(x / 8 * MathF.Tau)));              // rollers
        yield return null;

        Row(-125, -46);
        // Under one side's wheels. Any higher, and their sides would stop the body of the car
        Straight(new(-40, -123.9f), 0, 1.6f, "yellow", false, 1, (3.3f, 10));
        Straight(new(-8, -126.1f), 0, 1.6f, "yellow", true, 1, (3.3f, 10), (12, 0), (3.3f, -10), (1, 0));
        Wave(new(40, -125), 8, "blue", 36, .5f, x => 1 - MathF.Cos(x / 36 * MathF.Tau));                       // a crest: the car is light over it from 65 km/h
        Twist(new(108, -125), 12, 5, 3);
        yield return null;

        Row(-145, 20);
        Straight(new(25, -145), 0, 10, "red", false, 6, (8, 12), (12, 24));                                    // the big jump
        Straight(new(67, -145), 0, 13, "red", true, 4, (9, 24), (10, 0), (22, -11), (4, 0));                   // its landing
        yield return null;

        Row(-168, -66);
        Straight(new(-62, -168), 0, 10, "vermilion", false, 3, (40, 15), (30, 0));                             // a high platform, that ends in a drop
        Straight(new(80, -168), 0, 10, "red", true, 2, (9, 37), (6, 0), (9, -37), (3, 0));                     // too steep to climb without speed
        yield return null;

        HalfPipe(new(-50, -203), 70, 4, 7);
        Row(-237, 125);
        Bank(new(130, -220), 17, 10, 35);                                                                    // comes back into the half-pipe
        yield return null;

        foreach (var _ in Levels()) yield return null;
        Bowl();
        yield return null;

        void Row(double y, double to) => marks.Add(new("dash", new(-70, y - .08, to, y + .08)));
    }

    /// <summary>Its hub in a plan: the one that is there already, with the road that leads to it, or else a new one.</summary>
    public static void Enter(RegionPlan plan, Vector2 at)
    {
        if (!plan.Hubs.Exists(h => h.Name == Name && h.Pad != null)) plan.Hubs.Add(new() { Name = Name, Title = "練習場", X = at.X, Y = at.Y });
    }
    const string Name = "Playground";

    /// <summary>Puts it into a city: onto its pad there, or as one more place on the land.</summary>
    public Region AddTo(Region region)
    {
        if (region.Plan.Hubs.FindIndex(h => h.Name == Name && h.Pad != null) is var pad and >= 0)
        {
            region.Hubs[pad] = _layout.Moved(At.X, At.Y);
            region.Raise(pad);
            return region;
        }
        Enter(region.Plan, At);
        region.Hubs.Add(_layout.Moved(At.X, At.Y));
        region.Raise(region.Hubs.Count - 1);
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
                void Slope(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
                {
                    Terrain.Surface(a, b, c, d);
                    Faces.Add(new(a, b, c, d, Top, .01f));
                }
                if (side != 1 || b.Y < Gate - GateHalf || a.Y > Gate + GateHalf) { Slope(a, b, c, d); continue; }
                // level where the road comes in, with the sides of that gap run out over a little more
                const float ends = 1.5f;
                if (a.Y < Gate - GateHalf - ends)
                {
                    float y = Gate - GateHalf - ends;
                    Slope(a, new(b.X, y, b.Z), new(c.X, y, 0), d);
                    Slope(new(b.X, y, b.Z), new(b.X, y + ends, 0), new(c.X, y + ends, 0), new(c.X, y, 0));
                }
                if (b.Y > Gate + GateHalf + ends)
                {
                    float y = Gate + GateHalf + ends;
                    Slope(new(a.X, y, a.Z), b, c, new(d.X, y, 0));
                    Slope(new(a.X, y - ends, 0), new(a.X, y, a.Z), new(d.X, y, 0), new(d.X, y - ends, 0));
                }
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

    /// <summary>A road through pairs of points, left and right. It is solid down to the ground, but for the part between open, which is a bridge.
    /// ground: the height it stands on. joins: its end meets a level, so there is no wall. solid: the sides of a bridge stop a car that flies into them.</summary>
    void Ribbon(List<(Vector3 L, Vector3 R)> p, string color, Func<int, bool>? open = null, float ground = 0, bool joins = false, bool solid = false)
    {
        open ??= _ => false;
        float since = 0;
        for (int i = 0; i + 1 < p.Count; i++)
        {
            var (l0, r0) = p[i];
            var (l1, r1) = p[i + 1];
            Terrain.Surface(r0, r1, l1, l0);
            if (i % 3 == 0) Show(color, new Slab(r0, p[Math.Min(i + 3, p.Count - 1)].R, p[Math.Min(i + 3, p.Count - 1)].L, l0, false));
            // drawn as flat faces: narrow ones where the road twists, to lie less than 1 cm from the round surface that carries the car
            int strips = Math.Max((int)MathF.Ceiling(MathF.Abs(l0.Z - l1.Z + r1.Z - r0.Z) / 4 / .01f), 1);
            for (int k = 0; k < strips; k++)
            {
                float from = (float)k / strips, to = (k + 1f) / strips;
                Faces.Add(new(Vector3.Lerp(r0, l0, from), Vector3.Lerp(r1, l1, from), Vector3.Lerp(r1, l1, to), Vector3.Lerp(r0, l0, to), Top, .01f,
                    strips == 1 ? null : new[] { Light(i, from), Light(i + 1, from), Light(i + 1, to), Light(i, to) }));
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
                Vector3 backR = Vector3.Normalize(r0 - r1) * .12f, backL = Vector3.Normalize(l0 - l1) * .12f, x = r1 + a1 * .35f, y = l1 - a1 * .35f;
                Faces.Add(new(x + backR, x, y, y + backL, "paint", .03f));
            }

            bool bridge = open(i);
            Side(r0, r1, up, bridge);
            Side(l1, l0, up, bridge);
            if (bridge)
            {
                Terrain.OpenBelow(r0, r1, l1, l0, Deck);
                var d = -Vector3.UnitZ * Deck;
                Faces.Add(new(l0 + d, l1 + d, r1 + d, r0 + d, Wall));
            }
            // where solid ground ends below a bridge
            if (!bridge && i + 2 < p.Count && open(i + 1)) End(r1, l1, Deck);
            if (bridge && !open(i + 1)) End(l1, r1, Deck);
        }
        End(p[0].L, p[0].R, 0);
        if (!joins) End(p[^1].R, p[^1].L, 0);

        // the direction that light sees at a pair of points, this far from the right one to the left one
        Vector3 Light(int k, float across)
        {
            var (before, after) = (p[Math.Max(k - 1, 0)], p[Math.Min(k + 1, p.Count - 1)]);
            return Vector3.Normalize(Vector3.Cross(Vector3.Lerp(after.R - before.R, after.L - before.L, across), p[k].L - p[k].R));
        }

        // a and b: an upper edge, with the outside to the right
        void Side(Vector3 a, Vector3 b, Vector3 up, bool bridge)
        {
            if (a.Z <= ground && b.Z <= ground || a.X == b.X && a.Y == b.Y) return;                               // nothing there, or a step up
            Vector3 c = Bottom(a), d = Bottom(b);
            var n = Up(c, d, b, a);
            Faces.Add(new(c, d, b, a, Wall));
            Edges.Add((a, b, up, n));
            if (bridge) Edges.Add((c, d, n, -Vector3.UnitZ)); else Terrain.Side(a, b, ground);
            if (bridge && solid) Terrain.Side(a, b, Math.Min(c.Z, d.Z));
            Vector3 Bottom(Vector3 v) => v with { Z = bridge ? v.Z - Deck : ground };
        }

        void End(Vector3 a, Vector3 b, float below)
        {
            if (a.Z <= ground + .01f && b.Z <= ground + .01f) return;
            Vector3 lower = Vector3.UnitZ * below, c = a with { Z = ground }, d = b with { Z = ground };
            var n = Up(c, d, b, a);
            Faces.Add(new(c, d, b - lower, a - lower, Wall));
            Edges.Add((a - lower, b - lower, below > 0 ? n : Vector3.UnitZ, n));
            foreach (var v in new[] { a, b }) if (v.Z > ground + .05f) Edges.Add((v with { Z = ground }, v - lower, n, n));
            Terrain.Side(a, b, ground);
        }
    }

    // ------------------------------------------------------------ the derby
    /// <summary>The middle of the bowl for the demolition derby, west of the start, and half the width and length of its level floor.</summary>
    public static readonly Vector2 Derby = new(-140, -60);
    public const float DerbyWide = 41, DerbyLong = 61;
    /// <summary>For how many cars the derby has places free of loose things, and m around the middle of each place in which nothing loose stands: a car turned any way, and a meter more.</summary>
    public const int DerbyCars = 8;
    public const float DerbyClear = 4;
    /// <summary>Where its pillars stand, from its middle: with open lanes between them, and none in the way in.</summary>
    public static readonly Vector2[] DerbyPillars = [new(-14, 8), new(14, -8), new(24, 30), new(-24, 30), new(24, -30), new(-24, -30), new(0, 46), new(0, -46)];

    /// <summary>A point of an oval around the middle of the bowl, that is this share of the floor's size.</summary>
    public static Vector2 OnDerby(float angle, float share = 1) => Derby + new Vector2(DerbyWide * MathF.Cos(angle), DerbyLong * MathF.Sin(angle)) * share;

    /// <summary>
    /// An oval bowl: the asphalt is its floor, and all around a bank rises as a piece of a circle, up to 45 degrees at its rim. It is open in the east,
    /// toward the start. On the floor stand a few pillars, and Things has what is pushed around between them.
    /// </summary>
    void Bowl()
    {
        const int around = 120, parts = 8, gate = 2;                                                       // pieces of the bank, and those left out on each side of the way in
        const float radius = 20, steepest = MathF.PI / 4, stripe = .6f;
        Vector3 Out(int i)
        {
            float t = i * MathF.Tau / around;
            return new(Vector2.Normalize(new(MathF.Cos(t) / DerbyWide, MathF.Sin(t) / DerbyLong)), 0);
        }
        Vector3 At(int i, float k)
        {
            var (s, c) = MathF.SinCos(steepest * k / parts);
            return new Vector3(OnDerby(i * MathF.Tau / around), 0) + Out(i) * (radius * s) + Vector3.UnitZ * (radius * (1 - c));
        }
        Vector3 Light(int i, int k)
        {
            var (s, c) = MathF.SinCos(steepest * k / parts);
            return -Out(i) * s + Vector3.UnitZ * c;
        }
        for (int i = gate; i < around - gate; i++)
        {
            for (int k = 0; k < parts; k++)
            {
                Vector3 a = At(i, k), b = At(i, k + 1), c = At(i + 1, k + 1), d = At(i + 1, k);
                Terrain.Surface(a, b, c, d);
                Faces.Add(new(a, b, c, d, Top, .01f, new[] { Light(i, k), Light(i, k + 1), Light(i + 1, k + 1), Light(i + 1, k) }));
                if (i == gate) Outside(a, b);
                if (i == around - gate - 1) Outside(c, d);
                // a thin line up the bank every 10 pieces
                if (i % 10 == 0 && i > gate)
                {
                    var x = Vector3.Normalize(d - a) * .06f;
                    Faces.Add(new(a - x, b - x, b + x, a + x, "paint", .03f));
                }
            }
            Outside(At(i, parts), At(i + 1, parts));
            string color = i / 5 % 2 == 0 ? "red" : "white";
            Faces.Add(new(At(i, parts - stripe), At(i, parts), At(i + 1, parts), At(i + 1, parts - stripe), color, .03f));
            Faces.Add(new(At(i, 0), At(i, .25f), At(i + 1, .25f), At(i + 1, 0), "yellow", .03f));
            Show(i / 5 % 2 == 0 ? "red" : "blue", new Slab(At(i, 0), At(i, parts), At(i + 1, parts), At(i + 1, 0), false));
        }
        // dashes on the floor, on an oval inside the bank
        for (int i = 0; i < 96; i += 2)
        {
            float a = i * MathF.Tau / 96, b = (i + 1) * MathF.Tau / 96;
            Faces.Add(new(new(OnDerby(a, .9f - .004f), 0), new(OnDerby(a, .9f + .004f), 0), new(OnDerby(b, .9f + .004f), 0), new(OnDerby(b, .9f - .004f), 0), "paint", .03f));
        }
        foreach (var p in DerbyPillars) Post(Derby + p, 1.2f, 6);

        // a and b: an upper edge, with the outside to the right
        void Outside(Vector3 a, Vector3 b)
        {
            if (a.Z < .01f && b.Z < .01f) return;
            Vector3 c = a with { Z = 0 }, d = b with { Z = 0 };
            var n = Up(c, d, b, a);
            Faces.Add(new(c, d, b, a, Wall));
            Edges.Add((a, b, Vector3.UnitZ, n));
            Terrain.Side(a, b);
        }
    }

    /// <summary>A pillar with eight sides that stands free on the asphalt, with a yellow band at the height of a car. Solid.</summary>
    void Post(Vector2 at, float half, float high)
    {
        const int sides = 8;
        const float band = 1.2f;
        Vector3 Corner(int i, float z) => new(at.X + half * MathF.Cos((i + .5f) * MathF.Tau / sides), at.Y + half * MathF.Sin((i + .5f) * MathF.Tau / sides), z);
        for (int i = 0; i < sides; i++)
        {
            Vector3 a = Corner(i, 0), b = Corner(i + 1, 0), c = Corner(i + 1, high), d = Corner(i, high), n = Up(a, b, c, d), last = Up(Corner(i - 1, 0), a, d, Corner(i - 1, high));
            Faces.Add(new(a, b, c, d, Wall));
            Faces.Add(new(a, b, Corner(i + 1, band), Corner(i, band), i % 2 == 0 ? "yellow" : "paint", .02f));
            Faces.Add(new(new(at, high), d, c, new(at, high), Top));
            Edges.Add((a, d, n, last));
            Edges.Add((d, c, n, Vector3.UnitZ));
            Terrain.Side(d, c);
        }
        Show("red", Corner(1, high), Corner(5, high));
    }

    // ------------------------------------------------------------ levels
    const float One = 3.4f, Two = 6.8f, Three = 10.2f;                                                      // green, yellow and red

    /// <summary>
    /// Decks on three levels, with ways up, jumps from one to the next and open edges. In the west a ramp that switches back, in the middle
    /// two roofs with a steep shortcut, and over them a long road that a spiral also leads to. Its east end is open, with a ramp from the ground behind a gap.
    /// </summary>
    IEnumerable<object?> Levels()
    {
        // west: up to the east, back to the west, and to the east again
        Level(new(-48, 118, 0, 150), One, new Rect(-48, 129, -48, 138));
        Rise(new(-65, 133.5f), 0, 9, 0, One);
        Level(new(-70, 128, -31, 150), Two, new Rect(-31, 141, -31, 150));
        Rise(new(-14, 145.5f), MathF.PI, 9, One, Two);
        Level(new(-43, 128, -1, 140), Three, new Rect(-43, 129, -43, 138));
        Rise(new(-60, 133.5f), 0, 9, Two, Three);
        yield return null;

        // middle: a roof with a steep ramp from the ground and one up to the high road, and a lower roof behind it
        Level(new(1, 114, 40, 150), Two, new Rect(26, 114, 34, 114));
        Rise(new(30, 102.3f), MathF.PI / 2, 8, 0, Two, 11.7f, 2);
        Level(new(-14, 156, 40, 180), One, new Rect(9, 180, 17, 180));
        Rise(new(13, 197), -MathF.PI / 2, 8, 0, One);
        yield return null;

        // the high road, with a landing for the ramp from the roof and one for the spiral
        Level(new(8, 128, 118, 140), Three, new Rect(31, 140, 40, 140), new Rect(60.5, 140, 67.5, 140));
        Level(new(31, 140, 40, 150), Three, new Rect(31, 141, 31, 150), new Rect(31, 140, 40, 140));
        Rise(new(14, 145.5f), 0, 9, Two, Three);
        Level(new(60.5, 140, 67.5, 156), Three, new Rect(60.5, 140, 67.5, 140), new Rect(60.5, 156, 67.5, 156));
        Spiral(new(75, 156), 11, 7);
        yield return null;

        // jumps, each with a dashed line where to speed up. The east end of the high road has none: a kick there stops the car that comes up
        Kick(new(-6.5f, 143), MathF.PI / 2, 7, One, 7, 12);
        Kick(new(-8, 134), 0, 8, Three, 7, 12);
        Dashes(new(-6.5f, 120), new(-6.5f, 142), One);
        Dashes(new(6, 116), new(6, 149), Two);
        Dashes(new(-42, 134), new(-9, 134), Three);
        Dashes(new(14, 134), new(117, 134), Three);
        Dashes(new(30, 97), new(30, 101), 0);
        // Behind the open end of the high road a ramp from the ground, for both ways: up it and over the gap onto the road, or off the road and down it.
        // Its top is lower than the road by what a car falls on the way down, and as much as a small car gains on the way up
        const float gap = 4.5f, below = .8f, steep = 25, bends = 4;
        float length = (Three - below) / MathF.Tan(steep * MathF.PI / 180) + bends / 2, foot = 118 + gap + length;
        var ramp = Profile(bends, (length, steep));
        ramp.Reverse();
        Ribbon(ramp.Select(q => (new Vector3(foot - q.Along, 141, q.Z), new Vector3(foot - q.Along, 127, q.Z))).ToList(), "orange");
        Dashes(new(foot + 1, 134), new(183, 134), 0);

        foreach (float x in new[] { -46f, -32, -17, -2 }) foreach (float y in new[] { 119.5f, 139.5f, 148.5f }) Pillar(x, y, One);
        foreach (var (x, y) in new[] { (-69f, 129f), (-69, 149), (-57, 149), (-57, 139.5f), (-46.5f, 149), (-46.5f, 128.7f), (-33, 139.5f), (-33, 128.7f) }) Pillar(x, y, Two);
        foreach (var (x, y) in new[] { (-42f, 139.3f), (-28, 128.7f), (-28, 139.3f), (-15, 128.7f), (-15, 139.3f), (-1.7f, 128.7f), (-1.7f, 139.3f) }) Pillar(x, y, Three);
        foreach (float x in new[] { 2f, 14, 26, 39 }) foreach (float y in new[] { 115.5f, 132, 148.5f }) Pillar(x, y, Two);
        foreach (float x in new[] { -12.5f, 4, 21, 38 }) foreach (float y in new[] { 157.5f, 168, 178.5f }) Pillar(x, y, One);
        foreach (float x in new[] { 12.5f, 26, 39, 52, 66, 80, 94, 108 }) foreach (float y in new[] { 128.7f, 139.3f }) Pillar(x, y, Three);
        Pillar(39.3f, 149.3f, Three);
    }

    static string LevelColor(float z) => z == One ? "green" : z == Two ? "yellow" : "red";

    /// <summary>A flat deck in the color of its level, open below. gates: the parts of its edge where a ramp or another deck joins.</summary>
    void Level(Rect r, float z, params Rect[] gates)
    {
        const float stripe = .5f;
        string color = LevelColor(z);
        float x0 = (float)r.X0, y0 = (float)r.Y0, x1 = (float)r.X1, y1 = (float)r.Y1;
        Vector3 a = new(x0, y0, z), b = new(x1, y0, z), c = new(x1, y1, z), d = new(x0, y1, z), down = Vector3.UnitZ * Deck;
        Terrain.Surface(a, b, c, d);
        Faces.Add(new(a, b, c, d, Top, .01f));
        Terrain.OpenBelow(a, b, c, d, Deck);
        Faces.Add(new(d - down, c - down, b - down, a - down, Wall));
        Show(color, new Slab(a, b, c, d, true));
        foreach (var (from, to) in new[] { (a, b), (b, c), (c, d), (d, a) })
        {
            var way = Vector3.Normalize(to - from);
            Vector3 right = new(way.Y, -way.X, 0);
            // the places along this side where a gate begins or ends
            var open = gates.Select(g => (A: new Vector3((float)g.X0, (float)g.Y0, z), B: new Vector3((float)g.X1, (float)g.Y1, z)))
                .Where(g => MathF.Abs(Vector3.Dot(g.A - from, right)) < .01f && MathF.Abs(Vector3.Dot(g.B - from, right)) < .01f)
                .Select(g => (Vector3.Dot(g.A - from, way), Vector3.Dot(g.B - from, way))).Select(g => (From: Math.Min(g.Item1, g.Item2), To: Math.Max(g.Item1, g.Item2))).OrderBy(g => g.From).ToList();
            float at = 0, length = Vector3.Distance(from, to);
            foreach (var g in open.Append((From: length, To: length)))
            {
                if (g.From - at > .01f) Piece(from + way * at, from + way * g.From);
                at = g.To;
            }

            void Piece(Vector3 p, Vector3 q)
            {
                Faces.Add(new(p - down, q - down, q, p, color));
                Faces.Add(new(p, q, q - right * stripe, p - right * stripe, color, .03f));
                Edges.Add((p, q, Vector3.UnitZ, right));
                Edges.Add((p - down, q - down, right, -Vector3.UnitZ));
                foreach (var v in new[] { p, q }) Edges.Add((v - down, v, right, right));
                Terrain.Side(p, q, z - Deck);
            }
        }
    }

    /// <summary>Height along a way up that begins and ends level, and bends over some meters at both ends.</summary>
    static float Climbed(float along, float length, float bend, float high)
    {
        float slope = high / (length - bend), left = length - along;
        return along < bend ? slope * along * along / bend / 2 : left < bend ? high - slope * left * left / bend / 2 : slope * (along - bend / 2);
    }

    /// <summary>Solid where no car fits below, and a bridge from there on.</summary>
    static Func<int, bool> Above(List<(Vector3 L, Vector3 R)> p, float ground) => i => p[Math.Min(i, p.Count - 1)].L.Z > ground + 2.6f;

    /// <summary>A straight ramp from one level up to the next, in the color of the upper one.</summary>
    void Rise(Vector2 foot, float heading, float width, float from, float to, float length = 17, float bend = 3)
    {
        int n = (int)MathF.Ceiling(length * 2);
        var points = Across(foot, heading, width, Enumerable.Range(0, n + 1).Select(i => (length * i / n, i == n ? to : from + Climbed(length * i / n, length, bend, to - from))));
        Ribbon(points, LevelColor(to), Above(points, from), from, true, true);
    }

    /// <summary>A short ramp on a deck, that ends at its edge and throws the car up.</summary>
    void Kick(Vector2 foot, float heading, float width, float ground, float length, float degrees)
    {
        float bends = MathF.Tan(degrees * MathF.PI / 180) / length / 2;
        Ribbon(Across(foot, heading, width, Enumerable.Range(0, 15).Select(i => length * i / 14).Select(x => (x, ground + bends * x * x))), "orange", null, ground);
    }

    static List<(Vector3 L, Vector3 R)> Across(Vector2 foot, float heading, float width, IEnumerable<(float Along, float Z)> profile)
    {
        var ahead = new Vector2(MathF.Round(MathF.Cos(heading)), MathF.Round(MathF.Sin(heading)));             // along x or y
        var left = new Vector2(-ahead.Y, ahead.X) * (width / 2);
        return profile.Select(p => (new Vector3(foot + ahead * p.Along + left, p.Z), new Vector3(foot + ahead * p.Along - left, p.Z))).ToList();
    }

    /// <summary>One and a half turns to the left, from its east side, heading north, up to the highest level on its west side.</summary>
    void Spiral(Vector2 middle, float radius, float width)
    {
        const int parts = 216;
        float length = 3 * MathF.PI * radius;
        var points = Enumerable.Range(0, parts + 1).Select(i =>
        {
            var way = new Vector2(MathF.Cos(3 * MathF.PI * i / parts), MathF.Sin(3 * MathF.PI * i / parts));
            float z = i == parts ? Three : Climbed(length * i / parts, length, 6, Three);
            return (L: new Vector3(middle + way * (radius - width / 2), z), R: new Vector3(middle + way * (radius + width / 2), z));
        }).ToList();
        Ribbon(points, "blue", Above(points, 0), 0, true, true);
        for (int i = parts / 3 + 12; i < parts; i += 24)
        {
            var at = middle + Vector2.Normalize(new Vector2(points[i].L.X, points[i].L.Y) - middle) * (radius - width / 2 - .25f);
            Pillar(at.X, at.Y, points[i].L.Z);
        }
    }

    /// <summary>From whatever is below up to a deck of this height. Solid.</summary>
    void Pillar(float x, float y, float deck)
    {
        const float half = .5f;
        float top = deck - Deck, foot = Terrain.Under(new(x, y), top - .5f, At)?.Height ?? 0;
        Vector3 At4(int i, float z) => new(x + (i is 1 or 2 ? half : -half), y + (i >= 2 ? half : -half), z);
        for (int i = 0; i < 4; i++)
        {
            int k = (i + 1) % 4;
            Vector3 a = At4(i, foot), b = At4(k, foot), c = At4(k, top), d = At4(i, top), n = Up(a, b, c, d), last = Up(At4((i + 3) % 4, foot), a, d, At4((i + 3) % 4, top));
            Faces.Add(new(a, b, c, d, Wall));
            Edges.Add((a, d, n, last));
            Terrain.Side(d, c, foot);
        }
    }

    /// <summary>A dashed line on a deck.</summary>
    void Dashes(Vector2 from, Vector2 to, float z)
    {
        var way = Vector2.Normalize(to - from);
        var side = new Vector2(way.Y, -way.X) * .1f;
        for (float s = 0; s + 2 <= Vector2.Distance(from, to); s += 4)
        {
            Vector2 a = from + way * s, b = a + way * 2;
            Faces.Add(new(new(a + side, z), new(b + side, z), new(b - side, z), new(a - side, z), "paint", .03f));
        }
    }

    /// <summary>On the map: the land around these points, in a color.</summary>
    void Show(string color, params Vector3[] p) => _shapes.Marks.Add(new("ramp_" + color, new(p.Min(v => v.X), p.Min(v => v.Y), p.Max(v => v.X), p.Max(v => v.Y))));

    void Show(string color, Slab top)
    {
        Show(color, top.A, top.B, top.C, top.D);
        _shapes.Marks[^1] = _shapes.Marks[^1] with { Top = top };
    }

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
