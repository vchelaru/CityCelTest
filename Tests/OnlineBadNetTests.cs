using System.Numerics;
using CarPhysics;
using CityCelTest;
using Damage;
using Online;
using Traffic;
using Xunit;
using Xunit.Abstractions;
using Link = Traffic.Link;

/// <summary>Two and three players whose packets come late, unevenly, twice, in another order or not at all, and whose clocks aren't the same. Everything but the drawing is the game's own.</summary>
public class OnlineBadNetTests(ITestOutputHelper output)
{
    /// <summary>Lag and jitter: seconds one way. Lost and Twice: shares of the packets.</summary>
    sealed record Line(double Lag, double Jitter = 0, double Lost = 0, double Twice = 0);
    static readonly Dictionary<string, Line> Lines = new()
    {
        ["5 ms"] = new(.005), ["50 ms"] = new(.05), ["100 ms, 3 % lost"] = new(.1, .04, .03), ["200 ms, 10 % lost"] = new(.2, 0, .1), ["mixed up"] = new(.03, .12, .05, .3),
    };

    /// <summary>All computers and what is between them.</summary>
    sealed class Game
    {
        public readonly OnlineTests.Net Net;
        public readonly List<Computer> All = [];
        public readonly HashSet<int> Cut = [];                          // numbers of players whose line is dead
        readonly double _twice;
        readonly Random _luck = new(5);

        public Game(string line, IWorld? world, int cars, (Vector2 At, float Heading)[] at, double[]? clocks = null)
        {
            var l = Lines[line];
            (Net, _twice) = (new(l.Lag, l.Jitter, l.Lost), l.Twice);
            double Clock(int i) => clocks?[i] ?? 0;
            var host = new Host(new Wire(this, 0), OnlineTests.Files, "");
            List<Party> all = [host];
            for (int i = 1; i < at.Length; i++)
            {
                all.Add(Join(host, i));
                for (double end = Net.Now + 2; !((Joining)all[i]).Joined; Net.Now += .02) { Assert.True(Net.Now < end); for (int k = 0; k <= i; k++) all[k].Step(Net.Now + Clock(k)); }
            }
            for (double end = Net.Now + .5; Net.Now < end; Net.Now += .02) for (int k = 0; k < all.Count; k++) all[k].Step(Net.Now + Clock(k));
            for (int i = 0; i < all.Count; i++) All.Add(new(all[i], world, cars, at[i].At, at[i].Heading, Net.Now + Clock(i), Clock(i)));
        }

        public Joining Join(Party host, int i) => new(new Wire(this, i), OnlineTests.Net.Address(1), ((Host)host).Code, OnlineTests.Files, "", (ulong)i + 1);

        public void Run(double seconds, Action? each = null)
        {
            for (double end = Net.Now + seconds; Net.Now < end; Net.Now += 1 / 60.0) { foreach (var c in All) c.Frame(Net.Now); each?.Invoke(); }
        }

        /// <summary>number: of the computer. Its port is one more.</summary>
        sealed class Wire(Game game, int number) : IWire
        {
            readonly IWire _wire = game.Net.Wire(number + 1);
            public void Send(ReadOnlySpan<byte> packet, System.Net.SocketAddress to)
            {
                if (game.Cut.Contains(number)) return;
                _wire.Send(packet, to);
                if (game._luck.NextDouble() < game._twice) _wire.Send(packet, to);
            }
            public int Receive(Span<byte> packet, System.Net.SocketAddress from)
            {
                int n = _wire.Receive(packet, from);
                return n >= 0 && game.Cut.Contains(number) ? 0 : n;
            }
            public void Dispose() => _wire.Dispose();
        }
    }

    /// <summary>One player's game, without what is drawn. Without a world it is in the tiny town, with this many cars.</summary>
    sealed class Computer
    {
        public readonly Party Party;
        public readonly Car Car;
        public readonly OtherCars Others;
        public readonly Cars? Cars;
        public readonly SharedTraffic? Shared;
        public readonly Dents Dents = new();
        public readonly List<Hit> Blows = [];                           // of the own car
        public readonly Dictionary<int, List<Hit>> Hits = [];           // of each player's car, as told
        public readonly Dictionary<int, List<Hit>> Bent = [];           // of each car of the traffic, as shown
        public readonly Dictionary<int, (string Car, PaintLook? Look)> Looks = [];                      // of each player's car, as told
        public int Painted;                                             // how often somebody told of a look
        public DriverInput Input;
        public double Clock;                                            // from the time of the network to that of this computer
        double _time;
        byte _put;

