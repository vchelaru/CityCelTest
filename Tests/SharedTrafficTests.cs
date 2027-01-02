using System.Numerics;
using CarPhysics;
using CityCelTest;
using Online;
using Traffic;
using Xunit;
using Xunit.Abstractions;
using Link = Traffic.Link;
using Player = Traffic.Player;

/// <summary>One traffic for several players, each at a computer of their own, over a made-up network in the tiny town.</summary>
public class SharedTrafficTests(ITestOutputHelper output)
{
    internal sealed class Computer
    {
        public readonly Party Party;
        public readonly Car Car;
        public Cars Cars;
        public readonly SharedTraffic Shared;
        public readonly List<int> Renewed = [];
        public readonly Dents Dents = new();
        public readonly Dictionary<int, int> Bent = [];                  // how many hits each car shows
        public DriverInput Input;
        readonly OtherCars _others;
        double _time;

        public Computer(Party party, int cars, Vector2 at, float heading, bool parts = false)
        {
            var set = TinyTown.Settings(cars, 1);
            var things = new Movables(parts ? Things.Parts.Concat(Cars.Bodies(set)) : Cars.Bodies(set), Things.Kinds);
            Cars = new(new RoadMap(TinyTown.Region), set, things) { World = TinyTown.Ground };
            Party = party;
            Car = new(TinyTown.Read("kei"), TinyTown.Ground, TinyTown.Rules) { Things = things, Stepped = _ => { Shared!.Move(Cars); _others!.Move(); } };
            Car.Place(at, heading);
            _others = new(party, Car);
            Shared = new(party, Car, _others, Dents) { Renewed = (c, hits, _) => { Renewed.Add(c.Number); Bent[c.Number] = hits.Count; }, Bent = (c, _) => Bent[c.Number]++ };
        }

        byte _put;
        public void Place(Vector2 at, float heading, float height = 0)
        {
            _put++;
            if (height == 0) Car.Place(at, heading); else Car.Place(at, heading, height);
        }

        public bool Hit(int number)
        {
            bool may = Shared.Hit(Cars.All[number], new(new(1, 0, .5f), new(-1, 0, 0), 5, 1, 1, null));
            if (may) Bent[number]++;
            return may;
        }

        /// <summary>As H does: another traffic, and all cars whole.</summary>
        public void Again(int cars)
        {
            Car.Things!.Reset();
            Cars = new(new RoadMap(TinyTown.Region), TinyTown.Settings(cars, 1), Car.Things) { World = TinyTown.Ground };
            Bent.Clear();
            if (Party is Host) Dents.Clear();
        }

        public void Frame(double now)
        {
            _others.Begin(_time);
            Shared.Begin(_time);
            double seconds = now - _time;
            _time = now;
            Party.Step(now);
            while (Party.Next(out var h))
            {
                if (h.Kind == Kind.Dent) Shared.Take(h);
                if (h.Kind == Kind.Mends) Shared.Mend(h);
                if (h.Kind == Kind.Comes) Shared.Tell(h.From);
            }
            Car.Advance(Input, seconds);
            var (s, m) = (Car.State, Car.Motion);
            Party.Drives(new((double)s.Origin.X + s.Position.X, (double)s.Origin.Y + s.Position.Y, s.Height, s.Heading, s.Pitch, s.Roll, s.Stands, new(m.Velocity, 0), m.Turning, s.WheelAngle, s.WheelSpin, default, 0, false, _put));
        }
    }

    internal static (OnlineTests.Net, Computer[]) Begin(int cars, double lag, double lost, params (Vector2 At, float Heading)[] at) => Begin(cars, lag, lost, false, at);

    /// <summary>parts: there is room for parts that fall off the cars.</summary>
    internal static (OnlineTests.Net, Computer[]) Begin(int cars, double lag, double lost, bool parts, params (Vector2 At, float Heading)[] at)
    {
        var net = new OnlineTests.Net(lag, lag / 5, lost);
        var host = new Host(net.Wire(1), OnlineTests.Files, "");
        List<Party> all = [host];
        for (int i = 1; i < at.Length; i++) all.Add(OnlineTests.Join(net, host, 1 + i));
        for (; net.Now < 1; net.Now += .02) foreach (var p in all) p.Step(net.Now);
        return (net, [.. all.Select((p, i) => new Computer(p, cars, at[i].At, at[i].Heading, parts))]);
    }

    internal static void Run(OnlineTests.Net net, Computer[] all, double seconds, Action? each = null)
    {
        for (double end = net.Now + seconds; net.Now < end; net.Now += 1 / 60.0) { foreach (var c in all) c.Frame(net.Now); each?.Invoke(); }
    }

