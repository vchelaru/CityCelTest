using System.Numerics;
using CarPhysics;

namespace Traffic;

/// <summary>
/// Drives the player's car along the roads to a place, as a calm person with a gamepad does: it keeps a speed, its own or that of the traffic on each road, slows down for bends, stops at red lights,
/// lets others go first and stays behind them. It only gives pedals and wheel. No graphics.
/// </summary>
public sealed class Driver
{
    const float Dt = (float)Car.Step;
    const float Brakes = 1.8f, Gains = 1.8f, Hardest = 7;          // m/s2: for what it sees coming, to get faster, and at most
    const float Aside = 2.3f;                                       // m/s2 to the side in a bend
    const float Around = 3000;                                      // m that it drives rather than turn around, for which a street is too narrow
    const float HalfParked = .75f, HalfLong = 1.6f;                 // m, half the width and the length of a parked car
    const float Passing = 1.75f;                                    // m that another car needs between a parked one and this one
    const float Over = 12;                                          // m before and behind a parked car where it is not in the middle of its lane
    const float NoLanes = 20 / 3.6f;                                // m/s where only one car fits
    const float Apart = 2.5f;                                       // m between its way and the lane of those who come toward it, which it keeps in a bend
    const float Crawls = 1.8f;                                      // m/s in the tightest turn, where the wheels of a small car still turn far enough for a corner of two streets 7 m wide
    const float Patience = 12;                                      // s that it lets others go first

    readonly RoadMap _map;
    readonly Cars? _traffic;
    readonly Vector2? _goal;
    readonly float? _speed;
    readonly Route _route;
    readonly List<Vector2> _way = new();                            // a point for every meter, from 0,0
    float[] _fast = [];                                             // m/s at each of them, slow enough for all that follows
    readonly List<(float From, Link Turn)> _turns = new();
    readonly List<Standing> _parked = new();
    Vector2[] _lane = [];                                           // the way without the room that it leaves for parked cars
    // m that it moves over for cars at its own curb and in its way, m for those at the other curb (+ right), and 0 to 1 where one at its own forbids that
    float[] _toLeft = [], _toRight = [], _across = [], _own = [];
    readonly HashSet<(double, double)> _passes = new();
    (int, Vector2, Vector2) _known;
    float _s, _limit, _most = Hardest, _before, _missing, _pulls, _waited;
    bool _planned, _fixed;                                          // it has looked for a way over roads without lanes, and drives on one
    float _gas, _steer;                                             // m/s2 that it wants, and the angle of the wheels
    int _step;

    /// <summary>It stands where the way ends.</summary>
    public bool Arrived { get; private set; }
    /// <summary>No road leads there.</summary>
    public bool Lost { get; private set; }
    /// <summary>What it waits for, or "".</summary>
    public string Why { get; private set; } = "";
    /// <summary>The roads that the way it laid last leads over, each with its meters, in the order that it drives them. A crossing counts for the road before it.</summary>
    public IReadOnlyList<(string Road, int Meters)> Roads => _roads;
    /// <summary>How many ways it has laid: one more each time that it goes another way than before.</summary>
    public int Ways { get; private set; }
    readonly List<(string Road, int Meters)> _roads = new();
    /// <summary>Meters to go.</summary>
    public float Left => Math.Max(_way.Count - 1 - _s, 0);

    /// <summary>goal: null only to hold the speed. speed: in m/s, or null for what the traffic drives on each road. car: goes on from what it does now.</summary>
    public Driver(RoadMap map, Cars? traffic, Vector2? goal, float? speed, Car car)
    {
        (_map, _traffic, _goal, _speed, _route) = (map, traffic, goal, speed, new(map, Around));
        (_steer, _before) = (car.Latest.SteerAngle, car.Latest.Speed);
    }