        public Computer(Party party, IWorld? world, int cars, Vector2 at, float heading, double now, double clock)
        {
            (Party, Clock, _time) = (party, clock, now);
            var set = TinyTown.Settings(cars, 1);
            var things = new Movables(world == null ? Cars.Bodies(set) : [], Things.Kinds);
            if (world == null) Cars = new(new RoadMap(TinyTown.Region), set, things) { World = TinyTown.Ground };
            Car = new(TinyTown.Read("kei"), world ?? TinyTown.Ground, TinyTown.Rules) { Things = things, Struck = Struck, Stepped = _ => { Shared?.Move(Cars); Others!.Move(); } };
            Car.Place(at, heading);
            Others = new(party, Car);
            if (Cars == null) return;
            Shared = new(party, Car, Others, Dents)
            {
                Renewed = (c, hits, _) => Bent[c.Number] = [.. hits.Select(h => Of(Bump.Read(h)!.Value))],
                Bent = (c, b) => Bent[c.Number].Add(Of(b)),
            };
            for (int i = 0; i < cars; i++) Bent[i] = [];
            int first = things.Count - cars;
            things.Hurt = (body, b) =>
            {
                var hit = Of(b);
                if (things.Kind(body).Guided || hit.Speed <= hit.Harmless || body < first) return;
                if (Shared.Hit(Cars.All[body - first], new(b.At, b.Way, b.Speed, b.Wide, b.High, b.Slides))) Bent[body - first].Add(hit);
            };
        }

        static Hit Of(in Bump b) => new(b.At, b.Way, b.Speed, b.Wide, b.High, b.Slides);
        static Hit Of(in Blow b) => new(b.At, b.Way, b.Speed, b.Wide, b.High, b.Slides);

        void Struck(Blow b)
        {
            var hit = Of(b);
            Blows.Add(hit);
            if (hit.Speed > hit.Harmless) Party.Say(Kind.Hit, new Bump(b.At, b.Way, b.Speed, b.Wide, b.High, b.Slides).Bytes());
        }

        public void Place(Vector2 at, float heading, float height = 0)
        {
            _put++;
            Car.Place(at, heading, height);
        }

        /// <summary>It does nothing for so many s, as while its window is moved. loses: its clock stood too.</summary>
        public void Stand(double network, double seconds, bool loses)
        {
            _stands = network + seconds;
            if (loses) Clock -= seconds;
        }
        double _stands;

        public void Frame(double network)
        {
            if (network < _stands) return;
            double now = network + Clock, seconds = now - _time;
            Others.Begin(_time);
            Shared?.Begin(_time);
            _time = now;
            Party.Step(now);
            while (Party.Next(out var h)) Happens(h);
            Car.Advance(Input, seconds);
            Party.Drives(Now);
        }

        void Happens(in Happening h)
        {
            if (h.Kind == Kind.Shove) Others.Take(h.From, h.Data);
            else if (h.Kind == Kind.Comes) Shared?.Tell(h.From);
            else if (h.Kind == Kind.Dent) Shared?.Take(h);
            else if (h.Kind == Kind.Mends) Shared?.Mend(h);
            else if (h.Kind == Kind.Car) (Hits[h.From], Looks[h.From]) = ([], (System.Text.Encoding.UTF8.GetString(h.Data), null));
            else if (h.Kind == Kind.Paint) (Looks[h.From], Painted) = ((Looks[h.From].Car, Plan.Named(System.Text.Encoding.UTF8.GetString(h.Data))), Painted + 1);
            else if (h.Kind == Kind.Hit) (Hits.TryGetValue(h.From, out var all) ? all : Hits[h.From] = []).Add(Of(Bump.Read(h.Data)!.Value));
        }

        /// <summary>As CityGame.TellCar and TellPaint say it.</summary>
        public void Tell(string car, string look)
        {
            Party.Say(Kind.Car, OnlineTests.Text(car));
            Party.Say(Kind.Paint, OnlineTests.Text(look));
        }

        /// <summary>As CityGame.TellPose says it.</summary>
        public Pose Now
        {
            get
            {
                var (s, m) = (Car.State, Car.Motion);
                return new((double)s.Origin.X + s.Position.X, (double)s.Origin.Y + s.Position.Y, s.Height, s.Heading, s.Pitch, s.Roll, s.Stands, new(m.Velocity, m.Rising), m.Turning,
                    s.WheelAngle, s.WheelSpin, s.Wheels - new Vector4(s.Height), s.Held, false, _put);
            }
        }

        public Vector2 At => Car.State.InWorld;
        public Vector2 Sees(int other) => Others.Seen(other) is { } p ? new((float)p.X, (float)p.Y) : new(float.NaN);
        public void Push(float speed) => Car.Shove(speed * new Vector2(MathF.Cos(Car.State.Heading), MathF.Sin(Car.State.Heading)), default);
    }

    static float Turned(double a, double b) => MathF.Abs(MathF.IEEERemainder((float)(a - b), MathF.Tau));

