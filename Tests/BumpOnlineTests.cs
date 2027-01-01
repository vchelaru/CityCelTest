using System.Numerics;
using CarPhysics;
using CityCelTest;
using Online;
using Xunit;
using Xunit.Abstractions;

/// <summary>Two players' cars hit each other, each simulated by its own computer, over a made-up network.</summary>
public class BumpOnlineTests(ITestOutputHelper output)
{
    static readonly CarValues Kei = CarValues.Parse(Recording.Read("cars", "kei.txt"));
    static readonly Handling World = Handling.Parse(Recording.Read("handling.txt"));

    internal sealed class Flat : IWorld
    {
        public Vector2 PushOut(Vector2 c, float r) => Vector2.Zero;
        public (float, Surface) GroundAt(Vector2 p) => (0, Surface.Road);
    }

    internal sealed class Computer
    {
        public readonly Party Party;
        public readonly Car Car;
        public readonly OtherCars Others;
        public readonly List<Blow> Blows = [];
        public Func<double, DriverInput> Drives = _ => default;
        double _time;

        public Computer(Party party, Vector2 at, float heading, float speed, IEnumerable<Placed>? placed = null)
        {
            Party = party;
            Car = new(Kei, new Flat(), World) { Things = new Movables(placed ?? [], Things.Kinds), Struck = Blows.Add, Stepped = _ => Others!.Move() };
            Car.Place(at, heading);
            if (speed != 0) Car.Shove(speed * new Vector2(MathF.Cos(heading), MathF.Sin(heading)), new(0, 0));
            Blows.Clear();
            Others = new(party, Car);
        }

        public void Frame(double now)
        {
            Others.Begin(_time);
            double seconds = now - _time;
            _time = now;
            Party.Step(now);
            while (Party.Next(out var h)) if (h.Kind == Kind.Shove) Others.Take(h.From, h.Data);
            Car.Advance(Drives(now), seconds);
            var (s, m) = (Car.State, Car.Motion);
            Party.Drives(new((double)s.Origin.X + s.Position.X, (double)s.Origin.Y + s.Position.Y, s.Height, s.Heading, s.Pitch, s.Roll, s.Stands, new(m.Velocity, 0), m.Turning, s.WheelAngle, s.WheelSpin, default, 0, false, 0));
        }

        public Vector2 At => Car.State.InWorld;
        public Vector2? Sees(int other) => Others.Seen(other) is { } p ? new((float)p.X, (float)p.Y) : null;
    }

