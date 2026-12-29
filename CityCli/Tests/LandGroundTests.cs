using CityCli.Tests;
using CityCelTest;
using CityGen;
using Microsoft.Xna.Framework;
using Xunit;

/// <summary>The ground of the real land as it is drawn and driven on: water that runs down to something, and roads that no ground sticks through.</summary>
public class LandGroundTests
{
    static readonly Lazy<Region> Real = new(() =>
    {
        CityFiles.FindRoot();
        return CityFiles.Read(CityFiles.CityTexts(), new Playground(Playground.InCity), new Countryside(Countryside.InCity));
    });
    static readonly Lazy<LandTiles> Tiles = new(() => new(Real.Value));

    /// <summary>A player saw a torn patch of water in the middle of a hill.</summary>
    [Fact]
    public void EveryRiverRunsDownToSomething()
    {
        var land = Real.Value.Plan.Land!.Land;
        var ground = Tiles.Value.Look.Ground;
        Assert.True(land.Streams.Count > 10);
        foreach (var s in land.Streams)
        {
            double before = 1e9;
            foreach (var (at, level, _) in s.Points)
            {
                Assert.True(level <= before + 1e-6, $"{s.Name} climbs from {before} to {level} at {at}");
                before = level;
                var g = ground.At(at.X, at.Y);
                // or it runs through a pipe under a road
                Assert.True(g.Bank < 0 && g.Z < g.Water || g.High < g.Water + .5, $"{s.Name} is dry at {at}: {g}");
            }
            var (end, _, half) = s.Points[^1];
            bool sea = land.Shore(end.X, end.Y) < half + 30, edge = !land.Bounds.Grow(-40).Contains(end.X, end.Y);
            bool river = land.Streams.Exists(o => o != s && o.Points.Any(p => (p.At - end).Length < p.Half + 30));
            Assert.True(sea || edge || river, $"{s.Name} ends at {end}, in nothing");
        }
    }

    /// <summary>A player saw pointed pieces of ground on the road and on the strip beside it. The same triangles carry the cars.</summary>
    [Fact]
    public void NoGroundSticksThroughARoad()
    {
        var region = Real.Value;
        var tiles = Tiles.Value;
        var wrong = new System.Collections.Concurrent.ConcurrentBag<string>();
        Parallel.ForEach(region.Freeways, f =>
        {
            for (double s = 8; s < f.Line.Length - 8; s += 3)
            {
                if (f.Over!.Kind(s) != "" || f.Over.Kind(s - 6) != "" || f.Over.Kind(s + 6) != "") continue;
                double half = f.HalfAt(s), wide = half + Landscape.Verge - .05;
                for (double off = -wide; off <= wide; off += wide / 12)
                {
                    var (x, y) = f.Line.At(s, off);
                    int i = Enumerable.Range(0, tiles.Count).First(i => tiles.At(i).Contains(x, y));
                    double road = f.Z(s) - Math.Max(Math.Abs(off) - half, 0) * .1;
                    if (tiles[i].At(x, y) is { } g && g.Height > road - .05) wrong.Add($"{f.Plan.Name} at {s:0}, {off:0.0} from its middle: {g.Height - road:0.00} m over it");
                }
            }
        });
        Assert.Empty(wrong);
    }

    /// <summary>The round map of the dashboard draws the same shapes.</summary>
    [Fact]
    public void TunnelsArePaleOnTheMapAndOtherRoadsAreNot()
    {
        var region = Real.Value;
        var pale = CityMap.Shapes(region).Where(s => s.On == CityMap.On.Road && s.Color == CityMap.Tunnel).ToArray();
        foreach (var s in pale) Assert.Contains(region.Freeways, f => f.Line.Locate(s.X, s.Y, out double at, out double off) && Math.Abs(off) < 1 && f.Over!.Kind(at) == "tunnel");
        foreach (var f in region.Freeways)
            foreach (var (from, to) in MapSights.Parts(f, "tunnel"))
                for (double s = from + 20; s < to - 20; s += 40)
                    Assert.Contains(pale, p => Math.Abs(p.X - f.Line.At(s).X) + Math.Abs(p.Y - f.Line.At(s).Y) < 20);
    }

    /// <summary>From far away the land has squares of 32 m, and the roads and rivers lie on it.</summary>
    [Fact]
    public void TheRoughLandLiesBelowRoadsAndRivers()
    {
        var region = Real.Value;
        var At = Rough.Value;
        foreach (var f in region.Freeways)
            for (double s = 0; s < f.Line.Length; s += 5)
                foreach (int side in new[] { -1, 0, 1 })
                    if (f.Over!.Kind(s) != "tunnel" && f.Line.At(s, side * (f.HalfAt(s) + Landscape.Verge)) is var (x, y)) Assert.True(At(x, y) < f.Z(s) - .3, $"{f.Plan.Name} at {s}: {At(x, y) - f.Z(s)}");
        foreach (var r in region.Plan.Land!.Land.Streams)
            foreach (var (at, level, _) in r.Points)
                if (region.Plan.Land.Land.Bounds.Contains(at.X, at.Y)) Assert.True(At(at.X, at.Y) < level + LandFar.Over, $"{r.Name} at {at}: {At(at.X, at.Y) - level}");
    }