    // ------------------------------------------------------------ players who ram each other
    static readonly Dictionary<string, (Vector2 At, float Heading, float Speed, float Gas)[]> Rams = new()
    {
        ["head on"] = [(default, 0, 15, 0), (new(30, .3f), MathF.PI, 15, 0)],
        ["from behind"] = [(default, 0, 20, 0), (new(12, -.2f), 0, 8, 0)],
        ["into its side"] = [(default, 0, 15, 0), (new(15, -8), MathF.PI / 2, 8, 0)],
        ["leaning"] = [(default, 0, 2, 0), (new(5, .2f), MathF.PI, 0, 0)],
        ["nose to nose, both push"] = [(default, 0, 2, .6f), (new(5, .1f), MathF.PI, 2, .6f)],
        ["three"] = [(default, 0, 15, 0), (new(15, 0), .3f, 0, 0), (new(17, -14), MathF.PI / 2, 13, 0)],
        ["three in a row"] = [(default, 0, 18, 0), (new(14, .2f), 0, 0, 0), (new(18, -.1f), 0, 0, 0)],
    };

    public static TheoryData<string, string> EachRam()
    {
        var all = new TheoryData<string, string>();
        foreach (string how in Rams.Keys) foreach (string line in Lines.Keys) all.Add(how, line);
        return all;
    }

    [Theory, MemberData(nameof(EachRam))]
    public void Players_who_ram_each_other_end_up_in_the_same_places(string how, string line) => Ram(how, line);

    /// <summary>cut: s before they meet that the last player's line is dead, for how long.</summary>
    void Ram(string how, string line, (double Before, double Long)? cut = null, double[]? clocks = null)
    {
        var ram = Rams[how];
        var game = new Game(line, new BumpOnlineTests.Flat(), 0, [.. ram.Select(r => (r.At, r.Heading))], clocks);
        var all = game.All;
        int n = all.Count;
        game.Run(1.5);
        for (int i = 0; i < n; i++) { all[i].Push(ram[i].Speed); all[i].Input = new(ram[i].Gas, 0); }
        game.Run(.1);                                                   // the push of the start is no hit
        foreach (var c in all) c.Blows.Clear();
        float Energy() => all.Sum(c => c.Car.Motion.Velocity.LengthSquared()) / 2;
        float begins = Energy(), energy = 0, fast = 0, jump = 0, before = ram.Max(r => r.Speed);
        int shakes = 0;
        var speeds = all.Select(c => c.Car.Motion.Velocity).ToArray();
        var last = new Vector2[n];
        var saw = new Vector2[n, n];
        for (int i = 0; i < n; i++) for (int k = 0; k < n; k++) saw[i, k] = all[i].Sees(k);
        double began = game.Net.Now;
        Vector2[] stood = [];
        float moved = 0;
        void Watch(bool ends)
        {
            if (cut is var (start, seconds)) { if (game.Net.Now - began >= start && game.Net.Now - began < start + seconds) game.Cut.Add(n - 1); else game.Cut.Clear(); }
            energy = Math.Max(energy, Energy());
            for (int i = 0; i < n; i++)
            {
                var v = all[i].Car.Motion.Velocity;
                var change = v - speeds[i];
                if (change.Length() > .5f) { if (Vector2.Dot(change, last[i]) < 0) shakes++; last[i] = change; }
                speeds[i] = v;
                fast = Math.Max(fast, v.Length());
                for (int k = 0; k < n; k++)
                {
                    if (i == k) continue;
                    var sees = all[i].Sees(k);
                    if (game.Net.Now - began > .4) jump = Math.Max(jump, (sees - saw[i, k]).Length() - before / 60);
                    saw[i, k] = sees;
                    if (ends) moved = Math.Max(moved, (all[k].At - stood[k]).Length());
                }
            }
        }
        game.Run(6, () => Watch(false));
        float after = Energy();
        stood = [.. all.Select(c => c.At)];
        game.Run(1, () => Watch(true));
        float apart = 0, turned = 0, across = all.Max(c => MathF.Abs(Vector2.Dot(c.Car.Motion.Velocity, new(-MathF.Sin(c.Car.State.Heading), MathF.Cos(c.Car.State.Heading)))));
        for (int i = 0; i < n; i++)
            for (int k = 0; k < n; k++)
            {
                if (i == k) continue;
                apart = Math.Max(apart, (all[i].Sees(k) - all[k].At).Length());
                turned = Math.Max(turned, Turned(all[i].Others.Seen(k)!.Value.Heading, all[k].Car.State.Heading));
            }
        output.WriteLine($"{how}, {line}: fast {fast:F1} of {before}, energy {begins:F0} -> most {energy:F0}, then {after:F0}; shakes {shakes}, jump {jump:F2}, apart {apart:F2}, turned {turned:F2}, moved {moved:F2}, slides {across:F2}; blows {string.Join(" | ", all.Select(c => string.Join(" ", c.Blows.Select(b => $"{b.Speed:F1}"))))}");
        bool pushes = ram.Any(r => r.Gas > 0);
        if (!pushes) Assert.InRange(energy, 0, begins * 1.02f + .1f);   // none comes from nowhere
        Assert.InRange(fast, 0, before + (pushes ? 2.5f : .5f));
        Assert.InRange(shakes, 0, 2 * n);
        if (cut == null) Assert.InRange(jump, 0, .25f);                 // m that a car is seen to move in a frame, beyond what any does
        Assert.InRange(apart, 0, .5f);
        Assert.InRange(turned, 0, .1f);
        Assert.InRange(across, 0, .3f);                                 // nobody slides on after 7 s
        Assert.All(all, c => Assert.True(how == "leaning" || c.Blows.Count > 0));
    }

