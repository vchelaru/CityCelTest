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

    /// <summary>The end of the wind's slider, stronger than where EF5 begins. For 10 seconds, on a car that stands and on one at full throttle, from all around.</summary>
    [Fact]
    public void The_strongest_wind_shoves_a_car_away_and_it_drives_on_afterwards()
    {
        foreach (var (name, values) in Cars)
            foreach (float gas in new[] { 0f, 1 })
                for (int k = 0; k < 8; k++)
                {
                    var car = On(values, new(100, 0), 0, k * MathF.PI / 4);
                    float low = 0, high = 0, fast = 0, last = 0, turns = 0;
                    void Go(float seconds, DriverInput input)
                    {
                        for (int i = 0; i < seconds * 120; i++)
                        {
                            var before = car.Latest;
                            car.Advance(input, Car.Step);
                            var now = car.Latest;
                            Assert.True(float.IsFinite(now.InWorld.X + now.InWorld.Y + now.Heading + now.Height + now.Pitch + now.Roll), $"{name}: {now}");
                            (low, high) = (Math.Min(low, now.Height), Math.Max(high, now.Height));
                            fast = Math.Max(fast, last = Vector2.Distance(now.InWorld, before.InWorld) * 120);
                            turns = Math.Max(turns, MathF.Abs(now.Heading - before.Heading) * 120);
                        }
                    }
                    Go(10, new(gas, 0));
                    float shoved = car.Latest.InWorld.X;
                    car.Wind = default;
                    Go(40, new(0, 0, true));
                    float left = last;
                    Go(5, new(1, 0));
                    output.WriteLine($"{name}, gas {gas}, heading {k * 45}: shoved {shoved:F0} m, at most {fast:F0} m/s and {turns:F1} rad/s, height {low:F2} to {high:F2} m; then {left:F2} m/s, and {car.Latest.Speed:F1} m/s with gas");
                    if (gas == 0 && k % 4 != 0) Assert.True(shoved > 20, $"{shoved} m");         // with the wind along it, the brakes of a heavy car hold it, and an engine may too
                    Assert.InRange(fast, 0, 100);
                    Assert.InRange(low, -.3f, 0);
                    Assert.InRange(high, 0, .3f);
                    Assert.InRange(left, 0, .1f);
                    Assert.InRange(car.Latest.Speed, 5, 100);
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
