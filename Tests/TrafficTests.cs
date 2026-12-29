using System.Diagnostics;
using System.Numerics;
using System.Text.RegularExpressions;
using CarPhysics;
using CityCelTest;
using CityGen;
using Traffic;
using Xunit;
using Xunit.Abstractions;

public class TrafficTests(ITestOutputHelper output)
{
    static readonly Region City = RegionTests.Region;
    static readonly World Ground = new(City);
    static TrafficSettings Settings(int cars, int seed)
    {
        var s = TrafficSettings.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "traffic.txt")));
        (s.Cars, s.Seed) = (cars, seed);
        return s;
    }

    static TrafficRun In(int hub, int cars, int seed)
    {
        var b = City.Hubs[hub].Bounds;
        return new(City, Ground, Settings(cars, seed), (b.X0 + b.X1) / 2, (b.Y0 + b.Y1) / 2);
    }

    void Show(string name, TrafficRun r)
    {
        output.WriteLine($"{name}: {r.Hours:0.0} car hours, {r.Trips} trips, {r.Stands.Count} stood ({r.Stands.Count(s => s.Ring)} in rings), {r.Touched.Count} touched, {r.Off.Count} off, {r.Late.Count} late, {r.Gone.Count} taken away");
        foreach (var s in r.Stands.Take(4)) output.WriteLine($"  stands {s.Where} at {s.At:0} s, car {s.Car}{(s.Ring ? ", ring" : "")}: {s.Before}");
        foreach (var s in r.Touched.Take(5)) output.WriteLine($"  touched {s}");
        foreach (var s in r.Off.Take(5)) output.WriteLine($"  off {s}");
        foreach (var s in r.Late.Take(4)) output.WriteLine($"  late {s}");
        foreach (var s in r.Gone.Take(4)) output.WriteLine($"  gone {s}");
    }

    /// <summary>A recorded drive only replays when the same seed gives the same traffic, to the last bit: in a second run, in one at another place in memory
    /// and on another thread, and after Reset.</summary>
    [Fact]
    public void TheSameSeedGivesTheSameTraffic()
    {
        const int cars = 120, steps = 120 * 180;
        int hub = City.Plan.Hubs.FindIndex(h => h.Name == "Tenjin");
        var one = In(hub, cars, 5);
        var two = In(hub, cars, 5);
        var again = In(hub, cars, 5);
        again.Run(60);
        again.Things.Reset();
        again.Cars.Reset();
        var ways = new List<(int, double, double, float, float, string)>[3];
        Parallel.For(0, 3, k =>
        {
            var run = new[] { one, two, again }[k];
            var list = ways[k] = new();
            for (int s = 0; s < steps; s += 12)
            {
                run.Run(12 * Car.Step - 1e-6);
                foreach (var c in run.Cars.All) list.Add((c.Number, c.X, c.Y, c.Height, c.Speed, c.Why));
            }
        });
        foreach (int k in new[] { 1, 2 })
        {
            Assert.Equal(ways[0].Count, ways[k].Count);
            for (int i = 0; i < ways[0].Count; i++) Assert.True(ways[0][i] == ways[k][i], $"run {k}, look {i / cars}: {ways[0][i]} and {ways[k][i]}");
        }
        Assert.True(one.Trips > 10);
    }

    /// <summary>Otherwise many seeds in the simulations are one run counted many times.</summary>
    [Fact]
    public void AnotherSeedGivesOtherTraffic()
    {
        var ways = new[] { 1, 2 }.Select(seed =>
        {
            var run = In(City.Plan.Hubs.FindIndex(h => h.Name == "Tenjin"), 70, seed);
            run.Run(60);
            return run.Cars.All.Select(c => (Math.Round(c.X), Math.Round(c.Y))).ToHashSet();
        }).ToArray();
        Assert.True(ways[0].Intersect(ways[1]).Count() < 20, $"{ways[0].Intersect(ways[1]).Count()} of 70 cars are at the same place");
    }

    [Theory]
    [InlineData(70)]
    [InlineData(210)]
    public void Try(int cars)
    {
        int seeds = cars > 100 ? 1 : 6;
        var runs = new TrafficRun[7 * seeds];
        Parallel.For(0, runs.Length, k => { runs[k] = In(k / seeds, cars, 1 + k % seeds); runs[k].Run(600); });
        for (int h = 0; h < 7; h++)
        {
            var r = runs[(h * seeds)..((h + 1) * seeds)];
            output.WriteLine($"{City.Plan.Hubs[h].Name} {cars}: {r.Sum(x => x.Hours):0} car hours, {string.Join("+", r.Select(x => x.Trips))} trips, stood {string.Join("+", r.Select(x => x.Stands.Count))} ({r.Sum(x => x.Stands.Count(s => s.Ring))} in rings), {r.Sum(x => x.Touched.Count)} touched, {r.Sum(x => x.Off.Count)} off, {r.Sum(x => x.Late.Count)} late, {r.Sum(x => x.Gone.Count)} taken away");
        }
        var all = runs.SelectMany(r => r.Stands).ToList();
        output.WriteLine($"ALL {cars}: {all.Count} stood, {runs.Sum(r => r.Trips)} trips, {runs.Sum(r => r.Gone.Count)} taken away");
        // the first of each queue
        foreach (var g in all.Where(s => !Regex.IsMatch(s.Before.Split(" | ")[1], @"^\d+ s behind|queues")).GroupBy(s => s.Where.Split(" at ")[0]).OrderByDescending(g => g.Count()).Take(12)) output.WriteLine($"  {g.Count()} x {g.First().Where}: {g.First().Before}");
        foreach (var s in runs.SelectMany(r => r.Touched).Take(12)) output.WriteLine($"  touched {s}");
        foreach (var s in runs.SelectMany(r => r.Gone).Take(5)) output.WriteLine($"  gone {s}");
    }
}
