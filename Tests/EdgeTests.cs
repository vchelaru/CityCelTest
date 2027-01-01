using System.Numerics;
using CarPhysics;
using CityCelTest;
using CityGen;
using Xunit;
using Xunit.Abstractions;

/// <summary>
/// Rules that hold in every drive, however it hits a ramp, an edge or a wall: nothing jumps from one step to the next, no speed or height
/// comes from nowhere, and the car can always drive on.
/// </summary>
public partial class EdgeTests(ITestOutputHelper output)
{
    static readonly CarValues Kei = CarValues.Parse(Recording.Read("cars", "kei.txt"));
    static readonly Handling Rules = Handling.Parse(Recording.Read("handling.txt"));
    static readonly Playground Place = new(Vector2.Zero);
    static readonly World Ground = new(Place.AddTo(new Region { Plan = new RegionPlan(), Land = new Layout { Bounds = default } }), Place);
    const float Step = (float)Car.Step, Gravity = 9.81f;

    static Car On(IWorld world, float x, float y, float heading, float height = 0)
    {
        var car = new Car(Kei, world, Rules);
        car.Place(new(x, y), heading, height);
        return car;
    }

    static float Between(float a, float b) => MathF.Abs(MathF.IEEERemainder(a - b, MathF.Tau));

    /// <summary>Stands on its wheels and gets somewhere, back or ahead, within some seconds.</summary>
    static bool DrivesOn(Car car)
    {
        float way = 0;
        for (int i = 0; i < 120 * 16; i++)
        {
            var from = car.Latest.Position;
            car.Advance(new(i / 240 % 2 == 0 ? 1 : -1, .3f), Car.Step);
            var s = car.Latest;
            way = Math.Max(MathF.Abs(s.Pitch), MathF.Abs(s.Roll)) < .5f ? way + Vector2.Distance(from, s.Position) : 0;
            if (way > 4) return true;
        }
        return false;
    }

    /// <summary>Drives and keeps the worst break of each rule. Zero and less: it holds.</summary>
    sealed class Watch(Car car)
    {
        const int Window = 30;
        CarState _before = car.Latest, _last = car.Latest;
        readonly Queue<(float Energy, float Way)> _past = new();
        float _way;
        readonly float[] _stopped = new float[6];
        int _step;
        public readonly Dictionary<string, (float Over, string Where)> Worst = new();

        public void Advance(DriverInput input)
        {
            car.Advance(input, Car.Step);
            CarState a = _before, b = _last, s = car.Latest;
            (_before, _last) = (_last, s);
            if (Between(s.Heading, b.Heading) > 2) (a, b) = (a.TurnedOver(), b.TurnedOver());       // over its nose or tail: the same pose in other angles
            float moved = Vector2.Distance(s.Position, b.Position), moving = Vector2.Distance(b.Position, a.Position);
            // a wall may stop the car, and turn it with the speed that it stops. It eases out what got inside at 1 m/s. The ground that stops a fall rubs with a quarter of it,
            // also a few steps later: a car that comes down on its nose is stopped there first, and rubs when the rest of it arrives
            _stopped[_step++ % _stopped.Length] = MathF.Abs(s.Height - 2 * b.Height + a.Height);
            Rule("position", moved - moving - .015f - .25f * _stopped.Max());
            Rule("heading", Between(s.Heading, b.Heading) - Between(b.Heading, a.Heading) - .02f - .6f * moving);
            Rule("height", MathF.Abs(s.Height - b.Height) - MathF.Abs(b.Height - a.Height) - .035f);
            Rule("tilt", Math.Max(Between(s.Pitch, b.Pitch), Between(s.Roll, b.Roll)) - .08f);

            // the engine adds at most its pull along the way
            float up = (s.Height - b.Height) / Step, energy = Gravity * s.Height + (moved * moved / (Step * Step) + up * up) / 2;
            _way += moved;
            _past.Enqueue((energy, _way));
            if (_past.Count > Window)
            {
                var (was, way) = _past.Dequeue();
                Rule("energy", energy - was - Kei.Acceleration * (_way - way) - 9);
            }

            void Rule(string name, float over)
            {
                if (!Worst.TryGetValue(name, out var w) || over > w.Over)
                    Worst[name] = (over, $"at {s.Position}, height {s.Height:0.00}, pitch {s.Pitch:0.00}, roll {s.Roll:0.00}, {moving / Step:0.0} m/s");
            }
        }
    }

