using System.Numerics;
using CarPhysics;
using CityCelTest;
using Online;
using PlanePhysics;
using Xunit;
using Xunit.Abstractions;

/// <summary>One player flies a plane, and the computer of another one shows it.</summary>
public class PlaneOnlineTests(ITestOutputHelper output)
{
    static readonly CarValues Kei = CarValues.Parse(Recording.Read("cars", "kei.txt"));
    static readonly Handling World = Handling.Parse(Recording.Read("handling.txt"));

    [Fact]
    public void A_plane_arrives_as_it_was()
    {
        var bytes = new byte[Pose.Size];
        var w = new Writer(bytes);
        var p = new Pose(1000, 2000, 812.5f, 1, -.2f, .7f, new(-.9f, .8f), new(50, 20, -6), .3f, -1, .75f, default, 1 / 3f, false, 7) { Flies = true };
        p.Write(ref w);
        var r = new Reader(bytes);
        var q = Pose.Read(ref r);
        Assert.Equal((true, false, 812.5f, .75f, 0, false), (q.Flies, q.Away, q.Height, q.Spin, q.Signal, q.Brakes));
        Assert.True(Vector2.Distance(p.Stands, q.Stands) < .001f && MathF.Abs(q.WheelAngle + 1) < .001f);
        Assert.Equal(.75f, q.Later(.2f).Spin);                                                          // the power doesn't grow with the way, as a car's wheels do
    }

    /// <summary>A car changes to a plane, which turns in a circle far above the ground, is away for a moment as before a crash, stands again where it began, and is a car again.</summary>
    [Theory, InlineData(.002, 0, 0), InlineData(.08, .03, .03)]
    public void It_is_seen_to_fly_smoothly_and_gone_before_a_crash(double lag, double jitter, double lost)
    {
        var net = new OnlineTests.Net(lag, jitter, lost);
        var host = new Host(net.Wire(1), OnlineTests.Files, "");
        var joining = OnlineTests.Join(net, host, 2);
        for (; !joining.Joined || net.Now < .5; net.Now += .02) { host.Step(net.Now); joining.Step(net.Now); }
        OtherCars? others = null;
        var things = new Movables([], Things.Kinds);
        var car = new Car(Kei, new BumpOnlineTests.Flat(), World) { Things = things, Stepped = _ => others!.Move() };
        car.Place(new(0, -30), 0);
        others = new(host, car);
        const float speed = 50, round = 250;
        double began = net.Now, was = net.Now;
        Pose Told(double t)
        {
            var on = new Pose(8, 0, 0, 0, 0, 0, default, default, 0, 0, 0, default, 0, false, 1);
            if (t < 1) return on;
            if (t > 9) return on with { Put = 4 };
            if (t > 7) return on with { Flies = true, Put = 3 };
            float a = (float)(t - 1) * speed / round;
            return new(round * MathF.Sin(a), round - round * MathF.Cos(a), 300 + 5 * (float)(t - 1), a, -.1f, .7f, new(.2f, 0), new(speed * MathF.Cos(a), speed * MathF.Sin(a), 5), speed / round, 0, 1, default, 0, false, 2) { Flies = true, Away = t > 6 };
        }
        float jump = 0, off = 0;
        int flew = 0, hid = 0;
        Pose? before = null;
        for (; net.Now < began + 11; net.Now += 1 / 60.0)
        {
            double t = net.Now - began;
            host.Step(net.Now);
            joining.Step(net.Now);
            joining.Drives(Told(t));
            others.Begin(was);
            car.Advance(default, net.Now - was);
            was = net.Now;
            host.Drives(new(0, -30, 0, 0, 0, 0, default, default, 0, 0, 0, default, 0, false, 0));
            var seen = others.Seen(1);
            if (t is > 1.5 and < 5.9)
            {
                flew++;
                Assert.True(seen is { Flies: true, Height: > 290 }, $"at {t:F2}: {seen}");
                if (before is { } b) jump = Math.Max(jump, new Vector3((float)(seen!.Value.X - b.X), (float)(seen.Value.Y - b.Y), seen.Value.Height - b.Height).Length());
                if (t > 2) off = Math.Max(off, MathF.Abs(new Vector2((float)seen!.Value.X, (float)seen.Value.Y - round).Length() - round));
            }
            if (t is > 6.4 and < 6.9) { hid++; Assert.True(seen == null && others.Hides(1), $"at {t:F2}: {seen}"); }
            if (t is > 7.5 and < 8.9) Assert.True(seen is { Flies: true, Height: < 1 } && !others.Hides(1), $"at {t:F2}: {seen}");
            if (t > 9.5) Assert.True(seen is { Flies: false }, $"at {t:F2}: {seen}");
            before = seen;
        }
        output.WriteLine($"{flew} frames, most in one {jump:F2} m, off its circle by {off:F2} m");
        Assert.True(flew > 200 && hid > 20);
        Assert.InRange(jump, speed / 60 * .8f, speed / 60 * 1.6f);
        Assert.InRange(off, 0, 1.5f);
        Assert.InRange(Vector2.Distance(car.State.InWorld, new(0, -30)), 0, .5f);                       // nothing of it touched the car below
    }

