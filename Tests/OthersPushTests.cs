using System.Diagnostics;
using System.Numerics;
using CarPhysics;
using CityCelTest;
using Online;
using Xunit;
using Xunit.Abstractions;

/// <summary>The car of another player pushes the loose things of this computer, from the poses that come anyway.</summary>
public class OthersPushTests(ITestOutputHelper output)
{
    static readonly CarValues Kei = CarValues.Parse(Recording.Read("cars", "kei.txt"));
    static readonly Handling Rules = Handling.Parse(Recording.Read("handling.txt"));
    const float Step = 1 / 120f;

    sealed class Level : IWorld
    {
        public Vector2 PushOut(Vector2 center, float radius) => default;
        public (float, Surface) GroundAt(Vector2 point) => (0, Surface.Road);
    }

    /// <summary>The same with a vending machine that stands in it until something hits it.</summary>
    sealed class WithMachine(Standing machine) : IWorld
    {
        public Vector2 PushOut(Vector2 center, float radius) => default;
        public (float, Surface) GroundAt(Vector2 point) => (0, Surface.Road);
        public void Standing(Vector2 at, float reach, List<Standing> to) { if (Vector2.Distance(at, new((float)machine.X, (float)machine.Y)) < reach) to.Add(machine); }
        public IWorld Without(HashSet<(double X, double Y)>? gone) => this;
        public IWorld Fixed => this;
    }

    /// <summary>Crates across the way at x, three below, then two, then one.</summary>
    static Placed[] Stack(float x, float y = 0) =>
        [.. from row in Enumerable.Range(0, 3) from i in Enumerable.Range(0, 3 - row) select new Placed("crate", new(x, y + (i - (2 - row) / 2f) * .73f), row * .7f, 0)];

    static Movables With(Placed[] placed, int guests = 1)
    {
        var things = new Movables(placed, Things.Kinds);
        things.SetGuests([.. Enumerable.Repeat(Movables.Guest(Kei), guests)]);
        return things;
    }

    static Vector3 At(Movables t, int i) => t.Place(i, default).At;
    static float Moved(Movables t, int i) => Vector2.Distance(new(At(t, i).X, At(t, i).Y), t.Begins(i).Position);

    /// <summary>A guest that is told to be at x, and to go on along x with this speed, for some seconds. Returns the fastest and the highest that a thing was.</summary>
    static (float Fastest, float Highest) Drives(Movables things, float from, float speed, float seconds, IWorld? world = null, int guest = 0, float y = 0)
    {
        float fastest = 0, highest = 0;
        for (int n = 0; n < seconds / Step; n++)
        {
            things.Drive(things.GuestAt(guest), default, new(from + speed * n * Step, y, 0), Quaternion.Identity, new(speed, 0, 0));
            things.Step(Step, world ?? new Level());
            for (int k = 0; k < things.Awake; k++)
                (fastest, highest) = (Math.Max(fastest, things.Motion(things.AwakeOne(k)).Velocity.Length()), Math.Max(highest, At(things, things.AwakeOne(k)).Z));
        }
        return (fastest, highest);
    }

    [Fact]
    public void It_knocks_a_stack_over_about_as_the_own_car_does()
    {
        const float speed = 15;
        var own = new Movables(Stack(20), Things.Kinds);
        var car = new Car(Kei, new Level(), Rules) { Things = own };
        car.Place(new(5, 0), 0);
        car.Shove(new(speed, 0), default);
        for (int n = 0; n < 3 / Step; n++) car.Advance(new(.3f, 0), Step);

        var others = With(Stack(20));
        var (fastest, highest) = Drives(others, 5, speed, 3);

        float mine = Enumerable.Range(0, 6).Average(i => Moved(own, i)), theirs = Enumerable.Range(0, 6).Average(i => Moved(others, i));
        output.WriteLine($"the own car moved them by {mine:F1} m, another player's by {theirs:F1} m, fastest {fastest:F1} m/s, highest {highest:F1} m");
        Assert.All(Enumerable.Range(0, 6), i => Assert.True(Moved(others, i) > .3f, $"crate {i} lies where it was"));
        Assert.InRange(theirs / mine, .5f, 2);
        Assert.InRange(fastest, speed * .5f, speed * 1.6f);             // thrown ahead by a car of that speed, and no faster
        Assert.All(Enumerable.Range(0, 6), i => Assert.True(At(others, i).Z > -.05f, $"crate {i} is in the ground"));
    }