    [Theory]
    [InlineData(-60, 60, -50, 45)]
    [InlineData(-60, 160, -240, -100)]   // the south field
    public void Nothing_jumps_and_nothing_comes_from_nowhere(int x0, int x1, int y0, int y1)
    {
        var dice = new Random(7);
        var worst = new Dictionary<string, (float Over, string Where)>();
        var stuck = new List<string>();
        int drives = 0;
        for (int run = 0; run < 130; run++)
        {
            // toward a place among the ramps, from 18 m away. The first one is the drive that was thrown sideways out of a ramp
            float a = run == 0 && y1 > 0 ? 69 * MathF.PI / 180 : dice.NextSingle() * MathF.Tau;
            var at = run == 0 && y1 > 0 ? new(34, -14) : new Vector2(dice.Next(x0, x1), dice.Next(y0, y1)) - 18 * new Vector2(MathF.Cos(a), MathF.Sin(a));
            if (Ground.GroundAt(at, 100).Height > .01f || Ground.PushOut(at, 2.2f, 0) != Vector2.Zero) continue;
            drives++;
            var car = On(Ground, at.X, at.Y, a);
            var watch = new Watch(car);
            float gas = run == 0 ? 1 : .4f + .6f * dice.NextSingle(), steer = 0;
            for (int i = 0; i < 120 * 9; i++)
            {
                if (run > 0 && i % 100 == 99) steer = dice.NextSingle() < .4f ? dice.NextSingle() * 2 - 1 : 0;
                watch.Advance(new(gas, steer));
            }
            foreach (var (rule, w) in watch.Worst)
                if (!worst.TryGetValue(rule, out var most) || w.Over > most.Over) worst[rule] = (w.Over, $"drive {run}, {w.Where}");

            if (!DrivesOn(car)) stuck.Add($"drive {run}: {car.Latest.Position}");
        }
        output.WriteLine($"{drives} drives. How close to its limit each rule came:");
        foreach (var (rule, w) in worst) output.WriteLine($"{rule}: {w.Over:0.000}, {w.Where}");
        Assert.True(drives > 75);
        Assert.All(worst, w => Assert.True(w.Value.Over <= 0, $"{w.Key}: {w.Value.Over:0.000} too much, {w.Value.Where}"));
        Assert.Empty(stuck);
    }

    /// <summary>
    /// An hour and more of driving at random among the ramps, looked at as "citycli session" does: no speed or height that neither the engine nor a slope gives.
    /// In one of them the car got into the jump from the side, and was pushed up it at 3 g. With SWEEP set, many more.
    /// </summary>
    [Theory]
    [InlineData(-85, 85)]
    [InlineData(-245, -85)]              // the south field
    public void Random_drives_gain_no_energy(int fromY, int toY)
    {
        var events = new[] { new Session.Event(1, "car", new() { ("handling.txt", Recording.Read("handling.txt")), ("cars/kei.txt", Recording.Read("cars", "kei.txt")) }) };
        var gains = Enumerable.Range(0, Environment.GetEnvironmentVariable("SWEEP") is { Length: > 0 } ? 1500 : 200).AsParallel().SelectMany(seed =>
        {
            var dice = new Random(seed);
            Vector2 at;
            do at = new(dice.Next(-65, 150), dice.Next(fromY, toY));
            while (Ground.GroundAt(at, 100).Height > .01f || Ground.PushOut(at, 2.2f, 0) != Vector2.Zero);
            var car = On(Ground, at.X, at.Y, dice.NextSingle() * MathF.Tau);
            var steps = new List<SessionStep>();
            var input = new DriverInput(1, 0);
            for (int i = 0; i < 120 * 15; i++)
            {
                if (i % 100 == 0) input = new(dice.NextSingle() < .8f ? 1 : -1, dice.NextSingle() < .4f ? dice.NextSingle() * 2 - 1 : 0);
                car.Advance(input, Car.Step);
                steps.Add(SessionStep.Of(i + 1, input, car));
            }
            return SessionMoments.Find(steps, events).SelectMany(m => m).Where(f => f.Text.StartsWith("energy") || f.Text.StartsWith("speed"))
                .Select(f => $"drive {seed}, step {f.Step.Number}, at {f.Step.Position}, height {f.Step.Height:0.00}, pitch {f.Step.Pitch:0.00}, roll {f.Step.Roll:0.00}: {f.Text}");
        }).ToList();
        output.WriteLine(string.Join("\n", gains));
        Assert.Empty(gains);
    }

