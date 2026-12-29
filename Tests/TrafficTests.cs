using System.Diagnostics;
using System.Numerics;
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

    [Theory]
    [InlineData(70)]
    [InlineData(210)]
    public void Try(int cars)
    {
        Parallel.For(0, 7, h =>
        {
            var clock = Stopwatch.StartNew();
            var r = In(h, cars, 1);
            double made = clock.Elapsed.TotalSeconds;
            r.Run(600);
            lock (output) Show($"{City.Plan.Hubs[h].Name} {cars}, {made:0.00} s to begin, {clock.Elapsed.TotalSeconds:0.0} s", r);
        });
    }
}