    /// <summary>What it does in the next step.</summary>
    public DriverInput Next(Car car)
    {
        var s = car.Latest;
        float turned = _steer / Lock(car.Values, s.Speed);
        if (_goal is { } goal)
        {
            if (!_planned) (_planned, _fixed) = (true, OffLane(goal, s, car.Values));
            if (Lost) return new(Pedals(car, 0), turned, true);
            if (!_fixed)
            {
                _route.Follow(goal, s.InWorld, s.Height, s.Heading, true);
                if (Lost = !_route.Leads) return new(Pedals(car, 0), turned, true);
                if (_known != (_route.Points.Count, _route.Points[0], _route.Points[1]))
                {
                    _known = (_route.Points.Count, _route.Points[0], _route.Points[1]);
                    Lay(s, car.Values, _route.Points, 0, 0);
                }
            }
            Advance(s);
            turned = Steer(car, s);
            if (_step++ % 6 == 0) Look(car, s);
            if (Left < 1) (_limit, Arrived) = (0, MathF.Abs(s.Speed) < .1f);
        }
        else _limit = _speed ?? 0;
        return new(Pedals(car, _limit), turned, true);
    }

    /// <summary>Only the pedals, for a speed in m/s.</summary>
    public float Pedals(Car car, float speed)
    {
        var v = car.Values;
        float now = car.Latest.Speed;
        _pulls += ((now - _before) / Dt - _pulls) * (1 - MathF.Exp(-Dt / .15f));
        _before = now;
        float wants = Math.Min(Math.Clamp((speed - now) * (speed > now ? 1.2f : 4), -Hardest, Gains), _most);
        _gas = wants < -3 ? wants : _gas + Math.Clamp(wants - _gas, -8 * Dt, 3 * Dt);
        if (speed < .05f && now < .3f) return 0;                    // the brake would become the reverse gear
        // what hills and curves take, learned from what the car does
        _missing = Math.Clamp(_missing + (_gas - _pulls) * Dt, -3, 3);
        int gear = car.Latest.Gear;
        float pull = v.Acceleration * Math.Max((gear < 0 ? v.ReverseGear : v.Gears[gear - 1]) / v.Gears[0], v.LeastPull);
        float air = v.AirDrag * MathF.Pow(now * 3.6f / v.AirSpeed, 2), force = _gas + air + _missing;
        // a foot that rests on the gas neither pulls nor lets the engine brake
        return force > 0 ? Math.Min(force / pull, 1) : force > -.2f || now < .3f ? .001f : Math.Max(force / v.Braking, -1);
    }

    /// <summary>The largest angle of the wheels, as the car has it at this speed.</summary>
    static float Lock(CarValues v, float speed) => float.Lerp(v.SteerSlow, v.SteerAtSpeed, Math.Clamp(MathF.Sqrt(MathF.Abs(speed) * 3.6f / v.SteerSpeed), 0, 1)) * MathF.PI / 180;

    /// <summary>The speed in m/s up to which the wheels turn far enough for a bend of this radius: the faster, the less they turn.</summary>
    static float Turns(CarValues v, float radius)
    {
        float needs = MathF.Atan(v.Wheelbase / radius) * 180 / MathF.PI;
        if (needs <= v.SteerAtSpeed) return float.MaxValue;
        float share = Math.Clamp((v.SteerSlow - needs) / (v.SteerSlow - v.SteerAtSpeed), 0, 1);
        return Math.Max(share * share * v.SteerSpeed / 3.6f, Crawls);
    }

