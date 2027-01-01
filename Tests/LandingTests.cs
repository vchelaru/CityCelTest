using System.Numerics;
using CarPhysics;
using Xunit;
using Xunit.Abstractions;

/// <summary>Ground that comes at the car fast: after a fall, and in a ramp that bends up steeply. The car stays on it instead of going into it.</summary>
public class LandingTests(ITestOutputHelper output)
{
    static readonly CarValues Super = CarValues.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "cars", "super.txt")));
    static readonly CarValues Kei = CarValues.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "cars", "kei.txt")));
    static readonly Handling Rules = Handling.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "handling.txt")));
    const float Frame = 1 / 120f, Gravity = 9.81f;

    /// <summary>Ground whose height depends on the place along x, with its slope. The height can change, as a floor that is taken away.</summary>
    sealed class Ground(Func<float, float> height) : IWorld
    {
        public Func<float, float> Height = height;
        public Vector2 PushOut(Vector2 c, float r) => Vector2.Zero;
        public (float, Surface) GroundAt(Vector2 p) => (Height(p.X), Surface.Road);
        public GroundPoint GroundAt(Vector2 p, float below)
        {
            const float e = .01f;
            return new(Height(p.X), Surface.Road, new((Height(p.X + e) - Height(p.X - e)) / (2 * e), 0));
        }
    }

    /// <summary>What a fall did. Deep: m that the car got below where it stands at rest. Up: the fastest it rose after it had touched, m/s. Closing: how fast it fell.</summary>
    readonly record struct Met(float Deep, float Up, float Closing);

    /// <summary>Falls onto level ground from a floor that is taken away under it.</summary>
    static Met Drop(CarValues values, float closing)
    {
        float from = closing * closing / (2 * Gravity);
        var world = new Ground(_ => from);
        var car = new Car(values, world, Rules);
        car.Place(Vector2.Zero, 0, from);
        for (int i = 0; i < 60; i++) car.Advance(default, Frame);
        world.Height = _ => 0;
        float deep = 0, up = 0, fell = 0;
        bool touched = false;
        for (int i = 0; i < 120 * 8; i++)
        {
            if (!touched) fell = -car.Motion.Rising;
            car.Advance(default, Frame);
            touched |= car.Contacts[0].Touches || car.Contacts[2].Touches;
            deep = Math.Max(deep, -car.Latest.Height);
            if (touched) up = Math.Max(up, car.Motion.Rising);
        }
        return new(deep, up, fell);
    }

    /// <summary>
    /// The rubber stops were too soft for a fast fall: the car went on until it was 15 cm past them, and only there the ground stopped it at once, a step of its fall deeper
    /// still. From there its springs threw it up again.
    /// </summary>
    [Theory]
    [InlineData(20)]
    [InlineData(30)]
    [InlineData(40)]
    public void A_car_that_falls_onto_level_ground_stays_on_it(float closing)
    {
        foreach (var values in new[] { Super, Kei })
        {
            var met = Drop(values, closing);
            output.WriteLine($"{values.Name}: falls at {met.Closing:F1} m/s, {met.Deep:F3} m below where it rests, rises at {met.Up:F2} m/s after");
            Assert.InRange(met.Closing, closing - 1, closing + 1);
            Assert.True(met.Deep < values.WheelTravel + .08f, $"{values.Name} at {met.Closing:F1} m/s: it got {met.Deep:F3} m below where it rests, and its wheels have {values.WheelTravel} m");
            Assert.True(met.Up < 3, $"{values.Name} at {met.Closing:F1} m/s: it was thrown up again at {met.Up:F2} m/s");
        }
    }

    /// <summary>m that the deepest of nine places along the bottom of the body is inside the ground, square to it.</summary>
    static float Inside(IWorld world, CarState s, CarValues v)
    {
        var (sp, cp) = MathF.SinCos(s.Pitch);
        var (sh, ch) = MathF.SinCos(s.Heading);
        Vector3 along = new(cp * ch, cp * sh, -sp), up = new(sp * ch, sp * sh, cp), middle = new(s.Position, s.Height);
        float deep = 0;
        for (int i = -4; i <= 4; i++) deep = Math.Max(deep, world.Inside(middle + along * (v.Length / 8 * i) + up * v.Clearance).Deep);
        return deep;
    }

    const float Radius = 8, Steepest = 65 * MathF.PI / 180, Foot = 700, Lip = Foot + 7.25f;

    /// <summary>As the wall of the playground: a piece of a circle up to 65 degrees, and nothing behind its lip.</summary>
    static float Wall(float x) => x < Foot || x > Lip ? 0 : Radius - MathF.Sqrt(Radius * Radius - (x - Foot) * (x - Foot));

    /// <summary>
    /// The bumpers felt only how fast the body fell, and not the ramp that came at them with the speed of the car. Nose and tail went into it, by 0.3 m and by 0.6 m at
    /// 60 m/s, where every step is half a meter of a ramp that is 7 m long.
    /// </summary>
    [Theory]
    [InlineData(30)]
    [InlineData(60)]
    public void A_car_that_drives_into_a_ramp_that_bends_up_stays_on_it(float speed)
    {
        var world = new Ground(Wall);
        var car = new Car(Super, world, Rules);
        car.Place(Vector2.Zero, 0);
        float deep = 0, met = 0;
        for (int i = 0; i < 120 * 40 && car.Latest.Position.X < Lip; i++)
        {
            if (car.Latest.Position.X < Foot) met = car.Latest.Speed;
            car.Advance(new(car.Latest.Speed < speed ? 1 : 0, 0), Frame);
            // up to where its tail is at the lip: behind that there is nothing in this world, and a real one has a wall there
            if (car.Latest.Position.X < Lip - Super.Length / 2) deep = Math.Max(deep, Inside(world, car.Latest, Super));
        }
        output.WriteLine($"at {met:F1} m/s: {deep:F3} m into the ramp");
        Assert.InRange(met, speed - 3, speed + 1);                               // its nose is in the ramp before its middle is
        Assert.True(deep < .25f, $"at {met:F1} m/s the bottom of the car got {deep:F3} m into the ramp");
    }

    static readonly CityCelTest.Playground Place = new(Vector2.Zero);
    static readonly CityCelTest.World Real = new(Place.AddTo(new CityGen.Region { Plan = new CityGen.RegionPlan(), Land = new CityGen.Layout { Bounds = default } }), Place);

    /// <summary>
    /// The wall of the playground as the user drove it, at up to 190 km/h, with the flight and the landing after it. Its nose went through the wall: a bumper looked for
    /// ground no higher than the wheels of the car, so it found the ground below the wall. And a car that came down tipped was stopped with 12 g at most, 0.6 m deep.
    /// </summary>
    [Theory]
    [InlineData(40)]
    [InlineData(55)]
    public void On_the_wall_of_the_playground_and_after_the_flight_it_stays_out_of_the_ground(float speed)
    {
        var car = new Car(Super, Real, Rules);
        car.Place(new(-100, 86), 0);
        float wall = 0, landing = 0, met = 0, top = 0;
        for (int i = 0; i < 120 * 14; i++)
        {
            var before = car.Latest;
            if (before.Position.X < 139) met = before.Speed;
            car.Advance(new(before.Position.X < 150 && before.Speed < speed ? 1 : 0, 0), Frame);
            float deep = Inside(Real, car.Latest, Super);
            top = Math.Max(top, car.Latest.Height);
            if (car.Latest.Position.X < 148) wall = Math.Max(wall, deep); else landing = Math.Max(landing, deep);
        }
        output.WriteLine($"at {met:F1} m/s: {wall:F3} m into the wall, up to {top:F1} m, {landing:F3} m into the ground after the flight, ends at {car.Latest.Position}");
        Assert.True(met > Math.Min(speed, 53) - 1 && top > 20, $"{met:F1} m/s, up to {top:F1} m");
        Assert.True(wall < .3f, $"at {met:F1} m/s the bottom of the car got {wall:F3} m into the wall");
        Assert.True(landing < .3f, $"after the wall at {met:F1} m/s the bottom of the car got {landing:F3} m into the ground");
    }
}