    /// <summary>For some seconds. Jump: the farthest that a car is shown to move in a frame, beyond what a car does. Shakes: how often the own cars were thrown to and fro.</summary>
    void Run(double lag, double jitter, double lost, (Vector2 At, float Heading, float Speed, DriverInput Input) a, (Vector2 At, float Heading, float Speed, DriverInput Input) b, double seconds = 4)
    {
        var net = new OnlineTests.Net(lag, jitter, lost);
        var host = new Host(net.Wire(1), OnlineTests.Files, "");
        var joining = OnlineTests.Join(net, host, 2);
        for (; !joining.Joined || net.Now < .5; net.Now += .02) { host.Step(net.Now); joining.Step(net.Now); }
        var (A, B) = (new Computer(host, a.At, a.Heading, 0), new Computer(joining, b.At, b.Heading, 0));
        for (double end = net.Now + 1.5; net.Now < end; net.Now += 1 / 60.0) { A.Frame(net.Now); B.Frame(net.Now); }
        A.Car.Shove(a.Speed * new Vector2(MathF.Cos(a.Heading), MathF.Sin(a.Heading)), default);
        B.Car.Shove(b.Speed * new Vector2(MathF.Cos(b.Heading), MathF.Sin(b.Heading)), default);
        (A.Drives, B.Drives) = (_ => a.Input, _ => b.Input);
        float fastA = 0, fastB = 0, jump = 0, shakes = 0, inside = 0;
        var (sawA, sawB) = (B.Sees(0)!.Value, A.Sees(1)!.Value);
        var (vA, vB) = (A.Car.Motion.Velocity, B.Car.Motion.Velocity);
        var (dA, dB) = (Vector2.Zero, Vector2.Zero);
        double began = net.Now, next = 0;
        for (; net.Now < began + seconds; net.Now += 1 / 60.0)
        {
            A.Frame(net.Now); B.Frame(net.Now);
            var (seeA, seeB) = (B.Sees(0)!.Value, A.Sees(1)!.Value);
            if (net.Now > began + .4) jump = Math.Max(jump, Math.Max((seeA - sawA).Length(), (seeB - sawB).Length()) - Math.Max(a.Speed, b.Speed) / 60);
            (sawA, sawB) = (seeA, seeB);
            var (nA, nB) = (A.Car.Motion.Velocity, B.Car.Motion.Velocity);
            var (cA, cB) = (nA - vA, nB - vB);
            if (cA.Length() > .5f) { if (Vector2.Dot(cA, dA) < 0) shakes++; dA = cA; }
            if (cB.Length() > .5f) { if (Vector2.Dot(cB, dB) < 0) shakes++; dB = cB; }
            (vA, vB) = (nA, nB);
            if (net.Now < began + .1) { A.Blows.Clear(); B.Blows.Clear(); }                  // of the start
            else (fastA, fastB) = (Math.Max(fastA, nA.Length()), Math.Max(fastB, nB.Length()));
            inside = Math.Max(inside, Math.Max(Kei.Length - (A.At - seeB).Length(), Kei.Length - (B.At - seeA).Length()));
            if (net.Now - began >= next) { next += .25; output.WriteLine($"{net.Now - began:F2}: A {A.At.X:F2},{A.At.Y:F2} v {nA.X:F1},{nA.Y:F1} sees B {seeB.X:F2},{seeB.Y:F2} | B {B.At.X:F2},{B.At.Y:F2} v {nB.X:F1},{nB.Y:F1} sees A {seeA.X:F2},{seeA.Y:F2}"); }
        }
        output.WriteLine($"blows A {string.Join(" ", A.Blows.Select(x => $"{x.Speed:F1}"))} | B {string.Join(" ", B.Blows.Select(x => $"{x.Speed:F1}"))}; fast {fastA:F1} {fastB:F1}, jump {jump:F2}, shakes {shakes}, inside {inside:F2}, apart {(A.At - B.Sees(0)!.Value).Length():F2} {(B.At - A.Sees(1)!.Value).Length():F2}");
        // both got a hit, about as hard, nobody was thrown or shaken, and both see the same in the end
        float hardA = A.Blows.Max(x => x.Speed), hardB = B.Blows.Max(x => x.Speed), most = Math.Max(a.Speed, b.Speed);
        Assert.InRange(hardA / hardB, .6f, 1.7f);
        Assert.True(a.Input.Throttle > 0 || Math.Max(fastA, fastB) < most + 1.5f, $"{fastA} and {fastB} m/s");
        Assert.InRange(jump, 0, .25f);
        Assert.InRange(shakes, 0, 1);
        Assert.True((A.At - B.Sees(0)!.Value).Length() < .5f && (B.At - A.Sees(1)!.Value).Length() < .5f);
    }

    public static TheoryData<double, double, double> Nets => new() { { .002, 0, 0 }, { .05, .02, .03 }, { .1, .03, .03 } };

    [Theory, MemberData(nameof(Nets))]
    public void Into_a_standing_car(double lag, double jitter, double lost) => Run(lag, jitter, lost, (default, 0, 15, default), (new(15, 0), 0, 0, default));

    [Theory, MemberData(nameof(Nets))]
    public void Into_a_standing_car_at_120(double lag, double jitter, double lost) => Run(lag, jitter, lost, (default, 0, 33, default), (new(30, 0), 0, 0, default));

    [Theory, MemberData(nameof(Nets))]
    public void Head_on(double lag, double jitter, double lost) => Run(lag, jitter, lost, (default, 0, 15, default), (new(30, 0), MathF.PI, 15, default));

    [Theory, MemberData(nameof(Nets))]
    public void Pushing_for_long(double lag, double jitter, double lost) => Run(lag, jitter, lost, (default, 0, 0, new(1, 0)), (new(5, .2f), 0, 0, default), 5);

    [Theory, MemberData(nameof(Nets))]
    public void Side_by_side(double lag, double jitter, double lost) => Run(lag, jitter, lost, (default, .12f, 14, new(.5f, 0)), (new(0, 3), -.12f, 14, new(.5f, 0)));

    [Theory, MemberData(nameof(Nets))]
    public void Into_its_side(double lag, double jitter, double lost) => Run(lag, jitter, lost, (default, 0, 15, default), (new(15, -8), MathF.PI / 2, 8, default));

