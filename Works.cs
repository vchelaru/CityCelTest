using System.Numerics;
using CarPhysics;
using CityGen;

namespace CityCelTest;

/// <summary>The land of a hub that isn't level: roads and all, as its table of heights says. rise: of the hub, and ways: the roads over the land that come in.</summary>
public sealed class HubGround(Relief relief, GroundMap ground, double rise, LandWays? ways) : IRough
{
    public Rect Land => relief.Land;

    public GroundPoint? At(double x, double y)
    {
        if (!relief.Land.Contains(x, y)) return null;
        var (z, sx, sy) = relief.Solid(x, y);
        bool road = ground.IsRoad(x, y);
        // the strip beside a road that comes in climbs to the ground here, and belongs to the road
        if (!road && ways?.At(x, y) is { } strip && strip.Height >= rise) return null;
        return new((float)z + (road ? 0 : GroundMap.Curb), road ? Surface.Road : ground.IsWalk(x, y) ? Surface.Sidewalk : Surface.Grass, new((float)sx, (float)sy));
    }
}

/// <summary>
/// What is built into the ground of a hub: retaining walls, roads on pillars, canals, railings and the foundations of houses on a slope.
/// Faces and Edges say what to draw, in meters from At, and Terrain is what a car feels of it. No graphics.
/// </summary>
public sealed class Works
{
    const double Step = 2;                                       // length of the pieces of a deck
    const float Rail = 1.0f, Curb = GroundMap.Curb;
    public readonly Vector2 At;
    public readonly Terrain Terrain;
    public readonly List<Playground.Face> Faces = new();
    public readonly List<(Vector3 A, Vector3 B, Vector3 N0, Vector3 N1)> Edges = new();
    readonly Layout _layout;
    readonly Relief? _relief;
    readonly Rect[] _open;                                       // where a road leads over an edge

    /// <summary>One for every hub that has any of it.</summary>
    public static IEnumerable<Works> In(Region region) => region.Hubs.Where(Has).Select(h => Steps(h).Last()!);

    public static bool Has(Layout hub) => hub.Relief != null || hub.Fences.Count > 0 || hub.Decks.Count > 0;

    /// <summary>In short steps, see Beside.</summary>
    public static IEnumerable<Works?> Steps(Layout layout)
    {
        var made = new Works(layout);
        foreach (var _ in made.Make()) yield return null;
        yield return made;
    }

    Works(Layout layout)
    {
        (_layout, _relief) = (layout, layout.Relief);
        At = new((float)Math.Round((layout.Bounds.X0 + layout.Bounds.X1) / 2), (float)Math.Round((layout.Bounds.Y0 + layout.Bounds.Y1) / 2));
        Terrain = new Terrain(At);
        _open = layout.Marks.Where(m => m.Kind is "road" or "walk").Select(m => m.Area).ToArray();
    }

    IEnumerable<object?> Make()
    {
        yield return null;
        var layout = _layout;
        foreach (var (vertical, from, to) in _relief?.Walls() ?? []) { Retain(vertical, from, to); yield return null; }
        foreach (var d in layout.Decks) { Build(d); yield return null; }
        foreach (var p in layout.Piers) Build(p);
        foreach (var c in layout.Canals) Build(c);
        yield return null;
        foreach (var f in layout.Fences) Fence(P(f.X0, f.Y0, Ground(f.X0, f.Y0)), P(f.X1, f.Y1, Ground(f.X1, f.Y1)), !f.Shut);
        yield return null;
        foreach (var p in layout.Pieces) if (p.Base is { } on && Catalog.IsBuilding(p.Name)) Foundation(p.ToWorld(Catalog.Footprint(p.Name)), on);
    }

    Vector3 P(double x, double y, double z) => new((float)(x - At.X), (float)(y - At.Y), (float)z);
    double Height(double x, double y) => _relief?.At(x, y) ?? 0;
    double Ground(double x, double y) => Height(x, y) + Curb;