    /// <summary>Crashes that once made a car faster than any had been, by up to 17 m/s: from all sides into the middle.</summary>
    [Theory, InlineData("200 ms, 10 % lost", 65), InlineData("200 ms, 10 % lost", 133), InlineData("200 ms, 10 % lost", 142), InlineData("100 ms, 3 % lost", 41), InlineData("100 ms, 3 % lost", 116), InlineData("5 ms", 48)]
    public void Nobody_is_thrown_by_a_crash_that_two_computers_see_differently(string line, int seed)
    {
        var luck = new Random(seed);
        float Of(float a, float b) => a + (b - a) * (float)luck.NextDouble();
        int n = 2 + seed % 2;
        var at = Enumerable.Range(0, n).Select(_ => { float to = Of(0, 6.28f), heading = to + MathF.PI + Of(-.1f, .1f); return (new Vector2(MathF.Cos(to), MathF.Sin(to)) * Of(14, 18), heading); }).ToArray();
        var speeds = at.Select(_ => Of(8, 20)).ToArray();
        var game = new Game(line, new BumpOnlineTests.Flat(), 0, at);
        game.Run(1);
        for (int i = 0; i < n; i++) game.All[i].Push(speeds[i]);
        float fast = 0;
        game.Run(6, () => fast = Math.Max(fast, game.All.Max(c => c.Car.Motion.Velocity.Length())));
        output.WriteLine($"{fast:F1} m/s, {speeds.Max():F1} before");
        Assert.InRange(fast, 0, speeds.Max() + 1.5f);
    }

    // ------------------------------------------------------------ several players and one car of the traffic
    /// <summary>Where the players are from a car that stands on the main road, m ahead of it and to its left, and how they are turned. Each drives at it.</summary>
    static readonly Dictionary<string, (Vector2 Off, float Heading, float Speed)[]> Strikes = new()
    {
        ["host and guest, both ends"] = [(new(-9, -.3f), 0, 14), (new(9.7f, .3f), MathF.PI, 14)],
        ["host behind, guest beside"] = [(new(-9, -.3f), 0, 14), (new(.5f, -8), MathF.PI / 2, 12)],
        ["guest a moment later"] = [(new(-9, -.3f), 0, 14), (new(11, .3f), MathF.PI, 14)],
        ["two guests, both ends"] = [(new(0, 40), 0, 0), (new(-9, -.3f), 0, 14), (new(9.7f, .3f), MathF.PI, 14)],
        ["two guests, a moment later"] = [(new(0, 40), 0, 0), (new(-9, -.3f), 0, 14), (new(.5f, -10), MathF.PI / 2, 12)],
        ["all three"] = [(new(.5f, -8), MathF.PI / 2, 12), (new(-9, -.3f), 0, 14), (new(9.7f, .3f), MathF.PI, 14)],
    };

    public static TheoryData<string, string> EachStrike()
    {
        var all = new TheoryData<string, string>();
        foreach (string how in Strikes.Keys) foreach (string line in Lines.Keys) all.Add(how, line);
        return all;
    }

    [Theory, MemberData(nameof(EachStrike))]
    public void A_car_that_several_hit_ends_up_the_same_for_all(string how, string line) => Strike(how, line);

    /// <summary>The last player hits it, and nothing is heard of that one for a while, or never again. The host has it back, and all who are there see the same.</summary>
    [Theory]
    [InlineData("two guests, both ends", .15, 1), InlineData("two guests, both ends", .4, 3), InlineData("two guests, both ends", .3, 0)]
    [InlineData("host and guest, both ends", .15, 1), InlineData("host and guest, both ends", .5, 3), InlineData("guest a moment later", .3, 0)]
    [InlineData("two guests, a moment later", .25, 1.5), InlineData("two guests, a moment later", .1, 3), InlineData("all three", .4, 0)]
    public void Who_hits_a_car_and_is_lost_leaves_it_the_same_for_all(string how, double after, double gone)
    {
        foreach (string line in new[] { "5 ms", "50 ms", "100 ms, 3 % lost" })
            Strike(how, line, gone == 0
                ? [(after, (game, last) => { last.Party.Dispose(); game.All.Remove(last); })]
                : [(after, (game, _) => game.Cut.Add(game.All.Count - 1)), (after + gone, (game, _) => game.Cut.Clear())]);
    }

