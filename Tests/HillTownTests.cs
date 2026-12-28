using System.Numerics;
using CarPhysics;
using CityCelTest;
using CityGen;
using Xunit;
using Xunit.Abstractions;

/// <summary>Hubs with a table of heights: every road, slope, bridge and deck of the ones in city.txt, driven.</summary>
public class HillTownTests(ITestOutputHelper output)
{
    static readonly CarValues Kei = CarValues.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "cars", "kei.txt")));
    static readonly Handling Rules = Handling.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "handling.txt")));
    static readonly Region City = RegionTests.Region;
    static readonly World Ground = new(City);

    public sealed record Way(string Name, List<Vector3> Points);

    /// <summary>Every road of a hub and every deck, both ways, on the left of its middle.</summary>
    static IEnumerable<Way> Ways()
    {
        for (int h = 0; h < City.Plan.Hubs.Count; h++)
        {
            var (hub, layout) = (City.Plan.Hubs[h], City.Hubs[h]);
            if (layout.Relief is not { } relief) continue;
            foreach (var r in hub.Roads)
                foreach (int way in new[] { 1, -1 })
                {
                    double lane = r.Class switch { "avenue" => 5.3, "main" => 3, "street" => .7, _ => 0 };          // past the parked cars
                    var points = new List<Vector3>();
                    for (double u = r.A + 3; u < r.B - 2; u += 3)
                    {
                        var (x, y) = r.At(way > 0 ? u : r.A + r.B - u, (r.Vertical ? -way : way) * lane);
                        points.Add(new((float)(x + hub.X), (float)(y + hub.Y), (float)relief.At(x + hub.X, y + hub.Y)));
                    }
                    yield return new($"{r.Name} {(way > 0 ? "up" : "down")}", points);
                }
            foreach (var d in layout.Decks)
                foreach (int way in new[] { 1, -1 })
                {
                    var points = new List<Vector3>();
                    double length = d.Line.Length;
                    for (double s = d.Walk > 0 ? -20 : 3; s < (d.Walk > 0 ? length + 20 : length - 2); s += 3)
                    {
                        double at = way > 0 ? s : length - s, on = Math.Clamp(at, 0, length);
                        var (x, y) = d.Line.At(on, way * (d.Walk > 0 ? .7 : 2.1));
                        var along = d.Line.Way(on);
                        (x, y) = (x + along.X * (at - on), y + along.Y * (at - on));
                        points.Add(new((float)x, (float)y, (float)(at == on ? d.At(at).Z : relief.At(x, y))));
                    }
                    yield return new($"{d.Name} {(way > 0 ? "up" : "down")}", points);
                }
        }
    }

    /// <summary>What a car feels on its way: how far it is from the middle of its lane, how high it is over the ground, and how hard it is pushed up or down.</summary>
    static (float Off, float High, float Jolt, bool Arrives) Drive(IWorld world, Way way, float speed)
    {
        var p = way.Points;
        var car = new Car(Kei, world, Rules);
        var first = p[1] - p[0];
        car.Place(new(p[0].X, p[0].Y), MathF.Atan2(first.Y, first.X), p[0].Z);
        int at = 1;
        float off = 0, high = 0, jolt = 0, before = car.State.Height, rise = 0;
        const float step = 1 / 60f;
        for (float time = 0; time < 20 + p.Count * 3 / speed * 1.6f; time += step)
        {
            var state = car.State;
            var here = state.InWorld;
            while (at < p.Count && Vector2.Dot(new Vector2(p[at].X, p[at].Y) - here, new Vector2(p[at].X - p[at - 1].X, p[at].Y - p[at - 1].Y)) < 0) at++;
            if (at >= p.Count) return (off, high, jolt, true);
            Vector2 a = new(p[at - 1].X, p[at - 1].Y), b = new(p[at].X, p[at].Y), along = Vector2.Normalize(b - a);
            off = Math.Max(off, MathF.Abs(along.X * (here.Y - a.Y) - along.Y * (here.X - a.X)));
            float share = Vector2.Dot(here - a, along) / Vector2.Distance(a, b);
            high = Math.Max(high, MathF.Abs(state.Height - (p[at - 1].Z + (p[at].Z - p[at - 1].Z) * share)));
            float now = (state.Height - before) / step;
            if (time > .5f) jolt = Math.Max(jolt, MathF.Abs(now - rise) / step);
            (before, rise) = (state.Height, now);
            int ahead = Math.Min(at + 1 + (int)(state.Speed * .1f), p.Count - 1);
            var d = new Vector2(p[ahead].X, p[ahead].Y) - here;
            float turn = MathF.IEEERemainder(MathF.Atan2(d.Y, d.X) - state.Heading, MathF.Tau);
            car.Advance(new(Math.Clamp((speed - state.Speed) * 2, -1, 1), Math.Clamp(turn * 3, -1, 1)), step);
        }
        return (off, high, jolt, false);
    }

    [Theory]
    [InlineData(20)]
    [InlineData(40)]
    [InlineData(60)]
    public void Every_road_slope_and_bridge_carries_the_car_smoothly_to_its_end(float kmh)
    {
        var bad = new List<string>();
        foreach (var way in Ways())
        {
            var (off, high, jolt, arrives) = Drive(Ground, way, kmh / 3.6f);
            string says = $"{way.Name}: {off:0.00} m off, {high:0.000} m high, {jolt:0.0} m/s²{(arrives ? "" : ", doesn't arrive")}";
            output.WriteLine(says);
            if (!arrives || off > 1.2f || high > .12f || jolt > 9) bad.Add(says);
        }
        Assert.Empty(bad);
    }
}