    void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 d, string color, float lift = 0) => Faces.Add(new(a, b, c, d, color, lift));
    static Vector3 Out(Vector3 a, Vector3 b, Vector3 c, Vector3 d) => Vector3.Normalize(Vector3.Cross(c - a, d - b));

    /// <summary>A box with its outlines: the corners of its foot, counterclockwise from above, and the height of its top at each.</summary>
    void Box(Vector3[] foot, float[] top, string color, bool lid = true)
    {
        var up = foot.Select((p, i) => p with { Z = top[i] }).ToArray();
        int n = foot.Length;
        var side = Enumerable.Range(0, n).Select(i => Out(foot[i], foot[(i + 1) % n], up[(i + 1) % n], up[i])).ToArray();
        for (int i = 0; i < n; i++)
        {
            int k = (i + 1) % n;
            Face(foot[i], foot[k], up[k], up[i], color);
            if (lid) Edges.Add((up[i], up[k], Vector3.UnitZ, side[i]));
            Edges.Add((foot[k], up[k], side[i], side[k]));
        }
        if (lid) Face(up[0], up[1], up[2], up[3], color);
    }

    void Box(Rect r, double low, double high, string color, bool lid = true) =>
        Box(new[] { P(r.X0, r.Y0, low), P(r.X1, r.Y0, low), P(r.X1, r.Y1, low), P(r.X0, r.Y1, low) }, Enumerable.Repeat((float)high, 4).ToArray(), color, lid);

    // ------------------------------------------------------------ the ground's own steps
    const float Low = .25f;                                      // a higher step stops a car, so it gets a railing: it looks like a curb without one
    /// <summary>A wall where two lines of the table lie close together: stone, a coping, and a railing above a drop that is worth one.</summary>
    void Retain(bool vertical, double from, double to)
    {
        var cuts = vertical ? _relief!.CutsY : _relief!.CutsX;
        Vector3 On(double u, double v) => vertical ? P(v, u, Height(v, u)) : P(u, v, Height(u, v));
        for (int i = 0; i + 1 < cuts.Length; i++)
        {
            double middle = (cuts[i] + cuts[i + 1]) / 2;
            float drop = On(middle, from).Z - On(middle, to).Z;
            if (MathF.Abs(drop) < .05f) continue;
            bool first = drop > 0;                               // the higher side is the one the table names first
            double high = first ? from : to, low = first ? to : from;
            // the upper edge, with the drop to its right
            var (u0, u1) = vertical == first ? (cuts[i], cuts[i + 1]) : (cuts[i + 1], cuts[i]);
            Vector3 a = On(u0, high) + Vector3.UnitZ * Curb, b = On(u1, high) + Vector3.UnitZ * Curb, c = On(u0, low), d = On(u1, low);
            Vector3 a1 = c with { Z = a.Z }, b1 = d with { Z = b.Z };
            Face(c, d, b1, a1, "stone");
            Face(a, a1, b1, b, "concrete", .02f);
            var n = Out(c, d, b1, a1);
            Edges.Add((a1, b1, Vector3.UnitZ, n));
            for (float z = 1.5f; z < Math.Max(a1.Z - c.Z, b1.Z - d.Z) - .4f; z += 1.5f)      // courses of stone
            {
                Vector3 p = c with { Z = Math.Min(c.Z + z, a1.Z) }, q = d with { Z = Math.Min(d.Z + z, b1.Z) };
                Face(p + n * .02f, q + n * .02f, q + n * .02f + Vector3.UnitZ * .08f, p + n * .02f + Vector3.UnitZ * .08f, "concrete", .02f);
            }
            Terrain.Side(a1, b1, Math.Min(c.Z, d.Z));
            var (x, y) = ((a.X + b.X) / 2 + At.X, (a.Y + b.Y) / 2 + At.Y);
            var off = n * -.3f;
            if (Math.Abs(drop) > Low && !Array.Exists(_open, r => r.Contains(x + off.X, y + off.Y)) && !_layout.Decks.Exists(k => k.Over(x + off.X, y + off.Y) != null)) Fence(a, b, true);
        }
    }

    /// <summary>A steel railing: rails on posts. A car stops at it when it is not above.</summary>
    void Fence(Vector3 a, Vector3 b, bool stops)
    {
        float length = Vector3.Distance(a, b);
        if (length < .05f) return;
        var along = Vector3.Normalize(b - a);
        var flat = Vector3.Normalize(along with { Z = 0 });
        var aside = new Vector3(-flat.Y, flat.X, 0) * .04f;
        foreach (var (z, thick) in new[] { (Rail - .08f, .08f), (Rail * .55f, .05f), (Rail * .2f, .05f) }) Bar(a + Vector3.UnitZ * z, b + Vector3.UnitZ * z, thick, z > .8f);
        int n = Math.Max((int)MathF.Round(length / 2), 1);
        for (int i = 0; i < n; i++)
        {
            Vector3 p = Vector3.Lerp(a, b, (i + .5f) / n), w = flat * .04f;
            Box(new[] { p - w - aside, p + w - aside, p + w + aside, p - w + aside }, Enumerable.Repeat(p.Z + Rail - .08f, 4).ToArray(), "chrome", false);
        }
        if (stops) Terrain.Railing(a, b, Rail, .08f);

        void Bar(Vector3 p, Vector3 q, float thick, bool outlined)
        {
            var up = Vector3.UnitZ * thick;
            Face(p - aside, q - aside, q - aside + up, p - aside + up, "chrome");
            Face(q + aside, p + aside, p + aside + up, q + aside + up, "chrome");
            Face(p - aside + up, q - aside + up, q + aside + up, p + aside + up, "chrome");
            if (!outlined) return;
            Edges.Add((p - aside + up, q - aside + up, Vector3.UnitZ, -aside / .04f));
            Edges.Add((q + aside + up, p + aside + up, Vector3.UnitZ, aside / .04f));
        }
    }

    // ------------------------------------------------------------ decks
    void Build(Deck d)
    {
        int n = Math.Max((int)Math.Ceiling(d.Line.Length / Step), 1);
        double parapet = d.Half + d.Walk, edge = d.Edge;
        double S(int i) => d.Line.Length * i / n;
        Vector3 On(int i, double off, double up = 0) => d.Line.At(S(i), off) is var (x, y) ? P(x, y, d.At(S(i)).Z + up) : default;
        double Under(int i, double off) => d.Line.At(S(i), off) is var (x, y) ? Height(x, y) : 0;
        bool Open(int i) => d.At(d.Line.Length * (i + .5) / n).Z - Under(i, 0) > Deck.Open;
        // 1 where a ramp and a road lie side by side without a wall, 2 where this one's road goes on to its edge there
        // from the middle to so far out on one side. Where the lane of a ramp narrows, its left side lies further in
        double Off(int i, int side, double at) => side * at - (side > 0 ? d.Half - d.Left(S(i)) : 0);
        int Gap(int i, int side) => i < 0 || i >= n ? 0 : d.Gaps.Where(g => g.Side == side && (S(i) + S(i + 1)) / 2 is var m && m >= g.S0 && m <= g.S1).Select(g => g.Fill ? 2 : 1).DefaultIfEmpty(0).Max();
        for (int i = 0; i < n; i++)
        {
            int k = i + 1;
            bool bridge = Open(i);
            double right = Gap(i, -1) == 2 ? -edge : -d.Half, left = Gap(i, 1) == 2 ? edge : d.Half;
            // both edges, and what lies between two distances from the middle, seen from above
            void Quad(int side, double from, double to, double z, string color, float lift) => Face(
                On(i, Off(i, side, side < 0 ? to : from), z), On(k, Off(k, side, side < 0 ? to : from), z), On(k, Off(k, side, side < 0 ? from : to), z), On(i, Off(i, side, side < 0 ? from : to), z), color, lift);
            // upright, seen from the road
            void Upright(int side, double at, double low, double high, string color)
            {
                var (p, q) = side < 0 ? (k, i) : (i, k);
                Vector3 a = On(p, Off(p, side, at), low), b = On(q, Off(q, side, at), low), c = On(q, Off(q, side, at), high), e = On(p, Off(p, side, at), high);
                Face(a, b, c, e, color);
                Edges.Add((e, c, Vector3.UnitZ, Out(a, b, c, e)));
            }
            Terrain.Surface(On(i, -edge), On(k, -edge), On(k, Off(k, 1, edge)), On(i, Off(i, 1, edge)));
            Face(On(i, right), On(k, right), On(k, Off(k, 1, left)), On(i, Off(i, 1, left)), "road", .01f);
            foreach (int side in new[] { -1, 1 })
            {
                int gap = Gap(i, side);
                // the end of the wall where a gap begins or ends, seen from the gap
                foreach (int at in new[] { i, k })
                {
                    if (gap != 0 || Gap(at == i ? i - 1 : k, side) == 0) continue;
                    Vector3 w0 = On(at, Off(at, side, parapet)), w1 = On(at, Off(at, side, edge)), w2 = On(at, Off(at, side, edge), Rail), w3 = On(at, Off(at, side, parapet), Rail);
                    if (Vector3.Dot(Out(w0, w1, w2, w3), On(at == i ? k : i, 0) - On(at, 0)) > 0) (w0, w1, w2, w3) = (w1, w0, w3, w2);
                    Face(w0, w1, w2, w3, "concrete");
                }
                // a line of dashes between the lane of a ramp and the road
                if (gap == 0 || gap == 1 && i % 2 == 0) Quad(side, d.Half - .4, d.Half - .28, .012, "paint", .035f);
                if (gap != 0) continue;
                if (d.Walk > 0)
                {
                    Quad(side, d.Half, parapet, Curb, "sidewalk", .01f);
                    Upright(side, d.Half, 0, Curb, "curb");
                    double low = side < 0 ? -parapet : d.Half, high = side < 0 ? -d.Half : parapet;
                    Terrain.Surface(On(i, low, Curb), On(k, low, Curb), On(k, high, Curb), On(i, high, Curb));
                }
                Upright(side, parapet, 0, Rail, "concrete");
                Quad(side, parapet, edge, Rail, "concrete", 0);
                // the outside, from right to left as seen from there
                var (p, q) = side < 0 ? (i, k) : (k, i);
                Vector3 a = On(p, Off(p, side, edge), Rail), b = On(q, Off(q, side, edge), Rail), c, e;
                if (bridge) (c, e) = (On(p, Off(p, side, edge), -Deck.Thick), On(q, Off(q, side, edge), -Deck.Thick));
                else (c, e) = (a with { Z = (float)Under(p, Off(p, side, edge)) - .1f }, b with { Z = (float)Under(q, Off(q, side, edge)) - .1f });
                var out_ = Out(c, e, b, a);
                Face(c, e, b, a, "concrete");
                Edges.Add((a, b, Vector3.UnitZ, out_));
                if (bridge) Edges.Add((c, e, out_, -Vector3.UnitZ)); else Terrain.Side(a, b, Math.Min(c.Z, e.Z));
                Terrain.Railing(On(i, Off(i, side, (parapet + edge) / 2)), On(k, Off(k, side, (parapet + edge) / 2)), Rail, .15f);
                // a groove of shade between the wall and the beam below it
                Vector3 g = Vector3.UnitZ * (Rail + .12f), h = Vector3.UnitZ * .12f, o = out_ * .02f;
                Face(a - g + o, b - g + o, b - g + h + o, a - g + h + o, "wall_gray", .02f);
            }
            if (i % 4 < 2 && !d.OneWay) Face(On(i, -.07, .012), On(k, -.07, .012), On(k, .07, .012), On(i, .07, .012), "paint", .035f);
            if (bridge)
            {
                Terrain.OpenBelow(On(i, -edge), On(k, -edge), On(k, Off(k, 1, edge)), On(i, Off(i, 1, edge)), (float)Deck.Thick);
                // the beam of a ramp begins where that of the road beside it ends
                double from = Gap(i, -1) == 2 ? -d.Half : -edge, to = Gap(i, 1) == 2 ? d.Half : edge;
                Face(On(i, Off(i, 1, to), -Deck.Thick), On(k, Off(k, 1, to), -Deck.Thick), On(k, from, -Deck.Thick), On(i, from, -Deck.Thick), "concrete");
            }
            if (i + 1 < n && bridge != Open(i + 1))              // where the solid ramp ends and the bridge begins
            {
                int s = bridge ? 1 : -1;
                Vector3 a = On(k, Off(k, s, edge), -Deck.Thick), b = On(k, Off(k, -s, edge), -Deck.Thick), c = a with { Z = (float)Under(k, Off(k, s, edge)) }, e = b with { Z = (float)Under(k, Off(k, -s, edge)) };
                Face(c, e, b, a, "concrete");
                Terrain.Side(a, b, Math.Min(c.Z, e.Z));
            }
        }
    }

    void Build(Pier p)
    {
        if (p.Frame) { BuildFrame(p); return; }
        double beam = p.Top - 1.3;
        Box(p.Area, p.Ground - .3, beam + .1, "concrete", false);
        // the beam lies across, under the whole width of the deck, and is thinner toward its ends
        var (sin, cos) = Math.SinCos(p.Degrees * Math.PI / 180);
        Vector3 C(double along, double across, double z) => P(p.X + cos * along - sin * across, p.Y + sin * along + cos * across, z);
        double w = Pier.Column, half = p.Half - .3;
        foreach (int side in new[] { -1, 1 })
        {
            Vector3 a = C(-w, 0, beam), b = C(w, 0, beam), c = C(w, side * half, p.Top - .5), d = C(-w, side * half, p.Top - .5);
            Vector3 Up(Vector3 v) => v with { Z = (float)p.Top };
            void One(Vector3 q, Vector3 r, Vector3 s, Vector3 t) { if (side > 0) Face(q, r, s, t, "concrete"); else Face(r, q, t, s, "concrete"); }
            One(d, c, b, a);
            One(b, c, Up(c), Up(b));
            One(d, a, Up(a), Up(d));
            One(c, d, Up(d), Up(c));
            var ahead = Vector3.Normalize(b - a);
            var aside = Vector3.Normalize(Up(c) - Up(b));
            Edges.Add((b, c, ahead, -Vector3.UnitZ));
            Edges.Add((a, d, -ahead, -Vector3.UnitZ));
            Edges.Add((c, d, aside, -Vector3.UnitZ));
            Edges.Add((c, Up(c), aside, ahead));
            Edges.Add((d, Up(d), aside, -ahead));
        }
    }

    /// <summary>A column on each side of the road below, and a beam from one to the other.</summary>
    void BuildFrame(Pier p)
    {
        Vector3[] Foot(Plot area, double z) => area.Corners.Select(c => P(c.X, c.Y, z)).ToArray();
        float[] Level(double z) => Enumerable.Repeat((float)z, 4).ToArray();
        double beam = p.Top - Pier.Beam;
        foreach (var leg in p.Legs) Box(Foot(leg, p.Ground - .3), Level(beam), "concrete", false);
        var foot = Foot(p.Across, beam);
        Box(foot, Level(p.Top), "concrete");
        Face(foot[3], foot[2], foot[1], foot[0], "concrete");
        for (int i = 0; i < 4; i++) Edges.Add((foot[i], foot[(i + 1) % 4], Vector3.Normalize(Vector3.Cross(foot[(i + 1) % 4] - foot[i], Vector3.UnitZ)), -Vector3.UnitZ));
    }

    // ------------------------------------------------------------ canals
    void Build(Canal c)
    {
        var a = c.Area;
        for (double x = a.X0; x < a.X1; x += 20)
            for (double y = a.Y0; y < a.Y1; y += 20)
                Face(P(x, y, c.Water), P(Math.Min(x + 20, a.X1), y, c.Water), P(Math.Min(x + 20, a.X1), Math.Min(y + 20, a.Y1), c.Water), P(x, Math.Min(y + 20, a.Y1), c.Water), "water");
        void Bank(double x0, double y0, double x1, double y1)
        {
            int n = (int)Math.Ceiling(Math.Max(Math.Abs(x1 - x0), Math.Abs(y1 - y0)) / 10);
            for (int i = 0; i < n; i++)
            {
                (double X, double Y) p = (x0 + (x1 - x0) * i / n, y0 + (y1 - y0) * i / n), q = (x0 + (x1 - x0) * (i + 1) / n, y0 + (y1 - y0) * (i + 1) / n);
                Vector3 lo0 = P(p.X, p.Y, c.Water), lo1 = P(q.X, q.Y, c.Water), hi1 = P(q.X, q.Y, Ground(q.X, q.Y)), hi0 = P(p.X, p.Y, Ground(p.X, p.Y));
                var out_ = Out(lo0, lo1, hi1, hi0);
                Face(lo0, lo1, hi1, hi0, "stone");
                Vector3 m = Vector3.UnitZ * (Curb + .35f), o = out_ * .02f;
                Face(hi0 - m + o, hi1 - m + o, hi1 + o, hi0 + o, "concrete", .02f);
                Edges.Add((hi0, hi1, Vector3.UnitZ, out_));
                foreach (float z in new[] { .12f, .9f }) Face(lo0 + o + Vector3.UnitZ * z, lo1 + o + Vector3.UnitZ * z, lo1 + o + Vector3.UnitZ * (z + .1f), lo0 + o + Vector3.UnitZ * (z + .1f), "wall_gray", .02f);
            }
        }
        // each seen from the water, from its left to its right
        Bank(a.X1, a.Y0, a.X0, a.Y0);
        Bank(a.X0, a.Y1, a.X1, a.Y1);
        Bank(a.X0, a.Y0, a.X0, a.Y1);
        Bank(a.X1, a.Y1, a.X1, a.Y0);
        // the bridges, from below and from both sides
        bool along = a.X1 - a.X0 > a.Y1 - a.Y0;
        foreach (var b in _open.Where(r => r.Overlaps(a)))
        {
            if (_open.Any(o => o != b && o.X0 <= b.X0 && o.X1 >= b.X1 && o.Y0 <= b.Y0 && o.Y1 >= b.Y1)) continue;      // the road between its sidewalks
            Rect r = along ? new(b.X0, a.Y0, b.X1, a.Y1) : new(a.X0, b.Y0, a.X1, b.Y1);
            double z = Ground((r.X0 + r.X1) / 2, (r.Y0 + r.Y1) / 2), low = z - 1.1;
            Face(P(r.X0, r.Y1, low), P(r.X1, r.Y1, low), P(r.X1, r.Y0, low), P(r.X0, r.Y0, low), "concrete");
            void Beam(Vector3 p, Vector3 q)
            {
                Vector3 h = Vector3.UnitZ * (float)(z - low), n = Out(p, q, q + h, p + h);
                Face(p, q, q + h, p + h, "concrete");
                Edges.Add((p + h, q + h, Vector3.UnitZ, n));
                Edges.Add((p, q, n, -Vector3.UnitZ));
            }
            if (along) { Beam(P(r.X0, r.Y1, low), P(r.X0, r.Y0, low)); Beam(P(r.X1, r.Y0, low), P(r.X1, r.Y1, low)); Box(new(r.X0 + .4, (r.Y0 + r.Y1) / 2 - .6, r.X1 - .4, (r.Y0 + r.Y1) / 2 + .6), c.Water, low, "concrete", false); }
            else { Beam(P(r.X0, r.Y0, low), P(r.X1, r.Y0, low)); Beam(P(r.X1, r.Y1, low), P(r.X0, r.Y1, low)); Box(new((r.X0 + r.X1) / 2 - .6, r.Y0 + .4, (r.X0 + r.X1) / 2 + .6, r.Y1 - .4), c.Water, low, "concrete", false); }
        }
    }

    /// <summary>From the floor of a building down to the lowest ground around it.</summary>
    void Foundation(Rect r, double floor)
    {
        double least = double.MaxValue;
        for (int i = 0; i <= 4; i++)
            for (int j = 0; j <= 4; j++) least = Math.Min(least, Height(r.X0 + (r.X1 - r.X0) * i / 4, r.Y0 + (r.Y1 - r.Y0) * j / 4));
        if (floor - least > Curb + .06) Box(r.Grow(-.02), least - .1, floor + .02, "concrete", false);
    }
}