    /// <summary>Toward a point of the way that is farther ahead the faster it goes.</summary>
    float Steer(Car car, in CarState s)
    {
        var v = car.Values;
        float back = v.Wheelbase / 2 - v.AxlesAhead, far = Math.Clamp(.7f + s.Speed * .4f, 1.5f, 12);
        Vector2 ahead = new(MathF.Cos(s.Heading), MathF.Sin(s.Heading)), to = At(_s + far, s.Origin) - (s.Position - ahead * back);
        float off = MathF.IEEERemainder(MathF.Atan2(to.Y, to.X) - s.Heading, MathF.Tau);
        float most = Lock(v, s.Speed), wants = MathF.Abs(off) > MathF.PI / 2 ? MathF.CopySign(most, off) : MathF.Atan(2 * v.Wheelbase * MathF.Sin(off) / to.Length());
        _aims = off;
        wants = Math.Clamp(wants, -most, most);
        _steer += Math.Clamp((wants - _steer) * (1 - MathF.Exp(-Dt / .08f)), -2 * Dt, 2 * Dt);
        return Math.Clamp(_steer / most, -1, 1);
    }
    float _aims;

    // ------------------------------------------------------------ the way
    Vector2 At(float s, Vector2 origin)
    {
        int i = Math.Clamp((int)s, 0, _way.Count - 2);
        Vector2 a = _way[i] - origin, b = _way[i + 1] - origin;
        return a + (b - a) * (s - i);                               // straight on behind its end
    }

    /// <summary>When it stands on a road without lanes or goes to one: lays the shortest way, and keeps to it. False when lanes lead all the way.</summary>
    bool OffLane(Vector2 goal, in CarState s, CarValues values)
    {
        var (here, there) = (OffLanes.Of(_map, s.InWorld), OffLanes.Of(_map, goal));
        if (here == null && there == null) return false;
        var ahead = new Vector2(MathF.Cos(s.Heading), MathF.Sin(s.Heading));
        var firsts = here?.Ways(ahead, false, there) ?? [new([], (s.InWorld, ahead))];
        var lasts = there?.Ways(null, true) ?? [new([], (goal, default))];
        var (best, least, first, last) = (new List<Vector2>(), float.MaxValue, 0f, 0f);
        foreach (var a in firsts)
        {
            if (a.Lane is not { } from)
            {
                if (a.Length < least) (best, least, first, last) = (a.Way, a.Length, a.Length, 0);
                continue;
            }
            foreach (var b in lasts)
            {
                var way = new List<Vector2>();
                if (b.Lane is not { } to || !_route.From(to.At, from.At, s.Height, MathF.Atan2(from.Goes.Y, from.Goes.X), way) || way.Count < 2) continue;
                // it must come to the corner from the side that the turn begins on
                if (there != null && Vector2.Dot(Vector2.Normalize(way[^1] - way[^2]), to.Goes) > 0) continue;
                List<Vector2> all = [.. a.Way, .. way.Where(p => (a.Way.Count == 0 || Vector2.Distance(p, a.Way[^1]) > 1) && (b.Way.Count == 0 || Vector2.Distance(p, b.Way[^1]) > 1)), .. Enumerable.Reverse(b.Way)];
                float length = all.Zip(all.Skip(1)).Sum(p => Vector2.Distance(p.First, p.Second));
                if (length < least) (best, least, first, last) = (all, length, a.Length, b.Length);
            }
        }
        if (best.Count < 2) return Lost = here != null;              // there is no room to turn around on such a road
        Lay(s, values, best, first, last);
        return true;
    }

