using System.Numerics;
using CarPhysics;
using PlanePhysics;
using Xunit;
using Xunit.Abstractions;

/// <summary>How the plane flies for a player who only says where to, and when it sees a crash coming. Over made-up ground.</summary>
public class EasyPilotTests(ITestOutputHelper output)
{
    const float Degrees = MathF.PI / 180, Second = 1 / (float)Airplane.Step;

    /// <summary>Ground with a slope, and one house on it.</summary>
    sealed class Ground(Surface surface = Surface.Road, Vector2 slope = default, (Vector2 From, Vector2 To, float Top)? house = null) : IWorld
    {
        public (float, Surface) GroundAt(Vector2 p) => (Vector2.Dot(p, slope), surface);
        public GroundPoint GroundAt(Vector2 p, float below) => new(Vector2.Dot(p, slope), surface, slope);
        public Vector2 PushOut(Vector2 c, float r) => PushOut(c, r, 0);
        public Vector2 PushOut(Vector2 c, float r, float height)
        {
            if (house is not var (from, to, top) || height > top) return default;
            var d = c - Vector2.Clamp(c, from, to);
            return d == Vector2.Zero ? new(from.X - r - c.X, 0) : d.Length() < r ? d / d.Length() * (r - d.Length()) : default;
        }
    }

    sealed class Flight(Airplane plane, IWorld world)
    {
        public EasyPilot Pilot;
        public readonly PlaneAhead Ahead = new(plane.Values);
        public Airplane Plane => plane;
        /// <summary>The time of the first warning, and of the first hard hit.</summary>
        public float? Warned, Hit;
        public float Time, Stalled, Loads;

        /// <summary>Flies until it hits something, the time is over or it is so.</summary>
        public bool Go(float seconds, Func<Airplane, Stick> stick, Func<Airplane, bool>? until = null)
        {
            for (int i = 0; i < seconds * Second && Hit == null; i++)
            {
                if (until?.Invoke(plane) == true) return true;
                var does = stick(plane);
                var near = world.From(plane.Latest.Origin);
                if (i % 4 == 0 && Warned == null && Ahead.Hits(plane, Pilot, does, near, Foresight) != null) Warned = Time;
                plane.Advance(Pilot.Fly(plane, does, plane.Below, (float)Airplane.Step), Airplane.Step);
                Time += (float)Airplane.Step;
                if (plane.Air.Speed > 20) Stalled = Math.Max(Stalled, plane.Air.Stalled);
                near = world.From(plane.Latest.Origin);
                float sinks = Math.Max(plane.Wheels[0].Sinks, Math.Max(plane.Wheels[1].Sinks, plane.Wheels[2].Sinks));
                if (Ahead.Hit(plane.Latest, near, out var aside) > PlaneAhead.Hard || sinks > PlaneAhead.Hard) Hit = Time;
                plane.Aside(aside);
            }
            return until == null;
        }
    }
    const float Foresight = .7f;

    static Flight Standing(IWorld world)
    {
        var plane = new Airplane(PlaneValues.Cessna172, world);
        plane.Place(Vector2.Zero, 0);
        return new(plane, world);
    }

    static Flight Flying(IWorld world, float height, float speed = 50, Vector2 at = default)
    {
        var plane = new Airplane(PlaneValues.Cessna172, world);
        var level = plane.Level(speed, height);
        plane.Place(level, at, height, 0);
        return new(plane, world) { Pilot = EasyPilot.Flying(level.Throttle) };
    }

    static bool Rolls(Airplane p) => p.Wheels[1].Load + p.Wheels[2].Load > 0;
    static float Climbs(Airplane p) => MathF.Asin(p.Latest.Velocity.Z / Math.Max(p.Latest.Velocity.Length(), 1)) / Degrees;

    [Fact]
    public void Without_the_stick_it_holds_its_height()
    {
        foreach (float speed in new[] { 40f, 50, 62 })
        {
            var f = Flying(new Ground(), 150, speed);
            f.Go(10, _ => new(0, 1, 0, 0));
            f.Go(4, _ => new(.6f, 0, 0, 0));
            f.Go(4, _ => default);
            float height = f.Plane.Latest.Height;
            (float low, float high) = (height, height);
            f.Go(40, p => { (low, high) = (Math.Min(low, p.Latest.Height), Math.Max(high, p.Latest.Height)); return default; });
            output.WriteLine($"{speed}: {height:F1}, {low:F1} to {high:F1}, {f.Plane.Air.Speed:F1} m/s, bank {f.Plane.Latest.BankLeft / Degrees:F1}");
            Assert.InRange(high - low, 0, 4);
            Assert.InRange(f.Plane.Latest.BankLeft / Degrees, -1, 1);
        }
    }

