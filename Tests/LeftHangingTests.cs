using System.Numerics;
using CarPhysics;
using CityCelTest;
using Xunit;
using Xunit.Abstractions;

/// <summary>What sleeps on something falls when that moves away, and what lies on the ground sleeps on.</summary>
public sealed class LeftHangingTests(ITestOutputHelper output)
{
    const float Frame = 1 / 120f;
    static readonly CarValues Kei = CarValues.Parse(Recording.Read("cars", "kei.txt"));
    static readonly Handling Rules = Handling.Parse(Recording.Read("handling.txt"));

    sealed class Level : IWorld
    {
        public Vector2 PushOut(Vector2 center, float radius) => default;
        public (float, Surface) GroundAt(Vector2 point) => (0, Surface.Road);
    }

    static float Lowest(Movables t, int i)
    {
        var (at, turn) = t.Place(i, default);
        return t.Kind(i).Solid.Corners.Min(c => (at + Vector3.Transform(c + t.Kind(i).Solid.Center, turn)).Z);
    }
    static float Up(Movables t, int i) => Vector3.Transform(Vector3.UnitZ, t.Place(i, default).Turn).Z;

    /// <summary>Things in which number 0 is a car whose tail comes down on the hood of whatever stands at 0,0 and looks along x.</summary>
    static Movables Tail(params Placed[] others)
    {
        var things = new Movables([new Placed("car", default, 0, 0), .. others], Things.Kinds);
        var turn = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, .3f) * Quaternion.CreateFromAxisAngle(Vector3.UnitY, .35f);
        things.Drive(0, default, new(2.5f, .3f, .9f), turn, default);
        things.Let(0, 0);
        return things;
    }

    /// <summary>It comes to rest on the other car, and sleeps as long as that one stays.</summary>
    static void Rests(Movables things, Action step)
    {
        for (int i = 0; i < 1200 && (i < 60 || things.Awake > 0); i++) step();
        Assert.Equal(0, things.Awake);
        Assert.InRange(Up(things, 0), .8f, .97f);        // its tail is up
        for (int i = 0; i < 240; i++) { step(); Assert.Equal(0, things.Awake); }
    }

    /// <summary>And what it does when the other one has gone.</summary>
    void Falls(Movables things, Action<int> step, int steps = 600)
    {
        int woke = 0;
        for (int i = 0; i < steps; i++) { step(i); woke += things.Awake; }
        output.WriteLine($"up {Up(things, 0):F4}, lowest corner {Lowest(things, 0):F3} m, {woke} steps awake");
        Assert.InRange(Up(things, 0), .999f, 1.001f);
        Assert.InRange(Lowest(things, 0), .2f, .27f);    // of its body: it stands on its wheels
        Assert.Equal(0, things.Awake);
    }

    [Fact]
    public void A_car_on_the_hood_falls_when_the_player_drives_away()
    {
        var things = Tail();
        var car = new Car(Kei, new Level(), Rules) { Things = things };
        Rests(things, () => car.Advance(default, Frame));
        Falls(things, _ => car.Advance(new(-1, 0), Frame));
        Assert.True(car.Latest.Position.X < -10);
    }

    /// <summary>He gets another car, or none is there any more.</summary>
    [Theory, InlineData(true), InlineData(false)]
    public void A_car_on_the_hood_falls_when_the_players_car_is_gone(bool another)
    {
        var things = Tail();
        var car = new Hitter { Solid = Movables.Guest(Kei).Solid, At = Movables.Guest(Kei).Solid.Center, Turn = Quaternion.Identity, Mass = Kei.Mass, Inertia = 1.2f };
        void Step()
        {
            (car.Velocity, car.Turning) = (default, 0);  // it stands on its brakes
            things.Step(Frame, new Level(), default, ref car);
        }
        Rests(things, Step);
        car.Solid = another ? Solid.Box(1, 1, .2f) : null!;
        Falls(things, _ => Step());
    }

    /// <summary>Leaves: the other player isn't in the game any more. Creeps: so slowly that no step shows it.</summary>
    [Theory, InlineData("drives"), InlineData("creeps"), InlineData("leaves"), InlineData("disconnects")]
    public void A_car_on_the_hood_falls_when_another_player_goes_away(string how)
    {
        var things = Tail();
        things.SetGuests(Movables.Guest(Kei));
        int other = things.GuestAt(0);
        things.Drive(other, default, default, Quaternion.Identity, default);
        Rests(things, () => things.Step(Frame, new Level()));                 // the hit moves it, and then its own computer says that it stands there
        var (from, turn) = things.Place(other, default);
        void Step(Vector3 by, float speed = 0)
        {
            things.Settle(other);
            things.Drive(other, default, from + by, turn, new(speed, 0, 0));
            things.Step(Frame, new Level());
        }
        for (int i = 0; i < 120; i++) Step(default);
        Assert.Equal(0, things.Awake);
        if (how == "disconnects") things.SetGuests();
        if (how == "drives") Falls(things, i => Step(new(-.03f * i, 0, 0), -3.6f));
        else if (how == "creeps") Falls(things, i => Step(new(-.001f * i, 0, 0), -.12f), 3000);
        else if (how == "leaves") Falls(things, _ => Step(new(0, 0, Movables.Nowhere)));
        else Falls(things, _ => things.Step(Frame, new Level()));
    }

    /// <summary>Both sleep after the hit, and then the traffic drives on with the lower one, or takes it away.</summary>
    [Theory, InlineData(true), InlineData(false)]
    public void A_car_on_the_hood_falls_when_the_traffic_goes_on_with_the_lower_one(bool drives)
    {
        var things = Tail(new Placed("car", default, 0, 0));
        Rests(things, () => things.Step(Frame, new Level()));
        var (from, turn) = things.Place(1, default);
        Falls(things, i =>
        {
            // a hit of the one that falls stops it
            if (!things.IsAwake(1)) things.Drive(1, default, drives && i < 300 ? from - new Vector3(.03f * i, 0, 0) : new(0, 0, Movables.Nowhere), turn, new(drives ? -3.6f : 0, 0, 0));
            things.Step(Frame, new Level());
        });
    }

    /// <summary>Three crates on a box that is there no more: the lowest one wakes, and the others come down with it.</summary>
    [Fact]
    public void A_stack_comes_down_together()
    {
        var things = new Movables([.. Enumerable.Range(0, 4).Select(i => new Placed("crate", default, .7f * i, 0))], Things.Kinds);
        things.WakeAll();
        for (int i = 0; i < 600 && things.Awake > 0; i++) things.Step(Frame, new Level());
        Assert.Equal(0, things.Awake);
        things.Drive(0, default, new(50, 0, 0), Quaternion.Identity, default);
        for (int i = 0; i < 1200 && (i < 60 || things.Awake > 0); i++) things.Step(Frame, new Level());
        Assert.Equal(0, things.Awake);
        for (int i = 1; i < 4; i++) Assert.InRange(things.Place(i, default).At.Z, .7f * (i - 1) - .05f, .7f * (i - 1) + .05f);
    }

    /// <summary>A heap, and cars that the player's car stands beside, front and side. Nothing of it needs the player's car to stand.</summary>
    [Fact]
    public void What_stands_on_the_ground_sleeps_on_when_the_player_drives_away()
    {
        var things = new Movables([new("car", new(Kei.Length / 2 + 1.9f, 0), 0, 0), new("car", new(0, Kei.Width / 2 + .78f), 0, 0), new("crate", new(2, 5), 0, 0), new("crate", new(2, 5.75f), 0, 0), new("crate", new(2, 5.4f), .7f, 0)], Things.Kinds);
        things.WakeAll();
        var car = new Car(Kei, new Level(), Rules) { Things = things };
        int steps = 0;
        for (; steps < 1200 && things.Awake > 0; steps++) car.Advance(default, Frame);
        output.WriteLine($"asleep after {steps} steps");
        Assert.InRange(steps, 1, 200);
        int woke = 0;
        for (int i = 0; i < 480; i++) { car.Advance(new(i < 120 ? 0 : -1, 0), Frame); woke += things.Awake; }
        Assert.True(car.Latest.Position.X < -5);
        Assert.Equal(0, woke);
    }
}