    /// <summary>then: what the last player does, that many s after the start.</summary>
    void Strike(string how, string line, (double After, Action<Game, Computer> Does)[]? then = null)
    {
        var hits = Strikes[how];
        var game = new Game(line, null, 1, [.. hits.Select((_, i) => (new Vector2(100, 60 + 4 * i), 0f))]);
        var all = game.All;
        var host = all[0];
        var way = host.Cars!.Map.Hub(0).Links.Where(l => l.Kind == LinkKind.Lane && l.Road == "Omote" && l.Way(l.Length / 2).X > .9f).MinBy(l => l.Closest(45, 0).Far)!;
        float s = way.Closest(45, 0).S;
        var at = way.At(s);
        host.Cars.Put(host.Cars.All[0], s, 0, way);
        for (int i = 0; i < all.Count; i++) all[i].Place(new((float)(way.X + at.X) + hits[i].Off.X, (float)(way.Y + at.Y) + hits[i].Off.Y), hits[i].Heading, at.Z);
        game.Run(.6 + Lines[line].Lag * 2);
        for (int i = 0; i < all.Count; i++) all[i].Push(hits[i].Speed);
        double began = game.Net.Now;
        int next = 0;
        double moved = 0;
        var stood = new Vector2(float.NaN);
        var c = host.Cars.All[0];
        var by = new List<int> { c.By };
        game.Run(12, () =>
        {
            if (next < then?.Length && game.Net.Now - began >= then[next].After) then[next++].Does(game, all[^1]);
            if (by[^1] != c.By) by.Add(c.By);
            // later it tries to drive on every now and then, and gets some cm on
            if (c.Doing == Doing.Hit && !((new Vector2((float)c.X, (float)c.Y) - stood).Length() < .5f && c.By == 0)) (stood, moved) = (new((float)c.X, (float)c.Y), game.Net.Now - began);
        });
        double apart = all.Max(o => SharedTrafficTests.Apart(o.Cars!.All[0], c)) - c.Speed * Lines[line].Lag;          // later it drives on
        var shapes = all.Select(o => new CarDamage(DamageTests.Mirrors, o.Bent[0].Select(h => new CarDamage.Event(h, 0)))).ToArray();
        float bent = shapes.Max(d => d.Now.Zip(shapes[0].Now, (a, b) => (a - b).Length()).Max());
        bool parts = shapes.All(d => d.Off.Order().SequenceEqual(shapes[0].Off.Order()));
        output.WriteLine($"{how}, {line}: by {string.Join(" ", by)}, moved until {moved:F1} s, apart {apart:F2}; dents {string.Join("/", all.Select(o => o.Bent[0].Count))} shape {bent:F3} parts {parts}; now {string.Join("/", all.Select(o => $"{o.Cars!.All[0].Doing}"))}");
        Assert.InRange(moved, .1, 9);
        Assert.InRange(apart, -9, c.Doing == Doing.Hit ? .25 : 1);         // with a player's car in the way a guest's comes there only slowly
        Assert.Equal(0, c.By);
        Assert.All(all, o => Assert.Equal(c.Doing, o.Cars!.All[0].Doing));
        Assert.InRange(by.Count, 1, 7);                                 // it doesn't go from one to the other and back for ever
        Assert.NotEmpty(host.Bent[0]);
        foreach (var o in all) Assert.Equal(host.Bent[0], o.Bent[0]);   // in the same order, or they look different
        Assert.InRange(bent, 0, .0001f);
        Assert.True(parts);
    }

    // ------------------------------------------------------------ how it looks to the others
    /// <summary>A flat road, with a ramp from 60 m on if there is to be a jump: 1.6 m up in 10 m, and then nothing.</summary>
    sealed class Road(bool ramp, bool wall) : IWorld
    {
        public Vector2 PushOut(Vector2 c, float r) => wall && c.X > 60 - r ? new(60 - r - c.X, 0) : default;
        public (float, Surface) GroundAt(Vector2 p) => (GroundAt(p, 99).Height, Surface.Road);
        public GroundPoint GroundAt(Vector2 p, float below) => ramp && p.X is > 60 and < 70 ? new((p.X - 60) * .16f, Surface.Road, new(.16f, 0)) : new(0, Surface.Road, default);
    }

    /// <summary>What a driver does after 1 s at 25 m/s.</summary>
    static DriverInput Does(string what, double t) => what switch
    {
        "brakes" => new(-1, 0),
        "turns" => new(.4f, 1),
        "swerves" => new(.4f, Math.Sin(t * 5) > 0 ? 1 : -1),
        _ => default,
    };

