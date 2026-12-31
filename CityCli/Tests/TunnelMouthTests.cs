using Daylight;
using CityCli.Tests;
using CityCelTest;
using CityGen;
using Microsoft.Xna.Framework;
using Xunit;

/// <summary>The mouths of all tunnels of the real land, as they are drawn: a player saw the evening sky between a portal and its tunnel.</summary>
public class TunnelMouthTests
{
    readonly record struct Mouth(Freeway Road, double S, int Way)
    {
        /// <summary>From the mouth: meters into the tunnel, to the side and up from the road.</summary>
        public Vector3 At(double deep, double x, double z) => Road.Line.At(S + Way * deep, x) is var (px, py) ? new((float)px, (float)py, (float)(Road.Z(S + Way * deep) + z)) : default;
        public (double Deep, double X, double Z) From(Vector3 at)
        {
            double s = Road.Line.Near(at.X, at.Y, S);
            var ((x, y), way) = (Road.Line.At(s), Road.Line.Way(s));
            return (Math.Round((s - S) * Way, 2), Math.Round((at.Y - y) * way.X - (at.X - x) * way.Y, 2), Math.Round(at.Z - Road.Z(s), 2));
        }
        public override string ToString() => $"{Road.Plan.Name} at {S:0}, {(Way > 0 ? "in ahead" : "out ahead")}";
    }

    /// <summary>The triangles around a place, counted from it.</summary>
    internal sealed class Around(Vector3 middle, float reach)
    {
        readonly List<(Vector3 A, Vector3 AB, Vector3 AC)> _all = new();
        /// <summary>The lines there, in the world.</summary>
        public readonly List<(Vector3 A, Vector3 B)> Lines = new();
        /// <summary>Corners of rock whose faces only look turned.</summary>
        public int Rock;

        public void Add(CelModel m)
        {
            var from = new Vector3(m.From.X, m.From.Y, 0) - middle;
            Rock += m.Corners.Count(c => c.Shade.A == NightPaint.Flat);
            foreach (var e in m.Ink) if ((e.A + from).Length() < reach) Lines.Add((e.A + from + middle, e.B + from + middle));
            for (int i = 0; i < m.Triangles; i++)
            {
                var (a, b, c) = m.Triangle(i);
                (a, b, c) = (a + from, b + from, c + from);
                var (min, max) = (Vector3.Min(a, Vector3.Min(b, c)), Vector3.Max(a, Vector3.Max(b, c)));
                if (min.X < reach && min.Y < reach && max.X > -reach && max.Y > -reach) _all.Add((a, b - a, c - a));
            }
        }

        /// <summary>Whether a face lies that way, farther off than some meters. A shadow comes from both of its sides.</summary>
        public bool Shades(Vector3 at, Vector3 way, float closest)
        {
            at -= middle;
            foreach (var (a, ab, ac) in _all)
            {
                var p = Vector3.Cross(way, ac);
                float d = Vector3.Dot(ab, p);
                if (Math.Abs(d) < 1e-7f) continue;
                float u = Vector3.Dot(at - a, p) / d;
                if (u is < -1e-5f or > 1.00001f) continue;
                var q = Vector3.Cross(at - a, ab);
                float v = Vector3.Dot(way, q) / d;
                if (v >= -1e-5f && u + v <= 1.00001f && Vector3.Dot(ac, q) / d > closest) return true;
            }
            return false;
        }

        /// <summary>What one sees from there toward a place: the first face on the way that is drawn on this side.</summary>
        public Vector3? Seen(Vector3 eye, Vector3 at)
        {
            eye -= middle;
            var way = Vector3.Normalize(at - middle - eye);
            float near = float.PositiveInfinity;
            foreach (var (a, ab, ac) in _all)
            {
                var p = Vector3.Cross(way, ac);
                float d = Vector3.Dot(ab, p);
                if (d < 1e-7f) continue;
                var t = eye - a;
                float u = Vector3.Dot(t, p) / d;
                if (u is < -1e-5f or > 1.00001f) continue;
                var q = Vector3.Cross(t, ab);
                float v = Vector3.Dot(way, q) / d, s = Vector3.Dot(ac, q) / d;
                if (v >= -1e-5f && u + v <= 1.00001f && s > .05f && s < near) near = s;
            }
            return float.IsInfinity(near) ? null : middle + eye + way * near;
        }
    }

