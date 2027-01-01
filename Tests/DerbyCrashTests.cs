using System.Numerics;
using CarPhysics;
using Online;
using Xunit;
using Xunit.Abstractions;

/// <summary>What one crash between two players' cars costs in the derby: each simulated by its own computer over a made-up network, as in BumpOnlineTests, with the round at the host.</summary>
public class DerbyCrashTests(ITestOutputHelper output)
{
    static readonly Derby Bowl = new(default, 41, 61);

    /// <summary>Player 0 drives at this speed into the side of player 1, who stands. What each told the host, and the health of both afterwards.</summary>
    (List<Knock> Rammer, List<Knock> Rammed, float[] Health) Ram(float speed, float gas = 0, float across = 0, double lag = .03)
    {
        var net = new OnlineTests.Net(lag);
        var host = new Host(net.Wire(1), OnlineTests.Files, "");
        var joining = OnlineTests.Join(net, host, 2);
        for (; !joining.Joined || net.Now < .5; net.Now += .02) { host.Step(net.Now); joining.Step(net.Now); }
        var (a, b) = (new BumpOnlineTests.Computer(host, default, 0, 0), new BumpOnlineTests.Computer(joining, new(12, -across * .2f), MathF.PI / 2, 0));
        void Frame() { net.Now += 1 / 60.0; a.Frame(net.Now); b.Frame(net.Now); }
        for (int i = 0; i < 90; i++) Frame();
        var round = Round.Begin(Bowl, [true, true])!;
        round.Step(Bowl.Counts);
        a.Car.Shove(new(speed, 0), default);
        if (across != 0) b.Car.Shove(new(0, across), default);
        a.Drives = _ => new(gas, 0);
        for (int i = 0; i < 4; i++) Frame();                            // the shove itself is a blow
        a.Blows.Clear(); b.Blows.Clear();
        var told = new[] { new List<Knock>(), new List<Knock>() };
        for (int i = 0; i < 180; i++)
        {
            Frame();
            foreach (var (c, n) in new[] { (a, 0), (b, 1) })
            {
                foreach (var blow in c.Blows)
                {
                    var k = Knock.From(new(blow.Way.X, blow.Way.Y), blow.Speed, c.Others.Touched());
                    told[n].Add(k);
                    float before = round.Health[n];
                    round.Knocked(n, k);
                    output.WriteLine($"{i / 60f:F2} s player {n}: blow {blow.Speed:F1} m/s, knock by {k.By} {Event.FaceOf(k.Way)} {k.Speed:F1} m/s, health {before:F3} > {round.Health[n]:F3} (other {round.Health[1 - n]:F3})");
                }
                c.Blows.Clear();
            }
            round.Step(1 / 60f);
        }
        output.WriteLine($"{speed} m/s gas {gas} across {across} lag {lag}: rammer told {told[0].Count}, rammed told {told[1].Count}, health {round.Health[0]:F3} {round.Health[1]:F3}; one side hit by the rules costs {(speed - Derby.Harmless) * Derby.PerSpeed:F3}");
        return (told[0], told[1], [.. round.Health]);
    }

    [Theory, InlineData(10), InlineData(20), InlineData(30)]
    public void One_crash_into_a_side_costs_what_its_speed_says_once(float speed)
    {
        var (_, rammed, health) = Ram(speed);
        float once = (speed - Derby.Harmless) * Derby.PerSpeed;
        Assert.NotEmpty(rammed);
        Assert.Equal(1, health[0]);                                     // the nose that rams takes nothing
        Assert.InRange(1 - health[1], once * .7f, once * 1.05f);
    }
}