    /// <summary>10 m down from the high platform: the tail comes down at 11 m/s. The car squashes, bounces a little and settles.</summary>
    [Theory]
    [InlineData(15)]
    [InlineData(30)]
    public void A_hard_landing_does_not_throw_the_car_up_again(float speed)
    {
        var car = On(Ground, -72, -168, 0);
        int down = -1;
        float bounce = 0;
        for (int i = 0; i < 120 * 30 && (down < 0 || i < down + 240); i++)
        {
            car.Advance(new(Math.Clamp((speed - car.Latest.Speed) * 2, -1, 1), 0), Car.Step);
            if (down < 0 && car.Latest.Position.X > 0 && car.Latest.Height < .1f) down = i;
            if (down >= 0) bounce = Math.Max(bounce, car.Latest.Height);
        }
        output.WriteLine($"{bounce:0.00} m up again");
        Assert.True(down > 0);
        Assert.InRange(bounce, 0, 1.1f);
        Assert.InRange(car.Latest.Height, -.1f, .1f);
    }

    /// <summary>The shapes of the south field and the north edge, each from its own run-up, slowly and up to all it has. Same rules, and at the end the car drives on. top: how high it gets at least, at one of the speeds.</summary>
    [Theory]
    [InlineData("washboard, bumps and rollers", -70, -108, 0, .6f)]
    [InlineData("left wheels on a ramp", -70, -125, 0, 2)]
    [InlineData("right wheels on a ramp", -30, -125, 0, 2)]
    [InlineData("crest and twisted ramp", 5, -125, 0, 2)]
    [InlineData("twisted ramp", 78, -125, 0, 1.3f)]
    [InlineData("big jump", -70, -145, 0, 6)]
    [InlineData("big jump, backward", 180, -145, 180, 3.9f)]
    [InlineData("high platform", -72, -168, 0, 10)]
    [InlineData("steep climb", 18, -168, 0, 6)]
    [InlineData("half-pipe", -72, -203, 0, 0)]
    [InlineData("half-pipe, across it", -66, -209, 25, 3.7f)]
    [InlineData("steep bank", 20, -237, 0, 2.9f)]
    [InlineData("stairs", -60, 62, 0, .9f)]
    [InlineData("stairs, backward", 50, 62, 180, .9f)]
    [InlineData("beam", -70, 80, 0, 1.2f)]
    [InlineData("wall", 40, 82, 0, 4.4f)]
    public void The_car_gets_over_every_shape_at_any_speed(string name, float x, float y, float degrees, float top)
    {
        var bad = new List<string>();
        float highest = 0;
        foreach (float speed in new[] { 4f, 9, 15, 30 })
        {
            var car = On(Ground, x, y, degrees * MathF.PI / 180);
            var watch = new Watch(car);
            float high = 0, tilt = 0, fast = 0;
            for (int i = 0; i < 120 * 270 / Math.Min(speed, 15); i++)
            {
                var s = car.Latest;
                bool banked = name == "steep bank" && s.Position.X > 130;
                watch.Advance(new(Math.Clamp((speed - s.Speed) * 2, -1, 1), banked && MathF.Abs(s.Heading) < 3.1f ? .45f : 0));
                (high, tilt, fast) = (Math.Max(high, s.Height), Math.Max(tilt, Math.Max(MathF.Abs(s.Pitch), MathF.Abs(s.Roll))), Math.Max(fast, s.Speed));
            }
            var end = car.Latest;
            highest = Math.Max(highest, high);
            output.WriteLine($"{speed} m/s: up to {high:0.0} m, tilt {tilt:0.00}, {fast:0.0} m/s; ends at {end.Position}, height {end.Height:0.00}. " + string.Join(", ", watch.Worst.Select(w => $"{w.Key} {w.Value.Over:0.000}")));
            bad.AddRange(watch.Worst.Where(w => w.Value.Over > 0).Select(w => $"{speed} m/s, {w.Key}: {w.Value.Over:0.000} too much, {w.Value.Where}"));
            if (!DrivesOn(car)) bad.Add($"{speed} m/s: stuck at {car.Latest}");
        }
        Assert.True(bad.Count == 0, string.Join("\n", bad));
        Assert.True(highest >= top, $"only {highest:0.00} m up");
    }