    /// <summary>One drives, and another one beside the road sees it where it should be by now, or, from far away, where it was a moment ago. jump: m in a frame beyond its speed. off: m from where it really is.</summary>
    [Theory]
    [InlineData("brakes"), InlineData("turns"), InlineData("swerves"), InlineData("jumps"), InlineData("crashes")]
    public void Others_see_a_car_move_evenly_and_close_to_where_it_is(string what)
    {
        foreach (bool near in new[] { true, false })
        foreach (string line in Lines.Keys)
        {
            var game = new Game(line, new Road(what == "jumps", what == "crashes"), 0, [(near ? new(30, 12) : new(0, 400), 0), (default, 0)]);
            var (sees, drives) = (game.All[0], game.All[1]);
            game.Run(3);
            drives.Push(25);
            game.Run(1, () => drives.Input = new(.3f, 0));
            double began = game.Net.Now;
            float jump = 0, turn = 0, off = 0, sum = 0;
            int n = 0;
            var was = sees.Others.Seen(1)!.Value;
            game.Run(3, () =>
            {
                drives.Input = Does(what, game.Net.Now - began);
                var now = sees.Others.Seen(1)!.Value;
                var at = drives.Now;
                var by = new Vector3((float)(now.X - was.X), (float)(now.Y - was.Y), now.Height - was.Height);
                jump = Math.Max(jump, by.Length() - Math.Max(at.Velocity.Length(), 25) / 60);
                turn = Math.Max(turn, Turned(now.Heading, was.Heading));
                was = now;
                float wrong = new Vector3((float)(now.X - at.X), (float)(now.Y - at.Y), now.Height - at.Height).Length();
                (off, sum, n) = (Math.Max(off, wrong), sum + wrong, n + 1);
            });
            if (near && line != "200 ms, 10 % lost") Assert.InRange(off, 0, what == "crashes" ? 3 : 1);
            Assert.InRange(jump, 0, .25f);
            Assert.InRange(turn, 0, .06f);
            output.WriteLine($"{what}, {(near ? "near" : "far")}, {line}: jump {jump:F3} m, turn {turn:F3}, off {off:F2} m at most, {sum / n:F2} mean");
        }
    }

    /// <summary>The pedal is down all the time.</summary>
    [Fact]
    public void A_car_that_runs_out_of_gas_stands_and_drives_on_for_the_others_too()
    {
        foreach (string line in Lines.Keys)
        {
            var game = new Game(line, new Road(false, false), 0, [(new(30, 12), 0), (default, 0)]);
            var (sees, drives) = (game.All[0], game.All[1]);
            (sees.Car.Tank, drives.Car.Tank) = (new(10), new(.02));
            drives.Input = new(1, 0);
            float off = 0;
            void See() => off = Math.Max(off, Vector2.Distance(sees.Sees(1), drives.At));
            game.Run(1);
            game.Run(24, See);
            Assert.True(drives.Car.Tank.Dry);
            Assert.InRange(drives.At.X, 20, 400);
            Assert.Equal(0, drives.Car.State.Speed);
            Assert.InRange(Vector2.Distance(sees.Sees(1), drives.At), 0, .01f);
            Assert.InRange(sees.Car.Tank.Liters, 9.9, 10);               // it still has its own
            if (line != "200 ms, 10 % lost") Assert.InRange(off, 0, 1);
            var stood = drives.At;
            drives.Car.Tank.Liters = 27;
            game.Run(3);
            Assert.True(sees.Sees(1).X > stood.X + 10, $"{line}: it is seen at {sees.Sees(1)}, and stood at {stood}");
            output.WriteLine($"{line}: off {off:F2} m at most, stood at {stood.X:F1}");
        }
    }

