using System.Numerics;
using CarPhysics;
using CityCelTest;
using CityGen;
using Xunit;
using Xunit.Abstractions;

/// <summary>The playground at its place in the city of city.txt.</summary>
public class PlaygroundInCityTests(ITestOutputHelper output)
{
    static readonly CarValues Kei = CarValues.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "cars", "kei.txt")));
    static readonly Handling Rules = Handling.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "handling.txt")));
    static readonly Region Alone = RegionTests.Region;                       // the city without it
    static readonly World AloneWorld = new(Alone);
    static readonly Playground Place = new(Playground.InCity);
    static readonly Region City = Place.AddTo(RegionBuilder.Build(RegionPlan.Parse(RegionTests.Text)));
    static readonly World Ground = new(City, Place.Terrain);
    static Rect Land => City.Hubs[^1].Bounds;

    [Fact]
    public void A_click_on_it_or_near_it_puts_the_car_before_the_big_jump()
    {
        var near = Land.Grow(60);
        for (double x = near.X0; x <= near.X1; x += 19)
            for (double y = near.Y0; y <= near.Y1; y += 19)
                Assert.Equal((new Vector2(-60, 0) + Playground.InCity, 0f), LaneSpots.Nearest(City, Ground, Kei, new((float)x, (float)y)));
    }

    [Fact]
    public void Clicks_on_towns_and_freeways_lead_where_they_did()
    {
        void Same(double x, double y)
        {
            var click = new Vector2((float)x, (float)y);
            Assert.Equal(LaneSpots.Nearest(Alone, AloneWorld, Kei, click), LaneSpots.Nearest(City, Ground, Kei, click));
        }
        foreach (var hub in Alone.Hubs)
            for (double x = hub.Bounds.X0; x < hub.Bounds.X1; x += 47)
                for (double y = hub.Bounds.Y0; y < hub.Bounds.Y1; y += 47) Same(x, y);
        foreach (var f in Alone.Freeways)
            for (double s = 0; s < f.Line.Length; s += 90)
                foreach (int off in new[] { -150, 0, 150 }) { var (x, y) = f.Line.At(s, off); Same(x, y); }
    }

    [Fact]
    public void The_city_is_as_it_was_and_nothing_stands_on_the_playground()
    {
        for (int i = 0; i < Alone.Hubs.Count; i++) Assert.Equal(Alone.Hubs[i].ToText(), City.Hubs[i].ToText());
        Assert.Equal(Alone.Hubs.Count + 1, City.Hubs.Count);
        Assert.Equal(Alone.Land.ToText(), City.Land.ToText());

        var land = Land.Grow(20);
        Assert.DoesNotContain(Alone.All.SelectMany(l => l.Pieces), p => land.Grow(p.Name == "hill" ? 70 : 10).Contains(p.X, p.Y));
        Assert.DoesNotContain(Alone.All.SelectMany(l => l.Marks), m => m.Area.Overlaps(land));
        Assert.DoesNotContain(Alone.Plan.Seas, s => s.Overlaps(land));
        Assert.All(Alone.Freeways, f => Assert.True(f.Line.Distance((land.X0 + land.X1) / 2, (land.Y0 + land.Y1) / 2, 300) >= 300));
    }

    [Theory]
    [InlineData(150, 60, 0)]
    [InlineData(-40, 60, 180)]
    [InlineData(172, 180, 90)]
    [InlineData(178, -190, 270)]
    public void It_drives_out_onto_the_grass_without_a_kick(float x, float y, float degrees)
    {
        var car = new Car(Kei, Ground, Rules);
        car.Place(new Vector2(x, y) + Playground.InCity, degrees * MathF.PI / 180);
        float tilt = 0, last = 0, step = 0;
        for (int i = 0; i < 120 * 9; i++)
        {
            car.Advance(new(1, 0), Car.Step);
            if (i < 120) continue;                                           // pulling away
            var s = car.Latest;
            if (last != 0) step = Math.Max(step, MathF.Abs(s.Height - last));
            (last, tilt) = (s.Height, Math.Max(tilt, MathF.Abs(s.Roll)));
        }
        var at = car.Latest.Position;
        output.WriteLine($"at {at - Playground.InCity}, height {car.Latest.Height:0.000}, most {step * 1000:0.0} mm up in a step");
        Assert.False(Land.Grow(15).Contains(at.X, at.Y));                    // past where a town would end
        Assert.Equal(GroundMap.Curb, car.Latest.Height, .03f);
        Assert.True(step < .012f && tilt < .05f, $"{step} {tilt}");
        // the ground itself has no step anywhere around
        var out_ = new Vector2(MathF.Cos(degrees * MathF.PI / 180), MathF.Sin(degrees * MathF.PI / 180));
        var from = new Vector2(x, y) + Playground.InCity;
        for (float u = 0; u < 200; u += .02f)
            Assert.True(MathF.Abs(Ground.GroundAt(from + out_ * u, 2).Height - Ground.GroundAt(from + out_ * (u + .02f), 2).Height) < .002f, $"a step at {u:0.00}");
    }
}
