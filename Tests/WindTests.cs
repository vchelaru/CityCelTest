using System.Numerics;
using CarPhysics;
using CityCelTest;
using Xunit;
using Xunit.Abstractions;

/// <summary>What the wind at the ground does to the car.</summary>
public sealed class WindTests(ITestOutputHelper output)
{
    static readonly Handling Rules = Handling.Parse(Recording.Read("handling.txt"));
    static readonly (string Name, CarValues Values)[] Cars = Array.ConvertAll(new[] { "kei", "offroad", "sports", "van" }, n => (n, CarValues.Parse(Recording.Read("cars", n + ".txt"))));
    static CarValues Named(string name) => Cars.First(c => c.Name == name).Values;
    const float Light = 3.6f, Storm = 25;

    /// <summary>Rises toward +x.</summary>
    sealed class Slope(float rise) : IWorld
    {
        public Vector2 PushOut(Vector2 c, float r) => default;
        public (float, Surface) GroundAt(Vector2 p) => (p.X * rise, Surface.Road);
        public GroundPoint GroundAt(Vector2 p, float below) => new(p.X * rise, Surface.Road, new(rise, 0));
    }

    static Car On(CarValues values, Vector2 wind, float rise = 0, float heading = 0)
    {
        var car = new Car(values, new Slope(rise), Rules) { Wind = wind };
        car.Place(default, heading);
        return car;
    }

    /// <summary>Its top speed in km/h, and the seconds to 99 km/h, or none: the small car takes forever for the last bit.</summary>
    static (float Top, float? Hundred) Runs(CarValues values, float wind)
    {
        var car = On(values, new(wind, 0));
        float? hundred = null;
        for (int i = 1; i <= 120 * 60; i++)
        {
            car.Advance(new(1, 0), Car.Step);
            if (hundred == null && car.Latest.Speed * 3.6f >= 99) hundred = i / 120f;
        }
        return (car.Latest.Speed * 3.6f, hundred);
    }

    [Theory]
    [InlineData("kei"), InlineData("offroad"), InlineData("sports"), InlineData("van")]
    public void Against_the_wind_a_car_is_slower_and_with_it_faster_the_more_it_blows(string name)
    {
        var runs = new[] { -Storm, -Light, 0, Light, Storm }.Select(w => (Wind: w, Is: Runs(Named(name), w))).ToArray();
        foreach (var (wind, (top, hundred)) in runs) output.WriteLine($"{name}, {wind} m/s from behind: {top:F1} km/h, 99 km/h after {hundred:F2} s");
        Assert.All(runs.Zip(runs.Skip(1)), p => Assert.True(p.First.Is.Top + .5f < p.Second.Is.Top));
        Assert.InRange(runs[1].Is.Top / runs[2].Is.Top, .88f, .995f);          // a light wind is felt, and no more
        Assert.InRange(runs[0].Is.Top / runs[2].Is.Top, .4f, .85f);            // and a storm stops nobody
        Assert.InRange(runs[4].Is.Top / runs[2].Is.Top, 1.02f, 1.45f);
    }

    /// <summary>Over 100 m at 100 km/h, or as fast as it gets, without a hand on the wheel: meters to the left, and degrees that it turned.</summary>
    static (float Aside, float Turned) Drifts(CarValues values, float wind)
    {
        var car = On(values, default);
        for (int i = 0; i < 120 * 60 && car.Latest.Speed * 3.6f < 99; i++) car.Advance(new(1, 0), Car.Step);
        car.Wind = new(0, wind);
        var from = car.Latest.InWorld;
        while (car.Latest.InWorld.X - from.X < 100) car.Advance(new(.8f, 0), Car.Step);
        return (car.Latest.InWorld.Y - from.Y, car.Latest.Heading * 180 / MathF.PI);
    }

    [Theory]
    [InlineData("kei"), InlineData("offroad"), InlineData("sports"), InlineData("van")]
    public void Wind_from_the_side_pushes_a_car_aside_a_little_and_hardly_turns_it(string name)
    {
        var (light, storm, other) = (Drifts(Named(name), Light), Drifts(Named(name), Storm), Drifts(Named(name), -Storm));
        output.WriteLine($"{name}: {light} at {Light} m/s, {storm} at {Storm} m/s");
        Assert.InRange(light.Aside, .03f, .3f);
        Assert.InRange(storm.Aside, light.Aside * 4, 2);
        Assert.InRange(storm.Turned, -1.5f, 1.5f);
        Assert.Equal(storm.Aside, -other.Aside, .05f);
    }

    /// <summary>In 20 seconds. rise: a level road, a hill in a town, and a steep one.</summary>
    [Theory]
    [InlineData(0), InlineData(.06f), InlineData(.25f)]
    public void A_car_that_stands_without_gas_stays_there_in_gusts(float rise)
    {
        foreach (var (name, values) in Cars)
            for (int k = 0; k < 8; k++)
            {
                var car = On(values, default, rise, k * MathF.PI / 4);
                void Stand(float seconds, Func<float, Vector2> wind)
                {
                    for (int i = 0; i < seconds * 120; i++) { car.Wind = wind(i / 120f); car.Advance(default, Car.Step); }
                }
                Stand(3, _ => default);
                var from = car.Latest.InWorld;
                Stand(20, t => new Vector2(-.8f, .6f) * (Storm * (.5f + .5f * MathF.Sin(t * 5))));
                float crept = Vector2.Distance(from, car.Latest.InWorld);
                output.WriteLine($"{name}, heading {k * 45}, slope {rise}: {crept * 1000:F1} mm, and turned {(car.Latest.Heading - k * MathF.PI / 4) * 180 / MathF.PI:F2} degrees");
                Assert.InRange(crept, 0, .005f);
            }
    }

    [Fact]
    public void A_recorded_drive_in_a_wind_that_changes_repeats_exactly()
    {
        var folder = Directory.CreateTempSubdirectory("wind").FullName;
        var steps = new List<SessionStep>();
        string path;
        using (var log = new SessionLog(folder))
        {
            path = log.Path;
            var car = On(Named("kei"), default);
            car.Stepped = c => { log.Step(c); steps.Add(SessionStep.Of(steps.Count + 1, log.Input, c)); };
            log.Uses("car", [("handling.txt", Recording.Read("handling.txt")), ("cars/kei.txt", Recording.Read("cars", "kei.txt"))]);
            log.Uses("city", [("city.txt", "")]);
            log.Placed("test", default, 0);
            log.Input = new(1, .1f);
            foreach (var wind in new Vector2[] { new(3.3f, 1.3f), new(-20.1f, 14.7f), default })
            {
                log.Blows(car.Wind = wind);
                for (int i = 0; i < 200; i++) car.Advance(log.Input, Car.Step);
            }
        }
        var read = Session.Read(path);
        Directory.Delete(folder, true);
        Assert.Equal(steps, read.Replay(_ => new Slope(0)));
        read.Events.RemoveAll(e => e.Kind == "wind");
        Assert.NotEqual(steps, read.Replay(_ => new Slope(0)));
    }
}