    /// <summary>Hit from behind by 10 m/s, a player's car turns no more than one that just stands there, and dead center hardly.</summary>
    [Theory, InlineData(0), InlineData(.4f), InlineData(.9f)]
    public void A_hit_from_behind_turns_it_no_more_than_a_parked_car(float aside)
    {
        const float speed = 10;
        var things = new Movables([new("carbody", new(8, aside), 0, 0)], Things.Kinds);
        var car = new Car(Kei, new Flat(), World) { Things = things };
        car.Place(default, 0);
        car.Shove(new(speed, 0), default);
        var net = new OnlineTests.Net(.05);
        var host = new Host(net.Wire(1), OnlineTests.Files, "");
        var joining = OnlineTests.Join(net, host, 2);
        for (; !joining.Joined || net.Now < .5; net.Now += .02) { host.Step(net.Now); joining.Step(net.Now); }
        var (a, b) = (new Computer(host, default, 0, 0), new Computer(joining, new(8, aside), 0, 0));
        void Frame() { net.Now += 1 / 60.0; a.Frame(net.Now); b.Frame(net.Now); }
        for (int i = 0; i < 60; i++) Frame();
        a.Car.Shove(new(speed, 0), default);
        float parked = 0, player = 0;
        for (int i = 0; i < 90; i++)
        {
            car.Advance(default, 1 / 60.0);
            Frame();
            var ahead = Vector3.Transform(Vector3.UnitX, things.Place(0, default).Turn);
            (parked, player) = (Math.Max(parked, MathF.Abs(MathF.Atan2(ahead.Y, ahead.X))), Math.Max(player, MathF.Abs(b.Car.State.Heading)));
        }
        Assert.InRange(b.Car.Motion.Velocity.X, 2, 6);
        Assert.InRange(player, 0, parked + .03f);
    }

    /// <summary>R while the two push each other: the things begin again, and the other car is still where it is.</summary>
    [Fact]
    public void The_other_car_stays_when_the_things_begin_again()
    {
        var net = new OnlineTests.Net(.02);
        var host = new Host(net.Wire(1), OnlineTests.Files, "");
        var joining = OnlineTests.Join(net, host, 2);
        for (; !joining.Joined || net.Now < .5; net.Now += .02) { host.Step(net.Now); joining.Step(net.Now); }
        var (a, b) = (new Computer(host, new(500, 300), 0, 0), new Computer(joining, new(506, 300), 0, 0));
        void Frame() { net.Now += 1 / 60.0; a.Frame(net.Now); b.Frame(net.Now); }
        for (int i = 0; i < 60; i++) Frame();
        a.Car.Shove(new(9, 0), default);
        for (int i = 0; i < 60 && !a.Car.Things!.IsAwake(a.Car.Things.GuestAt(1)); i++) Frame();
        Assert.True(a.Car.Things!.IsAwake(a.Car.Things.GuestAt(1)));
        a.Car.Things.Reset();
        a.Car.Place(new(480, 300), 0);
        for (int i = 0; i < 30; i++)
        {
            Frame();
            Assert.InRange((a.Sees(1)!.Value - b.At).Length(), 0, 1.5f);
        }
    }

    [Fact]
    public void A_hit_that_only_the_other_computer_saw_arrives_once()
    {
        var net = new OnlineTests.Net(.02);
        var host = new Host(net.Wire(1), OnlineTests.Files, "");
        var joining = OnlineTests.Join(net, host, 2);
        for (; !joining.Joined || net.Now < .5; net.Now += .02) { host.Step(net.Now); joining.Step(net.Now); }
        var (a, b) = (new Computer(host, new(-7, 3), 0, 0), new Computer(joining, new(6, 0), 0, 0));
        void Run(double seconds) { for (double end = net.Now + seconds; net.Now < end; net.Now += 1 / 60.0) { a.Frame(net.Now); b.Frame(net.Now); } }
        Run(1);
        a.Car.Shove(new(9, 0), default);                                                       // past the other one
        Run(1);
        for (int i = 0; i < 3; i++) host.Say(Kind.Shove, new Shove(1, new(5, 0), new(-1.6f, 0)).Bytes());
        host.Say(Kind.Shove, new Shove(2, new(0, 30), default).Bytes());                       // for somebody else
        Run(.2);
        Assert.InRange(b.Car.Motion.Velocity.X, 3.5f, 5);
        Assert.InRange(Assert.Single(b.Blows).Speed, 4.5f, 5.5f);
        // made up, while both stand
        a.Car.Place(new(6, 3), 0);
        b.Car.Place(new(6, 0), 0);
        Run(1.5);
        b.Blows.Clear();
        for (int i = 0; i < 30; i++) { host.Say(Kind.Shove, new Shove(1, new(0, 40), default).Bytes()); Run(.15); b.Car.Place(new(6, 0), 0); }
        Assert.NotEmpty(b.Blows);
        Assert.All(b.Blows, x => Assert.InRange(x.Speed, 0, 5));
        Assert.Null(Shove.Read([1, 0, 0, 0, 0, 0, 0, 0, 0]));
        Assert.Null(Shove.Read(new byte[8]));
    }
}
