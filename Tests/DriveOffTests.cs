using System.Collections.Concurrent;
using System.Numerics;
using CarPhysics;
using CityCelTest;
using Xunit;
using Xunit.Abstractions;

/// <summary>Whatever small things the car drives onto, backs onto or falls onto, it can always drive off again.</summary>
public sealed class DriveOffTests(ITestOutputHelper output)
{
    const float Frame = 1 / 120f, Degrees = MathF.PI / 180, High = .7f;
    static readonly Handling Rules = Handling.Parse(Recording.Read("handling.txt"));
    static readonly (string Name, CarValues Values)[] Cars = Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "cars"), "*.txt").Order(StringComparer.Ordinal)
        .Select(f => (Path.GetFileNameWithoutExtension(f), CarValues.Parse(File.ReadAllText(f)))).ToArray();

    /// <summary>Level, or with something across the way at x = 0: a curb up, a wall, or the end of a deck that the car comes from.</summary>
    sealed class Ground(string kind) : IWorld
    {
        public Vector2 PushOut(Vector2 c, float r) => kind == "wall" && c.X + r > 0 ? new(-c.X - r, 0) : default;
        public Vector2 PushOut(Vector2 c, float r, float height) => kind == "deck" ? height < High - .3f && c.X - r < 0 ? new(r - c.X, 0) : default : PushOut(c, r);
        public (float, Surface) GroundAt(Vector2 p) => (kind == "deck" && p.X < 0 ? High : kind == "curb" && p.X > 0 ? .15f : 0, Surface.Road);
        public GroundPoint GroundAt(Vector2 p, float below) => GroundAt(p) is var (h, s) && kind == "deck" && h > below ? new(0, s) : new(h, s);
    }

    /// <summary>Back: the car comes tail first. Stops: m that its middle is past the first thing when it brakes.</summary>
    public readonly record struct Case(string Car, string Ground, string Thing, int Count, bool Lying, float Speed, float Angle, bool Back, float Stops, float Side);

    static Movables Things(Case c)
    {
        var random = new Random(c.Count * 7 + (int)c.Angle);
        float x = c.Ground == "deck" ? .9f : -1.2f;
        var kind = CityCelTest.Things.Kinds[c.Thing];
        float apart = kind.Solid.Wide * 2 + .06f;
        var t = new Movables(Enumerable.Range(0, c.Count).Select(i => new Placed(c.Thing, new(x + i / 2 * apart * (c.Ground == "deck" ? 1 : -1), (i % 2 - (c.Count > 1 ? .5f : 0)) * apart + c.Side), c.Lying ? .3f : 0, 0)), CityCelTest.Things.Kinds);
        if (!c.Lying) return t;
        t.WakeAll();
        for (int i = 0; i < c.Count; i++) t.Turn(i, new(random.NextSingle() * 2 - 1, 7, 0));
        for (int i = 0; i < 480 && t.Awake > 0; i++) t.Step(Frame, new Ground(c.Ground));
        return t;
    }

    /// <summary>How far the car gets with some seconds of gas from where it stopped. It drives no longer than until it is enough m away.</summary>
    static float Drive(Case c, bool things, bool on, int seconds = 2, float enough = float.MaxValue)
    {
        var world = new Ground(c.Ground);
        var car = new Car(Cars.First(k => k.Name == c.Car).Values, world, Rules);
        float heading = c.Angle * Degrees, way = c.Back ? -1 : 1;
        var ahead = new Vector2(MathF.Cos(heading), MathF.Sin(heading));
        var goal = new Vector2(c.Ground == "deck" ? 0 : -1.2f, 0);
        car.Place(goal - ahead * (3.2f + c.Speed * c.Speed / 8), c.Back ? heading + MathF.PI : heading, c.Ground == "deck" ? High : 0);
        if (things) car.Things = Things(c);
        float Gone() => Vector2.Dot(car.Latest.Position - goal, ahead);
        for (int i = 0; i < 960 && Gone() < c.Stops; i++) car.Advance(new(car.Latest.Speed * way < c.Speed ? way : 0, 0), Frame);
        for (int i = 0; i < 120 && MathF.Abs(car.Latest.Speed) > .05f; i++) car.Advance(new(-MathF.Sign(car.Latest.Speed), 0), Frame);
        for (int i = 0; i < 60; i++) car.Advance(default, Frame);
        var from = car.Latest.Position;
        for (int i = 0; i < seconds * 120 && Vector2.Distance(from, car.Latest.Position) < enough; i++) car.Advance(new(on ? way : -way, 0), Frame);
        return Vector2.Distance(from, car.Latest.Position);
    }

    /// <summary>With the things there it must get half as far as without them, on and back. At a wall one of the two is enough: things that it pushes against the wall may stop it there.</summary>
    (Case Case, string What)[] Stuck(IEnumerable<Case> cases)
    {
        var all = cases.ToArray();
        var alone = new ConcurrentDictionary<Case, Lazy<(float On, float Back)>>();
        var stuck = new ConcurrentBag<(Case, string)>();
        Parallel.ForEach(all, c =>
        {
            float on = Drive(c, true, true), back = Drive(c, true, false);
            var free = alone.GetOrAdd(c with { Thing = "", Count = 0, Lying = false, Side = 0 }, k => new(() => (Drive(k, false, true), Drive(k, false, false)))).Value;
            bool goesOn = on > free.On / 2 - .1f, goesBack = back > free.Back / 2 - .1f;
            if (c.Ground == "wall" ? !goesOn && !goesBack : !goesOn || !goesBack) stuck.Add((c, $"{on:0.00} m on and {back:0.00} m back, without things {free.On:0.00} and {free.Back:0.00}"));
        });
        output.WriteLine($"{all.Length} drives, {stuck.Count} stuck");
        foreach (var g in stuck.GroupBy(s => (s.Item1.Ground, s.Item1.Thing)).OrderBy(g => g.Key)) output.WriteLine($"{g.Key}: {g.Count()}");
        foreach (var s in stuck.Take(40)) output.WriteLine($"{s.Item1}: {s.Item2}");
        return stuck.ToArray();
    }

    static readonly string[] Small = ["cone", "carton", "crate", "barrel"];
    static readonly string[] Parked = ["car", "taxi", "truck"];

    static IEnumerable<Case> Every(float[] speeds, float[] angles, float[] stops, int[] counts, float[] sides, string[]? things = null) =>
        from car in Cars from ground in new[] { "level", "curb", "wall", "deck" } from thing in things ?? Small from count in counts from lying in new[] { false, true }
        from speed in ground == "deck" ? new[] { .7f, 2 } : speeds from angle in angles from back in new[] { false, true } from stop in stops from side in sides
        select new Case(car.Name, ground, thing, count, lying, speed, angle, back, stop, side);

    /// <summary>A quarter of them. For each car, ground and thing, any three of the other values still come in every combination.</summary>
    static bool Quarter(Case c)
    {
        bool fast = c.Speed > 5 || c.Ground == "deck" && c.Speed > 1, turned = c.Angle == 20, many = c.Count > 1, late = c.Stops > 0;
        return !(c.Lying ^ fast ^ turned ^ c.Back) && !(many ^ late ^ c.Back ^ fast);
    }

    // it pushed the cones up a ramp, they fell off its end, and it came down on them
    [Theory]
    [InlineData(1)]
    [InlineData(1.9f)]
    public void It_drives_off_after_it_rolled_slowly_off_a_ramp_onto_two_cones(float speed) =>
        Assert.Empty(Stuck([new("kei", "deck", "cone", 2, true, speed, 0, false, 1.2f, 0)]));

    /// <summary>A short version, and with SWEEP set the long one: every combination, and more values.</summary>
    [Fact]
    public void It_gets_away_from_everything_that_it_drives_or_falls_onto() =>
        Assert.Empty(Stuck(Environment.GetEnvironmentVariable("SWEEP") is { Length: > 0 }
            ? Every([1, 4, 12], [0, 20], [0, 1.5f], [1, 2, 4], [.2f])
            : Every([1.5f, 7], [0, 20], [0, 1.2f], [1, 4], [.2f]).Where(Quarter)));

    /// <summary>
    /// Into a parked car at speed, or off a deck down against it. It's as heavy as the car, which may hang between it and the deck's end for
    /// some seconds until it has pushed it away: so it has ten, and must get 3 m away on or back. Not with a row of them right below a deck's end,
    /// between which it can hang for good (28 of 48384 drives of the long version): nowhere do they stand so.
    /// </summary>
    [Fact]
    public void It_gets_away_from_every_parked_car_that_it_hits_or_falls_onto()
    {
        var cases = (Environment.GetEnvironmentVariable("SWEEP") is { Length: > 0 }
            ? Every([1, 4, 12, 25], [0, 20, 60, 90], [0, 1.5f, 3], [1, 2, 4], [.2f, .8f], Parked)
            : Every([4, 15], [0, 20, 90], [0, 1.2f], [1, 2], [.2f], Parked).Where(c => Quarter(c) && (Array.FindIndex(Cars, k => k.Name == c.Car) + Array.IndexOf(Parked, c.Thing)) % 2 == 0)).Where(c => c.Ground != "deck" || c.Count == 1).ToArray();
        var stuck = new ConcurrentBag<string>();
        Parallel.ForEach(cases, c =>
        {
            float on = Drive(c, true, true, 10, 3), back = on >= 3 ? 0 : Drive(c, true, false, 10, 3);
            if (on < 3 && back < 3) stuck.Add($"{c}: {on:0.00} m on and {back:0.00} m back");
        });
        output.WriteLine($"{cases.Length} drives, {stuck.Count} stuck");
        foreach (var s in stuck.Take(40)) output.WriteLine(s);
        Assert.Empty(stuck);
    }
}