    internal static readonly Lazy<Region> Real = new(() => { CityFiles.FindRoot(); return CityFiles.Read(CityFiles.CityTexts(), new Playground(Playground.InCity), new Countryside(Countryside.InCity)); });
    static Mouth[] All => Real.Value.Freeways.SelectMany(f => f.Over!.Portals.Select(p => new Mouth(f, p.S, p.Ahead ? 1 : -1))).ToArray();

    static readonly Lazy<(Mouth Mouth, Around Near, Func<Vector3, float?> Ground)[]> Mouths = new(() =>
    {
        var region = Real.Value;
        var tiles = new LandTiles(region);
        var city = new CityMesh(region, Folder.Materials);
        const float reach = 150;
        var found = All.Select(m => (m, new Around(m.At(0, 0, 0), reach))).ToArray();
        void Add(CelModel? m) { if (m != null) foreach (var (_, near) in found) near.Add(m); }
        foreach (var m in city.Roads(null)) Add(m);
        foreach (var m in city.Alongside(null)) Add(m);
        for (int i = 0; i < tiles.Count; i++)
            if (Array.Exists(found, f => tiles.At(i).Grow(reach).Contains(f.m.At(0, 0, 0).X, f.m.At(0, 0, 0).Y))) foreach (var m in city.Tile(null, tiles[i])) Add(m);
        // the ground that is drawn there, unless it is a town's
        return found.Select(f => (f.m, f.Item2, (Func<Vector3, float?>)(p => Enumerable.Range(0, tiles.Count).Where(i => tiles.At(i).Contains(p.X, p.Y)).Select(i => tiles[i].At(p.X, p.Y)?.Height).FirstOrDefault()))).ToArray();
    });

    /// <summary>A line of sunlight ran along the foot of the walls. The land casts no shadow, and what is closer than the texels of a shadow map are wide doesn't either.</summary>
    [Fact]
    public void NoSunComesInAtTheFootOfAWall()
    {
        var wrong = new System.Collections.Concurrent.ConcurrentBag<string>();
        Parallel.ForEach(Mouths.Value, m =>
        {
            var (mouth, near, ground) = m;
            for (double deep = 5; deep < 105; deep += 8)           // a low sun looks 35 m far along a tunnel, and what is here ends at 150
            {
                if (mouth.Road.Over!.Kind(mouth.S + mouth.Way * deep) != "tunnel") break;
                double r = mouth.Road.RailAt(mouth.S + mouth.Way * deep);
                foreach (int side in new[] { -1, 1 })
                {
                    foreach (double hour in new[] { 7, 9, 11, 14, 16, 18.0 })
                        if (deep > 40 && SunPath.Light(hour) is var sun && !near.Shades(mouth.At(deep, side * r, .02), new(sun.X, sun.Y, sun.Z), .5f)) wrong.Add($"{mouth}: sun at {hour}:00, {deep} m in, side {side}");
                    // and what keeps it out lies in the hill
                    var top = mouth.At(deep, side * (r + 1.1), Landscape.Room);
                    if (ground(top) is { } g && g < top.Z) wrong.Add($"{mouth}: the shell sticks {top.Z - g:0.0} m out of the hill, {deep} m in, side {side}");
                }
            }
        });
        Assert.True(wrong.IsEmpty, $"{wrong.Count}\n" + string.Join("\n", wrong.Order().Take(12)));
    }

    /// <summary>Hail stays on the road up to the mouth, and none lies in the tunnel.</summary>
    [Fact]
    public void The_road_in_a_tunnel_is_dry()
    {
        var mouths = All;
        int inside = 0, outside = 0;
        foreach (var m in new CityMesh(Real.Value, Folder.Materials).Roads(null).Where(m => m is { Land: true }))
            foreach (var c in m!.Corners)
            {
                var at = c.Position + new Vector3(m.From.X, m.From.Y, 0);
                foreach (var mouth in mouths)
                {
                    if (Vector3.DistanceSquared(at, mouth.At(0, 0, 0)) > 40 * 40) continue;
                    var (deep, x, z) = mouth.From(at);
                    if (Math.Abs(x) > 3 || Math.Abs(z) > .1 || Math.Abs(deep) is < 6 or > 30) continue;
                    Assert.True(c.Mid.A == GroundPaint.Dry == deep > 0, $"{mouth}: {deep} m in, {x} to the side");
                    if (deep > 0) inside++; else outside++;
                }
            }
        Assert.True(inside > mouths.Length && outside > mouths.Length, $"{inside} corners inside, {outside} outside");
    }

