using System.Numerics;
using CarPhysics;
using CityGen;
using Xunit;

/// <summary>The bridges over the rivers of the real land, whose roads rise for them.</summary>
public class BridgeTests
{
    /// <summary>The heights of a road from a place on, laid out straight along x.</summary>
    sealed class Straight(Freeway road, double from, int way, float x0) : IWorld
    {
        public double S(float x) => Math.Clamp(from + way * Math.Max(x - x0, 0), 0, road.Line.Length);
        public float Z(float x) => (float)(road.Z(S(x)) - road.Z(from));
        public (float, Surface) GroundAt(Vector2 p) => (Z(p.X), Surface.Road);
        public GroundPoint GroundAt(Vector2 p, float below) => new(Z(p.X), Surface.Road, p.X > x0 ? new((float)(way * road.Over!.At(S(p.X)).Slope), 0) : default);
        public Vector2 PushOut(Vector2 center, float radius) => default;
    }

    /// <summary>The fastest car, flat out over every low bridge both ways: one crest threw it 0.3 m up.</summary>
    [Fact]
    public void Flat_out_the_sports_car_keeps_its_wheels_on_every_low_bridge()
    {
        var region = RegionTests.Real();
        var values = CarValues.Parse(Recording.Read("cars", "sports.txt"));
        var wrong = new List<string>();
        int bridges = 0;
        foreach (var road in region.Freeways)
            foreach (var river in region.Plan.Land!.Land.Streams)
                for (int i = 1; i < river.Points.Length; i++)
                {
                    var ((a, level, _), (b, _, _)) = (river.Points[i - 1], river.Points[i]);
                    if (!road.Line.Locate(a.X, a.Y, out double at, out double off) || !road.Line.Locate(b.X, b.Y, out _, out double to) || off * to > 0) continue;
                    if (road.Z(at) > level + 10) continue;                                // high over a gorge
                    bridges++;
                    foreach (int way in new[] { 1, -1 })
                    {
                        var car = new Car(values, new Level(), Handling.Parse(Recording.Read("handling.txt")));
                        car.Place(default, 0);
                        for (float was = -1; car.Latest.Speed > was + .001f || car.Latest.Speed < 50;) { was = car.Latest.Speed; for (int k = 0; k < 120; k++) car.Advance(new(1, 0), Car.Step); }
                        double from = Math.Clamp(at - way * 450, 0, road.Line.Length);
                        float x0 = car.Latest.InWorld.X + 3;
                        var world = new Straight(road, from, way, x0);
                        car.World = world;
                        for (int k = 0; k < 120 * 30; k++)
                        {
                            car.Advance(new(1, 0), Car.Step);
                            var now = car.Latest;
                            double s = world.S(now.InWorld.X);
                            if (s < 5 || s > road.Line.Length - 5 || (s - at) * way > 200) break;
                            if ((s - at) * way < -200) continue;
                            float over = Enumerable.Range(0, 4).Min(w => now.Wheels[w] - world.Z(now.InWorld.X + (w < 2 ? 1.2f : -1.2f)));
                            if (over > .1f) { wrong.Add($"{road.Plan.Name} at {s:0}, {now.Speed * 3.6f:0} km/h: {over:0.00} m over the road"); break; }
                        }
                    }
                }
        Assert.True(bridges > 12, $"{bridges} bridges");
        Assert.Empty(wrong);
    }

    sealed class Level : IWorld
    {
        public (float, Surface) GroundAt(Vector2 p) => (0, Surface.Road);
        public Vector2 PushOut(Vector2 center, float radius) => default;
    }
}