    /// <summary>How far the guess from the last pose is off, after as long as its packet takes, and how far one with acceleration would be: worked out from the last two poses, or said by the one who drives.</summary>
    [Theory, InlineData("brakes"), InlineData("turns"), InlineData("swerves")]
    public void The_guess_is_close(string what)
    {
        var car = new Car(TinyTown.Read("kei"), new Road(false, false), TinyTown.Rules);
        car.Place(default, 0);
        car.Shove(new(25, 0), default);
        List<Pose> all = [];
        for (int i = 0; i < 120 * 4; i++)
        {
            double t = i / 120.0 - 1;
            car.Advance(t < 0 ? new(.3f, 0) : Does(what, t), 1 / 120.0);
            var (s, m) = (car.State, car.Motion);
            all.Add(new((double)s.Origin.X + s.Position.X, (double)s.Origin.Y + s.Position.Y, s.Height, s.Heading, s.Pitch, s.Roll, s.Stands, new(m.Velocity, 0), m.Turning, s.WheelAngle, s.WheelSpin, default, 0, false, 0));
        }
        foreach (int late in new[] { 6, 12 })                           // 50 and 100 ms
        {
            var most = new float[4];
            var sum = new float[4];
            float turned = 0;
            int n = 0;
            for (int i = 116; i + late + 4 < all.Count; i++, n++)       // a packet each 4 steps; the last one is 0 to 4 steps older than its way takes
            {
                var (p, before, now) = (all[i], all[i - 4], all[i + late + 2]);
                float time = (late + 2) / 120f;
                turned = Math.Max(turned, Turned(p.Later(time).Heading, now.Heading));
                Vector2 V(Pose q) => new(q.Velocity.X, q.Velocity.Y);
                // of the car itself, because a turn is already in the guess
                Vector2 Own(Pose q) => Turn(V(q), -q.Heading);
                static Vector2 Turn(Vector2 v, float by) => Vector2.Transform(v, Matrix3x2.CreateRotation(by));
                Vector2 Off(Vector2 acceleration) => new Vector2((float)(p.Later(time).X - now.X), (float)(p.Later(time).Y - now.Y)) + Turn(acceleration, p.Heading + p.Turning * time / 2) * time * time / 2;
                var worked = (Own(p) - Own(before)) * 30;
                var said = (Own(p) - Own(all[i - 1])) * 120;
                float[] off = [Off(default).Length(), Off(worked).Length(), Off(said).Length(), (V(p) * time).Length()];
                for (int k = 0; k < 4; k++) (most[k], sum[k]) = (Math.Max(most[k], off[k]), sum[k] + off[k]);
            }
            output.WriteLine($"{what}, {late / .12:F0} ms: as it is {most[0]:F2} m at most, {sum[0] / n:F3} mean; acceleration of the last two poses {most[1]:F2}, {sum[1] / n:F3}; acceleration sent {most[2]:F2}, {sum[2] / n:F3}; no guess {most[3]:F2}, {sum[3] / n:F3}; heading {turned:F3}");
            Assert.InRange(most[0], 0, late == 6 ? .1f : .2f);
            Assert.InRange(turned, 0, late == 6 ? .03f : .06f);
        }
    }

    /// <summary>Two drive toward each other from far away. When they meet, each sees the other where it is, or they would hit what isn't there. m that it is off at 12 m. And nobody jumps, from far away until they are far away again.</summary>
    [Theory, InlineData("5 ms", 15), InlineData("50 ms", 25), InlineData("100 ms, 3 % lost", 25), InlineData("100 ms, 3 % lost", 40), InlineData("200 ms, 10 % lost", 25), InlineData("mixed up", 40)]
    public void Who_comes_fast_is_seen_where_they_are(string line, float speed)
    {
        var game = new Game(line, new Road(false, false), 0, [(new(-200, 0), 0), (new(200, 4), MathF.PI)]);
        game.Run(1);
        foreach (var c in game.All) c.Push(speed);
        float off = float.NaN, jump = 0;
        var was = game.All[0].Sees(1);
        game.Run(400 / speed, () =>
        {
            foreach (var c in game.All) c.Input = new(c.Car.Motion.Velocity.Length() < speed ? 1 : 0, 0);
            if (float.IsNaN(off) && (game.All[0].At - game.All[1].At).Length() < 12) off = MathF.Abs(game.All[0].Sees(1).X - game.All[1].At.X);
            (jump, was) = (Math.Max(jump, (game.All[0].Sees(1) - was).Length() - speed / 60), game.All[0].Sees(1));
        });
        output.WriteLine($"{line}, {speed} m/s: {off:F2} m off, jump {jump:F2}");
        Assert.InRange(jump, 0, .25f);
        Assert.InRange(off, 0, speed * .035f);                          // two frames
    }

    // ------------------------------------------------------------ paint jobs
    static readonly PaintPlan Plan = PaintPlan.Parse("money 1\nlimit 20\nlook Taxi: black yellow 1\nlook Cherry: pink white 1", new HashSet<string> { "black", "yellow", "pink", "white" });

