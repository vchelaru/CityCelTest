using CityCelTest;
using CityGen;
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

    /// <summary>From far away the land has squares of 32 m, and the roads and rivers lie on it.</summary>
    [Fact]
    public void TheRoughLandLiesBelowRoadsAndRivers()
    {
        var region = Real.Value;
        var tiles = Tiles.Value;
        const int n = 32;
        const double step = LandTile.Size / n;
        var first = tiles.At(0);
        int nx = Enumerable.Range(0, tiles.Count).Count(i => tiles.At(i).Y0 == first.Y0), w = nx * n + 1, rows = tiles.Count / nx * n + 1;
        var z = new float[w * rows];
        LandFar.Read(LandFar.Make(tiles, region.Plan.Land!.Land, n), z, new float[z.Length], new float[z.Length * LandLook.Values]);
        double At(double x, double y)
        {
            double u = (x - first.X0) / step, v = (y - first.Y0) / step, s = u - (int)u, t = v - (int)v;
            int k = (int)v * w + (int)u;
            return s > t ? z[k] + (z[k + 1] - z[k]) * s + (z[k + w + 1] - z[k + 1]) * t : z[k] + (z[k + w + 1] - z[k + w]) * s + (z[k + w] - z[k]) * t;
        }
        foreach (var f in region.Freeways)
            for (double s = 0; s < f.Line.Length; s += 5)
                foreach (int side in new[] { -1, 0, 1 })
                    if (f.Over!.Kind(s) != "tunnel" && f.Line.At(s, side * (f.HalfAt(s) + Landscape.Verge)) is var (x, y)) Assert.True(At(x, y) < f.Z(s) - .3, $"{f.Plan.Name} at {s}: {At(x, y) - f.Z(s)}");
        foreach (var r in region.Plan.Land.Land.Streams)
            foreach (var (at, level, _) in r.Points)
                if (region.Plan.Land.Land.Bounds.Contains(at.X, at.Y)) Assert.True(At(at.X, at.Y) < level + LandFar.Over, $"{r.Name} at {at}: {At(at.X, at.Y) - level}");
    }
}