    /// <summary>first, last: m of the line at both ends that have no lanes.</summary>
    void Lay(in CarState s, CarValues values, IReadOnlyList<Vector2> line, float first, float last)
    {
        _way.Clear();
        _way.Add(line[0]);
        float rest = 1;
        for (int i = 1; i < line.Count; i++)
        {
            Vector2 a = line[i - 1], d = line[i] - a;
            float all = d.Length(), at = rest;
            for (; at <= all; at++) _way.Add(a + d * (at / all));
            rest = at - all;
        }
        // a way of whole meters has it already, and two points at one place have no direction
        if (_way[^1] != line[^1]) _way.Add(line[^1]);

        int n = _way.Count;
        float Bend(int i, int reach)
        {
            if (i < reach || i + reach >= n) return 0;
            Vector2 a = _way[i] - _way[i - reach], b = _way[i + reach] - _way[i];
            return MathF.Atan2(a.X * b.Y - a.Y * b.X, Vector2.Dot(a, b)) / reach;
        }
        // what is close to the way
        var squares = new Dictionary<(int, int), List<int>>();
        for (int i = 0; i < n; i++)
        {
            var key = ((int)MathF.Floor(_way[i].X / 8), (int)MathF.Floor(_way[i].Y / 8));
            if (!squares.TryGetValue(key, out var list)) squares[key] = list = new();
            list.Add(i);
        }
        float Close(Vector2 p, out int at)
        {
            float least = float.MaxValue;
            at = 0;
            int x = (int)MathF.Floor(p.X / 8), y = (int)MathF.Floor(p.Y / 8);
            for (int i = x - 1; i <= x + 1; i++)
                for (int k = y - 1; k <= y + 1; k++)
                    if (squares.TryGetValue((i, k), out var list))
                        foreach (int w in list) if (Vector2.Distance(_way[w], p) is var d && d < least) (least, at) = (d, w);
            return least;
        }
        var nets = _map.There(_map.RegionAt(s.InWorld.X, s.InWorld.Y))!;

        _fast = new float[n];
        var on = new string?[n];
        var against = new float[n];                                 // m to the closest lane of those who come toward it, on the outer side of its bend
        Array.Fill(against, float.MaxValue);
        foreach (var l in nets.SelectMany(net => net.Links))
            for (float at = 0; l.Kind == LinkKind.Lane && at <= l.Length; at++)
            {
                var p = Lanes.Place(l, at);
                float far = Close(p, out int i);
                if (far > Apart + .4f || i >= n - 1) continue;
                var goes = Vector2.Normalize(_way[i + 1] - _way[i]);
                float with = Vector2.Dot(goes, l.Way(at));
                // not of a road that only crosses it
                if (far < 1 && with > .9f) (_fast[i], on[i]) = (l.Fastest, l.Road);
                else if (with < -.5f && Vector2.Dot(p - _way[i], new(goes.Y, -goes.X)) * Bend(i, 3) > 0) against[i] = Math.Min(against[i], far);
            }
        _roads.Clear();
        Ways++;
        for (int i = 0; i < n - 1; i++)
            if (_roads.Count > 0 && (on[i] == null || on[i] == _roads[^1].Road)) _roads[^1] = (_roads[^1].Road, _roads[^1].Meters + 1);
            else if (on[i] != null) _roads.Add((on[i]!, 1));
        // a road overhead that only crosses above the way is not one of its roads
        for (int i = _roads.Count - 2; i > 0; i--)
            if (_roads[i].Meters < 20 && _roads[i - 1].Road == _roads[i + 1].Road)
            {
                _roads[i - 1] = (_roads[i - 1].Road, _roads[i - 1].Meters + _roads[i].Meters + _roads[i + 1].Meters);
                _roads.RemoveRange(i, 2);
                i--;
            }
        if (_speed is { } held) Array.Fill(_fast, held);
        else
        {
            // through a crossing as on the road before it, and up to the first lane as on that one
            float now = Array.Find(_fast, f => f > 0);
            for (int i = 0; i < n; i++) now = _fast[i] = _fast[i] > 0 ? _fast[i] : now;
        }
        for (int i = 0; i < n; i++) if (i < first || i > n - last) _fast[i] = _fast[i] > 0 ? Math.Min(_fast[i], NoLanes) : NoLanes;
        const int reach = 5;                                        // m to both sides of a place, over which a bend is looked at
        for (int i = 0; i < n; i++) _fast[i] = Math.Min(_fast[i], MathF.Sqrt(Aside / Math.Max(MathF.Abs(Bend(i, reach)), 1e-4f)));
        // and no faster than its wheels still turn far enough, or it leaves a tight turn on the lane of those who come toward it
        for (int i = 0; i < n; i++) _fast[i] = Math.Min(_fast[i], Turns(values, 1 / Math.Max(MathF.Abs(Bend(i, 3)), 1e-4f)));
        _fast[^1] = 0;
        for (int i = n - 2; i >= 0; i--) _fast[i] = Math.Min(_fast[i], MathF.Sqrt(_fast[i + 1] * _fast[i + 1] + 2 * Brakes));

        // the crossings that it leads through
        _turns.Clear();
        foreach (var net in nets)
            foreach (var x in net.Crossings)
                if (!x.Plain)
                    foreach (var t in x.Turns)
                        if (Close(Lanes.Place(t, 0), out int from) < 1 && Close(Lanes.Place(t, t.Length / 2), out int middle) < 1 && Close(Lanes.Place(t, t.Length), out int end) < 1 && from < middle && middle < end)
                            _turns.Add((from, t));
        // a little wide in tight bends, or the inner rear wheel would roll over the curb. Less through a whole bend that ends beside the lane of those who
        // come toward it: one of them may wait there
        var most = new float[n];
        for (int i = 0; i < n; i++) most[i] = Math.Min(.4f, Math.Max(against[i] - Apart, 0));
        for (int i = 1; i < n; i++) if (MathF.Abs(Bend(i, 3)) > .02f) most[i] = Math.Min(most[i], most[i - 1]);
        for (int i = n - 2; i >= 0; i--) if (MathF.Abs(Bend(i, 3)) > .02f) most[i] = Math.Min(most[i], most[i + 1]);
        var wide = new Vector2[n];
        for (int i = 0; i < n; i++)
        {
            var d = Vector2.Normalize(_way[Math.Min(i + 1, n - 1)] - _way[Math.Max(i - 1, 0)]);
            wide[i] = _way[i] + new Vector2(d.Y, -d.X) * Math.Clamp(Bend(i, 3) * 2, -most[i], most[i]);
        }
        for (int i = 0; i < n; i++) _way[i] = wide[i];
        (_lane, _toLeft, _toRight, _across, _own) = (wide, new float[n], new float[n], new float[n], new float[n]);
        _passes.Clear();
        _turns.Sort((a, b) => a.From.CompareTo(b.From));

        _s = 0;
        float near = float.MaxValue;
        for (int i = 0; i < n && i < 100; i++) if (Vector2.Distance(_way[i], s.InWorld) is var d && d < near) (near, _s) = (d, i);
    }

