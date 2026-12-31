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

        public void Frame(double network)
        {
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
            else if (h.Kind == Kind.Car) Hits[h.From] = [];
            else if (h.Kind == Kind.Hit) (Hits.TryGetValue(h.From, out var all) ? all : Hits[h.From] = []).Add(Of(Bump.Read(h.Data)!.Value));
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
        Assert.InRange(jump, 0, .25f);                                  // m that a car is seen to move in a frame, beyond what any does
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
        ["host and guest, both ends"] = [(new(-9, -.3f), 0, 14), (new(9, .3f), MathF.PI, 14)],
        ["host behind, guest beside"] = [(new(-9, -.3f), 0, 14), (new(.5f, -8), MathF.PI / 2, 12)],
        ["guest a moment later"] = [(new(-9, -.3f), 0, 14), (new(11, .3f), MathF.PI, 14)],
        ["two guests, both ends"] = [(new(0, 40), 0, 0), (new(-9, -.3f), 0, 14), (new(9, .3f), MathF.PI, 14)],
        ["two guests, a moment later"] = [(new(0, 40), 0, 0), (new(-9, -.3f), 0, 14), (new(.5f, -10), MathF.PI / 2, 12)],
        ["all three"] = [(new(.5f, -8), MathF.PI / 2, 12), (new(-9, -.3f), 0, 14), (new(9, .3f), MathF.PI, 14)],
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
        var c = host.Cars.All[0];
        var by = new List<int> { c.By };
        game.Run(12, () =>
        {
            if (next < then?.Length && game.Net.Now - began >= then[next].After) then[next++].Does(game, all[^1]);
            if (by[^1] != c.By) by.Add(c.By);
            // the last cm to where the host has it, with a player's car in the way, take some s more
            bool moves = c.By != 0 || host.Car.Things!.IsAwake(c.Body) || all.Any(o => o.Car.Things!.Motion(o.Cars!.All[0].Body).Velocity.Length() > .05f);
            if (moves && c.Doing == Doing.Hit) moved = game.Net.Now - began;
        });
        double apart = all.Max(o => SharedTrafficTests.Apart(o.Cars!.All[0], c)) - c.Speed * Lines[line].Lag;          // later it drives on
        var shapes = all.Select(o => new CarDamage(DamageTests.Mirrors, o.Bent[0].Select(h => new CarDamage.Event(h, 0)))).ToArray();
        float bent = shapes.Max(d => d.Now.Zip(shapes[0].Now, (a, b) => (a - b).Length()).Max());
        bool parts = shapes.All(d => d.Off.Order().SequenceEqual(shapes[0].Off.Order()));
        output.WriteLine($"{how}, {line}: by {string.Join(" ", by)}, moved until {moved:F1} s, apart {apart:F2}; dents {string.Join("/", all.Select(o => o.Bent[0].Count))} shape {bent:F3} parts {parts}; now {string.Join("/", all.Select(o => $"{o.Cars!.All[0].Doing}"))}");
        Assert.InRange(moved, .1, 9);
        Assert.InRange(apart, -9, c.Doing == Doing.Hit ? .1 : 1);
        Assert.Equal(0, c.By);
        Assert.All(all, o => Assert.Equal(c.Doing, o.Cars!.All[0].Doing));
        Assert.InRange(by.Count, 1, 7);                                 // it doesn't go from one to the other and back for ever
        Assert.NotEmpty(host.Bent[0]);
        foreach (var o in all) Assert.Equal(host.Bent[0], o.Bent[0]);   // in the same order, or they look different
        Assert.InRange(bent, 0, .0001f);
        Assert.True(parts);
    }
}