    /// <summary>However fast it rolls, a turn doesn't tip it onto a wing.</summary>
    [Theory, InlineData(.3f), InlineData(1)]
    public void A_turn_on_the_ground_never_tips_it(float gas)
    {
        var f = Standing(new Ground());
        float most = 0;
        f.Go(30, _ => new(-1, 1, gas, 0), p => { most = Math.Max(most, MathF.Abs(p.Latest.BankLeft)); return p.Latest.Height > 4; });
        output.WriteLine($"{most / Degrees:F1} degrees, {f.Plane.Latest.Velocity.Length():F1} m/s, turned {f.Plane.Latest.Heading / Degrees:F0}");
        Assert.InRange(most / Degrees, 0, 9);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 0)]
    [InlineData(1, 1)]
    [InlineData(0, 1)]
    public void The_stick_held_back_never_stalls_it_nor_climbs_steeply(float power, float turn)
    {
        var f = Flying(new Ground(), 300);
        (float steep, float slow) = (0, 99);
        f.Go(60, p => { (steep, slow) = (Math.Max(steep, Climbs(p)), Math.Min(slow, p.Air.Speed)); return new(1, turn, power, 1 - power); });
        output.WriteLine($"steepest {steep:F1}, slowest {slow:F1}, stalled {f.Stalled:F3}, bank {f.Plane.Latest.BankLeft / Degrees:F0}, height {f.Plane.Latest.Height:F0}, {Climbs(f.Plane):F1}");
        Assert.Null(f.Hit);
        Assert.InRange(steep, 3, 14);
        Assert.InRange(f.Stalled, 0, .1f);
        if (power == 1) Assert.True(f.Plane.Latest.Height > 320);
    }

    /// <summary>A flight by the keys, which hold.</summary>
    static bool Keys(Flight f, ref PlaneKeys keys, float seconds, Func<Airplane, bool>? until = null)
    {
        var k = keys;
        bool done = f.Go(seconds, p => k.Next(p.Rolls, p.Latest.Velocity.Length(), f.Pilot.Lever, (float)Airplane.Step), until);
        keys = k;
        return done;
    }

    /// <summary>A wing that came down into the crown of a tree is moved out of it over some steps, and the picture doesn't jump.</summary>
    [Fact]
    public void It_is_moved_aside_gradually()
    {
        var f = Flying(new Ground(), 50);
        var at = f.Plane.Latest.Position;
        f.Plane.Aside(new(0, .8f));
        Assert.Equal(Airplane.AsideAtMost, Vector2.Distance(at, f.Plane.Latest.Position), .001f);
        at = f.Plane.Latest.Position;
        f.Plane.Aside(new(0, .01f));
        Assert.Equal(.01f, Vector2.Distance(at, f.Plane.Latest.Position), .001f);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]                                                                     // pulled since it stood: it takes off and doesn't brake
    public void Full_power_takes_it_off(float nose)
    {
        var f = Standing(new Ground(Surface.Grass));
        var keys = new PlaneKeys { Nose = nose };
        keys.More();
        Assert.True(Keys(f, ref keys, 30, p => p.Latest.Height > 12));
        output.WriteLine($"{f.Time:F1} s, {f.Plane.Latest.Position.X:F0} m");
        Assert.InRange(f.Plane.Latest.Position.X, 100, 400);
        Assert.Null(f.Hit);
    }

    [Theory]
    [InlineData(EngineStep.Off, 0)]
    [InlineData(EngineStep.Off, 1)]
    [InlineData(EngineStep.Off, -1)]
    [InlineData(EngineStep.Low, 0)]
    [InlineData(EngineStep.Low, 1)]
    [InlineData(EngineStep.Low, -1)]
    public void With_less_power_it_sinks_without_a_stall(EngineStep engine, float nose)
    {
        var f = Flying(new Ground(Surface.Grass), 200, 60);
        var keys = new PlaneKeys { Engine = engine, Nose = nose };
        float slow = 99, sinks = 0;
        int n = 0;
        Assert.True(Keys(f, ref keys, 400, p => { if (p.Air.Speed > 0) slow = Math.Min(slow, p.Air.Speed); if (f.Time > 30 && p.Latest.Height > 20) (sinks, n) = (sinks - p.Latest.Velocity.Z, n + 1); return Rolls(p); }), $"{f.Plane.Latest.Height}");
        output.WriteLine($"{engine} {nose}: down after {f.Time:F0} s, sinks {sinks / Math.Max(n, 1):F1} m/s, slowest {slow:F1}, stalled {f.Stalled:F2}");
        Assert.InRange(slow, 24, 60);
        Assert.InRange(f.Stalled, 0, .1f);
        Assert.Null(f.Hit);
    }

    /// <summary>Down at full power with the nose pushed, or gliding, and then the key for less power is pressed and held.</summary>
    [Theory]
    [InlineData(EngineStep.Full)]
    [InlineData(EngineStep.Low)]
    [InlineData(EngineStep.Off)]
    public void After_a_landing_the_key_for_less_power_brings_it_to_a_stand(EngineStep engine)
    {
        var f = Flying(new Ground(Surface.Grass), 25, 40);
        var keys = new PlaneKeys { Engine = engine, Nose = -1 };
        Assert.True(Keys(f, ref keys, 60, Rolls));
        var (at, time, fast) = (f.Plane.Latest.Position.X, f.Time, f.Plane.Latest.Velocity.Length());
        (keys.Nose, keys.Brakes) = (0, true);
        keys.Less(f.Pilot.Lever);
        Assert.Equal(engine == EngineStep.Full ? EngineStep.Low : EngineStep.Off, keys.Engine);
        bool stood = Keys(f, ref keys, 40, p => p.Latest.Velocity.Length() < .1f);
        Assert.True(stood, $"{engine}: {f.Plane.Latest} hit {f.Hit} rolls {Rolls(f.Plane)}, landed with {fast} after {time}");
        output.WriteLine($"{engine}: from {fast:F0} m/s in {f.Plane.Latest.Position.X - at:F0} m and {f.Time - time:F1} s");
        Assert.InRange(f.Time - time, 2, 15);
        float stands = f.Plane.Latest.Position.X;
        Keys(f, ref keys, 10);
        Assert.InRange(f.Plane.Latest.Position.X - stands, -.3f, .3f);                  // while it is held
        keys.LetGo();
        Keys(f, ref keys, 6);
        Assert.Equal(engine == EngineStep.Full, f.Plane.Latest.Velocity.X > 3);           // low taxis on
        Assert.Null(f.Hit);
    }

    [Theory]
    [InlineData(0, Surface.Road)]
    [InlineData(0, Surface.Grass)]
    [InlineData(.1f, Surface.Grass)]
    [InlineData(-.1f, Surface.Grass)]
    [InlineData(-.2f, Surface.Road)]
    public void Low_power_taxis_and_never_takes_off(float slope, Surface surface)
    {
        var f = Standing(new Ground(surface, new(slope, 0)));
        var keys = new PlaneKeys { Engine = EngineStep.Low };
        Keys(f, ref keys, 8);
        float slow = 99, fast = 0;
        Keys(f, ref keys, 30, p => { float v = p.Latest.Velocity.Length(); (slow, fast) = (Math.Min(slow, v), Math.Max(fast, v)); return false; });
        output.WriteLine($"slope {slope}, {surface}: {slow:F1} to {fast:F1} m/s");
        Assert.InRange(slow, 1.5f, 8);
        Assert.InRange(fast, 1.5f, 9);
        // a turn, and S stops it
        if (slope == 0)
        {
            float heading = f.Plane.Latest.Heading, tips = 0;
            keys.Turn = 1;
            Keys(f, ref keys, 4, p => { tips = Math.Max(tips, MathF.Abs(p.Latest.BankLeft)); return false; });
            Assert.True(MathF.Abs(MathF.IEEERemainder(f.Plane.Latest.Heading - heading, MathF.Tau)) > .5f && tips < .15f, $"{f.Plane.Latest.Heading} {tips}");
            (keys.Turn, keys.Nose) = (0, 1);
            Assert.True(Keys(f, ref keys, 6, p => p.Latest.Velocity.Length() < .3f));
        }
        Assert.Null(f.Hit);
    }

    [Fact]
    public void One_press_is_full_power_and_the_other_key_goes_down_step_by_step()
    {
        var keys = new PlaneKeys();
        keys.Less(0);
        Assert.Equal(EngineStep.Off, keys.Engine);
        keys.More();
        Assert.Equal(EngineStep.Full, keys.Engine);
        Assert.Equal(new Stick(0, 0, 1, 0), keys.Next(false, 50, 1, .01f));
        keys.Nose = 1;
        Assert.Equal(new Stick(1, 0, 1, 0), keys.Next(true, 10, 1, .01f));                  // in the take-off run
        keys.Less(1);
        Assert.Equal(EngineStep.Low, keys.Engine);
        for (int i = 0; i < 250; i++) keys.Next(false, 40, 1, .01f);                       // a skip after a landing is over
        Assert.Equal(1, keys.Next(false, 40, 1, .01f).Climb);
        Assert.InRange(keys.Next(true, 30, .3f, .01f).Slow, 0, .02f);                       // the same key at the touchdown: gradually
        for (int i = 0; i < 100; i++) keys.Next(true, 30, 0, .01f);
        Assert.Equal(new Stick(0, 0, 0, 1), keys.Next(true, 30, 0, .01f));
        keys.LetGo();
        keys.Less(.3f);
        Assert.Equal(new Stick(0, 0, 0, 1), keys.Next(false, 40, .3f, .01f));
        keys.Pad = new(0, 0, .3f, 0);                                                    // the trigger takes it over
        Assert.Equal(new Stick(0, 0, .3f, 0), keys.Next(false, 40, .3f, .01f));
        keys.LetGo();
        Assert.Equal(default, keys.Next(false, 40, .3f, .01f));

        var f = Standing(new Ground());
        keys = new() { Nose = 1 };
        Keys(f, ref keys, 5);
        Assert.True(f.Plane.Latest.Velocity.X < -.5f, $"{f.Plane.Latest.Velocity}");            // it rolls back
    }

    /// <summary>A little steeper than the real plane with the gas and the stick held, and no faster in level flight. See PLANE.md.</summary>
    [Fact]
    public void Full_gas_climbs_well()
    {
        var f = Flying(new Ground(), 250, 60);
        f.Go(30, _ => new(0, 0, 1, 0));
        float level = f.Plane.Air.Speed, from = f.Plane.Latest.Height;
        f.Go(10, _ => new(1, 0, 1, 0));
        float soon = (f.Plane.Latest.Height - from) / 10;
        f.Go(60, _ => new(1, 0, 1, 0));                                 // until what it had more of speed is used up
        float slope = Climbs(f.Plane), rises = f.Plane.Latest.Velocity.Z, speed = f.Plane.Air.Speed;
        var up = Standing(new Ground(Surface.Grass));
        up.Go(200, _ => new(1, 0, 1, 0), p => p.Latest.Height > 300);
        output.WriteLine($"level {level:F1} m/s, {soon:F1} m/s in the first 10 s, then {slope:F1} degrees, {rises:F1} m/s at {speed:F1} m/s, 300 m high {up.Time:F0} s after standing, stalled {Math.Max(f.Stalled, up.Stalled):F2}");
        Assert.InRange(level, 60, 64.5f);
        Assert.InRange(slope, 8, 10);
        Assert.InRange(up.Time, 20, 75);
        Assert.Null(up.Hit);
    }

    [Theory]
    [InlineData(Surface.Road)]
    [InlineData(Surface.Grass)]
    public void Gas_alone_takes_it_off_the_ground(Surface surface)
    {
        var f = Standing(new Ground(surface));
        f.Go(40, _ => new(0, 0, 1, 0), p => p.Latest.Velocity.X > 20 && p.Wheels[1].Load + p.Wheels[2].Load == 0);
        output.WriteLine($"rolls {f.Plane.Latest.Position.X:F0} m, {f.Time:F0} s, {f.Plane.Air.Speed:F1} m/s");
        bool up = f.Go(40, _ => new(0, 0, 1, 0), p => p.Latest.Height > 10);
        output.WriteLine($"{f.Plane.Latest.Position.X:F0} m, {f.Time:F0} s, {f.Plane.Air.Speed:F1} m/s");
        Assert.True(up);
        Assert.InRange(f.Plane.Latest.Position.X, 150, 800);
        Assert.Null(f.Warned);
        Assert.Null(f.Plane.Touch);
    }

    [Fact]
    public void Wind_from_the_side_does_not_turn_it_on_the_ground()
    {
        var f = Standing(new Ground(Surface.Grass, new(0, .03f)));
        f.Plane.Wind = new(0, 7);
        f.Go(30, _ => new(0, 0, 1, 0), p => p.Latest.Velocity.X > 20 && p.Wheels[1].Load + p.Wheels[2].Load == 0);
        output.WriteLine($"{f.Plane.Latest.Heading / Degrees:F1} degrees, {f.Plane.Latest.Position}");
        Assert.InRange(f.Plane.Latest.Heading / Degrees, -12, 12);
    }

    /// <summary>It can be driven: gas, a turn, and the brake.</summary>
    [Fact]
    public void It_drives_on_the_ground()
    {
        var f = Standing(new Ground());
        f.Go(6, _ => new(0, 0, .5f, 0));
        float fast = f.Plane.Latest.Velocity.Length();
        f.Go(3, _ => new(0, 1, .2f, 0));
        float turned = f.Plane.Latest.Heading / Degrees;
        f.Go(8, _ => new(0, 0, 0, 1));
        output.WriteLine($"{fast:F1} m/s, {turned:F0} degrees, then {f.Plane.Latest.Velocity.Length():F2}");
        Assert.InRange(fast, 3, 25);
        Assert.InRange(turned, 20, 200);
        Assert.InRange(f.Plane.Latest.Velocity.Length(), 1, 3.2f);              // it has stopped and rolls back, as a car
        Assert.True(Vector3.Dot(f.Plane.Latest.Velocity, f.Plane.Latest.Ahead) < 0);
        f.Go(5, _ => default);
        Assert.InRange(f.Plane.Latest.Velocity.Length(), 0, .1f);
        Assert.Null(f.Warned);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(-1, 0)]
    [InlineData(-1, .03f)]
    [InlineData(-1, -.03f)]
    public void A_landing_is_no_crash_however_the_stick_is_held(float stick, float slope)
    {
        var f = Flying(new Ground(Surface.Grass, new(slope, 0)), 60, 45);
        Assert.True(f.Go(90, _ => new(stick, 0, 0, 1), Rolls));
        float sinks = -f.Plane.Latest.Velocity.Z, speed = f.Plane.Air.Speed;
        f.Go(40, p => new(0, 0, 0, p.Latest.Velocity.Length() > 1 ? 1 : 0));
        output.WriteLine($"down after {f.Time:F0} s with {speed:F1} m/s, {sinks:F1} down; then {f.Plane.Latest.Velocity.Length():F2}");
        Assert.Null(f.Warned);
        Assert.Null(f.Hit);
        Assert.InRange(f.Plane.Latest.Velocity.Length(), 0, .3f);
    }

    /// <summary>The picture has to be black before the hit, at every speed and from every side.</summary>
    [Fact]
    public void A_crash_is_seen_coming()
    {
        var house = new Ground(house: (new(400, -60), new(430, 60), 120));
        foreach (float speed in new[] { 35f, 50, 62 })
            foreach (var (stick, height) in new[] { (default(Stick), 20f), (new Stick(1, 0, 1, 0), 2), (new(-.3f, 0, 1, 0), 40), (new(0, .05f, 0, 0), 20) })
                Warns(Flying(house, height, speed), 20, _ => stick);
        // a hill that it cannot climb
        Warns(Flying(new Ground(slope: new(.5f, 0)), 150, 55), 20, _ => new(1, 0, 1, 0));
        // on the ground
        Warns(Standing(house), 60, _ => new(0, 0, .6f, 0));

        void Warns(Flight f, float seconds, Func<Airplane, Stick> stick)
        {
            f.Go(seconds, stick);
            output.WriteLine($"{f.Plane.Air.Speed:F0} m/s: warned at {f.Warned:F2}, hit at {f.Hit:F2}");
            Assert.NotNull(f.Hit);
            Assert.NotNull(f.Warned);
            Assert.InRange(f.Hit.Value - f.Warned.Value, .5f, 1f);
        }
    }

    [Fact]
    public void A_low_pass_and_a_steep_turn_beside_a_house_are_no_crash()
    {
        var low = Flying(new Ground(), 4);
        low.Go(15, _ => default);
        Assert.Null(low.Warned);
        var over = Flying(new Ground(house: (new(200, -60), new(230, 60), 20)), 24);
        over.Go(8, _ => default);
        Assert.Null(over.Warned);
        var beside = Flying(new Ground(house: (new(200, 8), new(230, 60), 50)), 30);
        beside.Go(8, _ => default);
        Assert.Null(beside.Warned);
        // straight at a wide house, and away in time
        var turns = Flying(new Ground(house: (new(400, -60), new(430, 300), 90)), 40);
        float closest = 999;
        turns.Go(12, p => { closest = Math.Min(closest, 400 - p.Latest.Position.X); return new(0, p.Latest.Position.X > 90 ? -1 : 0, 0, 0); });
        output.WriteLine($"{closest:F0} m from the wall");
        Assert.InRange(closest, 8, 80);
        Assert.Null(turns.Warned);
    }

    [Fact]
    public void A_light_bump_stops_it_and_is_no_crash()
    {
        var f = Standing(new Ground(house: (new(12, -60), new(20, 60), 20)));
        f.Go(12, _ => new(0, 0, .25f, 0));
        output.WriteLine($"{f.Plane.Latest.Position.X:F1}, {f.Plane.Latest.Velocity.Length():F2}");
        Assert.Null(f.Hit);
        Assert.InRange(f.Plane.Latest.Position.X, 8, 10.5f);
    }

    /// <summary>Far from 0,0 it flies the same: all is counted from close by.</summary>
    [Fact]
    public void Far_away_it_flies_the_same()
    {
        var near = Flying(new Ground(), 100);
        var far = Flying(new Ground(), 100, at: new(81920, 40960));
        foreach (var f in new[] { near, far }) f.Go(20, _ => new(.3f, .5f, 0, 0));
        Assert.InRange(Vector2.Distance(near.Plane.Latest.InWorld, far.Plane.Latest.InWorld - new Vector2(81920, 40960)), 0, .5f);
        Assert.InRange(near.Plane.Latest.Height - far.Plane.Latest.Height, -.1f, .1f);
    }

    /// <summary>Over a town nothing is in the way of what flies, and low between the houses everything is. For a car they have no top.</summary>
    [Fact]
    public void Houses_end_at_their_roofs()
    {
        int houses = 0, stop = 0;
        foreach (var p in TinyTown.Region.All.SelectMany(l => l.Pieces).Where(p => CityGen.Catalog.IsBuilding(p.Name)))
            foreach (var solid in p.Solids())
            {
                var at = new Vector2((float)(solid.Around.X0 + solid.Around.X1) / 2, (float)(solid.Around.Y0 + solid.Around.Y1) / 2);
                houses++;
                if (TinyTown.Ground.PushOutFlying(at, .75f, 2) != Vector2.Zero) stop++;
                Assert.Equal(Vector2.Zero, TinyTown.Ground.PushOutFlying(at, .75f, 150));
            }
        output.WriteLine($"{stop} of {houses}");
        Assert.True(houses > 3 && stop == houses);
    }

    /// <summary>Round hills in a row along x, of this height and this far from top to top.</summary>
    sealed class Hills(float high, float apart) : IWorld
    {
        public (float, Surface) GroundAt(Vector2 p) => (At(p).Height, Surface.Grass);
        public GroundPoint GroundAt(Vector2 p, float below) => At(p);
        GroundPoint At(Vector2 p) => new(high / 2 * (1 - MathF.Cos(p.X / apart * MathF.Tau)), Surface.Grass, new(high / 2 * MathF.Sin(p.X / apart * MathF.Tau) * MathF.Tau / apart, 0));
        public Vector2 PushOut(Vector2 c, float r) => default;
    }

    /// <summary>
    /// The turn is held, and the nose is pushed or pulled for a while and let go, by the keys and by the gamepad: the bank stays. High up, low, over hills that come close, and until it is slow (#90).
    /// Before, the bank of 0.8 went back to 0 where the wheels came nearer than 8 m to the ground, and to 0.43 where pulling had made it slow.
    /// </summary>
    [Theory, InlineData(false), InlineData(true)]
    public void A_held_turn_keeps_its_bank_when_the_nose_goes_up_or_down(bool gamepad)
    {
        (float low, float high) = (9, 0);
        foreach (var (hills, apart, over, speed) in new[] { (0f, 600f, 800f, 40f), (0, 600, 800, 62), (0, 600, 15, 50), (30, 600, 3, 40), (30, 600, 3, 62), (30, 600, 12, 40) })
            foreach (float nose in new[] { -1f, 1 })
                foreach (float gas in new[] { 0f, 1 })
                {
                    if (hills > 0 && speed < 50 && gas == 0) continue;                  // up a hill without power it gets slow, and then banks less instead of stalling
                    var f = Flying(new Hills(hills, apart), hills + over, speed, new(-60, 0));
                    var keys = new PlaneKeys { Engine = gas == 1 && !gamepad ? EngineStep.Full : null };
                    (float least, float most) = (9, 0);
                    f.Go(30, p =>
                    {
                        if (f.Time > 2) (least, most) = (Math.Min(least, -p.Latest.BankLeft), Math.Max(most, -p.Latest.BankLeft));
                        float now = f.Time is > 2 and < 4 or > 8 and < 10 or > 15 and < 25 ? nose : 0;
                        if (gamepad) keys.Pad = new(now, -1, gas, 0);
                        else (keys.Nose, keys.Turn) = (now, -1);
                        return keys.Next(Rolls(p), p.Latest.Velocity.Length(), f.Pilot.Lever, (float)Airplane.Step);
                    }, p => EasyPilot.Clear(p, p.Below) < 3);                            // from here on it is a landing on a wing tip, and the player's doing (#100)
                    output.WriteLine($"hills {hills}/{apart}, {over} m over them, {speed} m/s, nose {nose}, gas {gas}: bank {least:F2} to {most:F2}");
                    Assert.Null(f.Hit);
                    (low, high) = (Math.Min(low, least), Math.Max(high, most));
                }
        output.WriteLine($"bank {low:F2} to {high:F2}");
        Assert.InRange(low, .7f, .8f);
        Assert.InRange(high, .7f, .9f);
    }

    /// <summary>The nose held down from 100 m, by the keys: at every step of the engine it comes down without waiting above the ground, stays down while the key is held and after it, and lifts off again when it is pulled (#100).</summary>
    [Theory]
    [InlineData(EngineStep.Off, 45)]
    [InlineData(EngineStep.Low, 45)]
    [InlineData(EngineStep.Full, 45)]
    [InlineData(EngineStep.Full, 62)]
    [InlineData(EngineStep.Full, 62, 400)]
    public void Pushed_it_comes_down_and_stays_down(EngineStep engine, float speed, float height = 100)
    {
        var f = Flying(new Ground(Surface.Grass), height, speed);
        var keys = new PlaneKeys { Engine = engine, Nose = -1 };
        float last = 0, high = 0;
        Assert.True(Keys(f, ref keys, 60, p => { if (EasyPilot.Clear(p, p.Below) > 10) last = f.Time; return Rolls(p) || p.Wheels[0].Load > 0; }));
        var (time, fast, sinks) = (f.Time, f.Plane.Air.Speed, -f.Plane.Latest.Velocity.Z);
        Keys(f, ref keys, 10, p => { high = Math.Max(high, EasyPilot.Clear(p, p.Below)); return false; });
        float held = high;
        keys.Nose = 0;
        Keys(f, ref keys, 10, p => { high = Math.Max(high, EasyPilot.Clear(p, p.Below)); return false; });
        output.WriteLine($"{engine} {speed}: down after {time:F1} s with {fast:F0} m/s, sinks {sinks:F1}, the last 10 m in {time - last:F1} s, then up to {held:F2} m, let go {high:F2} m, {f.Plane.Latest.Velocity.Length():F0} m/s");
        Assert.Null(f.Hit);
        Assert.InRange(time, 5, height < 200 ? 14 : 35);
        Assert.InRange(time - last, 0, 3.5f);
        Assert.InRange(high, 0, .6f);
        if (engine != EngineStep.Full) return;
        keys.Nose = 1;
        Assert.True(Keys(f, ref keys, 10, p => p.Latest.Height > 15));
    }

    /// <summary>Let go in a dive above the ground, it levels off or lands softly, and is no crash.</summary>
    [Theory, InlineData(6), InlineData(10), InlineData(20)]
    public void Let_go_above_the_ground_it_is_no_crash(float above)
    {
        foreach (var engine in new[] { EngineStep.Off, EngineStep.Low, EngineStep.Full })
        {
            var f = Flying(new Ground(Surface.Grass), 100, 55);
            var keys = new PlaneKeys { Engine = engine, Nose = -1 };
            Assert.True(Keys(f, ref keys, 60, p => EasyPilot.Clear(p, p.Below) < above));
            keys.Nose = 0;
            Keys(f, ref keys, 15);
            output.WriteLine($"{engine}, let go at {above} m: {EasyPilot.Clear(f.Plane, f.Plane.Below):F1} m, hit {f.Hit}");
            Assert.Null(f.Hit);
        }
    }

    /// <summary>A plain that becomes a mountain at x = 1000.</summary>
    sealed class Mountain(float steep) : IWorld
    {
        public (float, Surface) GroundAt(Vector2 p) => (At(p).Height, Surface.Grass);
        public GroundPoint GroundAt(Vector2 p, float below) => At(p);
        GroundPoint At(Vector2 p) => p.X < 1000 ? new(0, Surface.Grass, default) : new((p.X - 1000) * steep, Surface.Grass, new(steep, 0));
        public Vector2 PushOut(Vector2 c, float r) => default;
    }

    /// <summary>Nobody touches the stick: the plane holds its height above the sea and flies into the mountain (#100).</summary>
    [Theory]
    [InlineData(40, .3f, 0)]
    [InlineData(62, .3f, 1)]
    [InlineData(62, .8f, 1)]
    [InlineData(50, .1f, 0)]
    public void Toward_a_mountain_nose_and_heading_stay(float speed, float steep, float gas)
    {
        var f = Flying(new Mountain(steep), 60, speed);
        f.Go(10, _ => new(0, 0, gas, 0));
        var (up, height) = (f.Plane.Latest.NoseUp, f.Plane.Latest.Height);
        float nose = 0, turns = 0, rises = 0;
        bool near = f.Go(40, _ => new(0, 0, gas, 0), p =>
        {
            if (EasyPilot.Clear(p, p.Below) < 1) return true;
            nose = Math.Max(nose, MathF.Abs(p.Latest.NoseUp - up) / Degrees);
            turns = Math.Max(turns, MathF.Abs(p.Latest.Heading) / Degrees);
            rises = Math.Max(rises, MathF.Abs(p.Latest.Height - height));
            return false;
        });
        f.Go(3, _ => new(0, 0, gas, 0));
        output.WriteLine($"{speed} m/s, slope {steep}: nose by {nose:F1}, heading by {turns:F1} degrees, height by {rises:F1} m, hit {f.Hit:F1} at {f.Plane.Latest.Position.X:F0}");
        Assert.InRange(nose, 0, 2);
        Assert.InRange(turns, 0, 1);
        Assert.InRange(rises, 0, 3);
        Assert.True(near);
        if (steep > .1f) Assert.NotNull(f.Hit);
    }

    /// <summary>The start is helped up to 20 m. Pushed on the way up, it comes down again and isn't lifted when the stick is let go.</summary>
    [Fact]
    public void The_help_of_a_start_ends()
    {
        var f = Standing(new Ground());
        var keys = new PlaneKeys { Engine = EngineStep.Full };
        Assert.True(Keys(f, ref keys, 40, p => p.Latest.Height > 12));
        keys.Nose = -1;
        Assert.True(Keys(f, ref keys, 10, Rolls));
        keys.Nose = 0;
        float high = 0;
        Keys(f, ref keys, 8, p => { high = Math.Max(high, EasyPilot.Clear(p, p.Below)); return false; });
        output.WriteLine($"{high:F2} m, {f.Plane.Latest.Velocity.Length():F0} m/s");
        Assert.InRange(high, 0, .6f);
        // once it was slow on the ground, the next start is helped
        keys.Engine = EngineStep.Low;
        Assert.True(Keys(f, ref keys, 90, p => p.Latest.Velocity.Length() < 10));
        keys.More();
        Assert.True(Keys(f, ref keys, 30, p => p.Latest.Height > 22));
        Keys(f, ref keys, 20);
        output.WriteLine($"then {f.Plane.Latest.Height:F1} m");
        Assert.InRange(f.Plane.Latest.Height, 20, 35);
        Assert.Null(f.Hit);
    }

    /// <summary>A start at full power by the gamepad, with a thumb that turns gently and moves the nose by a tenth, as the user flew it: the nose went 0.19, -0.05, 0.20 and the climb 3.3, -1.2, 2.3 m/s within 3 s (#100).</summary>
    [Fact]
    public void A_thumb_that_wobbles_does_not_pitch_it_after_the_start()
    {
        var f = Standing(new Ground(Surface.Grass));
        f.Go(40, _ => new(0, 0, 1, 0), p => p.Latest.Height > 4);
        float from = f.Time, low = 9, again = 0, slow = 99, rises = 0;
        f.Go(12, p =>
        {
            float now = f.Time - from, up = p.Latest.NoseUp, climbs = p.Latest.Velocity.Z;
            (low, slow) = (Math.Min(low, up), Math.Min(slow, climbs));
            (again, rises) = (Math.Max(again, up - low), Math.Max(rises, climbs - slow));
            return new(now % 2 < 1 ? 0 : -.1f, now < 2 ? -.3f : -.1f, 1, 0);
        });
        output.WriteLine($"nose up again by {again:F2}, climb by {rises:F1} m/s, then {f.Plane.Latest.Height:F0} m high");
        Assert.InRange(again, 0, .08f);
        Assert.InRange(rises, 0, 1.5f);
        Assert.True(f.Plane.Latest.Height > 18);
    }
}