    /// <summary>All see each car in its look: after it is painted, also twice at once and with dents, after another car, when somebody comes later, and after a line was dead for so long that the guest had to come back.
    /// A look that isn't known here is none. And nobody hears of a look more often than somebody chose one or came.</summary>
    [Theory, InlineData("5 ms"), InlineData("50 ms"), InlineData("100 ms, 3 % lost"), InlineData("200 ms, 10 % lost"), InlineData("mixed up")]
    public void All_see_the_look_that_somebody_chose(string line)
    {
        var world = new Road(false, false);
        var game = new Game(line, world, 0, [(default, 0), (new(0, 20), 0)]);
        var all = game.All;
        void Same(int of, string car, string? look, int hits)
        {
            game.Run(3);
            foreach (var c in all.Where(c => c.Party.Number != of)) Assert.Equal((car, look, hits), (c.Looks[of].Car, c.Looks[of].Look?.Name, c.Hits[of].Count));
        }
        Computer Comes()
        {
            var party = game.Join(all[0].Party, all.Count);
            for (double end = game.Net.Now + 3; !party.Joined; ) { Assert.True(game.Net.Now < end); game.Run(.02, () => party.Step(game.Net.Now)); }
            var c = new Computer(party, world, 0, new(0, 20 * all.Count), 0, game.Net.Now, 0);
            all.Add(c);
            return c;
        }
        var hit = new Bump(new(1, 0, .5f), -Vector3.UnitX, 9, 1, 1, default).Bytes();

        all[0].Tell("van", "Taxi");
        all[1].Tell("kei", "");
        Same(0, "van", "Taxi", 0);
        Same(1, "kei", null, 0);
        for (int i = 0; i < 3; i++) all[1].Party.Say(Kind.Hit, hit);
        all[1].Party.Say(Kind.Paint, OnlineTests.Text("Taxi"));
        all[1].Party.Say(Kind.Paint, OnlineTests.Text("Cherry"));
        Same(1, "kei", "Cherry", 3);
        Assert.Equal((2, 3), (all[1].Painted + 1, all[0].Painted));

        var late = Comes();
        late.Tell("kei", "Taxi");
        Same(0, "van", "Taxi", 0);
        Same(1, "kei", "Cherry", 3);
        Same(2, "kei", "Taxi", 0);
        Assert.Equal(2, late.Painted);                                  // the last look of each

        all[1].Party.Say(Kind.Paint, OnlineTests.Text("of another paint.txt"));
        Same(1, "kei", null, 3);
        all[1].Tell("van", "");
        Same(1, "van", null, 0);
        all[1].Tell("kei", "Cherry");
        Same(1, "kei", "Cherry", 0);

        game.Cut.Add(2);
        game.Run(Party.Silence + 1);
        Assert.Equal((Why.Lost, 2), (late.Party.Over, all[0].Party.There.Count()));
        game.Cut.Clear();
        all.Remove(late);
        all[0].Party.Say(Kind.Paint, OnlineTests.Text("Cherry"));       // while it is gone
        var back = Comes();
        back.Tell("kei", "Taxi");
        Same(0, "van", "Cherry", 0);
        Same(1, "kei", "Cherry", 0);
        Same(2, "kei", "Taxi", 0);
    }

    // ------------------------------------------------------------ clocks
    /// <summary>The computers' clocks say something else, their milliseconds begin at 0 again in the middle of a crash, or one of them runs a little faster: they meet as if all had one.</summary>
    [Theory]
    [InlineData("apart", 86400.5), InlineData("wraps", 4294967.296 - 4), InlineData("wraps late", 4294967.296 - 2.9)]
    public void Clocks_that_differ_change_nothing(string what, double clock)
    {
        foreach (string line in new[] { "5 ms", "100 ms, 3 % lost", "mixed up" })
            foreach (string how in new[] { "head on", "three" })
            {
                output.WriteLine($"{what}, the first:");
                Ram(how, line, clocks: [clock, 0, 777]);
                output.WriteLine($"{what}, the last:");
                Ram(how, line, clocks: how == "three" ? [3, 50, clock] : [3, clock]);
            }
    }

    /// <summary>A computer that does nothing for a moment, as while its window is moved, sends nothing. Right after that the others see its car where it is again, because it goes by the real clock.
    /// MonoGame's gives a frame half a second at most: with that one the car was seen 3 m off for 2 s.</summary>
    [Theory, InlineData(.3), InlineData(1.5), InlineData(3)]
    public void Who_stands_still_for_a_moment_is_soon_seen_where_they_are(double seconds)
    {
        var game = new Game("50 ms", new Road(false, false), 0, [(new(30, 12), 0), (default, 0)]);
        var (sees, drives) = (game.All[0], game.All[1]);
        game.Run(3);
        drives.Push(15);
        game.Run(1, () => drives.Input = new(drives.Car.Motion.Velocity.Length() < 15 ? .6f : 0, 0));
        drives.Stand(game.Net.Now, seconds, false);
        double began = game.Net.Now + seconds, wrong = 0;
        float most = 0;
        game.Run(6, () =>
        {
            drives.Input = new(drives.Car.Motion.Velocity.Length() < 15 ? .6f : 0, 0);
            float off = (sees.Sees(1) - drives.At).Length();
            most = Math.Max(most, off);
            if (off > 1) wrong = game.Net.Now - began;
        });
        output.WriteLine($"{seconds} s: off by up to {most:F1} m, for {wrong:F2} s");
        Assert.InRange(wrong, -9, .3);
    }

    /// <summary>Nothing is heard of a player for 1 to 3 s, before or while they meet. Then both are in the same places again, and nobody was thrown.</summary>
    [Theory, InlineData("head on", .3, 1), InlineData("head on", .9, 3), InlineData("into its side", .5, 2), InlineData("three", .7, 1), InlineData("from behind", .3, 1.5)]
    public void Who_is_not_heard_for_a_while_while_they_ram(string how, double before, double seconds)
    {
        foreach (string line in new[] { "5 ms", "100 ms, 3 % lost" }) Ram(how, line, (before, seconds));
    }
}
