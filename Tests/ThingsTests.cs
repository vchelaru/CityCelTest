using System.Numerics;
using CarPhysics;
using CityCelTest;
using Xunit;
using Xunit.Abstractions;

/// <summary>Things that the car pushes around.</summary>
public sealed class ThingsTests(ITestOutputHelper output) : IDisposable
{
    readonly string _folder = Directory.CreateTempSubdirectory("things").FullName;
    public void Dispose() => Directory.Delete(_folder, true);

    static readonly string CarText = Recording.Read("cars", "kei.txt"), RulesText = Recording.Read("handling.txt");
    static readonly CarValues Kei = CarValues.Parse(CarText);
    static readonly Handling Rules = Handling.Parse(RulesText);
    const float Frame = 1 / 120f, Degrees = MathF.PI / 180;

    sealed class Level : IWorld
    {
        public Vector2 PushOut(Vector2 center, float radius) => default;
        public (float, Surface) GroundAt(Vector2 point) => (0, Surface.Road);
    }

    /// <summary>A wall across the way at x = 5.</summary>
    sealed class Walled : IWorld
    {
        public Vector2 PushOut(Vector2 c, float r) => c.X + r > 5 ? new(5 - c.X - r, 0) : default;
        public (float, Surface) GroundAt(Vector2 point) => (0, Surface.Road);
    }

    static readonly Playground Ramps = new(Playground.InCity);
    sealed class Land : IWorld
    {
        public Vector2 PushOut(Vector2 center, float radius) => default;
        public (float, Surface) GroundAt(Vector2 point) => (0, Surface.Road);
        public GroundPoint GroundAt(Vector2 p, float below) => Ramps.Terrain.Under(p, below) is { } t ? new(t.Height, Surface.Road, t.Slope) : new(0, Surface.Road);
        public Vector2 PushOut(Vector2 center, float radius, float height) => Ramps.Terrain.PushOut(center, radius, height);
    }

    static Movables Of(params Placed[] all) => new(all, Things.Kinds);
    static Placed One(string kind, float x = 0, float y = 0, float degrees = 0, float height = 0) => new(kind, new(x, y), height, degrees * Degrees);

    /// <summary>A car that comes with this speed: pulled up on the way there.</summary>
    static Car Coming(Movables things, IWorld world, Vector2 at, float heading, float speed)
    {
        var car = new Car(Kei, new Level(), Rules);
        var way = new Vector2(MathF.Cos(heading), MathF.Sin(heading));
        car.Place(at, heading);
        while (car.Latest.Speed < speed) car.Advance(new(1, 0), Frame);
        float run = Vector2.Distance(car.Latest.Position, at);
        car.Place(at - way * run, heading);
        while (car.Latest.Speed < speed) car.Advance(new(1, 0), Frame);
        car.World = world;
        car.Things = things;
        return car;
    }

    static float Lowest(Movables t, int i)
    {
        var (at, turn) = t.Place(i, default);
        return t.Kind(i).Solid.Corners.Min(c => (at + Vector3.Transform(c + t.Kind(i).Solid.Center, turn)).Z);
    }

    static Vector3 Middle(Movables t, int i)
    {
        var (at, turn) = t.Place(i, default);
        return at + Vector3.Transform(t.Kind(i).Solid.Center, turn);
    }

    // a contact that is found or solved wrongly shakes a stack to pieces, or lets it sink
    [Theory]
    [InlineData("crate", .7f)]
    [InlineData("carton", .4f)]
    public void A_stack_that_nobody_touches_stands_still_and_falls_asleep(string kind, float high)
    {
        var t = Of(Enumerable.Range(0, 4).SelectMany(r => Enumerable.Range(0, 4 - r).Select(i => One(kind, 0, (i - (3 - r) / 2f) * .75f, 0, r * high))).ToArray());
        var before = Enumerable.Range(0, t.Count).Select(i => Middle(t, i)).ToArray();
        t.WakeAll();
        int steps = 0;
        for (; t.Awake > 0 && steps < 600; steps++) t.Step(Frame, new Level());
        float most = Enumerable.Range(0, t.Count).Max(i => Vector3.Distance(before[i], Middle(t, i)));
        output.WriteLine($"asleep after {steps} steps, moved {most * 1000:0.0} mm");
        Assert.InRange(steps, 1, 120);
        Assert.InRange(most, 0, .012f);
    }