    /// <summary>The lines in the rock around a mouth went on across its opening and into the tunnel, where there is no rock.</summary>
    [Fact]
    public void NoLineCrossesTheOpeningOfATunnel()
    {
        var wrong = new HashSet<string>();
        int beside = 0;
        foreach (var (mouth, near, _) in Mouths.Value)
        {
            double r = mouth.Road.RailAt(mouth.S);
            foreach (var (a, b) in near.Lines)
                for (int i = 0; i <= 20; i++)
                {
                    var (deep, x, z) = mouth.From(Vector3.Lerp(a, b, i / 20f));
                    if (deep is < -1 or > 40 || z is < 1.2 or > 3.4) continue;           // over the barrier, under the bends of the ceiling
                    if (Math.Abs(x) < r - .3) wrong.Add($"{mouth}: a line {deep:0.0} m in, {x:0.0} to the side, {z:0.0} up");
                    else if (Math.Abs(x) < r + 6) beside++;
                }
        }
        Assert.True(beside > 100, $"{beside} points of lines beside the mouths");
        Assert.All(Mouths.Value, m => Assert.True(m.Near.Rock > 0, $"the rock at {m.Mouth} doesn't say that its faces only look turned, for the headlights"));
        Assert.True(wrong.Count == 0, $"{wrong.Count}\n" + string.Join("\n", wrong.Order().Take(12)));
    }

    /// <summary>From where a camera can be, inside and outside, one sees the shell everywhere: its foot, walls and ceiling.</summary>
    [Fact]
    public void NoTunnelHasAGapAtItsMouth()
    {
        Assert.True(Mouths.Value.Length >= 8);
        var wrong = new System.Collections.Concurrent.ConcurrentBag<string>();
        Parallel.ForEach(Mouths.Value, m =>
        {
            var (mouth, near, _) = m;
            double r = mouth.Road.RailAt(mouth.S);
            // just behind the shell: the foot, the walls, the bends and the ceiling
            const double wide = .06;
            var shell = new List<(double X, double Z)>();
            foreach (int side in new[] { -1, 1 }) shell.AddRange([(side * (r + wide), -.02), (side * (r + wide), .1), (side * (r + wide), 1.8), (side * (r + wide), 3.55), (side * (r + wide - .8), 4.52), (side * (r + wide - 2.6), 5.92)]);
            for (int k = -2; k <= 2; k++) shell.Add((k * (r - 4) / 2, Landscape.Room - .09));
            foreach (double from in new[] { -20, -4, 1, 14 })
                foreach (double x in new[] { -.6, .6 })
                    foreach (double up in new[] { 1.2, 3.4 })
                    {
                        var eye = mouth.At(from, x * r, up);
                        for (double deep = -1.8; deep < 12; deep += .6)
                            foreach (var (to, z) in shell)
                            {
                                var at = mouth.At(deep, to, z);
                                var seen = near.Seen(eye, at);
                                if (seen is { } h && (Vector3.Distance(eye, h) < Vector3.Distance(eye, at) + .1f || mouth.From(h) is var (_, x1, z1) && Math.Abs(x1) < r + .3 && z1 > -.3 && z1 < Landscape.Room + .3)) continue;
                                wrong.Add($"{mouth}: from {from},{x * r:0.0},{up} one sees past {deep:0.0},{to:0.0},{z:0.0}, {(seen is { } p ? mouth.From(p) : "the sky")}");
                            }
                    }
        });
        Report(wrong);
    }

