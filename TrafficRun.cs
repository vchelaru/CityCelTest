using System.Numerics;
using CarPhysics;
using CityGen;
using Traffic;

namespace CityCelTest;

/// <summary>
/// Lets the traffic drive without graphics, much faster than real, and writes down what goes wrong: cars that stand for longer than a red light
/// and a queue explain, that take far too long, touch each other, run a red light or leave the road.
/// </summary>
public sealed class TrafficRun
{
    /// <summary>s. A red light takes 23 at most, and a queue may need three of them.</summary>
    public const float Limit = 70;
    public sealed record Stuck(string Where, string Why, double At, int Car, bool Ring, string Before);

    public readonly Cars Cars;
    public readonly Movables Things;
    readonly World _world;
    readonly bool[] _stood, _hit;
    readonly int[] _trips;
    readonly Dictionary<string, int>[] _whys;               // what each car said while it stood, and how often
    readonly float[] _took, _needs;
    readonly HashSet<(int, int)> Same = new();
    readonly HashSet<(int, int)> _touching = new();
    /// <summary>Where the player is, by seconds. Without one nobody is there, and the traffic is around the middle.</summary>
    public Func<double, Player>? Player;
    readonly Player _nobody;
    /// <summary>Or somebody who really drives, and hits what is in the way.</summary>
    public Car? Driver;
    public Func<Car, DriverInput>? Steers;
    public int Hits { get; private set; }

    public readonly List<Stuck> Stands = new();
    public readonly List<string> Touched = new(), Red = new(), Off = new(), Gone = new(), Late = new();
    public int Trips { get; private set; }
    public double Hours { get; private set; }               // of all cars together

    public TrafficRun(Region region, World world, TrafficSettings set, double x, double y, IEnumerable<Placed>? things = null, RoadMap? map = null)
    {
        _world = world;
        Things = new Movables((things ?? []).Concat(Cars.Bodies(set)), CityCelTest.Things.Kinds);
        Cars = new Cars(map ?? new RoadMap(region), set, Things) { World = world };
        Cars.OnTakenAway = (c, why) => Gone.Add($"{Place(c)}: {why}");
        int n = Cars.All.Count;
        (_stood, _hit, _trips, _took, _needs) = (new bool[n], new bool[n], new int[n], new float[n], new float[n]);
        _whys = Enumerable.Range(0, n).Select(_ => new Dictionary<string, int>()).ToArray();
        _nobody = new(x, y, 500, 0, 3, 1.5f, default);
    }

    static string Place(TrafficCar c) => c.On is { } l ? $"{l.Network.Name}.{l.Road}{(l.Kind == LinkKind.Lane ? "" : " " + l.Kind)} at {c.X:0},{c.Y:0}" : $"{c.X:0},{c.Y:0}";

    public void Run(double seconds, Action<double>? each = null)
    {
        double end = Cars.Seconds + seconds;
        for (int step = 0; Cars.Seconds < end; step++)
        {
            each?.Invoke(Cars.Seconds);
            if (Driver != null)
            {
                Driver.Things = Things;
                Driver.Advance(Steers!(Driver), Car.Step);
                Cars.Move(Traffic.Player.Of(Driver));
                if (step % 30 == 0) Look();
                continue;
            }
            var p = Player?.Invoke(Cars.Seconds) ?? _nobody;
            var origin = Car.Near(new((float)p.X, (float)p.Y));
            Things.Step((float)Car.Step, _world.From(origin), origin);
            Cars.Move(p);
            if (step % 30 == 0) Look();
        }
        Hours += seconds / 3600 * Cars.All.Count;
    }