    // without the pushes of the step before, the solver never gets to the bottom of a column
    [Fact]
    public void A_column_of_eight_crates_stands()
    {
        var t = Of(Enumerable.Range(0, 8).Select(i => One("crate", 0, 0, 0, i * .7f)).ToArray());
        t.WakeAll();
        float sunk = 0;
        for (int i = 0; i < 900 && t.Awake > 0; i++) { t.Step(Frame, new Level()); sunk = Math.Max(sunk, 7 * .7f + .35f - Middle(t, 7).Z); }
        output.WriteLine($"the top sank by {sunk * 1000:0} mm, awake {t.Awake}");
        Assert.Equal(0, t.Awake);
        Assert.InRange(sunk, 0, .06f);
    }

    // a turn that is not around one of its own axes changes all the time. Done carelessly, it spins up by itself
    [Fact]
    public void What_tumbles_in_the_air_keeps_its_momentum_and_gets_no_energy()
    {
        var t = Of(One("cone", 0, 0, 0, 3), One("barrel", 3, 0, 20, 3), One("car", 9, 0, 0, 3));
        t.WakeAll();
        t.Turn(0, new(20, 14, 10));
        t.Turn(1, new(7, 9, 4));
        t.Turn(2, new(.2f, 6, 3));
        // the direction of the momentum of its turning, which nothing in the air can change
        Vector3 Momentum(int k)
        {
            var turn = t.Place(k, default).Turn;
            return Vector3.Normalize(Vector3.Transform(Vector3.Transform(t.Motion(k).Spin, Quaternion.Conjugate(turn)) * t.Kind(k).Solid.Inertia, turn));
        }
        var before = Enumerable.Range(0, t.Count).Select(Momentum).ToArray();
        double was = t.Energy(), first = was;
        for (int i = 0; i < 60; i++)
        {
            t.Step(Frame, new Level());
            Assert.True(t.Energy() <= was + .01, $"step {i}: {was} to {t.Energy()} J");
            was = t.Energy();
        }
        Assert.InRange(was, first * .8, first);
        for (int k = 0; k < t.Count; k++) Assert.True(Vector3.Dot(before[k], Momentum(k)) > .999f, $"{t.Begins(k).Kind}: {before[k]} became {Momentum(k)}");
    }

    [Theory]
    [InlineData(5)]
    [InlineData(12)]
    [InlineData(25)]
    public void A_stack_falls_apart_when_it_is_hit_and_all_of_it_settles(float speed)
    {
        var t = Of(Enumerable.Range(0, 4).SelectMany(r => Enumerable.Range(0, 4 - r).Select(i => One("crate", 0, (i - (3 - r) / 2f) * .73f, 0, r * .7f))).ToArray());
        var car = Coming(t, new Level(), new(-4, 0), 0, speed);
        float was = car.Latest.Speed, least = was;
        double most = 0;
        for (int i = 0; i < 120 * 12 && (i < 240 || t.Awake > 0); i++)
        {
            car.Advance(new(i > 60 && car.Latest.Speed > .3f ? -1 : 0, 0), Frame);
            if (i < 60) least = Math.Min(least, car.Latest.Speed);
            for (int k = 0; k < t.Count; k++) { Assert.True(Lowest(t, k) > -.06f, $"thing {k} at {Lowest(t, k)} in step {i}"); most = Math.Max(most, t.Motion(k).Velocity.Length()); }
        }
        output.WriteLine($"car {was:0.0} to {least:0.0} m/s; fastest crate {most:0.0} m/s; awake {t.Awake}");
        for (int k = 0; k < t.Count; k++) if (t.Motion(k).Velocity != default) output.WriteLine($"{k} at {Middle(t, k)} moves {t.Motion(k)}, lowest {Lowest(t, k)}");
        Assert.Equal(0, t.Awake);
        Assert.True(least > was * .6f - 1, "crates are light");
        Assert.True(Enumerable.Range(0, t.Count).Max(k => Vector2.Distance(new(Middle(t, k).X, Middle(t, k).Y), t.Begins(k).Position)) > 1.5f);
        Assert.True(most < was * 1.5f);
    }