    /// <summary>Creeping over the side of a climb, 3 m up, at any angle: it tips and falls off, and no wheel holds it up there.</summary>
    [Fact]
    public void It_falls_off_an_edge_and_does_not_hang_there()
    {
        var hangs = new List<string>();
        for (int degrees = 10; degrees < 180; degrees += 5)
            foreach (float gas in new[] { .15f, .4f })
            {
                var car = On(Ground, -1, 38, degrees * MathF.PI / 180, 3);
                Assert.True(car.Latest.Height > 2.5f);
                for (int i = 0; i < 120 * 9; i++) car.Advance(new(car.Latest.Speed < 3 ? gas : 0, 0), Car.Step);
                if (car.Latest.Height > .2f && Ground.GroundAt(car.Latest.Position, 100).Height < .1f || !DrivesOn(car)) hangs.Add($"{degrees} degrees, gas {gas}: {car.Latest.Position}, height {car.Latest.Height:0.00}");
            }
        Assert.True(hangs.Count == 0, string.Join("\n", hangs));
    }

    /// <summary>A car whose wheels and bumpers are suddenly deep in the ground is lifted out, and not shot into the air.</summary>
    [Theory]
    [InlineData(.2f)]
    [InlineData(.28f)]
    public void Ground_lifts_out_a_car_that_is_inside_it(float deep)
    {
        var world = new Rising();
        var car = On(world, 0, 0, 0);
        for (int i = 0; i < 60; i++) car.Advance(default, Car.Step);
        world.Height = deep;
        float most = 0;
        for (int i = 0; i < 240; i++)
        {
            car.Advance(default, Car.Step);
            most = Math.Max(most, car.Latest.Height - deep);
        }
        output.WriteLine($"{most:0.00} m above it");
        Assert.InRange(most, -.01f, 1.5f);
        Assert.Equal(deep, car.Latest.Height, .02f);
    }

    /// <summary>Level ground that can be somewhere else in the next step.</summary>
    sealed class Rising : IWorld
    {
        public float Height;
        public Vector2 PushOut(Vector2 c, float r) => Vector2.Zero;
        public (float, Surface) GroundAt(Vector2 p) => (Height, Surface.Road);
    }

    /// <summary>A block to the left of y = 0, that pushes whatever is in it out to the right, however deep.</summary>
    sealed class Block : IWorld
    {
        public (float, Surface) GroundAt(Vector2 p) => (0, Surface.Road);
        public Vector2 PushOut(Vector2 c, float r) => c.Y > -r ? new(0, -r - c.Y) : Vector2.Zero;
    }

    [Fact]
    public void An_obstacle_eases_out_a_car_that_is_inside_it()
    {
        var car = On(new Block(), 0, 1, .3f);
        float last = 1;
        for (int i = 0; i < 120 * 4; i++)
        {
            car.Advance(default, Car.Step);
            Assert.InRange(last - car.Latest.Position.Y, -.001f, 1.05f * Step);
            last = car.Latest.Position.Y;
        }
        Assert.True(last < -Kei.Width / 2 + .01f, $"still inside at {last}");
    }

    [Theory]
    [InlineData(4)]
    [InlineData(12)]
    [InlineData(25)]
    public void A_wall_stops_a_car_at_any_speed(float speed)
    {
        // from below, straight at it and at an angle
        foreach (float heading in new[] { 90, 60, 20 })
        {
            float a = heading * MathF.PI / 180;
            var car = On(new Block(), 0, -300 * MathF.Sin(a), a);
            for (int i = 0; i < 120 * 60 && car.Latest.Position.Y < -2.5f; i++) car.Advance(new(Math.Clamp((speed - car.Latest.Speed) * 2, -1, 1), 0), Car.Step);
            Assert.True(car.Latest.Speed > speed * .9f, $"only {car.Latest.Speed} m/s");
            float most = -9;
            for (int i = 0; i < 240; i++)
            {
                car.Advance(new(1, 0), Car.Step);
                most = Math.Max(most, car.Latest.Position.Y);
            }
            Assert.True(most < -Kei.Width / 2 + .02f, $"{heading} degrees: {most + Kei.Width / 2:0.000} m into the wall");
        }
    }