    /// <summary>How far along the way the car is.</summary>
    void Advance(in CarState s)
    {
        float least = float.MaxValue, best = _s;
        for (int i = Math.Max((int)_s - 3, 0); i < _way.Count - 1 && i < _s + 8; i++)
        {
            Vector2 a = _way[i] - s.Origin, d = _way[i + 1] - _way[i];
            float f = Math.Clamp(Vector2.Dot(s.Position - a, d) / Math.Max(d.LengthSquared(), 1e-6f), 0, 1), far = Vector2.Distance(s.Position, a + d * f);
            if (far < least) (least, best) = (far, i + f);
        }
        _s = best;
    }

    // ------------------------------------------------------------ twenty times a second: how fast
    void Look(Car car, in CarState s)
    {
        float v = s.Speed, nose = car.Values.Length / 2;
        string why = "";
        _limit = _fast[Math.Clamp((int)(_s + v * .2f), 0, _fast.Length - 1)];
        if (MathF.Abs(_aims) > 1) _limit = Math.Min(_limit, 2.5f);  // it turns around
        _most = Hardest;
        if (_traffic != null)
        {
            FindParked(car, s, 45);
            MakeRoom(car, s);
            for (int i = 0; i < _turns.Count; i++)
            {
                var (from, turn) = _turns[i];
                float to = from - _s - nose;
                if (to < -.5f || MathF.Abs(turn.At(0).Z - s.Height) > 3) continue;       // that one lies below or above the road here
                if (to > v * v / (2 * Brakes) + 12) break;
                if ((Waits(turn, to, v, car.Values.Length) ?? (turn.Crossing!.Rails ? NoRoom(car, s, i, to) : null)) is not { } reason) continue;
                _limit = Math.Min(_limit, MathF.Sqrt(2 * Brakes * Math.Max(to - .8f, 0)));
                why = reason;
                break;
            }
            if (why == "" && _waited < Patience && Narrow(car, s) is { } there && there > v * v / 8)
            {
                _limit = Math.Min(_limit, MathF.Sqrt(2 * Brakes * Math.Max(there - Over + HalfLong, 0)));
                why = "an oncoming car, next to a parked one";
            }
            if (Ahead(car, s) is var (gap, along) && gap < float.MaxValue)
            {
                // the same rule as the traffic's own
                float wish = 2 + v * 1.1f + v * (v - along) / (2 * MathF.Sqrt(Gains * Brakes));
                _most = gap < 1.6f && along < .3f ? -Hardest : Math.Max(Gains * (1 - wish * MathF.Abs(wish) / (gap * gap)), -Hardest);
                if (gap < 2.2f && along < .3f) _limit = 0;
                if (_most < .3f && why == "") why = "a car ahead";
            }
        }
        Why = v < 1 && _limit < 1 || _most < 0 ? why : "";
        _waited = v < 1 && why != "" ? _waited + 6 * Dt : v > 2 ? 0 : _waited;
    }

