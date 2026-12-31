using System.Numerics;
using CarPhysics;
using CityCelTest;
using Xunit;
using Xunit.Abstractions;

/// <summary>A car uses its gas up, and without any only rolls.</summary>
public sealed class FuelTests(ITestOutputHelper output) : IDisposable
{
    readonly string _folder = Directory.CreateTempSubdirectory("fuel").FullName;
    public void Dispose() => Directory.Delete(_folder, true);

    static readonly string KeiText = Recording.Read("cars", "kei.txt"), Rules = Recording.Read("handling.txt");
    static readonly CarValues Kei = CarValues.Parse(KeiText);

    sealed class Flat : IWorld
    {
        public Vector2 PushOut(Vector2 center, float radius) => default;
        public (float, Surface) GroundAt(Vector2 point) => (0, Surface.Road);
    }

    static Car Begin(CarValues values, double? liters)
    {
        var car = new Car(values, new Flat(), Handling.Parse(Rules)) { Tank = liters is { } l ? new(l) : null };
        car.Place(default, 0);
        return car;
    }

    static void Drive(Car car, float seconds, Func<CarState, DriverInput> input)
    {
        for (int i = 0; i < seconds * 120; i++) car.Advance(input(car.Latest), Car.Step);
    }

    static float Kmh(CarState s) => s.Speed * 3.6f;

    /// <summary>How far a full tank goes, from what two minutes take: in town, on the gas up to 60 km/h and off it down to 50, with a stop every half minute, and with the pedal down.</summary>
    static (double Town, double Flat, double Standing) Lasts(CarValues v)
    {
        bool gas = true;
        int step = 0;
        double town = Km(s =>
        {
            if (step++ % 3600 > 3000) return new(0, 0, Stop: true);
            gas = Kmh(s) < 50 || gas && Kmh(s) < 60;
            return new(gas ? 1 : 0, 0);
        });
        return (town, Km(_ => new(1, 0)), v.Tank / Tank.Use(v, 0, 0) / 60);

        double Km(Func<CarState, DriverInput> input)
        {
            var car = Begin(v, v.Tank);
            Drive(car, 120, input);
            return car.Latest.InWorld.X / 1000 * v.Tank / (v.Tank - car.Tank!.Liters);
        }
    }

    [Theory]
    [InlineData("kei"), InlineData("oldhatch"), InlineData("sports"), InlineData("super"), InlineData("offroad"), InlineData("van"), InlineData("storm")]
    public void A_full_tank_lasts_as_far_as_the_file_of_the_car_says(string name)
    {
        var v = CarValues.Parse(Recording.Read("cars", name + ".txt"));
        var (town, flat, standing) = Lasts(v);
        output.WriteLine($"{name}: {town:F1} km in town, {flat:F1} km with the pedal down, {standing:F0} minutes standing");
        Assert.InRange(town, v.TankLasts * .9, v.TankLasts * 1.1);
        Assert.InRange(flat, town * .3, town * .85);
        Assert.InRange(standing, 180, 400);
    }

    [Fact]
    public void Without_gas_the_car_rolls_out_and_can_still_steer_and_brake()
    {
        Car Rolls(float gas, float steer)
        {
            var car = Begin(Kei, null);
            Drive(car, 6, _ => new(1, 0));
            car.Tank = new(0);
            Drive(car, 2, _ => new(gas, steer));
            return car;
        }
        var rolls = Rolls(1, 0);
        Assert.Equal(Rolls(0, 0).Latest.Position, rolls.Latest.Position);                 // the pedal does nothing
        Assert.InRange(Kmh(rolls.Latest), 40, 80);
        Assert.True(Rolls(1, 1).Latest.Heading > .3f);
        Assert.True(Kmh(Rolls(-1, 0).Latest) < Kmh(rolls.Latest) - 30);

        Drive(rolls, 30, _ => new(1, 0));
        Assert.Equal((0f, 0f), (rolls.Latest.Speed, rolls.Latest.Rpm));
        var stands = rolls.Latest.Position;
        Drive(rolls, 2, _ => new(-1, 0));
        Assert.Equal(stands, rolls.Latest.Position);
        rolls.Tank!.Liters = 5;
        Drive(rolls, 2, _ => new(1, 0));
        Assert.True(Kmh(rolls.Latest) > 30);
    }

    /// <summary>What an old recording is: no word about gas.</summary>
    [Fact]
    public void A_recorded_drive_repeats_with_its_gas_and_one_without_never_runs_dry()
    {
        var steps = new List<SessionStep>();
        string path;
        using (var log = new SessionLog(_folder))
        {
            path = log.Path;
            var car = Begin(Kei, null);
            car.Stepped = c => { log.Step(c); steps.Add(SessionStep.Of(steps.Count + 1, log.Input, c)); };
            log.Uses("car", [("handling.txt", Rules), ("cars/kei.txt", KeiText)]);
            log.Uses("city", [("city.txt", "")]);
            log.Placed("test", default, 0);
            void Gas(double liters) { car.Tank = new(liters); log.Note(SessionLog.GasText(liters)); }
            void Go(float seconds) { log.Input = new(1, .02f); Drive(car, seconds, _ => log.Input); }
            Gas(.1 / 3);
            Go(12);
            Assert.True(car.Tank!.Dry && Kmh(car.Latest) < 60, "it should run dry on the way");
            Gas(20 / 3.0);
            Go(4);
        }
        var read = Session.Read(path);
        Assert.Equal(steps, read.Replay(_ => new Flat()));

        read.Events.RemoveAll(e => e.Kind == "gas");
        var never = Begin(Kei, null);
        Drive(never, 16, _ => new(1, .02f));
        Assert.Equal(never.Latest.Position, read.Replay(_ => new Flat()).Last().Position);
    }
}