    /// <summary>From outside, also from above, one never sees anything that lies below the ground or in the wall around the mouth: they leave no hole.</summary>
    [Fact]
    public void TheHillClosesAroundTheMouthOfATunnel()
    {
        var wrong = new System.Collections.Concurrent.ConcurrentBag<string>();
        Parallel.ForEach(Mouths.Value, m =>
        {
            var (mouth, near, ground) = m;
            double r = mouth.Road.RailAt(mouth.S), wide = mouth.Road.HalfAt(mouth.S) + 11;
            // everywhere below the ground around the mouth, outside of the shell
            var under = new List<Vector3>();
            for (double deep = -1.5; deep < 5; deep += 1)
                for (double x = -wide; x <= wide; x += 1)
                    if (ground(mouth.At(deep, x, 0)) is { } top)
                        for (double z = -.5; mouth.At(deep, x, z).Z < top - .3; z += .8)
                            if (Math.Abs(x) > r + .3 || z > Landscape.Room + .3) under.Add(mouth.At(deep, x, z));
            // and in the wall around the mouth, down to the ground wherever that is
            for (double deep = -1.7; deep < 2; deep += 1.2)
                for (double x = r + .4; x < mouth.Road.HalfAt(mouth.S) + 8.9; x += .8)
                    foreach (int side in new[] { -1, 1 })
                        if (ground(mouth.At(deep, side * x, 0)) is { } foot)
                            for (float z = Math.Min(foot, mouth.At(deep, side * x, 0).Z) + .1f; z < mouth.At(deep, 0, 9.8).Z; z += .7f) under.Add(mouth.At(deep, side * x, 0) with { Z = z });
            foreach (var eye in new[] { (-25, -.6, 3.4), (-6, .5, 1.2), (-15, 0, 14), (20, 0, 30) }.Select(e => mouth.At(e.Item1, e.Item2 * r, e.Item3)))
            {
                if (ground(eye) is { } g && g > eye.Z - .5) continue;
                foreach (var at in under)
                {
                    // a ray can slip between two triangles that share an edge: a hole is wider than that
                    bool Hidden(Vector3 p) => near.Seen(eye, p) is { } h && Vector3.Distance(eye, h) < Vector3.Distance(eye, p) + .05f;
                    if (Hidden(at) || Hidden(at + new Vector3(.02f, .01f, .02f))) continue;
                    var seen = near.Seen(eye, at);
                    wrong.Add($"{mouth}: from {mouth.From(eye)} one sees into the ground or the wall at {mouth.From(at)}, {(seen is { } p ? mouth.From(p) : "the sky")}");
                }
            }
        });
        Report(wrong);
    }

    /// <summary>A car can't leave through the side of a mouth, nor drive into the wall around it.</summary>
    [Fact]
    public void NoCarDrivesThroughTheWallsOfAMouth()
    {
        var ways = new LandWays(Real.Value);
        const float radius = .85f;
        var wrong = new List<string>();
        foreach (var mouth in All)
        {
            double r = mouth.Road.RailAt(mouth.S);
            (double Deep, double X, double Z) Pushed(double deep, double x)
            {
                var at = mouth.At(deep, x, 0);
                var push = ways.PushOut(at.X, at.Y, radius, at.Z + .3f);
                return mouth.From(at + new Vector3(push.X, push.Y, 0));
            }
            foreach (int side in new[] { -1, 1 })
            {
                for (double deep = -1.8; deep < 14; deep += .3)
                    if (Pushed(deep, side * (r - .4)) is var p && Math.Abs(p.X) > r - radius + .05) wrong.Add($"{mouth}: a car stands in the side at {deep:0.0},{side * (r - .4):0.0}: {p}");
                for (double x = r + 1.2; x < mouth.Road.HalfAt(mouth.S) + 8.5; x += .5)
                    if (Pushed(-2.3, side * x) is var p && p.Deep > -1.9 - radius + .05) wrong.Add($"{mouth}: a car stands in the wall at {side * x:0.0}: {p}");
            }
        }
        Report(wrong);
    }

    static void Report(IReadOnlyCollection<string> wrong) => Assert.True(wrong.Count == 0, $"{wrong.Count}:\n" + string.Join("\n", wrong.GroupBy(w => w.Split(':')[0]).SelectMany(g => g.Take(8).Prepend($"{g.Key}: {g.Count()}"))));
}