    /// <summary>Why it can't drive over a crossing yet that is this far ahead, or null.</summary>
    string? Waits(Link turn, float to, float v, float length)
    {
        var x = turn.Crossing!;
        double now = _traffic!.Seconds;
        if (x.Lights && !x.Green(now, turn.Vertical) && (!x.Blue(now, turn.Vertical) || to > v * v / 6) && to > v * v / (2 * Hardest) - .5f) return x.Rails ? "a train" : "a red light";
        if (to < v * v / 8 && v > 2) return null;                   // too late to stop for politeness
        foreach (var (_, other) in x.Holders) if (other.From != turn.From && x.Meet(other, turn)) return "a car that crosses";
        if (_waited > Patience) return null;
        float mine = (Math.Max(to, 0) + turn.Length + length) / Math.Max(Math.Min(turn.Fastest, v + 2), 2);
        foreach (var o in x.Wanting)
            if (o.Wants is { } other && !o.Stuck && (o.Speed > 1 || o.WantsIn < 1) && o.WantsIn < mine && other.From != turn.From && x.Meet(other, turn)
                && (other.Rank < turn.Rank || turn.Side < 0 && other.Side >= 0) && (!x.Lights || x.Green(now, other.Vertical))) return "a car that goes first";
        return null;
    }

    /// <summary>Why it would have to stop on the rails that are this far ahead, or null: behind another car, or at a light right behind them.</summary>
    string? NoRoom(Car car, in CarState s, int rails, float to)
    {
        if (to < s.Speed * s.Speed / (2 * Hardest)) return null;
        float needs = to + _turns[rails].Turn.Length + car.Values.Length + 2.5f;
        if (Ahead(car, s) is var (gap, along) && gap < needs && along < 2.5f) return "room behind the rails";
        return rails + 1 < _turns.Count && _turns[rails + 1] is var (from, turn) && from - _s - car.Values.Length / 2 < needs && turn.Crossing!.Lights && !turn.Crossing.Green(_traffic!.Seconds, turn.Vertical) ? "a red light" : null;
    }

    /// <summary>The parked cars within so many meters: those of the traffic, and those that the city has put there.</summary>
    void FindParked(Car car, in CarState s, float seen)
    {
        _parked.Clear();
        car.World.Standing(s.InWorld, seen, _parked);
        _parked.RemoveAll(static p => CityGen.Catalog.IsLoose(p.Kind));             // at the walls, and far narrower than a car
        foreach (var c in _traffic!.All) if (c.Doing == Doing.Parked && Vector2.Distance(new((float)(c.X - s.Origin.X), (float)(c.Y - s.Origin.Y)), s.Position) < seen) _parked.Add(new("", c.X, c.Y, c.Height, c.Heading, ""));
    }

