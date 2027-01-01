using System.Numerics;
using CarPhysics;
using CityCelTest;
using Online;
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
}