    // overlapping, or not on the ground, they would jump when the first one is touched
    [Fact]
    public void Everything_in_the_playground_stands_well_where_it_begins()
    {
        var t = new Movables(Things.InCity(Playground.InCity), Things.Kinds);
        var before = Enumerable.Range(0, t.Count).Select(i => Middle(t, i)).ToArray();
        t.WakeAll();
        for (int i = 0; i < 130; i++) t.Step(Frame, new Land());
        Assert.Equal(0, t.Awake);
        for (int i = 0; i < t.Count; i++) Assert.True(Vector3.Distance(before[i], Middle(t, i)) < .012f, $"{t.Begins(i)} moved by {Middle(t, i) - before[i]}");
    }

    // too much bounce, or none, and a cone that shivers or stands in the ground
    [Theory]
    [InlineData(5)]
    [InlineData(10)]
    [InlineData(25)]
    public void A_cone_flies_and_settles_and_the_car_hardly_notices(float speed)
    {
        var t = Of(One("cone"));
        var car = Coming(t, new Level(), new(-4, .2f), 0, speed);
        float was = car.Latest.Speed, high = 0, lost = 0;
        for (int i = 0; i < 120 * 10 && (i < 240 || t.Awake > 0); i++)
        {
            float before = car.Latest.Speed;
            car.Advance(new(0, i < 60 ? 0 : 1), Frame);
            lost = Math.Max(lost, before - car.Latest.Speed);
            high = Math.Max(high, Lowest(t, 0));
            Assert.True(Lowest(t, 0) > -.05f);
        }
        output.WriteLine($"at {speed} m/s: {high:0.00} m high, came to rest at {Middle(t, 0)}; the car lost {lost:0.00} m/s in a step");
        Assert.Equal(0, t.Awake);
        Assert.True(Middle(t, 0).X > speed * .3f);
        Assert.InRange(high, speed > 5 ? .5f : 0, 5);
        Assert.True(lost < .1f + speed * .015f);
    }

    // both cars weigh the same: the speeds follow from momentum, the bounce and where the hit is
    [Theory]
    [InlineData("behind", 0, 0)]
    [InlineData("the side", 90, 0)]
    [InlineData("a corner", 0, .9f)]
    [InlineData("the front half of its side", 90, .8f)]
    public void A_parked_car_takes_over_the_momentum_of_a_hit(string where, float degrees, float off)
    {
        var t = Of(One("car", 0, 0, degrees));
        var car = Coming(t, new Level(), new(-3.6f, -off), 0, 10);
        var before = car.Motion;
        CarMotion after = default;
        Vector3 velocity = default, spin = default;
        for (int i = 0; i < 120; i++)
        {
            before = car.Motion;
            car.Advance(default, Frame);
            (after, (velocity, spin)) = (car.Motion, t.Motion(0));
            if (velocity.Length() > .5f) break;
        }
        output.WriteLine($"from {where}: car {before.Velocity.X:0.00} to {after.Velocity.X:0.00} m/s, turning {after.Turning:0.00}; parked {velocity}, turning {spin}");
        Assert.Equal(before.Velocity.X, after.Velocity.X + velocity.X, .25f);                    // the ground takes a little in this one step
        Assert.InRange(velocity.X - after.Velocity.X, 0, before.Velocity.X * .3f + .3f);              // no more comes back than the bounce, and more where it turns
        if (off == 0)
        {
            Assert.Equal(before.Velocity.X * 1.15f / 2, velocity.X, .4f);
            Assert.InRange(MathF.Abs(spin.Z), 0, .2f);
        }
        else Assert.True(spin.Z > .5f, "hit on its right, as seen by the car that comes, it turns to the left");

        // then it slides to a stop on its tires
        for (int i = 0; i < 120 * 8; i++) car.Advance(new(car.Latest.Speed > .3f ? -1 : 0, 0), Frame);
        float gone = new Vector2(Middle(t, 0).X, Middle(t, 0).Y).Length();
        output.WriteLine($"came to rest after {gone:0.0} m, awake {t.Awake}");
        Assert.Equal(0, t.Awake);
        Assert.InRange(gone, .8f, 9);
        Assert.InRange(Middle(t, 0).Z, .44f, .52f);
    }