    void Look()
    {
        foreach (var c in Cars.All)
        {
            int i = c.Number;
            if (c.Trips != _trips[i])
            {
                Trips++;
                _trips[i] = c.Trips;
                if (_took[i] > 3 * _needs[i] + 120) Late.Add($"{Place(c)}: {_took[i]:0} s for a way of {_needs[i]:0} s");
            }
            (_took[i], _needs[i]) = (c.Took, c.Needs);
            if (c.Doing == Doing.Hit && !_hit[i]) Hits++;
            _hit[i] = c.Doing == Doing.Hit;
            if (c.Stands < 1) _whys[i].Clear();
            _whys[i][c.Why] = _whys[i].GetValueOrDefault(c.Why) + 1;
            bool stands = c.Doing is Doing.Driving or Doing.Hit && c.Stands > Limit;
            if (stands && !_stood[i]) Stands.Add(new(Place(c), c.Why, Cars.Seconds, i, InRing(c), c.No + " # " + Chain(c) + " | " + string.Join(", ", _whys[i].OrderByDescending(w => w.Value).Take(14).Select(w => $"{w.Value / 4} s {w.Key}"))));
            _stood[i] = stands;
            if (c.Doing != Doing.Driving) continue;
            // ---- on the road, and nothing solid in it
            var origin = Car.Near(new((float)c.X, (float)c.Y));
            var at = new Vector2((float)(c.X - origin.X), (float)(c.Y - origin.Y));
            var near = _world.From(origin);
            if (near.GroundAt(at, c.Height + .5f) is var g && (g.Surface != Surface.Road || MathF.Abs(g.Height - c.Height) > .15f)) Off.Add($"{Place(c)}: {g.Surface}, {c.Height - g.Height:0.00} m above it");
            else if (near.PushOut(at, c.Kind.Half - .02f, c.Height + .3f) != Vector2.Zero) Off.Add($"{Place(c)}: inside something");
        }
        foreach (var g in Cars.All.Where(c => c.Goal != null).GroupBy(c => c.Goal!))
            if (g.Count() > 1 && Same.Add((g.First().Number, g.Last().Number))) Touched.Add("SAME SPACE " + string.Join(" / ", g.Select(c => $"{c.Number} {c.Doing} {Place(c)} trips {c.Trips} {Cars.Seconds:0} {c.Why}")));
        foreach (var c in Cars.All)
            if (c.Stands > 20 && c.WaitsFor >= 0 && Cars.All[c.WaitsFor] is { Doing: Doing.Parked } b && Same.Add((c.Number, -2)))
                Touched.Add($"PARKED {c.Number} {c.Kind.Model} {Place(c)} {c.X:0.00},{c.Y:0.00} h {c.Heading:0.00} link {c.On?.Kind} {c.Along:0.0}/{c.On?.Length:0.0} behind {b.Number} {b.Kind.Model} {b.X:0.00},{b.Y:0.00} h {b.Heading:0.00} {b.Why} {Cars.Seconds:0}");
        // ---- touching: the outlines, a little smaller
        for (int a = 0; a < Cars.All.Count; a++)
            for (int b = 0; b < a; b++)
            {
                TrafficCar p = Cars.All[a], q = Cars.All[b];
                bool touch = p.Doing is Doing.Driving or Doing.Parked && q.Doing is Doing.Driving or Doing.Parked && Math.Abs(p.X - q.X) + Math.Abs(p.Y - q.Y) < 7 && MathF.Abs(p.Height - q.Height) < 2 && Overlap(p, q);
                if (!touch) _touching.Remove((a, b));
                else if (_touching.Add((a, b))) Touched.Add($"{Place(p)} and {Place(q)}: {p.Number} {p.Speed:0.0} m/s along {p.Along:0} of {p.On?.Length:0} waits for {p.WaitsFor} {p.Why}; {q.Number} {q.Speed:0.0} m/s along {q.Along:0} of {q.On?.Length:0} waits for {q.WaitsFor} {q.Why}, {Cars.Seconds:0} s");
            }
    }

    static bool Overlap(TrafficCar a, TrafficCar b)
    {
        return !Apart(a, b) && !Apart(b, a);
        static bool Apart(TrafficCar a, TrafficCar b)
        {
            const float less = .06f;
            Vector2 x = new(MathF.Cos(a.Heading), MathF.Sin(a.Heading)), y = new(-x.Y, x.X), to = new((float)(b.X - a.X), (float)(b.Y - a.Y)), u = new(MathF.Cos(b.Heading), MathF.Sin(b.Heading)), v = new(-u.Y, u.X);
            float x0 = float.MaxValue, x1 = float.MinValue, y0 = float.MaxValue, y1 = float.MinValue;
            foreach (float e in new[] { b.Kind.Nose - less, b.Kind.Tail + less })
                foreach (float s in new[] { b.Kind.Half - less, less - b.Kind.Half })
                {
                    var p = to + u * e + v * s;
                    (x0, x1, y0, y1) = (Math.Min(x0, Vector2.Dot(p, x)), Math.Max(x1, Vector2.Dot(p, x)), Math.Min(y0, Vector2.Dot(p, y)), Math.Max(y1, Vector2.Dot(p, y)));
                }
            return x0 > a.Kind.Nose - less || x1 < a.Kind.Tail + less || y0 > a.Kind.Half - less || y1 < less - a.Kind.Half;
        }
    }

    /// <summary>Who it waits for, whom that one waits for, and so on.</summary>
    string Chain(TrafficCar c)
    {
        var chain = new List<string>();
        for (int at = c.WaitsFor; at >= 0 && chain.Count < 12; at = Cars.All[at].WaitsFor)
            if (Cars.All[at] is var o) chain.Add($"{at} ({Place(o)}, {o.Speed:0.0} m/s, {o.Why})");
        return string.Join(" < ", chain);
    }

    /// <summary>Does it wait for a car that waits for it?</summary>
    bool InRing(TrafficCar c)
    {
        int at = c.WaitsFor;
        for (int n = 0; n < Cars.All.Count && at >= 0; n++, at = Cars.All[at].WaitsFor) if (at == c.Number) return true;
        return false;
    }
}
