using System.Numerics;
using CityGen;

namespace Traffic;

/// <summary>Lane: along a road. Turn: through a crossing. Shift: from one lane of a freeway to the other, or from the lane of a ramp into the road beside it. In, Out: from a lane to a parking space at the curb, and back.</summary>
public enum LinkKind { Lane, Turn, Shift, In, Out }

/// <summary>
/// A line to drive along in one direction: the middle of a lane, a way through a crossing, or the way to a parking space. S counts the meters
/// along it. Its points count from X, Y, a place close by, so they are exact far from 0,0.
/// </summary>
public sealed class Link
{
    Vector3[] _p = [];
    float[] _at = [];
    int _last;                                          // the number of its last point
    float _step;
    public readonly LinkKind Kind;
    public double X { get; private set; }
    public double Y { get; private set; }
    public float Length { get; private set; }
    /// <summary>m/s that suit the road and its bends.</summary>
    public float Fastest { get; private set; }
    /// <summary>The road, for telling where a car is.</summary>
    public readonly string Road;
    /// <summary>Where it leads on, inside its network.</summary>
    public readonly List<Link> Next = new();
    /// <summary>It ends where another network begins.</summary>
    public Gate? Leaves { get; init; }
    public Network Network { get; internal set; } = null!;
    /// <summary>The crossing that a turn runs through, and its number there.</summary>
    public Crossing? Crossing { get; internal set; }
    public int Turn { get; internal set; }
    /// <summary>Of a turn: the lane that it comes from.</summary>
    public Link? From { get; init; }
    /// <summary>To which side a car goes on it, seen from its lane: 1 to the left, -1 to the right, 0 straight on. The road itself may bend the other way meanwhile.</summary>
    public int Side { get; init; }
    /// <summary>Of a turn: back out of the end of a road. It is too tight to be driven as it is, see Cars.TurnAround.</summary>
    public bool Around { get; init; }
    /// <summary>Of a turn straight on: 1 when it leads into a lane farther to the left, -1 to the right.</summary>
    public int Across { get; init; }
    /// <summary>The importance of the road that it comes from: 0 for main roads, 1 for streets, 2 for lanes.</summary>
    public int Rank { get; init; }
    /// <summary>A delivery truck would scrape along something here.</summary>
    public bool Narrow { get; init; }
    /// <summary>A delivery truck can get along here, and from here on for ever without a narrow one.</summary>
    public bool Wide { get; internal set; }
    /// <summary>Of a turn: it comes from the north or the south.</summary>
    public bool Vertical { get; init; }
    public int Number { get; internal set; }            // in its network
    /// <summary>Of a line that one car made for itself: to which side it goes first, from where on it goes back, to which side that is, and where it is in its lane again.</summary>
    internal (int Side, float Back, int Then, float End) Aside;
    /// <summary>Of a lane that ends at a crossing: m before its end where a car waits, so that it is out of the way of those that cross in front of it.</summary>
    internal float Wait;
    internal bool Shut;                                 // something lies there that cars couldn't get around
    internal int Load;                                  // cars on it now, looked at twice a second

    public Link(LinkKind kind, string road, float fastest, double x, double y, ReadOnlySpan<Vector3> points)
    {
        (Kind, Road) = (kind, road);
        Lay(x, y, points, fastest);
        _at = [];
    }

    /// <summary>A line to try, that is laid again and again.</summary>
    internal Link() => (Kind, Road) = (LinkKind.Lane, "");

    internal void Lay(double x, double y, ReadOnlySpan<Vector3> points, float fastest)
    {
        (X, Y) = (x, y);
        // the points evenly spaced along the line
        if (_at.Length < points.Length) _at = new float[points.Length];
        var at = _at.AsSpan(0, points.Length);
        at[0] = 0;
        for (int i = 1; i < at.Length; i++) at[i] = at[i - 1] + Flat(points[i] - points[i - 1]);
        Length = at[^1];
        int n = Math.Max((int)MathF.Ceiling(Length / (Kind is LinkKind.Lane or LinkKind.Shift ? 2 : .5f)), 1);
        _step = Length / n;
        _last = n;
        if (_p.Length < n + 1) _p = new Vector3[n + 1];
        for (int i = 0, k = 0; i <= n; i++)
        {
            while (k < at.Length - 2 && at[k + 1] < i * _step) k++;
            _p[i] = Vector3.Lerp(points[k], points[k + 1], Math.Clamp((i * _step - at[k]) / Math.Max(at[k + 1] - at[k], 1e-6f), 0, 1));
        }
        // no more than 2.6 m/s2 to the side in the tightest bend, looked at over 4 meters
        const float side = 2.6f;
        int wide = Math.Max((int)MathF.Round(2 / _step), 1);
        float most = fastest;
        for (int i = wide; i + wide <= n; i++)
        {
            Vector3 a = _p[i] - _p[i - wide], b = _p[i + wide] - _p[i];
            float bend = MathF.Abs(MathF.Atan2(a.X * b.Y - a.Y * b.X, a.X * b.X + a.Y * b.Y)) / (wide * _step);
            if (bend > 1e-4f) most = Math.Min(most, MathF.Sqrt(side / bend));
        }
        Fastest = most;
    }

