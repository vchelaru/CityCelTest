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
    /// <summary>s. A light is red for 26 at most: whoever stands for longer than this at the front of a queue has let a whole green go by.</summary>
    public const float Limit = 70;
    public sealed record Stuck(string Where, string Why, double At, int Car, bool Ring, string Before);

    public readonly Cars Cars;
    public readonly Movables Things;
    readonly World _world;
    readonly bool[] _stood, _hit;
    readonly int[] _trips;
    readonly Dictionary<string, int>[] _whys;               // what each car said while it stood, and how often
    readonly float[] _took, _needs;
    readonly HashSet<(int, int)> _touching = new();
    /// <summary>Where the player is, by seconds. Without one nobody is there, and the traffic is around the middle.</summary>
    public Func<double, Player>? Player;
    readonly Player _nobody;
    Player _at;
    float _here;                                            // seconds since the player came down onto the road, maybe onto a car
    readonly HashSet<int> _under = new();                   // the cars that it came down onto
    readonly Link?[] _on;
    readonly double[] _over;
    /// <summary>Or somebody who really drives, and hits what is in the way.</summary>
    public Car? Driver;
    public Func<Car, DriverInput>? Steers;
    public int Hits { get; private set; }
    public int TurnedAround { get; private set; }
    readonly HashSet<int> _turning = new();
    /// <summary>Those that stood on the road after a hit and drove over a sidewalk to get back into a lane.</summary>
    public readonly List<string> OverWalks = new();
    readonly Dictionary<int, double> _back = new();         // when those that stood on the road set off after a hit

    public readonly List<Stuck> Stands = new();
    public readonly List<string> Touched = new(), Red = new(), Off = new(), Gone = new(), Late = new(), IntoPlayer = new();
    /// <summary>Those that stood too long although the player was far away, where they should have been taken out of the world.</summary>
    public readonly List<string> Forgotten = new();
    public int Trips { get; private set; }
    public double Hours { get; private set; }               // of all cars together

    public TrafficRun(Region region, World world, TrafficSettings set, double x, double y, IEnumerable<Placed>? things = null, RoadMap? map = null)
    {
        Things = new Movables((things ?? []).Concat(Cars.Bodies(set)), CityCelTest.Things.Kinds);
        _world = world = (World)world.Without(Things.Gone);
        Cars = new Cars(map ?? new RoadMap(region), set, Things) { World = world };
        Cars.OnTakenAway = (c, why) => Gone.Add($"{Place(c)}: {why}");
        int n = Cars.All.Count;
        (_stood, _hit, _trips, _took, _needs) = (new bool[n], new bool[n], new int[n], new float[n], new float[n]);
        _whys = Enumerable.Range(0, n).Select(_ => new Dictionary<string, int>()).ToArray();
        (_on, _over) = (new Link?[n], new double[n]);
        _nobody = new(x, y, 500, 0, 3, 1.5f, default);
    }

    static string Place(TrafficCar c) => c.On is { } l ? $"{l.Network.Name}.{l.Road}{(l.Kind == LinkKind.Lane ? "" : " " + l.Kind)} at {c.X:0},{c.Y:0}" : $"{c.X:0},{c.Y:0}";

    (float Height, Surface Surface) Ground(TrafficCar c)
    {
        var origin = Car.Near(new((float)c.X, (float)c.Y));
        var g = _world.From(origin).GroundAt(new((float)(c.X - origin.X), (float)(c.Y - origin.Y)), c.Height + .5f);
        return (g.Height, g.Surface);
    }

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
                _at = Traffic.Player.Of(Driver);
                if (step % 30 == 0) Look();
                continue;
            }
            var p = Player?.Invoke(Cars.Seconds) ?? _nobody;
            var origin = Car.Near(new((float)p.X, (float)p.Y));
            Things.Step((float)Car.Step, _world.From(origin), origin);
            Cars.Move(p);
            _here = MathF.Abs(p.Height - _at.Height) < 1 ? _here + (float)Car.Step : 0;
            _at = p;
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
            if (c.Doing != Doing.Driving) _back.Remove(i);
            else if (_hit[i] && Ground(c).Surface == Surface.Road) _back[i] = Cars.Seconds;
            if (c.Why != "turns around" && c.Why != "waits for room to turn around") _turning.Remove(i);
            else if (_turning.Add(i)) TurnedAround++;
            _hit[i] = c.Doing == Doing.Hit;
            if (c.Stands < 1) _whys[i].Clear();
            _whys[i][c.Why] = _whys[i].GetValueOrDefault(c.Why) + 1;
            bool stands = c.Doing is Doing.Driving or Doing.Hit && c.Stands > Limit;
            if (stands && !_stood[i]) Stands.Add(new($"{c.Kind.Model} {Place(c)} link {c.On?.Kind}", c.Why, Cars.Seconds, i, InRing(c), Chain(c) + " | " + string.Join(", ", _whys[i].OrderByDescending(w => w.Value).Take(14).Select(w => $"{w.Value / 4} s {w.Key}"))));
            _stood[i] = stands;
            bool far = Math.Abs(c.X - _at.X) + Math.Abs(c.Y - _at.Y) > 600;
            if (far && c.Stands > 90 && c.Stands < 90.3f) Forgotten.Add($"{Place(c)}: {c.Why}");
            // ---- over a light that has been red ever since its nose came over the line
            var on = c.On is { Kind: LinkKind.Turn } t ? t : null;
            if (on != null && on != _on[i] && on.Crossing is { Lights: true } x && !WasBlue(x, on.Vertical, _over[i] - .5)) Red.Add($"{Place(c)} at {Cars.Seconds:0} s");
            _on[i] = on;
            if (on == null && (c.On is not { } l || l.Length - c.Along > c.Kind.Nose)) _over[i] = Cars.Seconds;
            // ---- into the player, unless the player came down onto it
            bool into = Driver == null && MathF.Abs(c.Height - _at.Height) < 2 && Overlap(Outline.Of(c), new(_at.X, _at.Y, _at.Heading, _at.Length / 2, -_at.Length / 2, _at.Width / 2));
            if (!into) _under.Remove(i);
            else if (_here < 1) _under.Add(i);
            else if (c.Doing == Doing.Driving && !_under.Contains(i)) IntoPlayer.Add($"{Place(c)} at {Cars.Seconds:0} s");
            if (c.Doing != Doing.Driving) continue;
            // ---- on the road, and nothing solid in it
            var origin = Car.Near(new((float)c.X, (float)c.Y));
            var at = new Vector2((float)(c.X - origin.X), (float)(c.Y - origin.Y));
            var near = _world.From(origin);
            if (_back.TryGetValue(i, out double since) && Ground(c).Surface != Surface.Road)
            {
                if (Cars.Seconds - since < 40) OverWalks.Add($"{Place(c)} at {Cars.Seconds:0} s");
                _back.Remove(i);
            }
            if (near.GroundAt(at, c.Height + .5f) is var g && (g.Surface != Surface.Road || MathF.Abs(g.Height - c.Height) > .15f)) Off.Add($"{Place(c)}: {g.Surface}, {c.Height - g.Height:0.00} m above it");
            else if (near.PushOut(at, c.Kind.Half - .02f, c.Height + .3f) != Vector2.Zero) Off.Add($"{Place(c)}: inside something");
        }
        // ---- touching: the outlines, a little smaller
        for (int a = 0; a < Cars.All.Count; a++)
            for (int b = 0; b < a; b++)
            {
                TrafficCar p = Cars.All[a], q = Cars.All[b];
                bool touch = p.Doing is Doing.Driving or Doing.Parked && q.Doing is Doing.Driving or Doing.Parked && Math.Abs(p.X - q.X) + Math.Abs(p.Y - q.Y) < 7 && MathF.Abs(p.Height - q.Height) < 2 && Overlap(Outline.Of(p), Outline.Of(q));
                if (!touch) _touching.Remove((a, b));
                else if (_touching.Add((a, b))) Touched.Add($"{Place(p)} and {Place(q)} at {Cars.Seconds:0} s");
            }
    }

    readonly record struct Outline(double X, double Y, float Heading, float Nose, float Tail, float Half)
    {
        public static Outline Of(TrafficCar c) => new(c.X, c.Y, c.Heading, c.Kind.Nose, c.Kind.Tail, c.Kind.Half);
    }

    static bool Overlap(Outline a, Outline b)
    {
        return !Apart(a, b) && !Apart(b, a);
        static bool Apart(Outline a, Outline b)
        {
            const float less = .06f;
            Vector2 x = new(MathF.Cos(a.Heading), MathF.Sin(a.Heading)), y = new(-x.Y, x.X), to = new((float)(b.X - a.X), (float)(b.Y - a.Y)), u = new(MathF.Cos(b.Heading), MathF.Sin(b.Heading)), v = new(-u.Y, u.X);
            float x0 = float.MaxValue, x1 = float.MinValue, y0 = float.MaxValue, y1 = float.MinValue;
            foreach (float e in new[] { b.Nose - less, b.Tail + less })
                foreach (float s in new[] { b.Half - less, less - b.Half })
                {
                    var p = to + u * e + v * s;
                    (x0, x1, y0, y1) = (Math.Min(x0, Vector2.Dot(p, x)), Math.Max(x1, Vector2.Dot(p, x)), Math.Min(y0, Vector2.Dot(p, y)), Math.Max(y1, Vector2.Dot(p, y)));
                }
            return x0 > a.Nose - less || x1 < a.Tail + less || y0 > a.Half - less || y1 < less - a.Half;
        }
    }

    bool WasBlue(Crossing x, bool vertical, double since)
    {
        for (double t = since; t <= Cars.Seconds; t += .5) if (x.Blue(t, vertical)) return true;
        return false;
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
