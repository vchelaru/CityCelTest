using System.Numerics;
using CarPhysics;
using Effects;
using Xunit;

public class TireWaterTests
{
    static readonly CarValues Kei = CarValues.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "cars", "kei.txt")));
    static readonly Handling Handling = Handling.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "handling.txt")));
    static readonly EffectSettings Settings = EffectSettings.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "effects.txt")));

    /// <summary>Level ground, with a roof 5 m over it or without.</summary>
    sealed class Level(Surface surface = Surface.Road, bool roof = false) : IWorld
    {
        public Vector2 PushOut(Vector2 c, float r) => Vector2.Zero;
        public (float, Surface) GroundAt(Vector2 p) => (0, surface);
        public GroundPoint GroundAt(Vector2 p, float below) => new(roof && below > 5 ? 5 : 0, surface);
    }

    /// <summary>A drive of some seconds in some rain.</summary>
    static (CarEffects Effects, Car Car) Drive(float rain, IWorld? world = null, double seconds = 2, float gas = .5f)
    {
        var effects = new CarEffects(Settings);
        effects.Water.Rain = rain;
        var car = new Car(Kei, world ?? new Level(), Handling) { Stepped = effects.Step };
        car.Place(Vector2.Zero, 0);
        for (int i = 0; i < seconds * 60; i++) car.Advance(new(gas, 0), 1 / 60.0);
        return (effects, car);
    }

    static WaterVertex[] Seen(CarEffects e, float later = 0)
    {
        var to = new WaterVertex[e.Water.Most];
        return to[..e.Water.Write(to, Settings, e.Time + later, out _)];
    }

    static WaterVertex[] Tracks(CarEffects e, float later = 0) => Seen(e, later).Where(v => v.Look.Z == 0 && v.At.W > .01f).ToArray();

    [Fact]
    public void Rolling_on_a_wet_road_leaves_a_track_as_wide_as_the_tire_that_fades_in_a_second()
    {
        var (e, car) = Drive(1);
        var now = Tracks(e);
        Assert.True(now.Max(v => v.At.X) - now.Min(v => v.At.X) > 5);
        Assert.InRange(MathF.Abs(now[0].At.Y - now[1].At.Y), Kei.TireWidth * .99f, Kei.TireWidth * 1.01f);
        // evenly
        float full = now.Max(v => v.At.W);
        Assert.InRange(Tracks(e, .5f).Max(v => v.At.W) / full, .45f, .55f);
        Assert.InRange(Tracks(e, .75f).Max(v => v.At.W) / full, .2f, .3f);
        Assert.Empty(Tracks(e, 1.01f));
        e.Water.Rain = .05f;
        Assert.NotEmpty(Seen(e, 1.2f));
        Assert.Empty(Tracks(e, 1.5f));
    }

    [Fact]
    public void Nothing_shows_on_a_dry_road_under_a_roof_and_off_the_road()
    {
        Assert.NotEmpty(Seen(Drive(1, seconds: 4, gas: 1).Effects));
        Assert.Empty(Seen(Drive(0, seconds: 4, gas: 1).Effects));
        Assert.Empty(Seen(Drive(1, new Level(roof: true), 4, 1).Effects));
        Assert.Empty(Seen(Drive(1, new Level(Surface.Grass), 4, 1).Effects));
        Assert.Empty(Seen(Drive(1, new Level(Surface.Sidewalk), 4, 1).Effects));
    }

    [Fact]
    public void A_sheet_grows_with_speed_and_on_the_side_that_the_car_slides_to()
    {
        static float At(float kmh, float left = 0, float outer = 1, Surface on = Surface.Road) => TireWater.Throws(new(Vector2.Zero, 0, on, Vector2.UnitX, 1, left, 0), kmh / 3.6f, outer);
        Assert.Equal(0, At(19));
        Assert.InRange(At(40), .15f, .35f);
        Assert.InRange(At(70), .5f, .7f);
        Assert.InRange(At(101), .98f, 1.02f);
        Assert.InRange(At(250), 1.25f, 1.4f);
        Assert.True(At(70, 2) > At(70) + .1f && At(70, 2, -1) < At(70) - .1f);
        Assert.Equal(At(70, 4), At(70, -4, -1));
        Assert.Equal(0, At(100, 3, 1, Surface.Grass));
    }

    static WaterVertex[] Sheets(CarEffects e, float late = 0)
    {
        var to = new WaterVertex[e.Water.Most];
        return to[..e.Water.Write(to, Settings, e.Time, out _, late)].Where(v => v.Look.Z >= 1).ToArray();
    }

    /// <summary>One shape for each wheel that starts at the outer edge of its tire: none in the middle of the track, and none left behind on the road.</summary>
    [Fact]
    public void Sheets_stay_with_the_wheels_and_go_outward()
    {
        for (double seconds = 6; seconds < 6.3; seconds += .1)
        {
            var (e, car) = Drive(1, seconds: seconds, gas: 1);
            var all = Sheets(e);
            float edge = (Kei.Track + Kei.TireWidth) / 2;
            foreach (var v in all)
            {
                Assert.InRange(MathF.Abs(v.At.Y - car.Latest.Position.Y), edge - .02f, edge + 1.2f);
                Assert.InRange(v.At.Z, -.001f, .7f);
            }
            foreach (var foot in all.Where(v => v.Look.X == 0)) Assert.Contains(car.Contacts.ToArray(), w => Vector2.Distance(w.Position, new(foot.At.X, foot.At.Y)) < Kei.TireWidth);
            Assert.Equal(4, all.Where(v => v.Look is { X: 0, Y: 0 }).Select(v => v.At).Distinct().Count());
        }
    }

    [Fact]
    public void A_sheet_rises_behind_the_hubcap_and_ends_wide()
    {
        var (e, car) = Drive(1, seconds: 8, gas: 1);
        var rear = Sheets(e).Where(v => v.At.Y > car.Latest.Position.Y).OrderByDescending(v => v.At.X).ToArray();
        var wheel = car.Contacts[2];
        // of a wheel 60 % is the hubcap
        float cap = Kei.WheelRadius * .6f;
        foreach (var v in rear.Where(v => v.At.X < wheel.Position.X + .1f))
            Assert.True(Vector2.Distance(new(v.At.X, v.At.Z), new(wheel.Position.X, wheel.Height + Kei.WheelRadius)) > cap, $"{v.At} {v.Look}");
        var end = rear.Where(v => v.Look.X == 1).ToArray();
        Assert.True(Vector4.Distance(end.First(v => v.Look.Y == 0).At, end.First(v => v.Look.Y == 1).At) > .35f);
    }

    /// <summary>The picture of the car is up to a step behind, 0.2 m at 100 km/h.</summary>
    [Fact]
    public void Sheets_are_drawn_where_the_car_is_drawn()
    {
        var (e, car) = Drive(1, seconds: 6, gas: 1);
        float late = (float)Car.Step / 2, moved = Sheets(e)[0].At.X - Sheets(e, late)[0].At.X;
        Assert.InRange(moved, car.Latest.Speed * late * .95f, car.Latest.Speed * late * 1.05f);
    }

    [Fact]
    public void The_rim_moves_smoothly()
    {
        var (e, car) = Drive(1, seconds: 8, gas: 1);
        float[] Rim() => Sheets(e).Where(v => v.Look.Y == 1).Select(v => v.At.Z).ToArray();
        var before = Rim();
        float most = 0;
        for (int i = 0; i < 60; i++)
        {
            car.Advance(new(1, 0), 1 / 60.0);
            var now = Rim();
            float step = before.Zip(now, (a, b) => MathF.Abs(a - b)).Max();
            Assert.True(step < .02f, $"{step} m in a frame");
            (before, most) = (now, Math.Max(most, step));
        }
        Assert.True(most > .003f);
    }

    [Fact]
    public void The_wind_leans_the_sheets()
    {
        float Side(float wind)
        {
            var (e, car) = Drive(1, seconds: 4, gas: 1);
            car.Wind = new(0, wind);
            for (int i = 0; i < 5; i++) car.Advance(new(1, 0), 1 / 60.0);
            return Sheets(e).Average(v => v.At.Y) - car.Latest.Position.Y;
        }
        Assert.True(Side(12) > Side(0) + .02f);
    }

    /// <summary>The road doesn't look wet, so tracks on it would seem wrong after the rain.</summary>
    [Fact]
    public void Tracks_and_splashes_end_with_the_rain()
    {
        var (e, car) = Drive(1, seconds: 4, gas: 1);
        float full = Tracks(e).Max(v => v.At.W);
        e.Water.Rain = .25f;
        Assert.InRange(Tracks(e).Max(v => v.At.W) / full, .4f, .6f);
        e.Water.Rain = 0;
        Assert.Empty(Tracks(e));
        for (int i = 0; i < 60; i++) car.Advance(new(1, 0), 1 / 60.0);
        Assert.Empty(Seen(e));
        // in the next rain nothing is left of the first
        e.Water.Rain = 1;
        car.Advance(new(1, 0), 1 / 60.0);
        Assert.True(Tracks(e).Min(v => v.At.X) > car.State.Position.X - 5);
    }

    [Fact]
    public void The_same_drive_leaves_the_same_water() => Assert.Equal(Seen(Drive(.7f, seconds: 4, gas: 1).Effects), Seen(Drive(.7f, seconds: 4, gas: 1).Effects));
}