    static float Flat(Vector3 v) => MathF.Sqrt(v.X * v.X + v.Y * v.Y);

    /// <summary>From X, Y. Before its beginning and after its end the line runs straight on.</summary>
    public Vector3 At(float s)
    {
        float k = s / _step;
        int i = Math.Clamp((int)k, 0, _last - 1);
        return _p[i] + (_p[i + 1] - _p[i]) * (k - i);
    }

    /// <summary>The way it runs there, as a flat unit vector.</summary>
    public Vector2 Way(float s)
    {
        int i = Math.Clamp((int)(s / _step), 0, _last - 1);
        var d = _p[i + 1] - _p[i];
        return Vector2.Normalize(new(d.X, d.Y));
    }

    /// <summary>The closest place on it to a point of the world, and how far away that is.</summary>
    public (float S, float Far) Closest(double x, double y)
    {
        var p = new Vector2((float)(x - X), (float)(y - Y));
        (float S, float Far) best = (0, float.MaxValue);
        for (int i = 0; i < _last; i++)
        {
            Vector2 a = new(_p[i].X, _p[i].Y), d = new Vector2(_p[i + 1].X, _p[i + 1].Y) - a;
            float f = Math.Clamp(Vector2.Dot(p - a, d) / d.LengthSquared(), 0, 1), far = Vector2.Distance(p, a + d * f);
            if (far < best.Far) best = ((i + f) * _step, far);
        }
        return best;
    }
}

/// <summary>A lane of a freeway in one direction, where a hub and the freeway meet. Forward: from the hub that the plan names first. Lane 0 is next to the barrier.</summary>
public readonly record struct Gate(int Freeway, bool Forward, int Lane);

/// <summary>The lamp of a traffic light that is on.</summary>
public enum Lamp { Red, Yellow, Blue }

/// <summary>Where roads meet: the ways through it, and which of them cars can't use at the same time.</summary>
public sealed class Crossing(double x, double y, bool lights, bool plain, int number, (Timetable Times, int Number)? rails = null)
{
    /// <summary>One where a road runs over rails. Its lights are the lamps and barriers that the train closes.</summary>
    public bool Rails => rails != null;
    public readonly double X = x, Y = y;
    /// <summary>It has traffic lights.</summary>
    public readonly bool Lights = lights;
    /// <summary>Only one road that goes on: nobody has to wait there.</summary>
    public bool Plain { get; private set; } = plain;
    public readonly int Number = number;
    public readonly List<Link> Turns = new();
    bool[,] _meet = new bool[0, 0];
    // ---- the cars of Traffic.Cars that may drive through it now, each with its turn, and those that wait to
    internal readonly List<(TrafficCar Car, Link Turn)> Holders = new(16);
    internal readonly List<TrafficCar> Wanting = new(16);

    const float Go = 14, Yellow = 5, AllRed = 1, Half = Go + Yellow + AllRed;
    float Phase(double seconds, bool vertical)
    {
        // neighbors change at different times
        double t = seconds + (Math.Abs(X * .37 + Y * .53) % (2 * Half)) + (vertical ? Half : 0);
        return (float)(t % (2 * Half));
    }
    /// <summary>With traffic lights: whether cars that come from the north or the south, or the others, may start to cross.</summary>
    public bool Green(double seconds, bool vertical) => rails is var (times, n) ? times.At(n, seconds) == default : Phase(seconds, vertical) < Go;
    /// <summary>The same as long as nobody has to have stopped: through the yellow too.</summary>
    public bool Blue(double seconds, bool vertical) => rails is var (times, n) ? times.At(n, seconds).Down == 0 : Phase(seconds, vertical) < Go + Yellow;
    /// <summary>The lamp that is on, as in Japan: blue, then the yellow one in the middle, then red. Never from blue straight to red.</summary>
    public Lamp Lamp(double seconds, bool vertical) => Green(seconds, vertical) ? Traffic.Lamp.Blue : Blue(seconds, vertical) ? Traffic.Lamp.Yellow : Traffic.Lamp.Red;
    /// <summary>Those who come toward it stop now, and the others don't start yet: one that has waited to turn right in front of them goes.</summary>
    internal bool Late(double seconds, bool vertical) => !Rails && Phase(seconds, vertical) is >= Go + 1 and < Go + Yellow;
    public bool Meet(Link a, Link b) => _meet[a.Turn, b.Turn];