    // ------------------------------------------------------------ landings
    /// <summary>Level ground up to x = 60, and as much lower beyond it. It falls away ahead of the car, turned by an angle.</summary>
    sealed class Ledge(float high, float turned = 0, Func<float, float, float>? shape = null) : IWorld
    {
        public Vector2 PushOut(Vector2 c, float r) => Vector2.Zero;
        public (float, Surface) GroundAt(Vector2 p)
        {
            var (s, c) = MathF.SinCos(turned);
            float x = p.X * c + p.Y * s, y = p.Y * c - p.X * s;
            return (shape?.Invoke(x, y) ?? (x < 60 ? high : 0), Surface.Road);
        }
        public GroundPoint GroundAt(Vector2 p, float below)
        {
            const float e = .01f;
            float H(float x, float y) => GroundAt(p + new Vector2(x, y)).Item1;
            return new(H(0, 0), Surface.Road, shape == null ? default : new((H(e, 0) - H(-e, 0)) / (2 * e), (H(0, e) - H(0, -e)) / (2 * e)));
        }
    }

    [Theory]
    [InlineData(.5f, 8)]
    [InlineData(1, 12)]
    [InlineData(2, 15)]
    [InlineData(3, 15)]
    public void A_drop_ends_on_the_wheels_without_a_big_bounce(float high, float speed)
    {
        var car = On(new Ledge(high), 0, 0, 0, high);
        float lowest = 9, bounce = 0;
        bool down = false;
        for (int i = 0; i < 120 * 14; i++)
        {
            car.Advance(new(car.Latest.Position.X < 58 && car.Latest.Speed < speed ? 1 : 0, 0), Car.Step);
            var s = car.Latest;
            if (s.Position.X < 62) continue;
            down |= car.Contacts.ToArray().Any(c => c.Touches);
            if (!down) continue;
            foreach (float x in new[] { -1.5f, 0, 1.5f }) lowest = Math.Min(lowest, s.Height + Kei.Clearance * MathF.Cos(s.Pitch) - x * MathF.Sin(s.Pitch));
            if (s.Pitch < .05f) bounce = Math.Max(bounce, s.Height);
            Assert.True(MathF.Abs(s.Pitch) < .75f && MathF.Abs(s.Roll) < .05f, $"{s}");
        }
        output.WriteLine($"lowest part {lowest:0.000} m, bounced {bounce:0.00} m");
        Assert.True(down);
        Assert.True(lowest > -.15f, $"{lowest:0.000} m into the ground");
        Assert.InRange(bounce, -.05f, .35f * high);
        Assert.Equal(0, car.Latest.Height, .02f);
        Assert.Equal(0, car.Latest.Pitch, .02f);
    }

    // ------------------------------------------------------------ the same from every side
    /// <summary>A ramp under the left wheels only, that ends in the air.</summary>
    static float Half(float x, float y) => x is > 40 and < 45 && y > 0 ? (x - 40) * .2f : 0;

    static List<CarState> OverHalf(bool mirrored, float turned)
    {
        var car = On(new Ledge(0, turned, (x, y) => Half(x, mirrored ? -y : y)), 0, 0, turned);
        var states = new List<CarState>();
        for (int i = 0; i < 120 * 7; i++)
        {
            float t = i / 120f, steer = t is > 5.5f and < 6 ? .5f : 0;
            car.Advance(new(car.Latest.Speed < 11 ? .8f : 0, mirrored ? -steer : steer), Car.Step);
            states.Add(car.Latest);
        }
        Assert.True(states.Max(s => MathF.Abs(s.Roll)) > .3f);
        return states;
    }

    [Fact]
    public void Left_and_right_are_the_same()
    {
        List<CarState> a = OverHalf(false, 0), b = OverHalf(true, 0);
        for (int i = 0; i < a.Count; i++)
        {
            Assert.Equal(a[i].Position.X, b[i].Position.X, .02f);
            Assert.Equal(a[i].Position.Y, -b[i].Position.Y, .02f);
            Assert.Equal(a[i].Heading, -b[i].Heading, .01f);
            Assert.Equal(a[i].Roll, -b[i].Roll, .01f);
            Assert.Equal(a[i].Pitch, b[i].Pitch, .01f);
        }
    }

    [Theory]
    [InlineData(90)]
    [InlineData(-130)]
    public void Every_direction_is_the_same(float degrees)
    {
        float turned = degrees * MathF.PI / 180;
        List<CarState> a = OverHalf(false, 0), b = OverHalf(false, turned);
        for (int i = 0; i < a.Count; i++)
        {
            var (s, c) = MathF.SinCos(turned);
            Assert.Equal(a[i].Position.X, b[i].Position.X * c + b[i].Position.Y * s, .05f);
            Assert.Equal(a[i].Heading, b[i].Heading - turned, .02f);
            Assert.Equal(a[i].Height, b[i].Height, .02f);
            Assert.Equal(a[i].Roll, b[i].Roll, .02f);
        }
    }
}