    internal static double Apart(TrafficCar a, TrafficCar b) => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));

    [Theory, InlineData(.002, 0), InlineData(.1, .03)]
    public void All_see_the_same_cars_and_they_move_evenly(double lag, double lost)
    {
        var (net, all) = Begin(40, lag, lost, (new(65, 50), 0), (new(60, 45), 0), (new(150, 40), 0));
        Run(net, all, 4);
        var before = new (double X, double Y, byte Came)[all.Length, 40];
        double worst = 0, jump = 0, clock = 0;
        int seen = 0;
        long sent = all[0].Party.Sent, began = all[1].Party.Sent;
        Run(net, all, 20, () =>
        {
            for (int k = 1; k < all.Length; k++)
            {
                clock = Math.Max(clock, Math.Abs(all[k].Cars.Seconds - all[0].Cars.Seconds));
                foreach (var c in all[k].Cars.All)
                {
                    var (x, y, came) = before[k, c.Number];
                    before[k, c.Number] = (c.X, c.Y, c.Came);
                    var there = all[0].Cars.All[c.Number];
                    if (c.Doing == Doing.Away || there.Doing == Doing.Away || (there.Came & 3) != (c.Came & 3) && c.Came != came) continue;
                    if (came == c.Came && x != 0) jump = Math.Max(jump, Math.Sqrt((c.X - x) * (c.X - x) + (c.Y - y) * (c.Y - y)) - c.Speed / 60);
                    if (Apart(c, there) > 50) continue;                  // it has just come into the world again there
                    worst = Math.Max(worst, Apart(c, there) - there.Speed * (lag * 1.3 + .15));
                    seen++;
                }
            }
        });
        output.WriteLine($"seen {seen}, wrong {worst:F2} m, jump {jump:F2} m, clock {clock:F3} s, host sends {(all[0].Party.Sent - sent) / 20 / 2} bytes/s to each, guest {(all[1].Party.Sent - began) / 20}");
        // its dents have to stay on a car as long as the host has the same one
        foreach (var c in all[1..]) Assert.InRange(c.Renewed.Count, 0, all[0].Renewed.Count);
        foreach (var c in all) Assert.Equal(all[0].Cars.All.Count(o => o.Doing != Doing.Away), c.Cars.All.Count(o => o.Doing != Doing.Away), 2.0);
        Assert.InRange(worst, 0, 1.5);
        Assert.InRange(jump, 0, .25);
        Assert.InRange(clock, 0, .1);
    }

    sealed class Mountain : IWorld
    {
        public Vector2 PushOut(Vector2 center, float radius) => default;
        public (float, Surface) GroundAt(Vector2 point) => (341, Surface.Road);
    }

    /// <summary>The host's car stands on a mountain and the guest drives in the valley, as in mark 88: every car hung 5.6 m over the road there, because the news of it reach only 327 m up and down.</summary>
    [Fact]
    public void Cars_stand_on_the_road_however_high_the_host_is()
    {
        var (net, all) = Begin(20, .03, 0, (new(65, 50), 0), (new(60, 45), 0));
        all[0].Car.World = new Mountain();
        all[0].Place(new(65, 50), 0, 341);
        int seen = 0;
        float worst = 0;
        Run(net, all, 3, () =>
        {
            foreach (var c in all[1].Cars.All) if (c.Doing != Doing.Away) (seen, worst) = (seen + 1, Math.Max(worst, MathF.Abs(c.Height - TinyTown.Ground.GroundAt(new((float)c.X, (float)c.Y), c.Height + .5f).Height)));
        });
        output.WriteLine($"seen {seen}, at most {worst:F3} m from the road");
        Assert.Equal(341, all[0].Car.Latest.Height, .1f);
        Assert.True(seen > 500, $"seen {seen}");
        Assert.InRange(worst, 0, .05f);
    }

    /// <summary>Whoever hits a car of the traffic, all see it pushed to the same place, and later it drives on.</summary>
    [Theory, InlineData(0, .03), InlineData(1, .03), InlineData(1, .1)]
    public void A_car_that_somebody_hits_is_pushed_for_all(int who, double lag)
    {
        var (net, all) = Begin(1, lag, .02, (new(100, 60), 0), (new(110, 60), 0));
        var way = Lane(all[0].Cars, 45);
        var at = way.At(way.Closest(45, 0).S);
        all[0].Cars.Put(all[0].Cars.All[0], way.Closest(45, 0).S, 0, way);
        var hits = all[who].Car;
        all[who].Place(new((float)(way.X + at.X) - 9, (float)(way.Y + at.Y) - .3f), 0, at.Z);
        Run(net, all, .3);
        Assert.Equal(all[0].Cars.All[0].Doing, all[1].Cars.All[0].Doing);
        hits.Shove(new(14, 0), default);
        var (a, b) = (all[0].Cars.All[0], all[1].Cars.All[0]);
        double from = a.X, most = 0, jump = 0, bx = b.X, by = b.Y;
        Vector2 slowest = new(99);
        Run(net, all, 2.5, () =>
        {
            most = Math.Max(most, Math.Max(a.X, b.X) - from);
            jump = Math.Max(jump, Math.Sqrt((b.X - bx) * (b.X - bx) + (b.Y - by) * (b.Y - by)));
            (bx, by) = (b.X, b.Y);
            slowest = Vector2.Min(slowest, hits.Motion.Velocity);
        });
        output.WriteLine($"pushed {most:F1} m, hitter down to {slowest.X:F1} m/s, now {a.Doing}/{b.Doing} by {a.By}/{b.By}, apart {Apart(a, b):F2} m, turned {a.Heading:F2}/{b.Heading:F2}, jump {jump:F2}");
        Assert.InRange(most, 1.5, 15);
        Assert.InRange(slowest.X, -1, 9);
        Assert.InRange(jump, 0, .3);
        // where it comes to lie
        var (apart, turned) = (99.0, 0f);
        Run(net, all, 3, () => { if (Apart(a, b) is var now && now < apart) (apart, turned) = (now, MathF.Abs(MathF.IEEERemainder(a.Heading - b.Heading, MathF.Tau))); });
        output.WriteLine($"lies {apart:F3} m apart, turned {turned:F3}");
        Assert.InRange(apart, 0, .03);
        Assert.InRange(turned, 0, .02f);
        all[who].Place(new(110, 45), 0);
        Run(net, all, 25);
        output.WriteLine($"later {a.Doing}/{b.Doing} {a.Why}, by {a.By}/{b.By}, {a.X:F1} and {b.X:F1}");
        Assert.Equal((Doing.Driving, 0), (a.Doing, a.By));
        Assert.InRange(Apart(a, b), 0, 8);
    }

    /// <summary>A car that stands on the main road, and somebody who has just driven into it from behind.</summary>
    static (TrafficCar At, TrafficCar There) Ram(OnlineTests.Net net, Computer[] all, int who, float speed = 14)
    {
        var way = Lane(all[0].Cars, 45);
        float s = way.Closest(45, 0).S;
        var at = way.At(s);
        all[0].Cars.Put(all[0].Cars.All[0], s, 0, way);
        all[who].Place(new((float)(way.X + at.X) - 9, (float)(way.Y + at.Y) - .3f), 0, at.Z);
        Run(net, all, .3);
        all[who].Car.Shove(new(speed, 0), default);
        return (all[0].Cars.All[0], all[1].Cars.All[0]);
    }

    /// <summary>How often a car came into the world is counted by every computer for itself: what a guest did before, and what it missed, must not matter.</summary>
    [Theory, InlineData("alone"), InlineData("R"), InlineData("away")]
    public void The_host_lets_a_guest_push_a_car(string before)
    {
        var (net, all) = Begin(1, .03, .02, (new(100, 60), 0), (new(110, 60), 0));
        var guest = all[1];
        void Back() { guest.Car.Things!.Reset(); guest.Cars.Reset(); }
        if (before == "alone")
            for (int i = 0; i < 120 * 60 || (guest.Cars.All[0].Came & 3) != 2; i++) { if (i % 3000 == 2999) Back(); guest.Cars.Move(new(100, 60, 0, 0, 3, 1.5f, default)); }
        Run(net, all, .5);
        if (before == "R") { Back(); Run(net, all, .5); }
        if (before == "away")
            for (int i = 0; i < 2; i++)
            {
                guest.Place(new(1300, 60), 0);
                Run(net, all, 4);
                Assert.Equal(Doing.Away, guest.Cars.All[0].Doing);
                guest.Place(new(110, 60), 0);
                Run(net, all, .5);
            }
        var (a, b) = Ram(net, all, 1);
        Assert.NotEqual(a.Came & 3, b.Came & 3);
        bool given = false;
        Run(net, all, 1, () => given |= a.By == 1);
        Assert.True(given);
        Assert.InRange(b.X, 48, 65);
        Assert.InRange(Apart(a, b), 0, 1.5);
    }

    /// <summary>All show as many hits on a car as the host, whoever saw them and whatever happened since.</summary>
    [Theory, InlineData("many"), InlineData("later"), InlineData("away"), InlineData("H there"), InlineData("H here"), InlineData("R there"), InlineData("others")]
    public void All_see_the_same_dents(string then)
    {
        var (net, all) = Begin(then == "many" ? 2 : 1, .03, .02, (new(100, 60), 0), (new(110, 60), 0));
        var (host, guest) = (all[0], all[1]);
        if (then == "later")                                             // hit before anybody joined
        {
            Run(net, all[..1], .1);
            host.Dents.Keep(0, host.Cars.All[0].Came, new Bump(new(1, 0, .5f), new(-1, 0, 0), 5, 1, 1, null).Bytes());
            host.Bent[0] = 1;
            var third = OnlineTests.Join(net, (Host)host.Party, 5);
            for (double end = net.Now + 1; net.Now < end; net.Now += 1 / 60.0) { host.Frame(net.Now); third.Step(net.Now); }
            var late = new Computer(third, 1, new(120, 60), 0);
            Run(net, [host, late], 1);
            Assert.Equal(1, late.Bent[0]);
            return;
        }
        Run(net, all, 1);
        guest.Place(new((float)host.Cars.All[0].X, (float)host.Cars.All[0].Y - 4), 0);
        Run(net, all, .3);
        for (int i = 0; i < 2; i++) { Assert.True(host.Hit(0)); Assert.True(guest.Hit(0)); }
        Run(net, all, .5);
        Assert.Equal((4, 4), (host.Bent[0], guest.Bent[0]));
        int should = 4;
        if (then == "many")                                              // faster than anybody may say, and more than one car takes
        {
            for (int i = 0; i < 160; i++) host.Hit(i < 80 ? 1 : 0);
            should = 60;
            Run(net, all, 8);
            Assert.Equal(60, guest.Bent[1]);
            Assert.False(guest.Hit(0));
        }
        if (then == "away")
        {
            guest.Place(new(1300, 60), 0);
            Run(net, all, 4);
            Assert.Equal(Doing.Away, guest.Cars.All[0].Doing);
            guest.Place(new(110, 60), 0);
        }
        if (then == "H there") guest.Again(1);
        if (then == "R there") { guest.Car.Things!.Reset(); guest.Cars.Reset(); guest.Bent.Clear(); }
        if (then == "H here") { host.Again(1); should = 0; }
        if (then == "others") { host.Cars.Reset(); should = 0; }
        Run(net, all, 1);
        Assert.Equal((should, should), (host.Bent[0], guest.Bent[0]));
        Assert.Equal(should, host.Dents.Of(0, host.Cars.All[0].Came).Count);
    }

    /// <summary>What a changed game could say: the host gives nobody a car that they can't have hit, or moves it as no car moves.</summary>
    [Theory, InlineData("near"), InlineData("far"), InlineData("high"), InlineData("elsewhere"), InlineData("fast"), InlineData("many"), InlineData("dent")]
    public void The_host_gives_only_what_somebody_can_have_hit(string what)
    {
        var (net, all) = Begin(what == "many" ? 16 : 1, .01, 0, (new(100, 60), 0), (new(110, 60), 0));
        var (host, cars) = (all[0], all[0].Cars.All);
        Run(net, all, 1);
        void Beside(TrafficCar c, float off) => all[1].Place(new((float)c.X, (float)c.Y - off), 0, c.Height);
        uint stamp = 1000000;
        void Says(TrafficCar c, double x, double y, float height)
        {
            var bytes = new byte[100];
            var w = new Writer(bytes);
            var head = new Moving.Head(stamp += 20, 0, (int)x, (int)y, (int)height);
            head.Write(ref w);
            new Moving(c.Number, Online.Does.Hit, 1, c.Came & 3, 1, x, y, height, 0, 0, 0, default, 0, 0).Write(ref w, head);
            host.Party.OfTraffic!(1, w.Written.ToArray());
        }
        all[1].Party.AboutTraffic = null;                                // it says only this
        var c = cars[0];
        Beside(c, what is "far" or "dent" ? 60 : 4);
        if (what == "elsewhere") all[1].Place(new((float)c.X + 40, (float)c.Y - 4), 0, c.Height);                  // beside the place, and not the car
        Run(net, all, .3);
        if (what == "dent")
        {
            all[1].Hit(0);
            Run(net, all, .3);
            Assert.Empty(host.Dents.Of(0, c.Came));
            return;
        }
        if (what == "many")
        {
            var way = Lane(host.Cars, 45);
            float s = way.Closest(45, 0).S;
            for (int i = 0; i < 16; i++) host.Cars.Put(cars[i], s - 20 + i * 2.5f, 0, way);
            Beside(cars[0], 4);
            Run(net, all, .1);
            for (int i = 0; i < 16; i++) Says(cars[i], cars[i].X, cars[i].Y, cars[i].Height);
            Assert.Equal(12, cars.Count(o => o.By == 1));
            return;
        }
        Says(c, c.X + (what == "elsewhere" ? 40 : 0), c.Y, c.Height);
        Assert.Equal(what is "far" or "elsewhere" ? 0 : 1, c.By);
        double x = c.X, y = c.Y;
        if (what == "high")
        {
            float ground = c.Height, most = 0;
            for (int i = 1; i <= 180; i++) { Says(c, x, y, ground + i * .7f); Run(net, all, 1 / 60.0); most = Math.Max(most, c.Height - ground); }
            Assert.InRange(most, 20, 75);                                // 126 without a limit
        }
        if (what != "fast") return;
        for (int i = 1; i <= 60; i++) { Says(c, x + i * 4, y, c.Height); Run(net, all, 1 / 60.0); }                            // 240 m/s
        Assert.InRange(c.X - x, 0, 100);
    }

    /// <summary>What a real player does is never refused: at 120 km/h into the first of five that stand in a row, with a bad line. All of them end up in the same places.</summary>
    [Theory, InlineData(.01, 0), InlineData(.1, .03)]
    public void A_guest_rams_a_row_at_120(double lag, double lost)
    {
        var (net, all) = Begin(5, lag, lost, (new(100, 60), 0), (new(110, 60), 0));
        var way = Lane(all[0].Cars, 45);
        float s = way.Closest(45, 0).S;
        for (int i = 0; i < 5; i++) all[0].Cars.Put(all[0].Cars.All[i], s + i * 5.5f - 11, 0, way);
        var at = way.At(s - 11);
        all[1].Place(new((float)(way.X + at.X) - 12, (float)(way.Y + at.Y) - .3f), 0, at.Z);
        Run(net, all, .3 + 2 * lag);
        all[1].Car.Shove(new(33, 0), default);
        var (given, hit, wrong) = (new bool[5], new bool[5], 0.0);
        Run(net, all, 6, () =>
        {
            for (int i = 0; i < 5; i++)
            {
                var (a, b) = (all[0].Cars.All[i], all[1].Cars.All[i]);
                given[i] |= a.By == 1;
                hit[i] |= all[1].Car.Things!.IsAwake(b.Body);
                if (a.Doing != Doing.Away && b.Doing != Doing.Away) wrong = Math.Max(wrong, Apart(a, b));
            }
        });
        output.WriteLine($"hit {string.Join(" ", hit)}, given {string.Join(" ", given)}, at most {wrong:F1} m apart; now {string.Join(" ", Enumerable.Range(0, 5).Select(i => $"{all[0].Cars.All[i].X:F1}/{all[1].Cars.All[i].X:F1}"))}");
        Assert.True(hit.Count(h => h) >= 3);
        Assert.Equal(hit, given);
    }

    /// <summary>A packet that comes twice or too late changes nothing.</summary>
    [Fact]
    public void Old_news_of_a_car_is_not_heard()
    {
        var (net, all) = Begin(1, .03, 0, (new(100, 60), 0), (new(110, 60), 0));
        var write = all[1].Party.AboutTraffic!;
        List<byte[]> said = [];
        all[1].Party.AboutTraffic = (to, most) => { var b = write(to, most); if (b.Length > 0) said.Add(b.ToArray()); return b; };
        var (a, b) = Ram(net, all, 1);
        for (int i = 0; i < 300 && (said.Count < 10 || a.By != 0 || all[1].Car.Things!.IsAwake(b.Body)); i++) Run(net, all, .015);
        Run(net, all, 1);
        var (x, y) = (a.X, a.Y);
        Assert.Equal(0, a.By);
        foreach (var old in said[..5]) all[0].Party.OfTraffic!(1, old);
        Assert.Equal(0, a.By);
        Assert.Equal((x, y), (a.X, a.Y));
    }

    [Theory, InlineData(.01), InlineData(.1)]
    public void The_host_can_push_a_car_that_a_guest_is_moving(double lag)
    {
        var (net, all) = Begin(1, lag, .03, (new(100, 60), 0), (new(110, 60), 0));
        var (a, b) = Ram(net, all, 1);
        for (int i = 0; i < 100 && a.By != 1; i++) Run(net, all, .015);
        Assert.Equal(1, a.By);
        // from the side
        all[0].Place(new((float)a.X + 1, (float)a.Y - 4), MathF.PI / 2, a.Height);
        all[0].Car.Shove(new(0, 12), default);
        double y = a.Y;
        int owner = 1;
        Run(net, all, .6, () => { if (owner == 1) owner = a.By; });
        output.WriteLine($"pushed {a.Y - y:F1} m by {a.By}, there {b.Y - y:F1} m");
        Assert.Equal(0, owner);
        Assert.InRange(a.Y - y, 1, 9);
        double apart = 99;
        Run(net, all, 4, () => apart = Math.Min(apart, Apart(a, b)));
        Assert.InRange(apart, 0, .05);
        Assert.Equal(0, a.By);
    }

    /// <summary>Stuck between the two, it isn't taken from one to the other and back for ever.</summary>
    [Theory, InlineData(0), InlineData(.3)]
    public void A_car_between_two_that_stand_comes_to_rest(double turned)
    {
        var (net, all) = Begin(1, .01, 0, (new(100, 60), 0), (new(110, 60), 0));
        var (a, b) = Ram(net, all, 1, 9);
        Run(net, all, .8);
        all[0].Place(new((float)a.X + 5, (float)a.Y + .4f), MathF.PI + (float)turned, a.Height);
        all[0].Car.Shove(new(-6, 0), default);
        all[1].Input = new(.5f, 0);
        Run(net, all, 2);
        all[1].Input = default;
        Run(net, all, 2);
        int awake = 0, changes = 0, by = a.By;
        Run(net, all, 3, () =>
        {
            if (all[0].Car.Things!.IsAwake(a.Body) || a.By != 0) awake++;
            if (a.By != by) changes++;
            by = a.By;
        });
        output.WriteLine($"awake in {awake} of 180 frames, {changes} times to another; gaps {a.X - all[1].Car.Latest.InWorld.X:F2} and {all[0].Car.Latest.InWorld.X - a.X:F2}");
        Assert.Equal(0, awake);
    }

    [Fact]
    public void A_car_falls_and_rolls_on_when_its_player_is_lost()
    {
        var (net, all) = Begin(1, .03, 0, (new(100, 60), 0), (new(110, 60), 0));
        var (a, b) = Ram(net, all, 1);
        for (int i = 0; i < 100 && a.By != 1; i++) Run(net, all, .015);
        // up into the air there, and that is the last of it
        var (things, origin) = (all[1].Car.Things!, Car.Near(new((float)b.X, (float)b.Y)));
        things.Settle(b.Body);
        things.Drive(b.Body, origin, new((float)b.X - origin.X, (float)b.Y - origin.Y, b.Height + 1.5f), Quaternion.Identity, new(5, 0, 3));
        things.Let(b.Body, 0);
        Run(net, all, .15);
        double x = a.X;
        Assert.True(a.Height > 1);
        Run(net, all[..1], 5);
        output.WriteLine($"from {x:F1} to {a.X:F1}, {a.Height:F2} m high, {a.Doing}");
        Assert.Equal(0, a.By);
        Assert.InRange(a.X - x, 2, 20);
        Assert.InRange(a.Height, -.2, .4);
    }

    internal static Link Lane(Cars cars, float x) => cars.Map.Hub(0).Links.First(l => l.Kind == LinkKind.Lane && l.Road == "Omote" && l.Way(l.Length / 2).X > .9f && l.Closest(x, 0).Far < 6 && l.X + l.At(0).X < x - 2 && l.X + l.At(l.Length).X > x + 8);

    /// <summary>Two hit the same car, one after the other: it ends up in one place.</summary>
    [Fact]
    public void Two_hit_the_same_car()
    {
        var (net, all) = Begin(1, .05, .03, (new(100, 60), 0), (new(110, 60), 0), (new(120, 60), 0));
        var way = Lane(all[0].Cars, 45);
        var at = way.At(way.Closest(45, 0).S);
        var c = all[0].Cars.All[0];
        all[0].Cars.Put(c, way.Closest(45, 0).S, 0, way);
        Run(net, all, .5);
        foreach (var (who, wait) in new[] { (1, .4), (2, .4), (0, .4), (2, 3) })
        {
            all[who].Place(new((float)c.X - 8, (float)c.Y + .2f), 0, at.Z);
            all[who].Car.Shove(new(13, 0), default);
            Run(net, all, wait);
            all[who].Place(new(100 + who * 10, 60), 0);
            Run(net, all, .2);
        }
        double apart = 99;
        Run(net, all, 4, () => apart = Math.Min(apart, all.Max(o => Apart(o.Cars.All[0], c))));
        output.WriteLine($"apart by {apart:F3}");
        Assert.InRange(apart, 0, .03);
        Assert.Equal(0, c.By);
    }

    /// <summary>One is closer to the town than the other. Cars that came for the other counted as those of the closer one, who had too many then, so they went and came all the time.</summary>
    [Fact]
    public void Cars_between_two_players_stay()
    {
        var set = TinyTown.Settings(20, 1);
        (set.ComeAt, set.GoAt) = (500, 900);
        var things = new Movables(Cars.Bodies(set), Things.Kinds);
        var cars = new Cars(new RoadMap(TinyTown.Region), set, things) { World = TinyTown.Ground };
        void Go(double seconds) { for (double t = 0; t < seconds; t += Car.Step) cars.Move(new(400, 490, .3f, 0, 3, 1.5f, default), [new(400, -600, .3f, 0, 3, 1.5f, default)]); }
        Go(10);
        int[] was = [.. cars.All.Select(c => (int)c.Came)];
        Go(20);
        int came = cars.All.Sum(c => c.Came - was[c.Number]), there = cars.All.Count(c => c.Doing != Doing.Away);
        output.WriteLine($"{there} there, {came} came in 20 s");
        Assert.InRange(there, 5, 20);
        Assert.InRange(came, 0, 5);
    }

    /// <summary>Two who are far from each other share the cars out, and one who jumps finds some at once, none of them before anybody's eyes.</summary>
    [Fact]
    public void Everybody_has_cars_around()
    {
        var set = TinyTown.Settings(20, 1);
        (set.ComeAt, set.GoAt) = (250, 330);
        var things = new Movables(Cars.Bodies(set), Things.Kinds);
        var cars = new Cars(new RoadMap(TinyTown.Region), set, things) { World = TinyTown.Ground };
        Player At(double x, double y) => new(x, y, .3f, 0, 3, 1.5f, default);
        void Go(double seconds, params Player[] others) { for (double t = 0; t < seconds; t += Car.Step) cars.Move(At(65, 50), others); }
        int Near(double x, double y) => cars.All.Count(c => c.Doing != Doing.Away && Math.Abs(c.X - x) + Math.Abs(c.Y - y) < 300);
        Go(5);
        Assert.Equal(0, Near(760, 30));
        int here = Near(65, 50);
        Go(5, At(70, 50));                                              // beside the first one: nothing to do
        Assert.InRange(Near(65, 50), here - 3, 20);
        var came = cars.All.Select(c => c.Came).ToArray();
        Go(1, At(760, 30));
        output.WriteLine($"{here} before, then {Near(65, 50)} and {Near(760, 30)}");
        Go(30, At(760, 30));
        output.WriteLine($"30 s later {Near(65, 50)} and {Near(760, 30)}");
        Assert.InRange(Near(760, 30), 5, 14);
        Assert.InRange(Near(65, 50), 5, 14);
        Go(60);
        Assert.InRange(Near(65, 50), 10, 20);
    }

    [Fact]
    public void What_others_say_about_the_traffic_may_be_anything()
    {
        var (net, all) = Begin(20, .01, 0, (new(65, 50), 0), (new(60, 45), 0));
        Run(net, all, 2);
        var luck = new Random(2);
        foreach (var c in all)
            for (int i = 0; i < 20000; i++)
            {
                var bytes = new byte[luck.Next(0, 300)];
                luck.NextBytes(bytes);
                c.Party.OfTraffic!(1 - c.Party.Number, bytes);
            }
        Run(net, all, 6);
        foreach (var c in all) Assert.All(c.Cars.All, o => Assert.True(double.IsFinite(o.X + o.Y + o.Height + o.Heading + o.Speed)));
        int same = all[0].Cars.All.Count(c => all[1].Cars.All[c.Number] is var o && c.Doing == o.Doing && Apart(c, o) < 5);
        Assert.InRange(same, 17, 20);
    }

    [Fact]
    public void A_car_arrives_as_it_was()
    {
        var head = new Moving.Head(123456, 789, 4000, -2000, 30);
        foreach (var m in new[] {
            new Moving(7, Online.Does.Drives, -1, 3, 0, 4012.345, -2600.001, 31.25f, 2, .05f, 0, default, 0, .3f),
            new Moving(199, Online.Does.Hit, 0, 1, 2, 3999.5, -1999.25, 28, -3, .7f, 3, new(3, -4, 1), 2.5f, 0),
            new Moving(12, Online.Does.Lies, 1, 2, Party.Players - 1, 3990, -2010, 29, 1, 0, 0, default, 0, 0) })                // moved by the sixth player: its number has a byte of its own
        {
            var bytes = new byte[100];
            var w = new Writer(bytes);
            head.Write(ref w);
            m.Write(ref w, head);
            Assert.Equal(Moving.Head.Size + m.Size, w.Count);
            var r = new Reader(w.Written);
            Assert.Equal(head, Moving.Head.Read(ref r));
            var n = Moving.Read(ref r, head, _ => 2)!.Value;
            Assert.True(r.Ok && r.Left == 0);
            Assert.Equal((m.Number, m.Does, m.Signal, m.Came, m.By), (n.Number, n.Does, n.Signal, n.Came, n.By));
            Assert.True(Math.Abs(m.X - n.X) + Math.Abs(m.Y - n.Y) < .003 && MathF.Abs(m.Height - n.Height) < .01f && MathF.Abs(m.Heading - n.Heading) < .001f && MathF.Abs(m.Pitch - n.Pitch) < .005f && MathF.Abs(m.Roll - n.Roll) < .001f);
            Assert.True(Vector3.Distance(m.Velocity, n.Velocity) < .02f && MathF.Abs(m.Steer - n.Steer) < .01f);
        }
    }

    /// <summary>The world as a computer in the game has it: made around its own car only. Elsewhere there is no town, and the ground is far below the road.</summary>
    sealed class Around(Func<Vector2> car, IWorld all, Vector2 origin = default) : IWorld
    {
        const float Reach = 900, Below = -340;
        bool Has(Vector2 p) => Vector2.Distance(origin + p, car()) < Reach;
        public Vector2 PushOut(Vector2 c, float r) => Has(c) ? all.PushOut(c, r) : default;
        public Vector2 PushOut(Vector2 c, float r, float height) => Has(c) ? all.PushOut(c, r, height) : default;
        public (float, Surface) GroundAt(Vector2 p) => Has(p) ? all.GroundAt(p) : (Below, Surface.Grass);
        public GroundPoint GroundAt(Vector2 p, float below) => Has(p) ? all.GroundAt(p, below) : new(Below, Surface.Grass);
        public IWorld From(Vector2 to) => new Around(car, all.From(to), origin + to);
    }

    /// <summary>
    /// A computer far away, where the world has no ground under the car that a guest pushes, hears of its dent and lets the part fall there too. The part
    /// touched the car and woke it, and with no ground under it there the car fell, for everybody.
    /// </summary>
    [Theory, InlineData(0), InlineData(2)]
    public void A_part_that_falls_off_far_from_a_computer_drops_no_car_through_the_road(int far)
    {
        var (net, all) = Begin(1, .03, .02, true, (new(100, 60), 0), (new(110, 60), 0), (new(105, 55), 0));
        var (a, b) = Ram(net, all, 1, 0);
        var away = all[far];
        away.Place(new(2000, 60), 0);
        var world = new Around(() => away.Car.Latest.InWorld, TinyTown.Ground);
        (away.Car.World, away.Cars.World) = (world, world);
        Run(net, all, 1);
        all[1].Car.Shove(new(14, 0), default);
        float lowest = 0, there = 0;
        bool thrown = false;
        double t0 = net.Now;
        Run(net, all, 20, () =>
        {
            var c = away.Cars.All[0];
            if (!thrown && net.Now - t0 > 1 && c.Doing != Doing.Away)
            {
                var things = away.Car.Things!;
                int part = Enumerable.Range(0, things.Count).First(i => things.Begins(i).Kind == Things.Part);
                var origin = Car.Near(new((float)c.X, (float)c.Y));
                things.Throw(new(part, new(1.7f, .2f, .4f), 4, origin, new((float)c.X - origin.X, (float)c.Y - origin.Y, c.Height + .3f), Quaternion.Identity, new(1, 0, 1), default));
                thrown = true;
            }
            if (b.Doing != Doing.Away) lowest = Math.Min(lowest, b.Height);
            if (a.Doing != Doing.Away) there = Math.Min(there, a.Height);
        });
        output.WriteLine($"lowest for the guest {lowest:F2} m, at the host {there:F2} m, now {a.Doing}/{b.Doing} by {a.By}/{b.By}");
        Assert.True(thrown);
        Assert.InRange(lowest, -.5, 0);
        Assert.InRange(there, -.5, 0);
    }
}