    /// <summary>
    /// A player saw blue and pink lines across the land: the sky, through a gap between a square with fine ground and one with rough ground, which was higher. Each has a wall down at
    /// its edge. Where the rough one is higher, its wall is looked at from the other side; where it is lower, the fine one's reaches down to it. Two fine ones have the same edge.
    /// </summary>
    [Fact]
    public void NoSkyBetweenTheSquaresOfTheLand()
    {
        var tiles = Tiles.Value;
        var ground = tiles.Look.Ground;
        var city = new CityMesh(Real.Value, new Palette(Path.Combine(Folder.Real, "Content", "Models", "City", "palette.txt")));
        var whole = city.Whole(null, tiles).Last(m => m != null)!;
        int nx = Enumerable.Range(0, tiles.Count).Count(i => tiles.At(i).Y0 == tiles.At(0).Y0);
        var wrong = new System.Collections.Concurrent.ConcurrentBag<string>();
        Parallel.For(0, tiles.Count, t =>
        {
            var r = tiles.At(t);
            var section = whole.Sections[t];
            int N = LandTile.N;
            for (int side = 0; side < 4; side++)
            {
                Vector3 inside = side == 0 ? Vector3.UnitX : side == 1 ? -Vector3.UnitX : side == 2 ? Vector3.UnitY : -Vector3.UnitY;
                for (int i = 1; i < N; i += 2)
                {
                    int gi = side == 0 ? 0 : side == 1 ? N : i, gj = side == 2 ? 0 : side == 3 ? N : i;
                    double x = r.X0 + gi * LandTile.Step, y = r.Y0 + gj * LandTile.Step;
                    if (!ground.Bounds.Grow(-1).Contains(x, y) || ground.InTown(x, y, 8)) continue;
                    var c = tiles[t].Corners[gj * (N + 1) + gi];
                    float fine = Math.Max(c.Z, c.Bank < 0 ? c.Water : c.Z), rough = (float)Rough.Value(x, y);
                    if (side == 1 && (t + 1) % nx != 0 && tiles[t + 1].Corners[gj * (N + 1)] is var other && Math.Abs(other.Z - c.Z) > .01) wrong.Add($"at {x:0},{y:0} two fine squares are {other.Z - c.Z:0.00} m apart");
                    if (fine - rough > LandTile.Wall) wrong.Add($"at {x:0},{y:0} the rough land is {fine - rough:0.0} m lower");
                    // from beside it, at each height between the two, every 32 m
                    for (float z = rough - .5f; z > fine && i % 8 == 3; z -= 2)
                        if (whole.Hit(new Vector3((float)(x - whole.From.X), (float)(y - whole.From.Y), z) - inside, inside, section.First * 3, (section.First + section.Count) * 3) > 1.1f)
                        {
                            wrong.Add($"at {x:0},{y:0} one looks under the rough land, which is {rough - fine:0.0} m higher");
                            break;
                        }
                }
            }
        });
        Assert.True(wrong.IsEmpty, $"{wrong.Count}: " + string.Join("\n", wrong.Take(5)));
    }

    /// <summary>The height of the rough land.</summary>
    static readonly Lazy<Func<double, double, double>> Rough = new(() =>
    {
        var tiles = Tiles.Value;
        const int n = 32;
        const double step = LandTile.Size / n;
        var first = tiles.At(0);
        int nx = Enumerable.Range(0, tiles.Count).Count(i => tiles.At(i).Y0 == first.Y0), w = nx * n + 1, rows = tiles.Count / nx * n + 1;
        var z = new float[w * rows];
        LandFar.Read(LandFar.Make(tiles, Real.Value.Plan.Land!.Land, n), z, new float[z.Length], new float[z.Length * LandLook.Values]);
        return (x, y) =>
        {
            double u = (x - first.X0) / step, v = (y - first.Y0) / step;
            int i = Math.Clamp((int)u, 0, w - 2), j = Math.Clamp((int)v, 0, rows - 2), k = j * w + i;
            (u, v) = (u - i, v - j);
            return u > v ? z[k] + (z[k + 1] - z[k]) * u + (z[k + w + 1] - z[k + 1]) * v : z[k] + (z[k + w + 1] - z[k + w]) * u + (z[k + w] - z[k]) * v;
        };
    });
}