    [Fact]
    public void Things_stop_at_a_wall_and_so_does_the_car_that_pushes_them()
    {
        var t = Of(One("car", 1), One("crate", -1.2f, 0));
        var car = Coming(t, new Walled(), new(-6, 0), 0, 15);
        for (int i = 0; i < 480; i++)
        {
            car.Advance(new(1, 0), Frame);
            Assert.True(Middle(t, 0).X < 3.78f, $"the parked car is in the wall: {Middle(t, 0).X}");
        }
        Assert.InRange(car.Latest.Speed, -.2f, .2f);
    }

    [Fact]
    public void Asleep_and_far_away_they_cost_nothing_and_change_nothing()
    {
        var many = Enumerable.Range(0, 20000).Select(i => One(i % 2 == 0 ? "car" : "crate", 200 + i % 200 * 5, 20 + i / 200 * 5)).ToArray();
        SessionStep[] Drive(Movables? t, out long bytes, out TimeSpan time)
        {
            var car = new Car(Kei, new Level(), Rules) { Things = t };
            var steps = new SessionStep[1200];
            car.Advance(default, .1);
            bytes = GC.GetAllocatedBytesForCurrentThread();
            long start = System.Diagnostics.Stopwatch.GetTimestamp();
            for (int i = 0; i < steps.Length; i++) { car.Advance(new(1, i > 600 ? .4f : 0), Frame); steps[i] = SessionStep.Of(i, default, car); }
            (bytes, time) = (GC.GetAllocatedBytesForCurrentThread() - bytes, System.Diagnostics.Stopwatch.GetElapsedTime(start));
            return steps;
        }
        Drive(null, out _, out _);
        var things = Of(many);
        var without = Drive(null, out _, out var alone);
        var with = Drive(things, out _, out var time);
        long Bytes(Movables? t) => Allocations.Least(() => { Drive(t, out long b, out _); return b; });
        long usual = Bytes(null), bytes = Bytes(things);
        output.WriteLine($"1200 steps: {alone.TotalMilliseconds:0.0} ms without, {time.TotalMilliseconds:0.0} ms with 20000 things; {bytes - usual} bytes more");
        Assert.Equal(without, with);
        Assert.Equal(0, things.Awake);
        Assert.True(bytes - usual < 5000, $"{bytes - usual} bytes");           // the outline of the car, once
    }

    // put on a pile, a car is shoved off its place by meters within a second
    [Fact]
    public void A_car_stays_where_the_derby_puts_it_before_a_round_and_after_it()
    {
        var bowl = new Online.Derby(Playground.Derby, Playground.DerbyWide, Playground.DerbyLong);
        var t = Of(Things.InPlayground().Where(p => Vector2.Distance(p.Position, Playground.Derby) < 70).ToArray());
        var places = Enumerable.Range(2, Playground.DerbyCars - 1).SelectMany(of => Enumerable.Range(0, of).SelectMany(slot => new[] { bowl.Begins(slot, of), bowl.After(slot, of) })).Distinct().ToArray();
        var wrong = new List<string>();
        foreach (var place in places)
        {
            var car = new Car(Kei, new Level(), Rules) { Things = t };
            car.Place(place.At, place.Heading);
            for (int i = 0; i < 60; i++) car.Advance(default, Frame);
            if (Vector2.Distance(car.Latest.InWorld, place.At) > .2f || t.Awake > 0) wrong.Add($"at {place.At - Playground.Derby}: {Vector2.Distance(car.Latest.InWorld, place.At):0.00} m off, {t.Awake} things moved");
        }
        Assert.True(wrong.Count == 0, string.Join('\n', wrong));
    }