    [Fact]
    public void One_that_stands_in_a_stack_lets_it_lie_and_pushes_it_when_it_drives_on()
    {
        var things = With(Stack(20));
        var (fastest, _) = Drives(things, 19.5f, 0, 2);                 // its nose is in the crates
        Assert.Equal(0, things.Awake);
        Assert.Equal(0, fastest);
        // and when something wakes them, they only move out of it
        things.WakeAll();
        (fastest, float highest) = Drives(things, 19.5f, 0, 2);
        output.WriteLine($"awake inside a car that stands: fastest {fastest:F1} m/s, highest {highest:F1} m");
        Assert.InRange(fastest, 0, 6);                                 // as fast as a crate falls from the top of the stack
        Assert.InRange(highest, 0, 2.5f);
        Assert.All(Enumerable.Range(0, 6), i => Assert.InRange(Moved(things, i), 0, 4));
        Assert.True(Drives(things, 16, 8, 2).Fastest > 3, "it drove on, and pushed nothing");
    }

    [Fact]
    public void A_pose_that_jumps_throws_nothing()
    {
        // 50 m in one step, into the stack, and it stands there: as after a restart or a fast travel
        var things = With(Stack(20));
        Drives(things, -30, 0, .5f);
        var (fastest, _) = Drives(things, 19.5f, 0, 2);
        Assert.Equal(0, things.Awake);
        Assert.Equal(0, fastest);

        // the same while it drives at 6 m/s, as after a gap in the line: a car of 6 m/s pushes them, and not one of 50 m in a step
        things = With(Stack(20));
        Drives(things, -30, 6, .5f);
        (fastest, float highest) = Drives(things, 19.5f, 6, 2);
        output.WriteLine($"jumped into the stack at 6 m/s: fastest {fastest:F1} m/s, highest {highest:F1} m");
        Assert.InRange(fastest, 2, 6 * 1.6f + 3);                       // 3 m/s is the fastest that anything leaves what it is inside of
        Assert.InRange(highest, 0, 3);
        Assert.All(Enumerable.Range(0, 6), i => Assert.True(At(things, i).Z > -.05f, $"crate {i} is in the ground"));
        Assert.All(Enumerable.Range(0, 6), i => Assert.InRange(Moved(things, i), 0, 25));
    }

    [Fact]
    public void A_player_far_away_costs_nothing()
    {
        // the own car stands at 0,0, and the other one drives through a stack 300 m from it, and then through one that is 60 m away
        var things = With([.. Stack(300), .. Stack(60)]);
        var car = new Car(Kei, new Level(), Rules) { Things = things };
        car.Place(default, 0);
        int looked = 0;
        for (int n = 0; n < 2 / Step; n++)
        {
            things.Drive(things.GuestAt(0), default, new(290 + 10 * n * Step, 0, 0), Quaternion.Identity, new(10, 0, 0));
            car.Advance(default, Step);
            looked += things.GuestLooks;
        }
        Assert.Equal(0, looked);
        Assert.Equal(0, things.Awake);
        for (int n = 0; n < 2 / Step; n++)
        {
            things.Drive(things.GuestAt(0), default, new(50 + 10 * n * Step, 0, 0), Quaternion.Identity, new(10, 0, 0));
            car.Advance(default, Step);
            looked += things.GuestLooks;
        }
        output.WriteLine($"looked at {looked} things in 2 s near the stack");
        Assert.InRange(looked, 1, 240 * 12);                            // only at those around it
        Assert.True(Moved(things, 6) > .3f);
        Assert.Equal(0, Moved(things, 0));
    }

    [Fact]
    public void A_vending_machine_wakes_up_when_another_player_hits_it()
    {
        var machine = new Standing("vending_red", 20, 0, 0, MathF.PI / 2, "-");
        var things = With([]);
        var world = new WithMachine(machine).Without(things.Gone);
        Drives(things, 19, 0, .5f, world);                              // one that stands before it leaves it in the world
        Assert.Equal(1, things.PushedCount);                            // the guest itself
        Drives(things, 10, 12, 2, world);
        Assert.Equal(2, things.PushedCount);
        Assert.Contains((20d, 0d), things.Gone);
        Assert.True(Moved(things, things.Pushed(1)) > 1, "the machine stands where it was");
    }

    [Fact]
    public void It_leaves_parked_cars_to_the_traffic()
    {
        var things = With([new("car", new(20, 0), 0, MathF.PI / 2)]);
        Drives(things, 10, 12, 2);
        Assert.Equal(0, things.Awake);
    }