    internal void Finish()
    {
        const float apart = 1.7f, bent = 2.25f;           // m between two cars that pass, more where the corners of one swing out
        int n = Turns.Count;
        _meet = new bool[n, n];
        for (int i = 0; i < n; i++) (Turns[i].Crossing, Turns[i].Turn) = (this, i);
        for (int i = 0; i < n; i++)
            for (int k = 0; k < i; k++)
            {
                Link a = Turns[i], b = Turns[k];
                if (a.From == b.From) continue;                  // one behind the other
                float need = a.Side == 0 && b.Side == 0 ? apart : bent;
                bool meet = false;
                for (float s = 0; s <= a.Length && !meet; s += .5f)
                {
                    var p = a.At(s);
                    for (float t = 0; t <= b.Length && !meet; t += .5f)
                    {
                        var q = b.At(t);
                        float dx = p.X - q.X, dy = p.Y - q.Y;
                        meet = dx * dx + dy * dy < need * need;
                    }
                }
                _meet[i, k] = _meet[k, i] = meet;
                if (meet) Plain = false;
            }
        foreach (var lane in Turns.Select(t => t.From).OfType<Link>().Distinct()) lane.Wait = Clears(lane);
    }

    /// <summary>At an angled crossing a way through it can run past the end of another lane so closely that whoever waited there would stop that car, while both wait for each other.</summary>
    float Clears(Link lane)
    {
        const float half = .81f, length = 4, need = 2 * half + .1f, most = 3, step = .25f;      // of the widest car, and what Cars.Look keeps free
        for (float wait = 0; wait <= most; wait += step) if (Free(wait)) return wait;
        return 0;                                           // a way beside the whole lane: to wait farther back wouldn't help

        bool Free(float wait)
        {
            foreach (var turn in Turns)
            {
                if (turn.From == lane || turn.Around) continue;
                for (float back = wait + half; back <= wait + length - half; back += .5f)
                {
                    var q = lane.At(lane.Length - back);
                    for (float s = 0; s <= turn.Length; s += step)
                    {
                        var p = turn.At(s);
                        float dx = p.X - q.X, dy = p.Y - q.Y;
                        if (dx * dx + dy * dy < need * need) return false;
                    }
                }
            }
            return true;
        }
    }
}

/// <summary>A place to park at the curb of a road, at the end of In.</summary>
public sealed record Space(Link In, Link Out);

/// <summary>The roads of one hub, or one freeway, as links.</summary>
public sealed class Network(string name, int hub, int freeway)
{
    public readonly string Name = name;
    /// <summary>The number of the hub in the RoadMap, or -1; and so for the freeway.</summary>
    public readonly int Hub = hub, Freeway = freeway;
    /// <summary>A barrier runs along its middle.</summary>
    public bool Divided { get; init; }
    public readonly List<Link> Links = new();
    public readonly List<Crossing> Crossings = new();
    public readonly List<Space> Spaces = new();
    /// <summary>Where cars come in.</summary>
    public readonly Dictionary<Gate, Link> Enter = new();
    /// <summary>Pairs of crossings on a road with no room for lanes between them: what meets it there, where, and how far apart they have to be.</summary>
    public readonly List<(Road Road, (string Name, double U) First, (string Name, double U) Second, double Least)> TooClose = new();
    /// <summary>Meters of all its lanes.</summary>
    public float Lanes { get; private set; }
    /// <summary>Cars that are in it or on their way to it.</summary>
    internal int Load;

    /// <summary>Takes away the lanes that lead over a gate where nothing goes on, and those that nobody comes to over one. to, from: the network that a gate leads to, and the one that cars come from, or null when that isn't here. False when there are none.</summary>
    internal bool Close(Func<Gate, Network?> to, Func<Gate, Network?> from)
    {
        var shut = Links.Where(l => l.Leaves is { } g && to(g)?.Enter.ContainsKey(g) == false).ToHashSet();
        var empty = Enter.Keys.Where(g => from(g)?.Links.Exists(l => l.Leaves == g) == false).ToList();
        foreach (var g in empty) Enter.Remove(g);
        if (shut.Count + empty.Count == 0) return false;
        Links.RemoveAll(shut.Contains);
        foreach (var l in Links) l.Next.RemoveAll(shut.Contains);
        foreach (var (gate, _) in Enter.Where(e => shut.Contains(e.Value)).ToList()) Enter.Remove(gate);
        foreach (var _ in Finish()) { }
        return true;
    }

    /// <summary>Takes away what leads nowhere and what nobody can reach, and numbers the rest.</summary>
    internal IEnumerable<object?> Finish()
    {
        while (true)
        {
            var reached = Links.SelectMany(l => l.Next).Concat(Enter.Values).ToHashSet();
            var gone = Links.Where(l => l.Next.Count == 0 && l.Leaves == null || !reached.Contains(l)).ToHashSet();
            if (gone.Count == 0) break;
            Links.RemoveAll(gone.Contains);
            foreach (var l in Links) l.Next.RemoveAll(gone.Contains);
            foreach (var c in Crossings) c.Turns.RemoveAll(gone.Contains);
            Spaces.RemoveAll(s => gone.Contains(s.In) || gone.Contains(s.Out));
            foreach (var (gate, _) in Enter.Where(e => gone.Contains(e.Value)).ToList()) Enter.Remove(gate);
        }
        for (int i = 0; i < Links.Count; i++) (Links[i].Number, Links[i].Network) = (i, this);
        yield return null;
        foreach (var c in Crossings)
        {
            c.Finish();
            yield return null;
        }
        Lanes = Links.Where(l => l.Kind == LinkKind.Lane).Sum(l => l.Length);
    }
}