    /// <summary>Leads the way around parked cars that its own car, which may be wide, would pass too closely.</summary>
    void MakeRoom(Car car, in CarState s)
    {
        const float room = .35f, most = .7f, before = 9;            // m between the sides; m to move over at most, and before and behind them to do it in
        foreach (var p in _parked)
        {
            if (MathF.Abs(p.Height - s.Height) > 3 || _passes.Contains(p.Key)) continue;
            var at = new Vector2((float)(p.X - s.Origin.X), (float)(p.Y - s.Origin.Y));
            var (best, least) = (-1, 25f);
            for (int i = (int)_s; i < _way.Count - 1 && i < _s + 45; i++) if (Vector2.DistanceSquared(_lane[i] - s.Origin, at) is var far && far < least) (best, least) = (i, far);
            if (best < 0) continue;
            _passes.Add(p.Key);
            Vector2 goes = Vector2.Normalize(_lane[best + 1] - _lane[best]), to = at - (_lane[best] - s.Origin);
            float off = goes.X * to.Y - goes.Y * to.X, side = car.Values.Width / 2 + HalfParked, over = Math.Min(side + room - MathF.Abs(off), most);
            // one at the other curb: who comes toward it swings around it
            bool across = MathF.Abs(off) > side + 1.2f;
            if (across) over = Math.Min(side + Passing + room - MathF.Abs(off), .4f);
            over = Math.Max(over, 0);
            for (int i = Math.Max(best - (int)Over, 1); i < _way.Count - 1 && i <= best + Over; i++)
            {
                float f = Math.Clamp((Over - Math.Abs(i - best)) / before, 0, 1);
                f *= f * (3 - 2 * f);
                if (across) { if (over * f > MathF.Abs(_across[i])) _across[i] = off > 0 ? over * f : -over * f; }
                else
                {
                    var moves = off > 0 ? _toRight : _toLeft;
                    (moves[i], _own[i]) = (Math.Max(moves[i], over * f), Math.Max(_own[i], f));
                }
                var d = Vector2.Normalize(_lane[i + 1] - _lane[i - 1]);
                _way[i] = _lane[i] + new Vector2(d.Y, -d.X) * (_toRight[i] - _toLeft[i] + _across[i] * (1 - _own[i]));
            }
        }
    }

    /// <summary>Meters to a parked car that stands close to its way, when somebody who comes toward it would be there at the same time.</summary>
    float? Narrow(Car car, in CarState s)
    {
        const float meets = 1.2f;                                   // m between the sides of two cars
        float half = car.Values.Width / 2, nose = car.Values.Length / 2, v = Math.Max(s.Speed, 3), seen = s.Speed * s.Speed / (2 * Brakes) + 20;
        float? first = null;
        foreach (var p in _parked)
        {
            if (Beside(p.X, p.Y, p.Height, p.Heading, s, seen) is not var (at, off, _) || off > half + HalfParked + Passing) continue;
            float begins = at - Over, ends = at + Over, to = at - HalfLong - nose;
            if (to < 0 || to >= (first ?? float.MaxValue)) continue;
            float enters = Math.Max(begins - nose, 0) / v, leaves = (ends + nose) / v;
            foreach (var o in _traffic!.All)
            {
                if (o.Doing != Doing.Driving || Beside(o.X, o.Y, o.Height, o.Heading, s, seen + 60) is not var (from, _, with) || with > -.5f || Between(o, begins, ends) > half + o.Kind.Half + meets) continue;
                float reach = o.Kind.Length / 2;
                if (from + reach < begins || (from - reach - ends) / Math.Max(o.Speed, 1) > leaves || (from + reach - begins) / Math.Max(o.Speed, 1) < enters) continue;
                first = to;
                break;
            }
        }
        return first;
    }

