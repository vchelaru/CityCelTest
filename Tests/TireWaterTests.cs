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

    /// <summary>A drive of some seconds in a rain that has lasted for long, and then others.</summary>
    static (CarEffects Effects, Car Car) Drive(float rain, IWorld? world = null, double seconds = 2, float gas = .5f)
    {
        var effects = new CarEffects(Settings);
        effects.Water.Rain = rain;
        effects.Water.Settle();
        var car = new Car(Kei, world ?? new Level(), Handling) { Stepped = effects.Step };
        car.Place(Vector2.Zero, 0);
        for (int i = 0; i < seconds * 60; i++) car.Advance(new(gas, 0), 1 / 60.0);
        return (effects, car);
    }

    static WaterVertex[] Seen(CarEffects e, float later = 0)
    {
        var to = new WaterVertex[e.Water.Most];
        return to[..e.Water.Write(to, Settings, e.Time + later)];
    }

    static WaterVertex[] Tracks(CarEffects e, float later = 0) => Seen(e, later).Where(v => v.Look.W == 0 && v.At.W > .01f).ToArray();

    [Fact]
    public void Rolling_on_a_wet_road_leaves_a_track_as_wide_as_the_tire_that_closes_again()
    {
        var (e, car) = Drive(1);
        var now = Tracks(e);
        Assert.True(now.Max(v => v.At.X) - now.Min(v => v.At.X) > 5);
        Assert.InRange(MathF.Abs(now[0].At.Y - now[1].At.Y), Kei.TireWidth * .99f, Kei.TireWidth * 1.01f);
        float lasts = e.Water.Lasts(Settings);
        Assert.True(Tracks(e, lasts * .9f).Max(v => v.At.W) < now.Max(v => v.At.W) * .5f);
        Assert.Empty(Tracks(e, lasts + .01f));
        e.Water.Rain = 0;
        Assert.True(e.Water.Lasts(Settings) > lasts * 1.5f);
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
    public void A_tire_throws_more_water_the_faster_it_rolls_and_when_it_slides()
    {
        static float At(float kmh, float slide = 0, Surface on = Surface.Road) => TireWater.Throws(new(Vector2.Zero, 0, on, Vector2.UnitX, 1, slide, 0), kmh / 3.6f);
        Assert.Equal(0, At(19));
        Assert.InRange(At(30), .02f, .12f);
        Assert.InRange(At(60), .25f, .5f);
        Assert.InRange(At(100), .9f, 1.1f);
        Assert.True(At(60, 3) > At(60) + .2f);
        Assert.Equal(0, At(100, 3, Surface.Grass));
    }

    [Fact]
    public void Splashes_drift_with_the_wind()
    {
        float Side(float wind)
        {
            var (e, car) = Drive(1, seconds: 4, gas: 1);
            car.Wind = new(0, wind);
            for (int i = 0; i < 30; i++) car.Advance(new(1, 0), 1 / 60.0);
            return Seen(e).Where(v => v.Look.W > 0).Average(v => v.At.Y) - car.State.Position.Y;
        }
        Assert.True(Side(12) > Side(0) + .1f);
    }

    [Fact]
    public void A_downpour_wets_the_road_in_seconds_and_it_dries_in_a_minute()
    {
        var (e, car) = Drive(0, seconds: .1);
        void Pass(double seconds, float rain)
        {
            e.Water.Rain = rain;
            for (int i = 0; i < seconds * 60; i++) car.Advance(default, 1 / 60.0);
        }
        Pass(7, 1);
        Assert.InRange(e.Water.Wet, .3f, .7f);
        Pass(10, 1);
        Assert.Equal(1, e.Water.Wet);
        Pass(30, 0);
        Assert.InRange(e.Water.Wet, .4f, .6f);
        Pass(32, 0);
        Assert.Equal(0, e.Water.Wet);
        Pass(60, .1f);
        Assert.InRange(e.Water.Wet, .2f, .4f);
    }

    [Fact]
    public void The_same_drive_leaves_the_same_water() => Assert.Equal(Seen(Drive(.7f, seconds: 4, gas: 1).Effects), Seen(Drive(.7f, seconds: 4, gas: 1).Effects));
}
