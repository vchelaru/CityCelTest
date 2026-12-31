using CityCli.Tests;
using CityCelTest;
using CityGen;
using Microsoft.Xna.Framework;
using Xunit;

/// <summary>Nothing of the land hangs into a tunnel. A player drove under a dark green piece of the hill that cut through ceiling and wall (marks 89, 90).</summary>
public class TunnelGroundTests
{
    /// <summary>From the middle of a tunnel to where ground may be, and from the road up to there: the walls with the shell around them.</summary>
    const double Beside = 1.05, Up = Landscape.Room + .3;

    /// <summary>
    /// All triangles of the land as they are drawn, close by and from far away, with the walls below the edges of its squares: those stay below the ground, where a test of its height doesn't see them.
    /// Lines run through every tunnel, along it and across. The far land is only drawn more than a kilometer away, and its large squares have to come down to the road
    /// somewhere behind each mouth, in a slope that faces out: of it only the walls count.
    /// </summary>
    [Fact]
    public void NoGroundIsInATunnel()
    {
        var region = TunnelMouthTests.Real.Value;
        var tiles = new LandTiles(region);
        var city = new CityMesh(region, Folder.Materials);
        var lines = new List<(Vector3 A, Vector3 B, string At)>();
        int tunnels = 0;
        foreach (var f in region.Freeways)
            foreach (var (from, to) in MapSights.Parts(f, "tunnel"))
            {
                tunnels++;
                Vector3 At(double s, double off, double up) => f.Line.At(s, off) is var (x, y) ? new((float)x, (float)y, (float)(f.Z(s) + up)) : default;
                const double step = 2;
                for (double s = from + .5; s + step < to; s += step)
                {
                    double wide = f.RailAt(s) + Beside;
                    string at = $"{f.Plan.Name} at {s:0}";
                    foreach (double up in new[] { .3, 2.5, 4.5, Up })
                    {
                        lines.Add((At(s, -wide, up), At(s, 0, up), at));
                        lines.Add((At(s, 0, up), At(s, wide, up), at));
                        for (int k = -4; k <= 4; k++) lines.Add((At(s, wide * k / 4, up), At(s + step, wide * k / 4, up), at));
                    }
                }
            }
        Assert.True(tunnels > 0);
        // by squares, as there are many of both
        const float cell = 16;
        static IEnumerable<(int, int)> Cells(Vector3 min, Vector3 max)
        {
            for (int j = (int)MathF.Floor(min.Y / cell); j <= (int)MathF.Floor(max.Y / cell); j++)
                for (int i = (int)MathF.Floor(min.X / cell); i <= (int)MathF.Floor(max.X / cell); i++) yield return (i, j);
        }
        var near = lines.SelectMany((l, i) => Cells(Vector3.Min(l.A, l.B), Vector3.Max(l.A, l.B)).Select(c => (c, i))).ToLookup(l => l.c, l => l.i);

        var close = Enumerable.Range(0, tiles.Count).AsParallel().Where(i => tiles.At(i).Grow(20) is var r && lines.Exists(l => r.Contains(l.A.X, l.A.Y)))
            .SelectMany(i => Inside(new CityMesh(city).Tile(null, tiles[i]).Last()!, false)).Distinct().ToArray();
        var far = Inside(new CityMesh(city).Whole(null, tiles, true).Last()!, true);
        string Say(string of, IEnumerable<string> l) => $"{of}: {l.Count()} places: {string.Join(", ", l.Order().Take(400))}\n";
        Assert.True(close.Length + far.Count == 0, Say("close by", close) + Say("from far away", far));

        HashSet<string> Inside(CelModel m, bool walls)
        {
            var found = new HashSet<string>();
            var from = new Vector3(m.From.X, m.From.Y, 0);
            for (int t = 0; t < m.Triangles; t++)
            {
                var (a, b, c) = m.Triangle(t);
                Vector3 min = Vector3.Min(a, Vector3.Min(b, c)) + from, max = Vector3.Max(a, Vector3.Max(b, c)) + from;
                var lies = Vector3.Cross(b - a, c - a);
                if (walls && Math.Abs(lies.Z) > 1e-3f * lies.Length()) continue;
                foreach (var at in Cells(min, max))
                    foreach (int i in near[at])
                    {
                        var (p, q, where) = lines[i];
                        if (Math.Max(p.Z, q.Z) < min.Z || Math.Min(p.Z, q.Z) > max.Z || !Cross(p - from, q - from, a, b, c)) continue;
                        found.Add(where);
                    }
            }
            return found;
        }

        static bool Cross(Vector3 p, Vector3 q, Vector3 a, Vector3 b, Vector3 c)
        {
            Vector3 way = q - p, ab = b - a, ac = c - a, n = Vector3.Cross(way, ac), t = p - a;
            float d = Vector3.Dot(ab, n);
            if (MathF.Abs(d) < 1e-7f) return false;
            var o = Vector3.Cross(t, ab);
            float u = Vector3.Dot(t, n) / d, v = Vector3.Dot(way, o) / d, s = Vector3.Dot(ac, o) / d;
            return u >= 0 && v >= 0 && u + v <= 1 && s is >= 0 and <= 1;
        }
    }
}
