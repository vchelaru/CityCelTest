using System.Numerics;
using CityCelTest;
using CityGen;
using Xunit;

/// <summary>The round map of the dashboard: what is where on it, and which level of the decks it shows.</summary>
public class MiniMapTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(90)]
    [InlineData(200)]
    [InlineData(-35)]
    public void Ahead_is_up_and_left_is_left_whichever_way_the_car_points(float degrees)
    {
        float heading = degrees * MathF.PI / 180;
        var view = new MiniMapView(new(12, -7), heading, 120);
        Vector2 ahead = new(MathF.Cos(heading), MathF.Sin(heading)), left = new(-ahead.Y, ahead.X);
        Near(new(0, MiniMapView.Low), view.ToDial(view.Car));
        Near(new(0, -1), view.ToDial(view.Car + ahead * 120));                       // the rim before the car
        Near(new(-.5f, MiniMapView.Low), view.ToDial(view.Car + left * view.Radius / 2));
        foreach (var dial in new Vector2[] { new(0, 0), new(1, 0), new(-.3f, .8f) }) Near(dial, view.ToDial(view.ToLand(dial)));

        // the N is where the map goes when one drives north from its middle
        var middle = view.ToLand(Vector2.Zero);
        Near(MiniMapView.North(heading), view.ToDial(middle + new Vector2(0, view.Radius)));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(90, 0)]
    [InlineData(200, 110)]
    [InlineData(-35, 145)]
    public void The_arrow_of_another_car_points_on_the_dial_where_that_car_drives_to(float own, float other)
    {
        float heading = other * MathF.PI / 180;
        var view = new MiniMapView(new(12, -7), own * MathF.PI / 180, 120);
        var there = new Vector2(40, 25);
        var drives = Vector2.Normalize(view.ToDial(there + new Vector2(MathF.Cos(heading), MathF.Sin(heading))) - view.ToDial(there));
        // an arrow that points right, turned against the clock on a dial whose y grows downward
        var (sin, cos) = MathF.SinCos(MiniMapView.Turn(view.Heading, heading) * MathF.PI / 180);
        Near(drives, new(cos, -sin));
    }

    [Fact]
    public void A_way_up_changes_the_level_once_near_its_middle_and_a_bouncing_car_does_not_change_it_back()
    {
        int level = 0, changes = 0;
        float at = 0;
        void To(float z)
        {
            int now = MiniMapView.Level(z, 3, level);
            if (now != level) (changes, at) = (changes + 1, z);
            level = now;
        }
        for (float z = 0; z <= 3.4f; z += .01f) To(z + .15f * MathF.Sin(z * 60));    // the body swings on its springs
        Assert.Equal((1, 1), (level, changes));
        Assert.InRange(at, 1.2f, 2.3f);
        for (float z = 3.4f; z >= 0; z -= .01f) To(z + .15f * MathF.Sin(z * 60));
        Assert.Equal((0, 2), (level, changes));
        Assert.InRange(at, 1.1f, 2.2f);

        // a car that is put on a deck, or falls from the highest one
        foreach (var (height, expected) in new[] { (10.2f, 3), (3.4f, 1), (6.8f, 2), (0f, 0), (-4f, 0) }) { To(height); Assert.Equal(expected, level); }
    }

    [Fact]
    public void The_playground_tells_the_map_its_decks_at_their_heights_and_moves_them_along()
    {
        var region = new Playground(Playground.InCity).AddTo(RegionBuilder.Build(RegionPlan.Parse(TinyTown.Text)));
        var tops = region.Hubs[^1].Marks.Where(m => m.Top != null).ToList();
        Assert.Equal(new[] { 0, 1, 2, 3 }, tops.Select(m => MiniMapView.Level((m.Top!.A.Z + m.Top.C.Z) / 2, 3)).Distinct().Order());
        foreach (var m in tops)
            foreach (var v in new[] { m.Top!.A, m.Top.B, m.Top.C, m.Top.D })
                Assert.True(m.Area.Grow(.01).Contains(v.X, v.Y), $"{v} is not in {m.Area}");
    }

    [Fact]
    public void It_shows_less_land_among_decks_and_changes_smoothly_around_them()
    {
        var decks = new[] { new MiniMapPlace(new(0, 0, 100, 100), null, 3), new MiniMapPlace(new(-500, -500, 500, 500), null, 1) };
        float before = MiniMapView.AheadAt(decks, new(50, 50));
        Assert.Equal(80, before);
        for (float x = 100; x < 200; x += .5f)                                        // at 100 km/h that is 1/55 of a second
        {
            float now = MiniMapView.AheadAt(decks, new(x, 50));
            Assert.InRange(now - before, 0, .7f);
            before = now;
        }
        Assert.Equal(120, before);
    }

    [Fact]
    public void On_a_road_over_a_town_with_hills_it_is_one_level_from_ramp_to_ramp_and_the_streets_below_are_the_ground()
    {
        var hub = RegionTests.Region is var region ? region.Hubs[region.Plan.Hubs.FindIndex(h => h.Name == "Tenjin")] : null!;
        var places = MiniMapPlace.In(region);
        var deck = hub.Decks.First(d => d.Name == "Kosoku");
        int level = 0, changes = 0;
        for (double s = 0; s <= deck.Line.Length; s++)
        {
            var (x, y) = deck.Line.At(s);
            var at = new Vector2((float)x, (float)y);
            float ground = hub.Relief!.Drawn(x, y), z = (float)deck.At(s).Z;
            int now = MiniMapView.Level(places, at, z, level);
            if (now != level) changes++;
            level = now;
            if (z - ground > 3) Assert.True(level == 1, $"{s} m along it, {z - ground:0.0} m above the ground");
            Assert.Equal(0, MiniMapView.Level(places, at, ground, level));
        }
        Assert.InRange(changes, 1, 2);
    }

    static void Near(Vector2 expected, Vector2 actual) => Assert.True(Vector2.Distance(expected, actual) < 1e-3f, $"{actual} instead of {expected}");
}