    // the derby is for hitting each other: what lies in it may be driven through at any speed
    [Theory]
    [InlineData(12, 18, 90)]            // into a wall of crates
    [InlineData(-29, -24, 0)]           // into a pyramid of crates
    [InlineData(22, 0, 180)]            // into barrels
    public void Nothing_that_lies_in_the_derby_harms_the_car(float x, float y, float degrees)
    {
        var t = Of(Things.InPlayground().Where(p => Vector2.Distance(p.Position, Playground.Derby) < Playground.DerbyLong).ToArray());
        var car = Coming(t, new Level(), Playground.Derby + new Vector2(x, y), degrees * Degrees, 22);
        float worst = 0;
        car.Struck = b => worst = Math.Max(worst, b.Speed);
        for (int i = 0; i < 120 * 3; i++) car.Advance(new(1, 0), Frame);
        output.WriteLine($"the hardest hit took {worst:0.00} m/s, {t.Awake} things moved");
        Assert.True(t.Awake > 8, "it should drive into a pile");
        Assert.True(worst <= new Damage.Hit(default, default, worst, 1, 1).Harmless, $"a hit of {worst:0.0} m/s bends the car");
    }

    [Fact]
    public void Nothing_is_allocated_while_things_fly()
    {
        var t = Of(Things.InPlayground().Take(25).ToArray());
        var world = new Level();
        t.WakeAll();
        for (int i = 0; i < 60; i++) t.Step(Frame, world);
        Assert.Equal(0, Allocations.Least(() => { for (int i = 0; i < 30; i++) t.Step(Frame, world); },
            before: () => { t.Reset(); t.WakeAll(); }));
    }

    [Fact]
    public void A_recorded_drive_with_hits_repeats_exactly_and_so_do_the_things()
    {
        var placed = Things.InCity(Playground.InCity);
        var steps = new List<SessionStep>();
        string path;
        var car = new Car(Kei, new Land(), Rules) { Things = new(placed, Things.Kinds) };
        using (var log = new SessionLog(_folder))
        {
            path = log.Path;
            car.Stepped = c => { log.Step(c); steps.Add(SessionStep.Of(steps.Count + 1, log.Input, c)); };
            log.Uses("car", [("handling.txt", RulesText), ("cars/kei.txt", CarText)]);
            log.Uses("city", [("city.txt", "")]);
            log.Uses("things", [("things.txt", Things.ToText(placed))]);
            void Go(Vector2 at, float heading, float seconds)
            {
                log.Placed("test", Playground.InCity + at, heading);
                car.Place(Playground.InCity + at, heading);
                log.Input = new(1, .02f);
                for (float s = 0; s < seconds; s += 1 / 47f) car.Advance(log.Input, 1 / 47f);
            }
            Go(new(-60, -8), 0, 4);
            Go(new(-55, 7), 0, 4);
            log.Note("back");
            car.Things.Reset();
            Go(new(-60, -8), 0, 4);
        }
        Assert.True(car.Things.Awake > 0 || Vector3.Distance(Middle(car.Things, 0), new(placed[0].Position, .35f)) > .5f, "it should hit something");
        var read = Session.Read(path);
        Assert.Equal(steps, read.Replay(_ => new Land()));
        // and without the things it is another drive
        read.Events.RemoveAll(e => e.Kind is "things" or "back");
        Assert.NotEqual(steps, read.Replay(_ => new Land()));
    }

    /// <summary>A roof: it falls 45 degrees to both sides of its ridge, which runs along y at x = 0, 2 m high.</summary>
    sealed class Ridge : IWorld
    {
        public Vector2 PushOut(Vector2 center, float radius) => default;
        public (float, Surface) GroundAt(Vector2 p) => (2 - MathF.Abs(p.X), Surface.Road);
        public GroundPoint GroundAt(Vector2 p, float below) => 2 - MathF.Abs(p.X) <= below ? new(2 - MathF.Abs(p.X), Surface.Road, new(p.X > 0 ? -1 : 1, 0)) : new(float.MinValue, Surface.Road);
    }

    // only its corners touched the ground: the rim of the derby's bowl went through a cone that lay across it
    [Theory]
    [InlineData("crate")]
    [InlineData("cone")]
    [InlineData("barrel")]
    public void A_ridge_does_not_come_in_up_to_the_middle_of_what_lies_across_it(string kind)
    {
        var world = new Ridge();
        var t = Of(One(kind, height: 2.3f));
        t.WakeAll();
        float least = float.MaxValue;
        for (int i = 0; i < 120 * 2; i++)
        {
            t.Step(Frame, world);
            var at = Middle(t, 0);
            least = Math.Min(least, at.Z - (2 - MathF.Abs(at.X)));
        }
        output.WriteLine($"{kind}: its middle came as close as {least:0.000} m to the roof");
        Assert.True(least > .05f, $"{least}");
    }

