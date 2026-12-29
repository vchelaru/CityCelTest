using System.Diagnostics;
using CityGen;
using SkiaSharp;

// Draws land.txt from above: dotnet run --project LandMaps -c Release -- <land.txt> <folder>
string text = File.ReadAllText(args[0]), folder = args[1];
Directory.CreateDirectory(folder);
var watch = Stopwatch.StartNew();
var full = new Land(text);
Console.WriteLine($"land ready in {watch.ElapsedMilliseconds} ms: {full.Rivers.Count} rivers and ravines");
Speed(full);
watch.Restart();
var roads = full.Roads.AsParallel().AsOrdered().Select(r => LandRoads.Find(full, r)).ToArray();
Console.WriteLine($"roads found in {watch.ElapsedMilliseconds} ms");
foreach (var r in roads) Console.WriteLine($"{r.Plan.Name,-8} {r.Length / 1000:0.0} km, up {r.Climb.Up:0} down {r.Climb.Down:0}, highest {r.Points.Max(p => p.Z):0}, steepest {r.Steepest:P1}, bridges {r.In("bridge"):0} m, tunnels {r.In("tunnel"):0} m");
var bare = new Land(text, 2);
foreach (var t in full.Towns) Console.WriteLine($"{t.Name} at {t.At.X},{t.At.Y} {t.Z} m, the ground there without it {string.Join(" ", new[] { (t.Level.X0, t.Level.Y0), (t.Level.X1, t.Level.Y0), (t.Level.X0, t.Level.Y1), (t.Level.X1, t.Level.Y1), (t.At.X, t.At.Y) }.Select(p => $"{bare.Height(p.Item1, p.Item2):0}"))}");
foreach (var m in full.Marks.Where(m => m.Kind is "peak" or "pass" or "view")) Console.WriteLine($"{m.Kind} {m.Name} {full.Height(m.At.X, m.At.Y):0} m");
foreach (var m in full.Marks.Where(m => m.Kind == "peak")) Console.WriteLine($"why {m.Name} {full.Why(m.At.X, m.At.Y)}");
// --zoom x0,y0,x1,y1 name: a part of it, with a line every 10 m
for (int i = 0; i < args.Length; i++)
    if (args[i] == "--zoom" && args[i + 1].Split(',').Select(double.Parse).ToArray() is var z) new Map(full, roads, 5, 1400, new(z[0], z[1], z[2], z[3])).Draw(Path.Combine(folder, args[i + 2] + ".png"));
if (args.Contains("--no-maps")) return;

new Map(new Land(text, 1), [], 1, 1600, full.Bounds).Draw(Path.Combine(folder, "a1_level1.png"));
new Map(new Land(text, 2), [], 2, 1600, full.Bounds).Draw(Path.Combine(folder, "a2_level2.png"));
new Map(full, roads, 3, 1600, full.Bounds).Draw(Path.Combine(folder, "a3_level3.png"));
new Map(full, roads, 4, 2400, full.Bounds).Draw(Path.Combine(folder, "b_map.png"));

static void Speed(Land land)
{
    var dice = new Random(1);
    var spots = Enumerable.Range(0, 1_000_000).Select(_ => (land.Bounds.X0 + dice.NextDouble() * 17000, land.Bounds.Y0 + dice.NextDouble() * 15000)).ToArray();
    double sum = 0;
    foreach (var (x, y) in spots) sum += land.Height(x, y);
    var w = Stopwatch.StartNew();
    foreach (var (x, y) in spots) sum += land.Height(x, y);
    Console.WriteLine($"Height: {w.Elapsed.TotalNanoseconds / spots.Length:0} ns at random places, one thread ({sum:0})");
}
