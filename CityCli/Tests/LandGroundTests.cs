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

    /// <summary>A player saw clouds of dust come out of the asphalt of the coast road (mark 66). One place of each kind of paved surface, and loose ground so that it does not only say no.</summary>
    [Fact]
    public void NoDustStartsOnAnyPavedSurface()
    {
        var (playground, country) = (new Playground(Playground.InCity), new Countryside(Countryside.InCity));
        var built = new BuiltRegion(Real.Value, playground, country);
        var ground = new LooseGround([built]);
        var world = new World(Real.Value, playground, country);
        (float Dust, string Material, bool) At(double x, double y, bool tire = false)
        {
            var origin = new System.Numerics.Vector2(MathF.Round((float)x), MathF.Round((float)y));
            return ground.At(world.From(origin), new((float)(x - origin.X), (float)(y - origin.Y)), origin, tire);
        }
        var places = new List<(string, Spot)> { ("coast road", new(6023.62, 4248.724)) };
        foreach (string kind in new[] { "", "bridge" })
        {
            var road = Real.Value.Freeways.First(f => Enumerable.Range(1, (int)f.Line.Length / 10 - 1).Any(i => f.Over!.Kind(i * 10) == kind));
            double s = Enumerable.Range(1, (int)road.Line.Length / 10 - 1).First(i => road.Over!.Kind(i * 10) == kind) * 10;
            var (x, y) = road.Line.At(s);
            places.Add((kind == "" ? "freeway" : kind, new(x, y)));
        }
        Spot Middle(string mark) => Real.Value.Hubs.SelectMany(h => h.Marks).First(m => m.Kind == mark).Area is var a ? new((a.X0 + a.X1) / 2, (a.Y0 + a.Y1) / 2) : default;
        places.Add(("street", Middle("road")));
        places.Add(("parking lot", Middle("pave_concrete")));
        Assert.Equal(places.Select(p => (p.Item1, 0f)), places.Select(p => (p.Item1, At(p.Item2.X, p.Item2.Y).Dust)));
        Assert.True(At(Middle("pave_sand").X, Middle("pave_sand").Y).Dust > 0);
        // a tire on a beach, and in the sea beside it
        Assert.Equal((1, "sand"), (At(5330, -1740, true).Dust, At(5330, -1740, true).Material));
        Assert.Equal(0, At(5139, -161, true).Dust);
        // around the mark: what gives dust there is neither the road nor the cliff
        for (int x = -60; x <= 60; x += 4) for (int y = -60; y <= 60; y += 4)
            if (At(6023 + x, 4248 + y).Dust > 0 && world.GroundAt(new(6023 + x, 4248 + y), float.MaxValue) is var g) Assert.True(g.Surface != CarPhysics.Surface.Road && g.Slope.Length() < .45f);
    }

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
                Assert.True(g.Bank < 0 && g.Z < g.Water, $"{s.Name} is dry at {at}: {g}");
            }
            var (end, _, half) = s.Points[^1];
            bool sea = land.Shore(end.X, end.Y) < half + 30, edge = !land.Bounds.Grow(-40).Contains(end.X, end.Y);
            bool river = land.Streams.Exists(o => o != s && o.Points.Any(p => (p.At - end).Length < p.Half + 30));
            Assert.True(sea || edge || river, $"{s.Name} ends at {end}, in nothing");
        }
    }

    /// <summary>The edge of a narrow river was torn: between corners 4 m apart its water was drawn too narrow, and in places not at all.</summary>
    [Fact]
    public void NarrowRiversAreDrawnAsWideAsTheyAre()
    {
        var land = Real.Value.Plan.Land!.Land;
        var tiles = Tiles.Value;
        var on = new System.Collections.Concurrent.ConcurrentDictionary<int, LandTile>();
        // meters to the water, as the triangles have it
        float Drawn(Spot p)
        {
            var t = on.GetOrAdd(Enumerable.Range(0, tiles.Count).First(i => tiles.At(i).Contains(p.X, p.Y)), i => tiles[i]);
            double u = (p.X - t.X0) / LandTile.Step, v = (p.Y - t.Y0) / LandTile.Step;
            var (z, row) = (t.Corners, LandTile.N + 1);
            if (t.Fine.TryGetValue((int)v * LandTile.N + (int)u, out var h)) (z, row, u, v) = (h, LandTile.Parts + 1, u % 1 * LandTile.Parts, v % 1 * LandTile.Parts);
            int k = (int)v * row + (int)u;
            float a = z[k].Bank, b = z[k + 1].Bank, c = z[k + row + 1].Bank, d = z[k + row].Bank, s = (float)(u % 1), r = (float)(v % 1);
            return s > r ? a + (b - a) * s + (c - b) * r : a + (c - d) * s + (d - a) * r;
        }
        var torn = new System.Collections.Concurrent.ConcurrentBag<string>();
        int seen = 0;
        Parallel.ForEach(land.Streams.SelectMany(s => s.Points.Select(p => (s.Name, p.At, p.Half))).Where(p => p.Half < 5 && land.Bounds.Grow(-20).Contains(p.At.X, p.At.Y)), p =>
        {
            // not where a road or a town changes the ground, or two rivers meet
            if (Math.Abs(tiles.Look.Ground.At(p.At.X, p.At.Y).Bank + p.Half) > .3) return;
            Interlocked.Increment(ref seen);
            if (Drawn(p.At) > -.6 * p.Half) torn.Add($"{p.Name} at {p.At}: {-Drawn(p.At):0.0} of {p.Half:0.0} m");
        });
        Assert.True(seen > 1500, $"{seen} places");
        Assert.True(torn.IsEmpty, $"{torn.Count} of {seen}: " + string.Join("\n", torn.Take(6)));
    }

    /// <summary>Smaller squares that lie side by side have the same corners along the edge between them, also where a river leaves those of a road.</summary>
    [Fact]
    public void SmallSquaresMeetAtTheirEdges()
    {
        const int N = LandTile.N, m = LandTile.Parts + 1;
        var tiles = Tiles.Value;
        var apart = new System.Collections.Concurrent.ConcurrentBag<string>();
        static bool Gap(LandTile.Corner a, LandTile.Corner b) => Math.Abs(a.Z - b.Z) > .02 || Math.Min(a.Bank, b.Bank) < 0 && (Math.Abs(a.Bank - b.Bank) > .02 || Math.Abs(a.Water - b.Water) > .02);
        Parallel.For(0, tiles.Count, k =>
        {
            var t = tiles[k];
            _ = t.Corners;
            foreach (var (q, h) in t.Fine)
                for (int e = 0; e < m; e++)
                {
                    if (q % N < N - 1 && t.Fine.TryGetValue(q + 1, out var right) && Gap(h[e * m + m - 1], right[e * m])) apart.Add($"{t.X0 + (q % N + 1) * LandTile.Step},{t.Y0 + q / N * LandTile.Step + e}");
                    if (t.Fine.TryGetValue(q + N, out var above) && Gap(h[(m - 1) * m + e], above[e])) apart.Add($"{t.X0 + q % N * LandTile.Step + e},{t.Y0 + (q / N + 1) * LandTile.Step}");
                }
        });
        Assert.True(apart.IsEmpty, $"{apart.Count}: " + string.Join(" ", apart.Take(8)));
    }

    /// <summary>At 12 of 17 bridges a river ended at the road with a straight edge, because the road was too low over it.</summary>
    [Fact]
    public void EveryRiverPassesUnderEveryRoad()
    {
        var region = Real.Value;
        var ground = Tiles.Value.Look.Ground;
        var wrong = new List<string>();
        int bridges = 0;
        foreach (var f in region.Freeways)
            foreach (var river in region.Plan.Land!.Land.Streams)
                for (int i = 1; i < river.Points.Length; i++)
                {
                    var (a, b) = (river.Points[i - 1], river.Points[i]);
                    if (!f.Line.Locate(a.At.X, a.At.Y, out double s, out double from) || !f.Line.Locate(b.At.X, b.At.Y, out _, out double to) || from * to > 0) continue;
                    var at = $"{f.Plan.Name} at {s:0} over {river.Name}";
                    bridges++;
                    if (f.Over!.Kind(s) != "bridge") wrong.Add($"{at}: no bridge");
                    if (f.Z(s) - a.Level < Landscape.Beam + .3) wrong.Add($"{at}: {f.Z(s) - a.Level:0.0} m over the water");
                    // along the river, from one side of the road to the other
                    for (int k = Math.Max(i - 5, 0); k < Math.Min(i + 5, river.Points.Length); k++)
                        if (river.Points[k].At is var p && ground.At(p.X, p.Y) is var g && (g.Bank >= 0 || g.Z >= g.Water)) wrong.Add($"{at}: dry at {p}");
                    // and as deep there as beside it: no shallows across the river
                    if (ground.At((a.At.X + b.At.X) / 2, (a.At.Y + b.At.Y) / 2).Bank > -2) wrong.Add($"{at}: shallow below the bridge");
                }
        Assert.True(bridges > 12, $"{bridges} bridges");
        Assert.Empty(wrong);
    }

    /// <summary>A player drove below the water of the river beside the road. A road lies over all water that one sees beside it: rivers, lakes and the sea.</summary>
    [Fact]
    public void NoRoadLiesLowerThanTheWaterBesideIt()
    {
        var land = Real.Value.Plan.Land!.Land;
        var wrong = new List<string>();
        int beside = 0;
        foreach (var f in Real.Value.Freeways)
            for (double s = 10; s < f.Line.Length; s += 10)
            {
                if (f.Over!.Kind(s) == "tunnel") continue;
                var (at, way) = (f.Line.At(s), f.Line.Way(s));
                double water = land.Beside(new(at.X, at.Y), new(way.X, way.Y), f.HalfAt(s)), over = f.Z(s) - water;
                if (water > -1) beside++;
                // at both ends it is as high as the town
                if (over < (Math.Min(s, f.Line.Length - s) < 160 ? .5 : Landscape.Above - .25)) wrong.Add($"{f.Plan.Name} at {s:0}: {over:0.0} m over the water beside it");
            }
        Assert.True(beside > 400, $"water beside {beside * 10} m of road");
        Assert.Empty(wrong);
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
                    double road = f.Z(s) + Math.Max(Math.Abs(off) - half, 0) / Landscape.Verge * region.Edge(f, s, off);
                    if (tiles[i].At(x, y) is { } g && g.Height > road - .05) wrong.Add($"{f.Plan.Name} at {s:0}, {off:0.0} from its middle: {g.Height - road:0.00} m over it");
                }
            }
        });
        Assert.True(wrong.IsEmpty, string.Join("\n", wrong.Order()));
    }

    /// <summary>
    /// A player drove under brown and green fields that lay over the road, and saw one hang over a beach (marks 69, 70, 72): the fields around a town that thins out went on past its level ground,
    /// at its height. What is drawn of each town lies below the roads over the land with the strips beside them, and outside of the town's box on the ground of the land.
    /// </summary>
    [Fact]
    public void NoGroundOfATownLiesOverARoadOrHangsOverTheLand()
    {
        const double cell = 8;
        var region = Real.Value;
        var tiles = Tiles.Value;
        var city = new CityMesh(region, new Palette(CityFiles.Materials));
        var over = new List<(double High, string Where)>();
        var hangs = new List<(double High, string Where)>();
        int looked = 0, outside = 0;
        var bounds = tiles.Look.Ground.Bounds;
        int row = (int)Math.Ceiling((bounds.X1 - bounds.X0) / LandTile.Size);
        double Land(double x, double y) => tiles[(int)((y - bounds.Y0) / LandTile.Size) * row + (int)((x - bounds.X0) / LandTile.Size)].At(x, y)?.Height ?? double.NaN;
        foreach (var (hub, plan) in region.Hubs.Zip(region.Plan.Hubs))
        {
            // its triangles by the squares that they reach into
            var at = new Dictionary<(int, int), List<(Vector3 A, Vector3 B, Vector3 C)>>();
            foreach (var m in new CityMesh(city).Ground(null, hub).OfType<CelModel>())
                for (int t = 0; t < m.Triangles; t++)
                {
                    Vector3 P(int c) => m.Corners[m.Corner(t, c)].Position + new Vector3(m.From.X, m.From.Y, (float)hub.Rise);
                    var (a, b, c) = (P(0), P(1), P(2));
                    for (int i = (int)Math.Floor(Math.Min(a.X, Math.Min(b.X, c.X)) / cell); i <= Math.Max(a.X, Math.Max(b.X, c.X)) / cell; i++)
                        for (int j = (int)Math.Floor(Math.Min(a.Y, Math.Min(b.Y, c.Y)) / cell); j <= Math.Max(a.Y, Math.Max(b.Y, c.Y)) / cell; j++)
                            if (at.TryGetValue((i, j), out var l)) l.Add((a, b, c)); else at[(i, j)] = [(a, b, c)];
                }
            float? Top(double x, double y)
            {
                float? top = null;
                if (!at.TryGetValue(((int)Math.Floor(x / cell), (int)Math.Floor(y / cell)), out var l)) return null;
                foreach (var (a, b, c) in l)
                {
                    float px = (float)(x - a.X), py = (float)(y - a.Y), bx = b.X - a.X, by = b.Y - a.Y, cx = c.X - a.X, cy = c.Y - a.Y, all = bx * cy - by * cx;
                    if (Math.Abs(all) < 1e-6f) continue;
                    float u = (px * cy - py * cx) / all, v = (bx * py - by * px) / all;
                    if (u >= 0 && v >= 0 && u + v <= 1 && a.Z + (b.Z - a.Z) * u + (c.Z - a.Z) * v is var z && !(z < top)) top = z;
                }
                return top;
            }
            foreach (var f in region.Freeways)
            {
                double high = 0, from = -1, last = -1;
                void End() { if (from >= 0) over.Add((high, $"{plan.Name} over {f.Plan.Name} from {from:0} to {last:0}")); (high, from) = (0, -1); }
                for (double s = 0; s <= f.Line.Length; s += 2)
                {
                    double half = f.HalfAt(s), wide = half + Landscape.Verge - .05, most = -1e9;
                    if (f.Over!.Kind(s) == "tunnel" || !hub.Bounds.Grow(300).Contains(f.Line.At(s).X, f.Line.At(s).Y)) { End(); continue; }
                    looked++;
                    for (int k = -8; k <= 8; k++)
                        // in the town's box the strip beside the road is the town's own curb
                        if (f.Line.At(s, wide * k / 8) is var (x, y) && (Math.Abs(wide * k / 8) < half - .1 || !hub.Bounds.Contains(x, y)) && Top(x, y) is { } z) most = Math.Max(most, z - f.Z(s) + Math.Max(Math.Abs(wide * k / 8) - half, 0) * .1);
                    if (most > .02) { if (from < 0) from = s; (high, last) = (Math.Max(high, most), s); } else End();
                }
                End();
            }
            // squares of 2 m of what is drawn outside of its box, and which of its marks that is
            var box = hub.Bounds;
            var found = new Dictionary<string, double>();
            foreach (var ((i, j), _) in at)
                for (int k = 0; k < 16; k++)
                {
                    double x = i * cell + k % 4 * 2 + 1, y = j * cell + k / 4 * 2 + 1;
                    if (box.Contains(x, y) || Top(x, y) is not { } z) continue;
                    outside++;
                    double off = z - Land(x, y);
                    if (Math.Abs(off) < .15) continue;
                    var m = hub.Marks.FirstOrDefault(m => m.Plot.Grow(.2).Contains(x, y));
                    string where = $"{plan.Name} {(m == null ? $"at {x:0},{y:0}" : $"{m.Kind} at {(m.Area.X0 + m.Area.X1) / 2:0},{(m.Area.Y0 + m.Area.Y1) / 2:0}")}";
                    if (Math.Abs(off) > Math.Abs(found.GetValueOrDefault(where))) found[where] = off;
                }
            hangs.AddRange(found.Select(f => (f.Value, f.Key)));
        }
        Assert.True(looked > 300 && outside > 1000, $"{looked} places on roads, {outside} outside of towns");
        static string Worst(List<(double High, string Where)> l) => $"{l.Count}: " + string.Join("; ", l.OrderByDescending(o => Math.Abs(o.High)).Take(8).Select(o => $"{o.High:0.00} m, {o.Where}"));
        Assert.True(over.Count + hangs.Count == 0, $"over a road {Worst(over)}\nnot on the land {Worst(hangs)}\n{outside} m2 / 4 outside");
    }

    /// <summary>Where two squares of the land meet in a town, a thin green wall stood 14 cm high across its streets.</summary>
    [Fact]
    public void TheEdgeOfASquareOfLandDoesNotCrossATown()
    {
        var tiles = Tiles.Value;
        var town = Real.Value.Hubs[0].Bounds.Grow(-3);
        var mesh = new CityMesh(Real.Value, Folder.Materials);
        int squares = 0;
        for (int i = 0; i < tiles.Count; i++)
        {
            var a = tiles.At(i);
            if (a.X1 < town.X0 || a.X0 > town.X1 || a.Y1 < town.Y0 || a.Y0 > town.Y1) continue;
            squares++;
            foreach (var model in new CityMesh(mesh).Tile(null, tiles[i]))
                if (model != null) Assert.DoesNotContain(model.Corners, c => town.Contains(c.Position.X + model.From.X, c.Position.Y + model.From.Y));
        }
        Assert.True(squares > 1);
    }

    /// <summary>The bank of a road was lit as if it fell 2 to 1, so a gentle one was dark in full sun (mark 85). A road without a railing, and a freeway.</summary>
    [Fact]
    public void ABankIsLitAsSteepAsItIs()
    {
        var tiles = Tiles.Value;
        var mesh = new CityMesh(Real.Value, Folder.Materials);
        var seen = new List<string>();
        foreach (var (road, from, side) in new[] { ("Kita", 1190, -1), ("Aozora", 805, 1) })
        {
            var f = Real.Value.Freeways.First(f => f.Plan.Name == road);
            var (px, py) = f.Line.At(from);
            var angles = new List<double>();
            foreach (var m in new CityMesh(mesh).Tile(null, tiles[Enumerable.Range(0, tiles.Count).First(i => tiles.At(i).Contains(px, py))]))
                for (int i = 0; i < (m?.Triangles ?? 0); i++)
                {
                    var c = Enumerable.Range(0, 3).Select(k => m!.Corners[m.Corner(i, k)]).ToArray();
                    var way = Vector3.Cross(c[1].Position - c[0].Position, c[2].Position - c[0].Position);
                    if (way.Length() < .02f || !c.All(v => f.Line.Locate(v.Position.X + m!.From.X, v.Position.Y + m.From.Y, out double s, out double off) && Math.Abs(s - from) < 20
                        && off * side - f.HalfAt(s) - Landscape.Verge is > .2 and < 4 && tiles.Look.Ground.At(v.Position.X + m.From.X, v.Position.Y + m.From.Y) is var g && g.Low > g.Land + .1)) continue;
                    var n = Vector3.Normalize(c.Select(v => { var u = v.Normal.ToVector4(); return new Vector3(u.X, u.Y, u.Z); }).Aggregate((a, b) => a + b));
                    angles.Add(Math.Acos(Math.Clamp(Math.Abs(Vector3.Dot(n, Vector3.Normalize(way))), 0, 1)) * 180 / Math.PI);
                }
            seen.Add($"{road}: {angles.Count} triangles, {angles.DefaultIfEmpty(99).Average():0} degrees off, {angles.DefaultIfEmpty(99).Max():0} at most");
            Assert.True(angles.Count > 20 && angles.Average() < 5, string.Join("\n", seen));
        }
    }

    /// <summary>While the game starts, all processors make the ground, and later one thread in short steps: the triangles and their order are the same.</summary>
    [Fact]
    public void TheGroundIsTheSameFromOneThreadAndFromAll()
    {
        var tiles = Tiles.Value;
        var mesh = new CityMesh(Real.Value, Folder.Materials);
        var at = Real.Value.Hubs[0].Bounds;
        int square = Enumerable.Range(0, tiles.Count).First(i => tiles.At(i).Contains(at.X0, at.Y0));                 // with a part of a town, which is left out
        Same(atOnce => new CityMesh(mesh).Tile(null, tiles[square], atOnce));
        Same(atOnce => new CityMesh(mesh).Whole(null, tiles, atOnce));

        static void Same(Func<bool, IEnumerable<CelModel?>> make)
        {
            var (one, all) = (make(false).Last(m => m != null)!, make(true).Last(m => m != null)!);
            Assert.True(one.Triangles > 1000);
            Assert.Equal(one.Triangles, all.Triangles);
            Assert.True(one.Corners.AsSpan().SequenceEqual(all.Corners));
            Assert.True(Enumerable.Range(0, one.Triangles * 3).All(i => one.Corner(i / 3, i % 3) == all.Corner(i / 3, i % 3)));
            Assert.Equal(one.Sections, all.Sections);
        }
    }

    /// <summary>In a tall window a river stopped in the middle of the map, where the known land ends.</summary>
    [Fact]
    public void RiversOnTheMapGoOnPastTheEndOfTheLand()
    {
        var land = Real.Value.Plan.Land!.Land;
        int past = 0;
        foreach (var (course, stream) in MapRelief.Courses(land).Zip(land.Streams))
        {
            var (end, last) = (course[^1].At, stream.Points[^1].At);
            for (int i = 1; i < course.Length; i++) Assert.True((course[i].At - course[i - 1].At).Length < 400, $"{stream.Name} jumps at {course[i].At}");
            if (land.Bounds.Grow(-40).Contains(last.X, last.Y)) { Assert.True((end - last).Length < 20); continue; }
            past++;
            Assert.True((end - last).Length > 300, $"{stream.Name} ends at {end}");
        }
        Assert.True(past > 0);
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

    /// <summary>
    /// A player saw saw-toothed edges between rock and woods beside a tunnel. The kinds of ground have smooth borders, but where a cut or a fill of a road ended all at once, at a tunnel
    /// or a bridge, the ground jumped from one square to the next. Beside the concrete around a mouth it goes on without a jump, and so does what decides where rock begins.
    /// </summary>
    [Fact]
    public void CutsAndFillsDoNotEndInAStep()
    {
        var ground = Tiles.Value.Look.Ground;
        var wrong = new List<string>();
        int seen = 0;
        foreach (var f in Real.Value.Freeways)
            for (double s = 1; s < f.Line.Length; s += .5)
            {
                string before = f.Over!.Kind(s - .5), after = f.Over.Kind(s);
                if (before == after) continue;
                seen++;
                double half = f.HalfAt(s);
                for (double off = half + (before == "tunnel" || after == "tunnel" ? LandWays.PortalWide : Landscape.Verge + 1); off < half + 60; off += 1)
                    foreach (int side in new[] { -1, 1 })
                    {
                        var (x0, y0) = f.Line.At(s - .5, side * off);
                        var (x1, y1) = f.Line.At(s, side * off);
                        var (a, b) = (ground.At(x0, y0), ground.At(x1, y1));
                        // a cut or a fill is as steep as 4 to 1 at most
                        double step = Math.Sqrt((x1 - x0) * (x1 - x0) + (y1 - y0) * (y1 - y0)) * 4 + .3;
                        if (Math.Abs(a.Z - b.Z) > step) wrong.Add($"{f.Plan.Name} at {s:0}, {side * off:0} from its middle, {before}-{after}: {b.Z - a.Z:0.0} m");
                        if ((a.Land > a.High || b.Land > b.High) && Math.Abs(a.Beside - b.Beside) > step) wrong.Add($"{f.Plan.Name} at {s:0}, {side * off:0} from its middle, {before}-{after}: the cut ends");
                    }
            }
        // and to the sides, where nothing knows of the road any more
        foreach (var f in Real.Value.Freeways)
            for (double s = 4; s < f.Line.Length; s += 8)
                foreach (int side in new[] { -1, 1 })
                {
                    double? before = null;
                    for (double off = f.HalfAt(s) + LandWays.PortalWide + 1; off < CityGen.Curve.Reach + 4; off += .25)
                    {
                        var (x, y) = f.Line.At(s, side * off);
                        double z = ground.At(x, y).Z;
                        if (before is { } last && Math.Abs(z - last) > 2) wrong.Add($"{f.Plan.Name} at {s:0}, {side * off:0.0} from its middle: {z - last:0.0} m");
                        before = z;
                    }
                }
        Assert.InRange(seen, 10, 1000);
        Assert.True(wrong.Count == 0, $"{wrong.Count} at {seen} ends: " + string.Join("\n", wrong.Take(12)));
    }

    /// <summary>A player's car hung over the edge of a road, half on it: the bank fell as steeply as a wall right beside the strip along the road, and no rail stood there (mark 79).</summary>
    [Fact]
    public void WhereNoRailStandsACarCanDriveOffARoadAndBack()
    {
        const double wide = .75, most = .6;                           // the bank falls 1 in 3, and the land beyond it may be steeper
        var region = Real.Value;
        var ground = Tiles.Value.Look.Ground;
        var wrong = new List<string>();
        int open = 0;
        foreach (var f in region.Freeways)
        {
            var rails = region.Land.Rails.Where(r => r.Line == f.Line && r.Kind != "barrier").ToArray();
            for (double s = 2; s < f.Line.Length; s += 6)
                foreach (int side in new[] { -1, 1 })
                {
                    if (f.Over!.Kind(s) != "" || Array.Exists(rails, r => r.S0 <= s && s <= r.S1 && r.Off0 > 0 == side > 0)) continue;
                    open++;
                    double before = f.Z(s) - Landscape.Verge * .1;
                    for (double beside = Landscape.Verge + wide; beside < 8; beside += wide)
                    {
                        var (x, y) = f.Line.At(s, side * (f.HalfAt(s) + beside));
                        // another road has its own bank, and a town its own ground
                        if (ground.InTown(x, y) || ground.Road(x, y) is var near && (near.Road != f || near.Beside < Landscape.Verge)) break;
                        double z = ground.At(x, y).Z;
                        if (before < f.Z(s) + .5 && before - z > most) wrong.Add($"{f.Plan.Name} at {s:0}, {side * beside:0.0} from its edge: {before - z:0.0} m down");
                        before = z;
                    }
                }
        }
        Assert.InRange(open, 1000, 100000);
        Assert.True(wrong.Count == 0, $"{wrong.Count} beside {open} open places: " + string.Join("\n", wrong.Take(12)));
    }

    /// <summary>The slowest car leaves the road with two wheels or all four, slow and fast, and drives back by itself. At the mark, and where the banks were highest.</summary>
    [Theory]
    [InlineData("Tatsumi", 100, -1)]
    [InlineData("Furumichi", 700, 1)]
    [InlineData("Furumichi", 507, -1)]
    [InlineData("Kita", 1190, -1)]                               // 2.1 m down at 6 m, as far as a bank goes without a rail. At 2030 the land lies 3 m lower, and a rail stands there now
    [InlineData("Nishi", 5494, -1)]
    public void ACarThatLeavesTheRoadDrivesBack(string road, double at, int side)
    {
        var world = new World(Real.Value, new Playground(Playground.InCity), new Countryside(Countryside.InCity));
        string Text(string file) => File.ReadAllText(Path.Combine(CityFiles.Root, file));
        var values = CarPhysics.CarValues.Parse(Text("cars/van.txt"));
        var f = Real.Value.Freeways.First(f => f.Plan.Name == road);
        var wrong = new List<string>();
        foreach (float kmh in new[] { 15f, 60 })
            foreach (bool all in new[] { false, true })
            {
                var (x, y) = f.Line.At(at, side * f.HalfAt(at) / 2);
                var way = f.Line.Way(at);
                var car = new CarPhysics.Car(values, world, CarPhysics.Handling.Parse(Text("handling.txt")));
                car.Place(new((float)x, (float)y), MathF.Atan2((float)way.Y, (float)way.X), (float)f.Z(at));
                double s = at, off = 0, beside = 0, most = 0, lean = 0, time = 0, there = 0;
                // out until it has been beside the road for a second, then back to its lane
                for (; time < 40 && !(there > 1 && Math.Abs(off) < f.HalfAt(s) - 1.2); time += CarPhysics.Car.Step)
                {
                    var now = car.Latest;
                    f.Line.Locate(now.InWorld.X, now.InWorld.Y, out s, out off);
                    beside = off * side - f.HalfAt(s);
                    most = Math.Max(most, beside);
                    lean = Math.Max(lean, Math.Abs(now.Roll));
                    double goal = Landscape.Verge + (all ? 2.5 : .2);
                    if (beside > goal - .4) there += CarPhysics.Car.Step;
                    double ahead = 6 + now.Speed * .6;
                    var (tx, ty) = f.Line.At(s + ahead, side * (there > 1 ? f.HalfAt(s) / 2 : f.HalfAt(s) + goal + .3));
                    float turn = MathF.IEEERemainder(MathF.Atan2((float)ty - now.InWorld.Y, (float)tx - now.InWorld.X) - now.Heading, MathF.Tau);
                    car.Advance(new(Math.Clamp((kmh / 3.6f - now.Speed) * .5f, -1, 1), Math.Clamp(turn * 3, -1, 1)), CarPhysics.Car.Step);
                }
                string what = $"{road} at {at}, {kmh} km/h, {(all ? "all" : "two")} wheels off: {most:0.0} m beside the road, leaned {lean * 180 / Math.PI:0} degrees, {time:0.0} s, at {s:0}, {beside:0.0}";
                if (time >= 40 || lean > .5) wrong.Add(what);
            }
        Assert.True(wrong.Count == 0, string.Join("\n", wrong));
    }

    /// <summary>
    /// The same player saw saw-toothed edges between rock and woods on a cliff. A border lies where a value crosses 0, on a straight line between the corners of a triangle. Where the
    /// value leapt from 1 to -50 beside it, it curved so much there that the line lay beside the true place, on each edge by something else: a zigzag, which a steep slope shows large.
    /// </summary>
    [Fact]
    public void BordersOfTheGroundHaveNoTeeth()
    {
        // twice as many places as the ground has corners, so there is one in the middle of every edge
        const int n = LandTile.N + 1, each = (int)(LandLook.Rough / LandTile.Step), half = 2 * n - 1;
        const double small = LandTile.Step / 2;
        int F = LandLook.Values, seen = 0;
        var tiles = Tiles.Value;
        var off = new System.Collections.Concurrent.ConcurrentBag<(double Meters, string At)>();
        Parallel.For(0, tiles.Count, t =>
        {
            var r = tiles.At(t);
            var kinds = new float[half * half * F];
            foreach (var _ in tiles.Look.Lie(r.X0, r.Y0, half, half, 2 * each, kinds)) { }
            int borders = 0;
            for (int f = 0; f < LandLook.Kinds.Length; f++)
                for (int j = 2; j + 2 < half; j += 2)
                    for (int i = 2; i + 2 < half; i += 2)
                        foreach (var (di, dj) in new[] { (1, 0), (0, 1), (1, 1) })
                        {
                            float At(int a, int b) => kinds[((j + b) * half + i + a) * F + f];
                            float a = At(0, 0), m = At(di, dj), b = At(2 * di, 2 * dj);
                            if (a > 0 == b > 0) continue;
                            double sx = (At(di + 1, dj) - At(di - 1, dj)) / (2 * small), sy = (At(di, dj + 1) - At(di, dj - 1)) / (2 * small), steep = Math.Sqrt(sx * sx + sy * sy);
                            if (steep < .025) continue;                  // it hardly changes there: the tip of a patch, or a neck between two
                            borders++;
                            double meters = Math.Abs(m - (a + b) / 2) / steep;
                            if (meters > 2) off.Add((meters, $"{LandLook.Kinds[f]} at {r.X0 + i * small:0},{r.Y0 + j * small:0}"));
                        }
            Interlocked.Add(ref seen, borders);
        });
        Assert.True(seen > 100000, $"{seen} borders");
        Assert.True(off.IsEmpty, $"{off.Count} of {seen}: " + string.Join("\n", off.OrderByDescending(o => o.Meters).Take(6).Select(o => $"{o.Meters:0.0} m, {o.At}")) + "\n" + string.Join(" ", off.GroupBy(x => x.At.Split(' ')[0]).Select(g => $"{g.Key} {g.Count()}")));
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
        var city = new CityMesh(Real.Value, Folder.Materials);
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
                    if (fine - rough > Math.Min(LandTile.Wall, fine - ground.Floor(x, y, x + 1, y))) wrong.Add($"at {x:0},{y:0} the rough land is {fine - rough:0.0} m lower");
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

    /// <summary>
    /// Of the trees around the roads, with every trunk of a piece of woods: beside the roads with their verge or well below a bridge, outside of the towns, and not in water. Each stops a car: it is
    /// pushed out where a trunk is drawn, up to its top and no higher.
    /// </summary>
    [Fact]
    public void TreesStandBesideRoadsAndWaterAndAreSolid()
    {
        var region = Real.Value;
        var tiles = Tiles.Value;
        var ground = tiles.Look.Ground;
        var wrong = new System.Collections.Concurrent.ConcurrentBag<string>();
        // the roads, where they lie on the ground, in squares of 32 m
        var roads = new Dictionary<(int, int), List<(double X, double Y, double Half, double Z, string Name)>>();
        foreach (var f in region.Freeways)
            for (double s = 0; s < f.Line.Length; s += 1)
                if (f.Over!.Kind(s) != "tunnel" && f.Line.At(s) is var (x, y))
                {
                    var key = ((int)Math.Floor(x / 32), (int)Math.Floor(y / 32));
                    if (!roads.TryGetValue(key, out var list)) roads[key] = list = new();
                    list.Add((x, y, f.HalfAt(s) + Landscape.Verge, f.Over.Kind(s) == "bridge" ? f.Z(s) - Landscape.Beam : 1e3, f.Plan.Name));
                }
        var areas = WorldArea.In(region).Skip(region.Hubs.Count + 1);
        int all = 0;
        var sorts = new System.Collections.Concurrent.ConcurrentDictionary<string, int>();
        // the squares that a road leads through
        var crossed = roads.Keys.Select(k => Enumerable.Range(0, tiles.Count).First(i => tiles.At(i).Contains(k.Item1 * 32 + 16, k.Item2 * 32 + 16))).ToHashSet();
        Parallel.ForEach(areas.Select((a, i) => (Area: a, Index: i)).Where(a => crossed.Contains(a.Index)).Select(a => (a.Area, Tile: tiles[a.Index])), p =>
        {
            var world = new World([p.Area]);
            int count = 0;
            foreach (var t in p.Tile.Trees)
            {
                Interlocked.Increment(ref all);
                sorts.AddOrUpdate(t.Model, 1, (_, n) => n + 1);
                bool some = count++ % 10 == 0;                              // these take longer
                foreach (var r in LandTrees.Trunks(t))
                {
                    double x = (r.X0 + r.X1) / 2, y = (r.Y0 + r.Y1) / 2;
                    string at = $"{t.Model} at {x:0},{y:0}";
                    if (region.Hubs.Any(h => h.Bounds.Contains(x, y))) wrong.Add($"{at} is in a town");
                    int i = (int)Math.Floor(x / 32), j = (int)Math.Floor(y / 32);
                    for (int k = 0; k < 9; k++)
                        if (roads.TryGetValue((i + k % 3 - 1, j + k / 3 - 1), out var near) && near.Exists(n => Math.Sqrt((n.X - x) * (n.X - x) + (n.Y - y) * (n.Y - y)) < n.Half && t.Z + LandTrees.Tall > n.Z)) wrong.Add($"{at} is on {near[0].Name}");
                    if (!some) continue;
                    if (ground.At(x, y).Bank < 0) wrong.Add($"{at} is in water");
                    var flat = new System.Numerics.Vector2((float)x + .1f, (float)y);
                    // two trunks can push against each other, but not from every side
                    if (world.PushOut(flat, .2f, (float)t.Z + 1) == default && world.PushOut(flat + new System.Numerics.Vector2(-.1f, .1f), .2f, (float)t.Z + 1) == default) wrong.Add($"{at} does not stop a car");
                    if (world.PushOut(flat, .85f, (float)t.Z + 40) != default) wrong.Add($"{at} stops one 40 m over it");
                    if (world.PushOut(flat, .85f, (float)t.Z - 14) != default) wrong.Add($"{at} stops one in a tunnel below it");
                }
            }
        });
        Assert.True(wrong.IsEmpty, $"{wrong.Count} of {all}: " + string.Join("\n", wrong.Take(8)));
        Assert.Superset(LandTrees.Models(region.Plan.Land!.Land).ToHashSet(), sorts.Keys.ToHashSet());
        Assert.InRange(all, 100000, 1000000);
    }

    /// <summary>
    /// The small things stand on the ground that is drawn, and never on or right beside a road, in a town, in water, on a cut or at the mouth of a tunnel. Those of the sea are on its water, in no river and under no bridge. Those of stone and wood stop a car, also far from 0,0,
    /// but not one that is over them, and a car fits between any two of them. The plants stop none.
    /// </summary>
    [Fact]
    public void ThingsStandWhereTheyMayAndNoCarGetsStuck()
    {
        var region = Real.Value;
        var tiles = Tiles.Value;
        var ground = tiles.Look.Ground;
        var wrong = new System.Collections.Concurrent.ConcurrentBag<string>();
        var sorts = new System.Collections.Concurrent.ConcurrentDictionary<string, int>();
        var areas = WorldArea.In(region).Skip(region.Hubs.Count + 1).ToArray();
        Parallel.For(0, tiles.Count, k =>
        {
            var trees = tiles[k].Trees;
            var things = tiles[k].Things;
            if (things.Length == 0) return;
            World? world = null;
            var hard = new List<(int Thing, double X, double Y, double Half)>();
            for (int n = 0; n < things.Length; n++)
            {
                var t = things[n];
                sorts.AddOrUpdate(t.Model, 1, (_, c) => c + 1);
                string at = $"{t.Model} at {t.X:0},{t.Y:0}";
                var solids = LandThings.Solids(t).ToArray();
                bool rail = LandThings.Rail(t) != null, solid = rail || solids.Length > 0;
                // of what is soft every tenth will do
                if (!solid && n % 10 != 0) continue;
                if (region.Hubs.Any(h => h.Bounds.Contains(t.X, t.Y))) wrong.Add($"{at} is in a town");
                var g = ground.At(t.X, t.Y);
                bool sea = t.Model is "skerry" or "buoy" or "floats" or "trawler";
                if (sea ? t.Z != g.Water : tiles[k].At(t.X, t.Y)?.Height is not { } z || Math.Abs(z - t.Z) > .15) wrong.Add($"{at} is not on the ground");
                if (sea ? g.Bank > -4 || ground.InRiver(t.X, t.Y) : g.Bank < 0) wrong.Add($"{at} is {(sea ? "not in the sea" : "in water")}");
                if (g.High < Math.Max(g.Land, g.Low)) wrong.Add($"{at} is on a cut");
                if (ground.Mouths.Any(m => m.Item1.Grow(8).Contains(t.X, t.Y))) wrong.Add($"{at} is at a tunnel");
                foreach (var f in region.Freeways)
                    if (f.Line.Locate(t.X, t.Y, out double s, out double off) && Math.Abs(off) < f.HalfAt(s) + Landscape.Verge + (sea ? 9 : solid ? 1.5 : 0)) wrong.Add($"{at} is on {f.Plan.Name}");
                foreach (var r in solids) hard.Add((n, (r.At.X0 + r.At.X1) / 2, (r.At.Y0 + r.At.Y1) / 2, (r.At.X1 - r.At.X0) / 2));
                world ??= new World([areas[k]]);
                var middle = new System.Numerics.Vector2((float)t.X + .05f, (float)t.Y + .03f);
                bool stops = world.PushOut(middle, .85f, (float)t.Z + .1f) != default;
                if (stops != solid && (solid || trees.Concat(things.Where(o => LandThings.Rail(o) != null || LandThings.Solids(o).Any())).All(o => Math.Abs(o.X - t.X) + Math.Abs(o.Y - t.Y) > 16))) wrong.Add($"{at} {(solid ? "does not stop" : "stops")} a car");
                if (solids.Length > 0 && world.PushOut(middle, .85f, (float)t.Z + 3) != default) wrong.Add($"{at} stops one 3 m over it");
            }
            const double car = 2;
            // signs and lamps of the roads
            foreach (var p in region.Land!.Pieces)
                if (tiles.At(k).Contains(p.X, p.Y))
                    foreach (var r in p.Solids().Select(s => s.Around))
                        foreach (var b in hard) if (Math.Max(Math.Max(r.X0 - b.X, b.X - r.X1), Math.Max(r.Y0 - b.Y, b.Y - r.Y1)) - b.Half < car) wrong.Add($"no way between {things[b.Thing]} and {p.Name}");
            foreach (var a in hard)
            {
                foreach (var b in hard) if (b.Thing > a.Thing && Math.Max(Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y)) - a.Half - b.Half < car) wrong.Add($"no way between {things[a.Thing]} and {things[b.Thing]}");
                foreach (var t in trees)
                    if (Math.Abs(t.X - a.X) < 12 && Math.Abs(t.Y - a.Y) < 12)
                        foreach (var r in LandTrees.Trunks(t)) if (Math.Max(Math.Max(r.X0 - a.X, a.X - r.X1), Math.Max(r.Y0 - a.Y, a.Y - r.Y1)) - a.Half < car) wrong.Add($"no way between {things[a.Thing]} and a tree");
            }
        });
        Assert.True(wrong.IsEmpty, $"{wrong.Count}: " + string.Join("\n", wrong.Take(8)));
        Assert.Equal(LandThings.Models.Order(), sorts.Keys.Order());
    }

    /// <summary>A player found long stretches of ground with nothing on it. Beside a road without trees there is always something before one gets bored, but calm ground between; and through a bend one sees the road ahead.</summary>
    [Fact]
    public void OpenRoadsHaveThingsBesideThemAndClearBends()
    {
        var tiles = Tiles.Value;
        var ground = tiles.Look.Ground;
        var near = Enumerable.Range(0, tiles.Count).AsParallel().SelectMany(k => { _ = tiles[k].Trees; return tiles[k].Things; }).ToLookup(t => ((int)Math.Floor(t.X / 32), (int)Math.Floor(t.Y / 32)));
        IEnumerable<LandTrees.Tree> Around(double x, double y) => Enumerable.Range(0, 9).SelectMany(k => near[((int)Math.Floor(x / 32) + k % 3 - 1, (int)Math.Floor(y / 32) + k / 3 - 1)]);
        var wrong = new System.Collections.Concurrent.ConcurrentBag<string>();
        int open = 0, some = 0;
        Parallel.ForEach(Real.Value.Freeways, f =>
        {
            double empty = 0;
            for (double s = 60; s < f.Line.Length - 60; s += 10)
            {
                var (x, y) = f.Line.At(s);
                var g = ground.At(x + f.Line.Way(s).Y * -(f.HalfAt(s) + 8), y + f.Line.Way(s).X * (f.HalfAt(s) + 8));
                var h = ground.At(x - f.Line.Way(s).Y * -(f.HalfAt(s) + 8), y - f.Line.Way(s).X * (f.HalfAt(s) + 8));
                bool plain = f.Over!.Kind(s) == "" && !ground.InTown(x, y, 100) && new[] { g, h }.All(c => c.Bank > 5 && Math.Abs(c.Z - f.Z(s)) < 2);
                if (plain)
                {
                    Interlocked.Increment(ref open);
                    bool any = Around(x, y).Any(t => Math.Sqrt((t.X - x) * (t.X - x) + (t.Y - y) * (t.Y - y)) < f.HalfAt(s) + 20);
                    if (any) Interlocked.Increment(ref some);
                    empty = any ? 0 : empty + 10;
                    if (empty == 300) wrong.Add($"300 m of nothing beside {f.Plan.Name} at {s:0}");
                }
                else empty = 0;
                // from the lane at the inner side of a bend to the same lane 50 m on
                if (f.Over.Kind(s) != "") continue;
                foreach (int side in new[] { -1, 1 })
                {
                    var (ax, ay) = f.Line.At(s, side * (f.HalfAt(s) - 2));
                    var (bx, by) = f.Line.At(s + 50, side * (f.HalfAt(s + 50) - 2));
                    double l = Math.Sqrt((bx - ax) * (bx - ax) + (by - ay) * (by - ay)), ux = (bx - ax) / l, uy = (by - ay) / l;
                    foreach (var t in Around((ax + bx) / 2, (ay + by) / 2).Where(t => t.Model is "pampas" or "shrub" or "reeds" or "fence" or "rowboat"))
                        if ((t.X - ax) * ux + (t.Y - ay) * uy is > 0 and var on && on < l && Math.Abs((t.X - ax) * uy - (t.Y - ay) * ux) < .5) wrong.Add($"{t.Model} at {t.X:0},{t.Y:0} hides the bend of {f.Plan.Name} at {s:0}");
                }
            }
        });
        Assert.True(wrong.IsEmpty, $"{wrong.Count}, {some} of {open}: " + string.Join("\n", wrong.Take(12)));
        Assert.True(open > 300 && some > open * .4 && some < open * .97, $"{some} of {open}");
    }

    /// <summary>A player saw a dead straight strip of dirt in the grass that ended at a river. Every field had such a lane, whatever lay beside it, and without it the edge between two greens was as straight.</summary>
    [Fact]
    public void NoLineRunsThroughTheGreen()
    {
        var cut = new LandCut(Tiles.Value.Look);
        var kinds = new HashSet<string>();
        // around the place that was marked, as if all of it were fields, without the round dark patches
        for (double x = 3800; x < 4700; x += LandTile.Step)
            for (double y = -500; y < 400; y += LandTile.Step)
            {
                var p = cut.Take();
                foreach (var (i, j) in new[] { (0, 0), (1, 0), (1, 1), (0, 1) })
                {
                    var v = p.Add();
                    v.Clear();
                    (v[0], v[1], v[5]) = ((float)(x + i * LandTile.Step), (float)(y + j * LandTile.Step), 1);
                    v[LandCut.First..].Fill(-1);
                    v[LandCut.First + LandLook.Farm] = 1;
                }
                cut.Kinds(p, (_, kind) => kinds.Add(kind));
                cut.Give(p);
            }
        Assert.Contains("rice", kinds);
        kinds.ExceptWith(["rice", "wheat", "stubble"]);
        Assert.True(kinds.Count == 0, $"among the fields there is {string.Join(", ", kinds)}");
    }

    /// <summary>The border of a village left narrow triangles of other fields along it.</summary>
    [Fact]
    public void NoWheatFieldIsASliver()
    {
        const int n = 300, step = 4;
        var look = Tiles.Value.Look;
        var villages = new List<Spot>();
        var crops = new string[n, n];
        for (int j = 0; j < n; j++) for (int i = 0; i < n; i++) crops[i, j] = look.Field(600 + i * step, 100 + j * step, villages).Crop;
        var wrong = new List<string>();
        int fields = 0;
        for (int j = 0; j < n; j++)
            for (int i = 0; i < n; i++)
            {
                if (crops[i, j] is not ("wheat" or "stubble")) continue;
                var (crop, size, whole, open) = (crops[i, j], 0, true, new Stack<(int, int)>([(i, j)]));
                while (open.TryPop(out var at))
                {
                    var (a, b) = at;
                    if (a < 0 || b < 0 || a >= n || b >= n) { whole = false; continue; }
                    if (crops[a, b] != crop) continue;
                    crops[a, b] = "";
                    size += step * step;
                    // across corners too: along a slanted border a field has places that touch the rest of it only there, every 4 m
                    for (int c = -1; c <= 1; c++) for (int d = -1; d <= 1; d++) if (c != 0 || d != 0) open.Push((a + c, b + d));
                }
                if (!whole) continue;
                fields++;
                if (size < 4500) wrong.Add($"{size} m2 of {crop} at {600 + i * step},{100 + j * step}");
            }
        Assert.True(fields > 5 && wrong.Count == 0, $"{fields} fields: {string.Join(", ", wrong)}");
    }

    /// <summary>A player saw a short fence alone in a meadow. Only wheat and stubble look like fields from the road, so a fence stands along one of those.</summary>
    /// <summary>"trees &lt;road&gt; &lt;sort&gt; from= to=" in land.txt: a row on both sides, without gaps, and none on the rest of the road.</summary>
    [Fact]
    public void ARowOfTreesAlongAPartOfARoadHasNoGapsAndEndsThere()
    {
        var tiles = Tiles.Value;
        foreach (var (name, row) in tiles.Look.Rows.Where(r => r.Value.From > 0))
        {
            var line = Real.Value.Freeways.Single(f => f.Plan.Name == name).Line;
            var near = new List<(double S, double Off)>();
            for (int k = 0; k < tiles.Count; k++)
                if (tiles.At(k) is var at && Enumerable.Range(0, (int)(line.Length / 20)).Any(i => line.At(i * 20) is var (x, y) && at.Grow(20).Contains(x, y)))
                    foreach (var t in tiles[k].Trees)
                        if (t.Model.StartsWith($"crown_{row.Sort}") && line.Locate(t.X, t.Y, out double s, out double off) && Math.Abs(off) < 15) near.Add((s, off));
            foreach (int side in new[] { -1, 1 })
            {
                var along = near.Where(t => t.Off * side > 0).Select(t => t.S).Order().ToArray();
                Assert.InRange(along[0], row.From - 10, row.From + 25);
                Assert.InRange(along[^1], row.To - 25, row.To + 10);
                Assert.All(along.Zip(along.Skip(1)), p => Assert.True(p.Second - p.First < 30, $"no tree from {p.First:0} to {p.Second:0}"));
            }
        }
    }

    [Fact]
    public void EveryFenceStandsAlongAField()
    {
        var tiles = Tiles.Value;
        var look = tiles.Look;
        var fences = Enumerable.Range(0, tiles.Count).AsParallel().SelectMany(k => { _ = tiles[k].Trees; return tiles[k].Things.Where(t => t.Model == "fence"); }).ToArray();
        // the first 4 m behind it, seen from the road
        var wrong = fences.Where(t => look.Ground.Away(t.X, t.Y) is var way && !Enumerable.Range(1, 4).Any(d => look.Field(t.X + way.X * d, t.Y + way.Y * d, []).Crop is "wheat" or "stubble"
            && tiles.Rough.Kind(LandLook.Farm, t.X + way.X * d, t.Y + way.Y * d) > -.1)).ToArray();
        Assert.NotEmpty(fences);
        Assert.True(wrong.Length == 0, $"{wrong.Length} of {fences.Length} pieces of fence without a field: {string.Join(" ", wrong.Take(8).Select(t => $"{t.X:0},{t.Y:0}"))}");
    }

    /// <summary>A boat in the headlights had dark stripes: its boxes are not its shape, and the light ended at each of them.</summary>
    [Fact]
    public void LightEndsAtATrunkButNotAtABoat()
    {
        var tiles = Tiles.Value;
        var areas = WorldArea.In(Real.Value).Skip(Real.Value.Hubs.Count + 1).ToArray();
        int k = Enumerable.Range(0, tiles.Count).First(k => tiles[k].Trees.Length > 0 && tiles[k].Things.Any(t => t.Model == "rowboat"));
        float Lit(double x, double y, double z)
        {
            var shade = new HeadlightShade();
            var lamp = new System.Numerics.Vector2((float)(x - 8), (float)y);
            shade.Begin(lamp, 0);
            new World([areas[k]]).Shade(shade, lamp, (float)z + .66f, System.Numerics.Vector2.UnitX, 20);
            return shade.Free[HeadlightShade.Columns / 2];
        }
        var boat = tiles[k].Things.First(t => t.Model == "rowboat");
        var trunk = LandTrees.Trunks(tiles[k].Trees[0]).First();
        Assert.InRange(Lit((trunk.X0 + trunk.X1) / 2, (trunk.Y0 + trunk.Y1) / 2, tiles[k].Trees[0].Z), 1, 10);
        Assert.True(Lit(boat.X, boat.Y, boat.Z) > 11);
    }

    /// <summary>
    /// A player saw trees that floated: a piece of five on a slope stood even, so its lower trunks ended in the air. Of every model of a tree, also the light ones for the distance, the
    /// lowest corners are in the ground that is drawn, and its trunks still come out of it.
    /// </summary>
    [Fact]
    public void NoTrunkEndsInTheAir()
    {
        var tiles = Tiles.Value;
        // the lowest corners of each trunk, and the middle of it, which the slope moves it by: see Stand in Cel.fx
        var feet = LandTrees.Models(Real.Value.Plan.Land!.Land).ToDictionary(m => m, m => (CityFiles.HasFarthest(m) ? new[] { "", "far_", "far_far_" } : ["", "far_"]).SelectMany(far =>
        {
            var v = new MeshFile(Path.Combine(Folder.Real, CityFiles.Model(far + m)), Folder.Materials).Corners.Select(c => c.Position).ToArray();
            float low = v.Min(c => c.Z);
            var trunks = CityFiles.HasFarthest(m) ? Catalog.Trunks(m).ToArray() : [(X: 0, Y: 0)];
            return v.Where(c => c.Z < low + .01f).Distinct().Select(c => (Corner: c, Trunk: trunks.MinBy(t => Math.Abs(t.X - c.X) + Math.Abs(t.Y - c.Y)), Model: far + m));
        }).ToArray());
        var wrong = new System.Collections.Concurrent.ConcurrentBag<(double Up, string At)>();
        int all = 0;
        Parallel.For(0, tiles.Count, k =>
        {
            var tile = tiles[k];
            foreach (var t in tile.Trees)
            {
                Interlocked.Increment(ref all);
                var (sin, cos) = Math.SinCos(t.Turn * Math.PI / 180);
                (double X, double Y) Turned(double x, double y) => (x * cos - y * sin, x * sin + y * cos);
                foreach (var (corner, trunk, model) in feet[t.Model])
                {
                    var (x, y) = Turned(corner.X, corner.Y);
                    var (u, v) = Turned(trunk.X, trunk.Y);
                    if (tile.At(t.X + x, t.Y + y)?.Height is not { } ground) continue;
                    double up = t.Z + corner.Z + t.East * u + t.North * v - ground;
                    if (up > .02 || up < -5) wrong.Add((up, $"{model} at {t.X:0},{t.Y:0} is {up:0.00} m over the ground"));
                }
            }
        });
        Assert.True(wrong.IsEmpty, $"{wrong.Count} of {all}: " + string.Join("\n", wrong.OrderByDescending(w => Math.Abs(w.Up)).Take(8).Select(w => w.At)));
        Assert.True(all > 20000, all.ToString());
    }

    /// <summary>
    /// A player saw forests of trees that were all the same size, in clumps, and one kind that ended where the other began. In the woods: small and very tall trees in any piece's neighborhood, pieces that
    /// don't repeat, and places where both kinds stand among each other.
    /// </summary>
    [Fact]
    public void WoodsAreMixed()
    {
        var tiles = Tiles.Value;
        int pieces = 0, same = 0, small = 0, tall = 0, trees = 0, mixed = 0, places = 0;
        Parallel.For(0, tiles.Count / 4, k =>
        {
            foreach (var place in tiles[k * 4].Trees.Where(t => CityFiles.HasFarthest(t.Model)).GroupBy(t => (Math.Floor(t.X / 100), Math.Floor(t.Y / 100))).Where(g => g.Count() > 30))
            {
                Interlocked.Increment(ref places);
                double cedars = place.Count(t => t.Model == "cedars") / (double)place.Count();
                if (cedars is > .1 and < .9) Interlocked.Increment(ref mixed);
                Interlocked.Add(ref pieces, place.Count());
                Interlocked.Add(ref same, place.Count() - place.Select(t => (t.Model, t.Sizes)).Distinct().Count());
                foreach (var t in place)
                    for (int i = 0; i < 5; i++)
                        if (t.Sizes == 0 || (t.Sizes >> 4 * i & 15) is > 0)
                        {
                            int size = t.Sizes == 0 ? 7 : t.Sizes >> 4 * i & 15;           // 7: about as high as it was made
                            Interlocked.Increment(ref trees);
                            if (size < 7) Interlocked.Increment(ref small);
                            if (size > 12) Interlocked.Increment(ref tall);
                        }
            }
        });
        string all = $"{places} places, {mixed} mixed; {pieces} pieces, {same} as another one beside them; {trees} trees, {small} small, {tall} tall";
        Assert.True(places > 200 && same < pieces * .01 && small > trees * .2 && tall > trees * .02 && tall < trees * .2 && mixed > places * .1, all);
    }

    /// <summary>A player saw mountains packed with trees up to a line, and nothing above it. A wood gets thinner with the height, has openings, and isn't painted where it is too steep for trees.</summary>
    [Fact]
    public void WoodsThinOutUpTheMountains()
    {
        var tiles = Tiles.Value;
        var rough = tiles.Rough;
        const int Band = 100, Most = 11;
        var (slopes, woods, singles) = (new int[Most], new int[Most], new int[Most]);
        int cliffs = 0, painted = 0;
        for (int j = 0; j < rough.Rows; j += 2)
            for (int i = j / 2 % 2; i < rough.W; i += 2)
            {
                var (x, y) = rough.Place(i, j);
                var (z, east, north) = rough.At(x, y);
                if (z < 60 || rough.Water(x, y) < 40) continue;
                if (rough.Kind(LandLook.Rock, x, y) > .1f) { cliffs++; if (rough.Kind(LandLook.Woods, x, y) > 0) painted++; }
                if (east * east + north * north < .25 * .25 || (int)(z / Band) is not (< Most and var at)) continue;
                slopes[at]++;
                if (LandTrees.Grows((int)Math.Floor(x / LandTrees.Apart), (int)Math.Floor(y / LandTrees.Apart), rough.Kind) is { } g) (g.Alone ? singles : woods)[at]++;
            }
        double Wood(int at) => woods[at] / (double)slopes[at];
        string all = string.Join("; ", Enumerable.Range(0, Most).Select(b => $"{b * Band} m: {Wood(b):P0} wood, {singles[b] / (double)slopes[b]:P0} alone")) + $"; {painted} of {cliffs} cliffs green";
        Assert.True(Wood(2) is > .5 and < .95 && Wood(6) is > .05 and < .5 && Wood(10) < .02, all);
        for (int b = 2; b + 1 < Most; b++) Assert.True(Wood(b) - Wood(b + 1) < .3 && Wood(b + 1) < Wood(b) + .05, all);
        Assert.True(Enumerable.Range(4, 5).All(b => singles[b] > slopes[b] * .03) && cliffs > 100 && painted == 0, all);
    }

    /// <summary>A square gets its own trees as a whole: with fewer far ones at its back, the wood there would close up at that moment.</summary>
    [Fact]
    public void NoFarTreeIsMissingWhenASquareGetsItsOwn() => Assert.Equal(1, LandWoods.Share(Surroundings.Tile + (float)LandTile.Size));

    /// <summary>Mark 151: a wooded mountain across a valley, 5 to 6 km away, was ground in the color of a wood and looked bare. One tree in twenty still shows it as a wood there.</summary>
    [Theory]
    [InlineData(5110)]
    [InlineData(6000)]
    public void AWoodAcrossAValleyKeepsSomeOfItsTrees(float far) => Assert.InRange(LandWoods.Share(far), .05f, 1);

    /// <summary>Mark 151 said only "ground or rail" of a far slope: a mark names the ground of the land there, and how many of a wood's trees are drawn from so far.</summary>
    [Fact]
    public void AMarkOnFarLandSaysWhetherItIsAWoodAndHowManyTreesAreDrawn()
    {
        var tiles = Tiles.Value;
        var tree = tiles[Enumerable.Range(0, tiles.Count / 8).Select(k => k * 8).MaxBy(k => tiles[k].Trees.Length)].Trees[0];
        string far = ZMark.Land(new((float)tree.X, (float)tree.Y, 0), 5110, tiles.Rough), close = ZMark.Land(new((float)tree.X, (float)tree.Y, 0), 300, tiles.Rough);
        Assert.Matches(@"^, land: .*(leaf_dark|cedar) \d\.\d\d.*, about \d+ % of its trees are drawn from here and none from 9000 m on$", far);
        Assert.EndsWith(", its trees are all drawn", close);
        Assert.Equal("", ZMark.Land(default, 100, null));
    }

    /// <summary>Where the ground of a square isn't there yet, few triangles stand for its trees: at the same places, or a car that comes closer sees the woods change.</summary>
    [Fact]
    public void WoodsFarAwayAreThoseCloseBy()
    {
        var tiles = Tiles.Value;
        var land = Real.Value.Plan.Land!.Land;
        using var models = new PieceModels(null, new Palette(CityFiles.Materials));
        foreach (var name in LandWoods.Models) foreach (var _ in models.Load(name)) { }
        // the square with the most trees of all sorts
        int tile = Enumerable.Range(0, tiles.Count / 8).Select(k => k * 8).MaxBy(k => tiles[k].Trees.Length);
        (string Model, Vector3 At)[] Far(bool thin) => LandWoods.Batches(tiles, tile, models, thin).OfType<(string, Batch)>()
            .SelectMany(b => b.Item2.Places.Select(c => (b.Item1, new Vector3(c.Place.X + b.Item2.From.X, c.Place.Y + b.Item2.From.Y, c.Place.Z)))).ToArray();
        var (all, few) = (Far(false), Far(true));
        var places = all.ToLookup(p => ((int)Math.Floor(p.At.X / 4), (int)Math.Floor(p.At.Y / 4)));
        // those that stand on the rough land too; it knows roads, rivers and borders of a wood only about
        var near = tiles[tile].Trees.Where(t => CityFiles.HasFarthest(t.Model)).ToArray();
        int there = 0, high = 0;
        foreach (var t in near)
        {
            var found = Enumerable.Range(0, 9).SelectMany(k => places[((int)Math.Floor(t.X / 4) + k % 3 - 1, (int)Math.Floor(t.Y / 4) + k / 3 - 1)]).Where(p => Math.Abs(p.At.X - t.X) + Math.Abs(p.At.Y - t.Y) < .2).ToArray();
            if (found.Length == 0) continue;
            there++;
            if (Math.Abs(found[0].At.Z - t.Z) < 6) high++;
        }
        string about = $"square {tile}: {near.Length} close by, {there} of them far away, {high} as high; {all.Length} and {few.Length} far away";
        Assert.True(near.Length > 1000 && there > near.Length * .9 && high > there * .95 && all.Length < near.Length * 1.5, about);
        // farther on there are only those that are drawn there, and nobody sees the others come back at once
        Assert.True(few.Length > 100 && Math.Abs(few.Length / (double)all.Length - LandWoods.Share(LandWoods.Thin)) < .05, about);
        Assert.Equal(1, LandWoods.Share(1250));
        Assert.Equal(0, LandWoods.Share(LandWoods.Reach));
        for (float far = 1250; far < LandWoods.Reach; far += 50) Assert.InRange(LandWoods.Share(far) - LandWoods.Share(far + 50), 0, .06f);
    }

    /// <summary>Cars come off the ramps and over the edge of the playground at full speed. And a piece of several trees stands as far from a road as its trunks need, also where it is a lone one.</summary>
    [Fact]
    public void NothingStopsACarAroundThePlaygroundOrRightBesideARoad()
    {
        var region = Real.Value;
        var tiles = Tiles.Value;
        var ground = tiles.Look.Ground;
        var pad = region.Hubs.Select(h => h.Bounds).First(b => b.Contains(Playground.InCity.X, Playground.InCity.Y));
        var wrong = new System.Collections.Concurrent.ConcurrentBag<string>();
        Parallel.For(0, tiles.Count, k =>
        {
            void Check(string model, Rect r)
            {
                double x = (r.X0 + r.X1) / 2, y = (r.Y0 + r.Y1) / 2;
                if (pad.Grow(Playground.Free - 5).Contains(x, y)) wrong.Add($"{model} at {x:0},{y:0} is too close to the playground");
                if (ground.At(x, y).Beside < Landscape.Verge) wrong.Add($"{model} at {x:0},{y:0} is on the strip of a road");
            }
            foreach (var t in tiles[k].Trees) foreach (var r in LandTrees.Trunks(t)) Check(t.Model, r);
            foreach (var t in tiles[k].Things) foreach (var (r, _) in LandThings.Solids(t)) Check(t.Model, r);
        });
        Assert.True(wrong.IsEmpty, $"{wrong.Count}: {string.Join("; ", wrong.Order().Take(8))}");
    }

    /// <summary>A square of far trees that is left out stands behind a hill with all of them.</summary>
    [Fact]
    public void NoTreeInViewIsLeftOut()
    {
        var tiles = Tiles.Value;
        var rough = tiles.Rough;
        int hidden = 0, all = 0;
        var wrong = new List<string>();
        foreach (var road in tiles.Look.Ground.Roads)
        {
            var on = road.Line.At(road.Line.Length * .4);
            var eye = new Vector3((float)on.X, (float)on.Y, (float)road.Z(road.Line.Length * .4) + 3);
            for (int t = 0; t < tiles.Count; t++)
            {
                var at = tiles.At(t);
                double x = (at.X0 + at.X1) / 2, y = (at.Y0 + at.Y1) / 2, far = Math.Sqrt(Math.Pow(x - eye.X, 2) + Math.Pow(y - eye.Y, 2));
                if (far is < 1800 or > 4500) continue;
                all++;
                var sight = new LandWoods.Sight(rough, at.X0, at.Y0);
                sight.Look(eye);
                if (sight.Seen) continue;
                hidden++;
                // the tops of trees 22 m high, at other places than those that it looks at
                for (int k = 0; k < 400; k++)
                {
                    double tx = at.X0 + (k % 20 + .5) * LandTile.Size / 20, ty = at.Y0 + (k / 20 + .5) * LandTile.Size / 20;
                    var top = new Vector3((float)tx, (float)ty, (float)rough.At(tx, ty).Z + 22);
                    bool behind = false;
                    for (float s = 100; s < Vector3.Distance(eye, top) - 40 && !behind; s += 16)
                    {
                        var p = Vector3.Lerp(eye, top, s / Vector3.Distance(eye, top));
                        behind = rough.At(p.X, p.Y).Z > p.Z;
                    }
                    if (!behind) wrong.Add($"square {t} from ({eye.X:0}, {eye.Y:0}): the tree at ({tx:0}, {ty:0}) is in view");
                }
            }
        }
        Assert.True(hidden > all / 10, $"{hidden} of {all} squares are behind hills");
        Assert.True(wrong.Count == 0, $"{wrong.Count} trees; {string.Join("; ", wrong.Take(5))}");
    }

    /// <summary>A square of the rough land that is left out stands behind a hill with all of its ground, also while the eye moves on as far as that counts.</summary>
    [Fact]
    public void NoGroundInViewIsLeftOut()
    {
        var tiles = Tiles.Value;
        var rough = tiles.Rough;
        int hidden = 0, all = 0;
        var wrong = new List<string>();
        foreach (var road in tiles.Look.Ground.Roads)
            foreach (double share in new[] { .2, .5, .8 })
            {
                double s0 = road.Line.Length * share;
                Vector3 Eye(double s) => road.Line.At(s) is var on ? new((float)on.X, (float)on.Y, (float)road.Z(s) + 3) : default;
                var from = Eye(s0);
                Vector3[] eyes = [from, Eye(Math.Max(s0 - (LandWoods.Sight.Sure - .5), 0)), Eye(Math.Min(s0 + LandWoods.Sight.Sure - .5, road.Line.Length)), from + new Vector3(0, 0, LandWoods.Sight.Sure / LandWoods.Sight.Climb - .1f)];
                for (int t = 0; t < tiles.Count; t++)
                {
                    var at = tiles.At(t);
                    var sight = new LandWoods.Sight(rough, at.X0, at.Y0);
                    sight.Look(from);
                    all++;
                    if (sight.Seen) continue;
                    hidden++;
                    foreach (var eye in eyes)
                    {
                        if (!sight.HidesGround(eye)) continue;
                        for (int k = 0; k < 256; k++)
                        {
                            double x = at.X0 + (k % 16 + .5) * LandTile.Size / 16, y = at.Y0 + (k / 16 + .5) * LandTile.Size / 16;
                            var ground = new Vector3((float)x, (float)y, (float)rough.At(x, y).Z + 1);
                            float far = Vector3.Distance(eye, ground);
                            bool behind = false;
                            for (float s = 60; s < far - 20 && !behind; s += 16) behind = Vector3.Lerp(eye, ground, s / far) is var p && rough.At(p.X, p.Y).Z > p.Z;
                            if (!behind) wrong.Add($"square {t} from ({eye.X:0}, {eye.Y:0}), {Vector3.Distance(from, eye):0} m on: the ground at ({x:0}, {y:0}) is in view");
                        }
                    }
                }
            }
        Assert.True(hidden > all / 10, $"{hidden} of {all} squares are behind hills");
        Assert.True(wrong.Count == 0, $"{wrong.Count} places, {hidden} of {all} squares are behind hills; {string.Join("; ", wrong.Take(5))}");
    }

    /// <summary>What LandTrees says about the size of a tree is what the graphics card makes of it.</summary>
    [Fact]
    public void TreesAreAsHighAsTheirNumberSays()
    {
        var made = System.Text.RegularExpressions.Regex.Match(File.ReadAllText(Path.Combine(Folder.Real, "Content", "Cel.fx")), @"high = ([.\d]+) \+ ([.\d]+) \* high;");
        Assert.True(made.Success);
        double least = double.Parse(made.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture), step = double.Parse(made.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture);
        Assert.Equal(LandTrees.Highest, least + 4 * step, 6);
        for (int i = 0; i < 5; i++) Assert.Equal(2 + 3 * i, LandTrees.Size(least + step * i, .5));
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