    // a wrong contact shows as a jump, as something in the ground, or as energy from nowhere
    [Fact]
    public void Random_drives_through_all_of_it_give_no_jumps_no_sinking_and_no_energy()
    {
        var random = new Random(5);
        var world = new Land();
        double worst = 0;
        float deepest = float.MinValue, fastest = 0, jump = 0;
        string where = "";
        for (int drive = 0; drive < 24; drive++)
        {
            var t = new Movables(Things.InCity(Playground.InCity), Things.Kinds);
            var car = new Car(Kei, world, Rules) { Things = t };
            var goal = t.Begins(random.Next(t.Count)).Position;
            float heading = random.NextSingle() * MathF.Tau;
            car.Place(goal - new Vector2(MathF.Cos(heading), MathF.Sin(heading)) * (8 + 12 * random.NextSingle()), heading);
            var input = new DriverInput(1, 0);
            float top = 0;
            for (int i = 0; i < 120 * 8; i++)
            {
                if (i > 200 && i % 60 == 0) input = new(random.Next(4) == 0 ? -1 : 1, random.NextSingle() * 2 - 1);
                var was = car.Motion;
                double energy = t.Energy();
                int awake = t.Awake;
                car.Advance(input, Frame);
                top = Math.Max(top, was.Velocity.Length());
                for (int k = 0; k < t.Count; k++)
                {
                    float speed = t.Motion(k).Velocity.Length();
                    if (speed == 0) continue;
                    fastest = Math.Max(fastest, speed / Math.Max(top, 5));
                    var at = Middle(t, k);
                    var under = world.GroundAt(new(at.X, at.Y), at.Z + .3f);
                    if (under.Height - at.Z > deepest)
                    {
                        deepest = under.Height - at.Z;
                        where = $"{t.Begins(k).Kind} {k} in drive {drive} at step {i}: its middle at {at - new Vector3(Playground.InCity, 0)} in the playground, the ground there at {under.Height:0.00} with slope {under.Slope}, moving {t.Motion(k).Velocity}, and it began at {t.Begins(k).Position - Playground.InCity}";
                    }
                    var (now, _) = t.Place(k, default);
                    var (last, _) = t.Place(k, default, 0);
                    jump = Math.Max(jump, Vector3.Distance(now, last) - (speed + 3 + t.Motion(k).Spin.Length()) * Frame);
                }
                // what the things gain comes from the car
                if (awake == t.Awake)
                {
                    double lost = 350 * (was.Velocity.LengthSquared() - car.Motion.Velocity.LengthSquared()), gained = t.Energy() - energy;
                    double engine = 700 * 12 * Frame * was.Velocity.Length() + 40;
                    if (gained > Math.Max(lost, 0) + engine) worst = Math.Max(worst, gained - Math.Max(lost, 0) - engine);
                }
            }
        }
        output.WriteLine($"deepest middle {deepest:0.000} m, fastest {fastest:0.00} x the car, jump {jump:0.000} m, energy from nowhere {worst:0} J");
        Assert.True(deepest < -.05f, $"{deepest}: {where}");
        Assert.True(fastest < 1.8f, $"{fastest}");
        Assert.True(jump < .02f, $"{jump}");
        Assert.True(worst < 300, $"{worst}");
    }

    [Fact]
    public void Far_from_0_0_a_hit_is_the_same_as_here()
    {
        List<Vector3> Run(Vector2 at)
        {
            var t = Of(One("car") with { Position = at }, One("crate", 4) with { Position = at + new Vector2(4, 0) });
            var car = new Car(Kei, new Level(), Rules) { Things = t };
            car.Place(at - new Vector2(16, 0), 0);
            var all = new List<Vector3>();
            for (int i = 0; i < 480; i++) { car.Advance(new(1, 0), Frame); all.Add(t.Place(1, at).At); }
            return all;
        }
        var here = Run(default);
        var there = Run(new(102400, 51200));
        float most = here.Zip(there).Max(p => Vector3.Distance(p.First, p.Second));
        output.WriteLine($"{most} m, moved {here[^1]}");
        Assert.True(here[^1].X > 5);
        Assert.InRange(most, 0, .02f);
    }
}