    /// <summary>How close the way of another car comes to this one, between two places ahead: it may move over for parked cars, too.</summary>
    float Between(TrafficCar o, float begins, float ends)
    {
        float least = float.MaxValue;
        for (float d = Math.Max(begins, 0); d < ends; d++)
        {
            var at = At(_s + d, default);
            for (int i = o.At; i < o.Route.Count && i < o.At + 3; i++) least = Math.Min(least, o.Route[i].Closest(at.X, at.Y).Far);
        }
        return least;
    }

    /// <summary>Where a car is along the way, counted from here, how far beside it, and from -1 to 1 whether it goes the same way. Null: not on this stretch.</summary>
    (float At, float Off, float With)? Beside(double x, double y, float height, float heading, in CarState s, float seen)
    {
        var at = new Vector2((float)(x - s.Origin.X), (float)(y - s.Origin.Y));
        if (Vector2.Distance(at, s.Position) > seen || MathF.Abs(height - s.Height) > 3) return null;
        var (best, least) = (0f, 25f);
        for (float d = 0; d < seen; d++) if (Vector2.DistanceSquared(At(_s + d, s.Origin), at) is var far && far < least) (best, least) = (d, far);
        if (least == 25 || best == 0) return null;
        var goes = Vector2.Normalize(At(_s + best + 1, s.Origin) - At(_s + best, s.Origin));
        var off = at - At(_s + best, s.Origin);
        return (best, MathF.Abs(goes.X * off.Y - goes.Y * off.X), goes.X * MathF.Cos(heading) + goes.Y * MathF.Sin(heading));
    }

    /// <summary>Meters to the first car on its way, and how fast that one goes along it.</summary>
    (float Gap, float Along) Ahead(Car car, in CarState s)
    {
        const float margin = .12f;
        float half = car.Values.Width / 2, front = car.Values.Length / 2 - half, seen = s.Speed * s.Speed / (2 * Brakes) + s.Speed * 1.5f + 12;
        var (gap, along) = (float.MaxValue, 0f);
        foreach (var c in _traffic!.All)
        {
            if (c.Doing == Doing.Away) continue;
            var at = new Vector2((float)(c.X - s.Origin.X), (float)(c.Y - s.Origin.Y));
            if (Vector2.Distance(at, s.Position) > seen + 6 || MathF.Abs(c.Height - s.Height) > 2) continue;
            var way = new Vector2(MathF.Cos(c.Heading), MathF.Sin(c.Heading));
            float reach = c.Kind.Length / 2 - c.Kind.Half, wide = half + c.Kind.Half + (c.On?.Kind == LinkKind.Out ? .7f : margin);      // one that leaves the curb comes over
            // one that turns or crosses is soon farther on
            int soon = c.Doing == Doing.Driving && c.On?.Kind == LinkKind.Turn ? 3 : 1;
            for (int e = -1; e <= soon; e++)
            {
                var p = at + way * (e <= 1 ? reach * e : reach + c.Speed * (e - 1) * .5f);
                for (float d = 0; d < seen && d < gap + half + c.Kind.Half; d += .5f)
                {
                    var on = At(_s + front + d, s.Origin);
                    if (Vector2.DistanceSquared(on, p) > wide * wide) continue;
                    var goes = Vector2.Normalize(At(_s + front + d + 1, s.Origin) - on);
                    if (d == 0 && Vector2.Dot(p - on, goes) < 0) break;     // beside it or behind it
                    if (d - .3f < gap) (gap, along) = (Math.Max(d - .3f, .05f), Math.Max(c.Speed * Vector2.Dot(way, goes), 0));
                    break;
                }
            }
        }
        return (gap, along);
    }
}