    /// <summary>Two computers over a made-up network: the host drives through a stack, and the one who watches sees it fall too, and notes who did it.</summary>
    [Fact]
    public void A_game_of_two_shows_the_stack_fall_on_the_other_screen()
    {
        var net = new OnlineTests.Net(.05, .02, .03);
        var host = new Host(net.Wire(1), OnlineTests.Files, "");
        var joining = OnlineTests.Join(net, host, 2);
        for (; !joining.Joined || net.Now < .5; net.Now += .02) { host.Step(net.Now); joining.Step(net.Now); }
        var (A, B) = (new BumpOnlineTests.Computer(host, default, 0, 0, Stack(30)), new BumpOnlineTests.Computer(joining, new(30, 25), 0, 0, Stack(30)));
        var pushes = new List<(int Player, int Thing)>();
        B.Others.Pushes = (player, thing) => pushes.Add((player, thing));
        for (double end = net.Now + 1.5; net.Now < end; net.Now += 1 / 60.0) { A.Frame(net.Now); B.Frame(net.Now); }
        A.Car.Shove(new(15, 0), default);
        A.Drives = _ => new(.3f, 0);
        float fastest = 0;
        for (double end = net.Now + 4; net.Now < end; net.Now += 1 / 60.0)
        {
            A.Frame(net.Now); B.Frame(net.Now);
            for (int k = 0; k < B.Car.Things!.Awake; k++) fastest = Math.Max(fastest, B.Car.Things.Motion(B.Car.Things.AwakeOne(k)).Velocity.Length());
        }
        float there = Enumerable.Range(0, 6).Average(i => Moved(A.Car.Things!, i)), here = Enumerable.Range(0, 6).Average(i => Moved(B.Car.Things!, i));
        output.WriteLine($"where it was driven the crates moved by {there:F1} m, where it was watched by {here:F1} m, fastest {fastest:F1} m/s; noted {string.Join(" ", pushes)}");
        Assert.InRange(here / there, .4f, 2.5f);
        Assert.InRange(fastest, 5, 15 * 1.6f);
        Assert.Equal([0], pushes.Select(p => p.Player));                // once, by the host
        Assert.Equal("crate", B.Car.Things!.Kind(pushes[0].Thing).Name);
        Assert.StartsWith("pushes player=0 thing=", SessionLog.PushesText(0, B.Car.Things, pushes[0].Thing));
        Assert.True(B.Sees(0) is { } seen && Vector2.Distance(seen, A.At) < 1.5f, "the watched car is not where its player has it");
    }

    /// <summary>Three other players drive through the piles of the derby while the own car stands among them: what a step of the things costs then, and that each looks only around itself.</summary>
    [Fact]
    public void Three_others_in_the_derby_stay_cheap()
    {
        var placed = Things.InPlayground().Where(p => p.Kind != "car" && Vector2.Distance(p.Position, Playground.Derby) < 70).ToArray();
        (double Ms, double Worst, int Looks, int Awake) Run(bool pass)
        {
            var things = With(placed, 3);
            var car = new Car(Kei, new Level(), Rules) { Things = things };
            car.Place(Playground.Derby + new Vector2(24, 0), 0);
            for (int g = 0; g < 3; g++) things.Pass(things.GuestAt(g), pass);
            int looks = 0, most = 0, awake = 0;
            double worst = 0;
            var all = Stopwatch.StartNew();
            for (int n = 0; n < 4 / Step; n++)
            {
                float t = n * Step;
                for (int g = 0; g < 3; g++)
                {
                    // around the middle, 12, 24 and 34 m from it, at 14 m/s
                    float far = 12 + g * 11, angle = t * 14 / far + g * 2, heading = angle + MathF.PI / 2;
                    var at = Playground.Derby + new Vector2(MathF.Cos(angle), MathF.Sin(angle) * 1.3f) * far;
                    things.Drive(things.GuestAt(g), default, new(at, 0), Quaternion.CreateFromAxisAngle(Vector3.UnitZ, heading), new Vector3(MathF.Cos(heading), MathF.Sin(heading), 0) * 14);
                }
                long before = Stopwatch.GetTimestamp();
                car.Advance(default, Step);
                worst = Math.Max(worst, Stopwatch.GetElapsedTime(before).TotalMilliseconds);
                (looks, most, awake) = (looks + things.GuestLooks, Math.Max(most, things.GuestLooks), Math.Max(awake, things.Awake));
            }
            Assert.InRange(most, 0, 3 * 40);
            return (all.Elapsed.TotalMilliseconds / (4 / Step), worst, looks, awake);
        }
        Run(false);                                                     // compiled
        var (through, with) = (Run(true), Run(false));
        output.WriteLine($"{placed.Length} things, 3 others at 14 m/s for 4 s. Through them as before: {through.Ms * 1000:F0} us a step, worst {through.Worst:F2} ms. Pushing them: {with.Ms * 1000:F0} us a step, worst {with.Worst:F2} ms, up to {with.Awake} awake, {with.Looks / (4 / Step):F1} looks a step");
        Assert.True(with.Awake > 20, "they pushed hardly anything");
        Assert.Equal(0, through.Awake);
    }
}
