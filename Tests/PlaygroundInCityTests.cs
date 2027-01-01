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
    static readonly Region City = Place.AddTo(RegionTests.Real());
    static readonly World Ground = new(City, Place);
    static readonly int Pad = Alone.Plan.Hubs.FindIndex(h => h.Pad != null);
    static Rect Land => City.Hubs[Pad].Bounds;

    [Fact]
    public void A_click_on_it_or_near_it_puts_the_car_before_the_big_jump()
    {
        var near = Land.Grow(60);
        for (double x = near.X0; x <= near.X1; x += 37)
            for (double y = near.Y0; y <= near.Y1; y += 37)
                if (!OnRoad(x, y)) Assert.Equal((new Vector2(-60, 0) + Playground.InCity, 0f), LaneSpots.Nearest(City, Ground, Kei, new((float)x, (float)y)));
        // beside it a road may be closer
        bool OnRoad(double x, double y) => City.Freeways.Any(f => f.Line.Distance(x, y, 100) < 90);
    }

    [Fact]
    public void Clicks_on_towns_and_freeways_lead_where_they_did()
    {
        Region alone = RegionTests.Fixed, with = Place.AddTo(RegionTests.Copy());
        World aloneWorld = RegionTests.FixedWorld, ground = new(with, Place);
        void Same(double x, double y)
        {
            var click = new Vector2((float)x, (float)y);
            Assert.Equal(LaneSpots.Nearest(alone, aloneWorld, Kei, click), LaneSpots.Nearest(with, ground, Kei, click));
        }
        foreach (var hub in alone.Hubs)
            for (double x = hub.Bounds.X0; x < hub.Bounds.X1; x += 71)
                for (double y = hub.Bounds.Y0; y < hub.Bounds.Y1; y += 71) Same(x, y);
        foreach (var f in alone.Freeways)
            for (double s = 0; s < f.Line.Length; s += 170)
                foreach (int off in new[] { -150, 0, 150 }) { var (x, y) = f.Line.At(s, off); Same(x, y); }
    }

    [Fact]
    public void The_city_is_as_it_was_and_nothing_stands_on_the_playground()
    {
        // it lies on the pad that city.txt keeps for it
        for (int i = 0; i < Alone.Hubs.Count; i++) if (i != Pad) Assert.Equal(Alone.Hubs[i].ToText(), City.Hubs[i].ToText());
        Assert.Equal(Alone.Hubs.Count, City.Hubs.Count);
        Assert.Equal(Alone.Hubs[Pad].Bounds, City.Hubs[Pad].Bounds);
        Assert.Equal(Alone.Land.ToText(), City.Land.ToText());

        var land = Land.Grow(20);
        Assert.DoesNotContain(Alone.All.SelectMany(l => l.Pieces), p => land.Grow(p.Name == "hill" ? 70 : 10).Contains(p.X, p.Y));
        Assert.DoesNotContain(Alone.Hubs.Where((_, i) => i != Pad).SelectMany(l => l.Marks), m => m.Area.Overlaps(land));
        Assert.DoesNotContain(Alone.Plan.Seas, s => s.Overlaps(land));
        Assert.All(Alone.Freeways.Where(f => f.Plan.To.Hub != Alone.Plan.Hubs[Pad]), f => Assert.True(f.Line.Distance((land.X0 + land.X1) / 2, (land.Y0 + land.Y1) / 2, 300) >= 300));
    }

    /// <summary>The road from Sakura comes in at the height of the asphalt, over its whole width, with nothing in the way as far as the open middle.</summary>
    [Fact]
    public void The_road_from_Sakura_comes_in_without_a_step()
    {
        var gate = City.Plan.Hubs[Pad].Roads.Single();
        for (double v = -gate.Half + .1; v < gate.Half; v += .3)
            for (double u = gate.A - 10; u < gate.B + FreewayShape.Mouth; u += .1)
            {
                var (x, y) = gate.At(u, v);
                var at = new Vector2((float)x, (float)y) + Playground.InCity;
                Assert.Equal(0, Ground.GroundAt(at, 20).Height - City.Hubs[Pad].Rise, .002);
                Assert.Equal(Vector2.Zero, Ground.PushOut(at, .8f));
            }
    }

    [Theory]
    [InlineData(178, -190, 0)]
    [InlineData(-170, 60, 180)]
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
        var at = car.Latest.InWorld;
        output.WriteLine($"at {at - Playground.InCity}, height {car.Latest.Height:0.000}, most {step * 1000:0.0} mm up in a step");
        Assert.False(Land.Grow(15).Contains(at.X, at.Y));                    // past where a town would end
        Assert.Equal(Ground.GroundAt(at, car.Latest.Height + 1).Height, car.Latest.Height, .06f);
        Assert.True(step < .012f && tilt < .05f, $"{step} {tilt}");
        // the ground itself has no step anywhere around. Where the land comes to the edge of a road, which is the one to the castle town, it may be as steep as FlushLandTests allows there, up to the road and across it
        var out_ = new Vector2(MathF.Cos(degrees * MathF.PI / 180), MathF.Sin(degrees * MathF.PI / 180));
        var from = new Vector2(x, y) + Playground.InCity;
        float Up(float u, float over) => MathF.Abs(Ground.GroundAt(from + out_ * (u + over), 60).Height - Ground.GroundAt(from + out_ * u, 60).Height);
        bool Roadside(Vector2 p)
        {
            const double reach = Landscape.Verge + LandGround.Meets + LandTile.Step;      // the slope begins in the square of land in which it reaches 10 m
            return City.Freeways.Any(f => f.Line.Distance(p.X, p.Y, f.Half + reach) < f.Half + reach);
        }
        for (float u = 0; u < 165; u += .02f)
            if (Roadside(from + out_ * u)) Assert.True(Up(u, .5f) < .15f * .5f, $"beside a road the ground climbs {Up(u, .5f) * 200:0} in 100 at {u:0.00}");
            else Assert.True(Up(u, .02f) < .002f, $"a step at {u:0.00}: {Up(u, .02f) * 1000:0.0} mm");
    }
}