    /// <summary>A house whose wall is at x = 0, 60 m wide and 20 m high.</summary>
    sealed class House : IWorld
    {
        public (float Height, Surface Surface) GroundAt(Vector2 p) => (0, Surface.Grass);
        public Vector2 PushOut(Vector2 c, float r) => PushOut(c, r, 0);
        public Vector2 PushOut(Vector2 c, float r, float height)
        {
            if (height > 20) return default;
            var d = c - Vector2.Clamp(c, new(0, -30), new(40, 30));
            return d == Vector2.Zero ? new(-r - c.X, 0) : d.Length() < r ? d / d.Length() * (r - d.Length()) : default;
        }
    }

    /// <summary>A plane flies into a house at 50 m/s. Its computer tells that it is away so many seconds before, and the others, close by or far off and with a delay, never see it touch the house.
    /// Then it stands 3 km away, at once. third: a second guest looks, to whom it comes by way of the host.</summary>
    [Theory]
    [InlineData(.05, .2, 30, false), InlineData(.1, .2, 30, false), InlineData(.1, .2, 800, false), InlineData(.1, 0, 30, false)]
    [InlineData(.05, .2, 30, true), InlineData(.1, .2, 30, true), InlineData(.1, 0, 800, true)]
    public void Nobody_sees_it_hit_a_house_and_it_never_glides_to_its_new_place(double lag, double before, float watcher, bool third)
    {
        var net = new OnlineTests.Net(lag, .01, .02);
        var host = new Host(net.Wire(1), OnlineTests.Files, "");
        var flies = OnlineTests.Join(net, host, 2);
        var looks = third ? OnlineTests.Join(net, host, 3) : null;
        for (; !flies.Joined || looks is { Joined: false } || net.Now < .5; net.Now += .02) { host.Step(net.Now); flies.Step(net.Now); looks?.Step(net.Now); }
        Party sees = looks is { } l ? l : host;
        OtherCars? others = null;
        var car = new Car(Kei, new House(), World) { Things = new Movables([], Things.Kinds), Stepped = _ => others!.Move() };
        car.Place(new(-watcher, -60), 0);
        others = new(sees, car);
        const float speed = 50, hits = 3;
        double began = net.Now, was = net.Now;
        float nose = PlaneValues.Cessna172.Parts.Max(p => p.At.X);
        Pose Told(double t) => t > hits + .6
            ? new Pose(-3000, 500, 0, 1, 0, 0, default, default, 0, 0, 0, default, 0, false, 2) { Flies = true }
            : new Pose(-nose + speed * (Math.Min(t, hits) - hits), 0, 10, 0, 0, 0, default, t < hits ? new(speed, 0, 0) : default, 0, 0, 1, default, 0, false, 1) { Flies = true, Away = t > hits - before };
        double deepest = -1e9, seenLast = 0, back = 0;
        for (; net.Now < began + 6; net.Now += 1 / 60.0)
        {
            double t = net.Now - began;
            host.Step(net.Now);
            flies.Step(net.Now);
            looks?.Step(net.Now);
            flies.Drives(Told(t));
            others.Begin(was);
            car.Advance(default, net.Now - was);
            was = net.Now;
            sees.Drives(new(-watcher, -60, 0, 0, 0, 0, default, default, 0, 0, 0, default, 0, false, 0));
            if (looks != null) host.Drives(new(-900, -60, 0, 0, 0, 0, default, default, 0, 0, 0, default, 0, false, 0));
            if (t < 1 || others.Seen(flies.Number) is not { } seen) continue;
            if (seen.Put == 1) (deepest, seenLast) = (Math.Max(deepest, seen.X + nose), t);
            else
            {
                if (back == 0) back = t;
                Assert.InRange(Math.Abs(seen.X + 3000) + Math.Abs(seen.Y - 500), 0, .1);
            }
            Assert.True(seen.Put == 2 || seen.X < 1, $"between the two places at {t:F2}: {seen}");
        }
        output.WriteLine($"seen last {seenLast - hits:F2} s after the hit, its nose {deepest:F1} m from the wall, back after {back - hits:F2} s");
        Assert.InRange(deepest, -60, 0);
        Assert.InRange(back, hits + .6, hits + 1.2);
    }
}
