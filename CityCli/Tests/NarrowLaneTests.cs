using CityCelTest;
using CityGen;
using Microsoft.Xna.Framework;
using Xunit;

namespace CityCli.Tests;

/// <summary>What stands along the lanes of 3 m, in its real models: wares, pots and benches have no body that stops a car, so only a picture would show one driving through them.</summary>
public class NarrowLaneTests
{
    [Fact]
    public void A_car_in_the_middle_of_a_narrow_lane_touches_nothing()
    {
        const float half = .74f, free = .35f, low = .12f, high = 1.7f;             // of a car, m that stay beside it, and the heights between which it touches something
        City.Open();
        var palette = new Palette(CityFiles.Materials);
        var region = City.Build();
        var models = new Dictionary<string, Vector3[]>();
        Vector3[] Low(string name) => models.TryGetValue(name, out var c) ? c : models[name] =
            (HomeShapes.Is(name) || File.Exists(CityFiles.Model(name)) ? new MeshFile(CityFiles.Model(name), palette).Corners.Select(v => v.Position).Where(v => v.Z > low && v.Z < high).ToArray() : []);
        var wrong = new SortedSet<string>();
        int lanes = 0;
        foreach (var (town, hub) in region.Hubs.Zip(region.Plan.Hubs))
            foreach (var r in town.Sections.Select(s => s.On?.Road).OfType<Road>().Where(r => r.Class == "narrow").Distinct())
            {
                lanes++;
                foreach (var p in town.Pieces)
                {
                    if (!r.Locate(p.X - hub.X, p.Y - hub.Y, out double at, out double off) || Math.Abs(off) > 14 || at < r.A + 3 || at > r.B - 3) continue;
                    foreach (var c in Low(p.Name))
                    {
                        var (dx, dy) = Piece.Rotate(c.X, c.Y, p.Turn);
                        if (r.Locate(p.X - hub.X + dx, p.Y - hub.Y + dy, out double u, out double v) && u > r.A + 3 && u < r.B - 3 && Math.Abs(v) < half + free) wrong.Add($"{r.Name} at {at:0}: {p.Name} {Math.Abs(v):0.0} m from the middle");
                    }
                }
            }
        Assert.True(lanes > 0 && models.Count > 5, $"{lanes} lanes, {models.Count} models");
        Assert.True(wrong.Count == 0, string.Join("\n", wrong));
    }
}
