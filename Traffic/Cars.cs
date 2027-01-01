using System.Numerics;
using CarPhysics;

namespace Traffic;

/// <summary>The car that somebody drives, as the traffic sees it. X, Y: from 0,0.</summary>
public readonly record struct Player(double X, double Y, float Height, float Heading, float Length, float Width, Vector2 Velocity)
{
    public static Player Of(Car car)
    {
        var s = car.Latest;
        return new((double)s.Origin.X + s.Position.X, (double)s.Origin.Y + s.Position.Y, s.Height, s.Heading, car.Values.Length, car.Values.Width, car.Motion.Velocity);
    }
}

/// <summary>
/// The traffic: a fixed number of cars around the player, each on a trip from one parking space to another. It moves in the fixed steps of the
/// car's physics and draws all its choices from a seed, so the same drive meets the same traffic. No graphics.
/// Others may play too, see Shared.cs. This file: who there is, where they come and go. Driving.cs: how they drive. Trouble.cs: what they do when something is wrong.
/// </summary>
public sealed partial class Cars
{
    const float Step = (float)Car.Step;
    const int ThinksEvery = 8;                            // steps
    const int Anywhere = -2;                              // the goal of one that finds no way to any town: onto a freeway, whichever it can
    const float Close = 40, Nowhere = -1000;               // m from the player inside which no car appears; height of those that aren't in the world

    /// <summary>A car or a thing as others see it: three circles in a row, and for one that may stand at an angle its corners, which are outside of those.</summary>
    struct Shape
    {
        public double X, Y;
        public float Z, WayX, WayY, Reach, Radius, Vx, Vy;
        public bool Here, Corners;
        public readonly int Circles => Corners ? 7 : 3;
        /// <summary>One of its circles: how far from its middle, and its radius.</summary>
        public readonly (float X, float Y, float Radius) Circle(int i)
        {
            const float small = .1f;
            if (i < 3) return (WayX * Reach * (i - 1), WayY * Reach * (i - 1), Radius);
            float along = (Reach + Radius - small) * (i < 5 ? 1 : -1), left = (Radius - small) * ((i & 1) == 0 ? 1 : -1);
            return (WayX * along - WayY * left, WayY * along + WayX * left, small);
        }
        public readonly float Speed => MathF.Sqrt(Vx * Vx + Vy * Vy);
    }

    public readonly RoadMap Map;
    readonly Router _router;
    readonly TrafficSettings _set;
    readonly Movables _bodies;
    readonly int _first;
    readonly TrafficCar[] _cars;
    Shape[] _shapes;                              // of the cars, then of the player, then of things that lie around
    readonly int[] _loose;                                 // the things of those last ones
    int _shapeCount;
    readonly HashSet<Space> _taken = new();
    readonly List<Network> _near = new(), _around = new();
    readonly List<Link> _best = new(256), _rest = new(256);   // while it looks for a way, so that nothing is thrown away afterwards
    double _nearX = double.MaxValue, _nearY;
    Luck _luck;
    Player _player;
    long _step;
    int _here, _most = int.MaxValue;                       // cars in the world, and how many may be, by the lanes near the player
    int _searches;                                         // in this step
    /// <summary>The world, counted from 0,0. Without one, a car that was hit takes the ground beside its lane as free.</summary>
    public IWorld? World;

    public IReadOnlyList<TrafficCar> All => _cars;
    /// <summary>The hubs and freeways around the player.</summary>
    public IReadOnlyList<Network> Near => _near;
    public double Seconds => _step * Car.Step;
    /// <summary>How often a car was taken away because nothing else helped it, and why the last time.</summary>
    public int TakenAway { get; private set; }
    public Action<TrafficCar, string>? OnTakenAway;

    /// <summary>What has to be in Movables for these settings, behind everything else.</summary>
    public static IEnumerable<Placed> Bodies(TrafficSettings set)
    {
        // most are small cars. The kinds stay together, since each is drawn as one batch
        int n = (int)set.Cars, taxis = n / 6, trucks = n / 6, large = (int)(n * set.DeliveryTrucks);
        for (int i = 0; i < n; i++)
        {
            var kind = CarKind.All[i >= n - large ? 3 : i >= n - large - trucks ? 2 : i >= n - large - trucks - taxis ? 1 : 0];
            yield return new(kind.Model, default, Nowhere, 0, kind.Colors[i % kind.Colors.Length]);
        }
    }

    /// <summary>bodies: ends with what Bodies gave for the same settings.</summary>
    public Cars(RoadMap map, TrafficSettings set, Movables bodies)
    {
        (Map, _set, _bodies, _router) = (map, set, bodies, new(map));
        _cars = new TrafficCar[(int)set.Cars];
        _first = bodies.Count - _cars.Length;
        _said = new string?[4, _cars.Length + 2];
        for (int b = TrafficCar.Thing; b < _cars.Length; b++) if (b != TrafficCar.Nobody) foreach (var what in Enum.GetValues<Said>()) Say(what, b);
        for (int i = 0; i < _cars.Length; i++) _cars[i] = new(i, _first + i, Array.Find(CarKind.All, k => k.Model == bodies.Begins(_first + i).Kind)!, bodies.Begins(_first + i).Color);
        _loose = new int[Math.Min(_first, 64)];
        _shapes = new Shape[_cars.Length + 1 + _loose.Length];
        Reset();
    }

    /// <summary>All anew, when the things of the world go back to where they began.</summary>
    public void Reset()
    {
        foreach (var c in _cars) Leave(c);
        Open(true);
        Count();
        (_luck, _step, _nearX, _shapeCount, _lying) = (new((ulong)_set.Seed), Told ? _step : 0, double.MaxValue, _cars.Length + 1, _cars.Length + 1);
    }

    // ------------------------------------------------------------ for others
    public TrafficCar? Nearest(double x, double y, Func<TrafficCar, bool>? which = null)
    {
        TrafficCar? best = null;
        double least = double.MaxValue;
        foreach (var c in _cars)
            if (c.Doing != Doing.Away && (which == null || which(c)) && (c.X - x) * (c.X - x) + (c.Y - y) * (c.Y - y) is var d && d < least) (best, least) = (c, d);
        return best;
    }

    /// <summary>Gives a car another destination: a hub, and in it a street. False when it finds no way or no free space there; then it keeps the one it has.</summary>
    public bool Send(TrafficCar car, string hub, string? road = null)
    {
        int goal = Enumerable.Range(0, Map.Hubs).FirstOrDefault(i => Map.Plan(i).Name == hub && Map.Plan(i).Roads.Count > 0, -1);
        if (goal < 0 || car.Doing is not (Doing.Driving or Doing.Parked)) return false;
        var spaces = Map.Hub(goal).Spaces.Where(s => (road == null || s.In.Road == road) && !_taken.Contains(s) && !Filled(s)).ToList();
        if (spaces.Count == 0) return false;
        var space = spaces[_luck.Below(spaces.Count)];
        if (car.Doing == Doing.Parked)
        {
            if (!SetOff(car, goal, space)) return false;
            car.Until = _step;
            return true;
        }
        return Turn(car, goal, space, null);
    }

    /// <summary>For tests: puts a car on the first of these links, s meters along it, at some speed. It drives along all of them, and then where it wants.</summary>
    internal void Put(TrafficCar c, float s, float speed, params Link[] way)
    {
        Leave(c);
        c.Route.AddRange(way);
        var net = way[^1].Network;
        c.GoalHub = net.Hub >= 0 ? net.Hub : _router.End(net.Freeway, Forward(way[^1]));
        _here++;
        (c.At, c.S, c.Speed, c.Gas, c.Doing, c.Keep) = (0, s, speed, 0, Doing.Driving, true);
        Pose(c, true);
        (c.Still, c.StillX, c.StillY, c.Took, c.Needs, c.Stands) = (_step, c.X, c.Y, 0, 0, 0);
    }

    public string HubOf(TrafficCar car) => car.GoalHub < 0 ? "" : Map.Plan(car.GoalHub).Name;

    // ------------------------------------------------------------ one step
    /// <summary>After every step of the car that somebody drives.</summary>
    public void Move(in Player player, ReadOnlySpan<Player> others = default)
    {
        _step++;
        _searches = 0;
        bool jumped = _step == 1 || Math.Abs(player.X - _player.X) + Math.Abs(player.Y - _player.Y) > 100;
        _player = player;
        _shapes[_cars.Length] = Looks(player);
        bool shared = Join(others, jumped);
        if (Math.Abs(player.X - _nearX) + Math.Abs(player.Y - _nearY) > 100)
        {
            (_nearX, _nearY) = (player.X, player.Y);
            Map.Near(player.X, player.Y, _set.ComeAt + 100, _near);
            _most = Most();
        }
        if (Told) return;
        if (jumped)
        {
            if (_bodies.PushedCount > 0) LookForThings();                      // around the place where it is now
            if (!shared) Fill();
        }
        if (_step % 30 == 0) LookForThings();
        if (shared) Share();
        if (_step % 60 == 1) { Count(); Open(false); }
        foreach (var c in _cars)
        {
            // Where another player is, far from here, this computer's world has no ground. What woke a car there, such as a part that fell off it
            // here too, hit it for nobody, and it would fall through the road for everybody
            if (c.Doing != Doing.Away && _bodies.IsAwake(c.Body) && Ground(c.X, c.Y) == null) _bodies.Settle(c.Body);
            if (c.By != 0) { Kept(c); continue; }
            if (c.Doing != Doing.Hit && c.Doing != Doing.Away && _bodies.IsAwake(c.Body)) WasHit(c);
            if ((_step + c.Number) % ThinksEvery == 0) { Think(c); Signal(c); }
            if (c.Doing == Doing.Driving) Drive(c);
            else if (c.Doing == Doing.Hit) Lie(c);
        }
    }

    readonly List<Network> _counted = new();
    readonly List<Link> _countedLinks = new();

    /// <summary>How many cars each network has or expects.</summary>
    void Count()
    {
        foreach (var n in _counted) n.Load = 0;
        _counted.Clear();
        foreach (var l in _countedLinks) l.Load = 0;
        _countedLinks.Clear();
        foreach (var c in _cars)
        {
            if (c.Doing != Doing.Driving) continue;
            if (c.Route[c.At].Load++ == 0) _countedLinks.Add(c.Route[c.At]);
            Network? last = null;
            for (int i = c.At; i < c.Route.Count; i++)
                if (c.Route[i].Network is var n && n != last)
                {
                    if (n.Load++ == 0) _counted.Add(n);
                    last = n;
                }
        }
    }

    /// <summary>Are the roads around a place there? If not they are begun, and a step with the player there would wait for them.</summary>
    public bool HasRoads(double x, double y) => Map.Has(x, y, _set.ComeAt + 100);

    /// <summary>Meters of lane of a network for one car. 0: no limit.</summary>
    float Each(Network n) => n.Hub >= 0 ? _set.TownEach : n.Divided ? _set.FreewayEach : _set.RoadEach;

    /// <summary>More cars than one for each 30 m of its lanes would fill the streets of a town up. A road between towns is to be as quiet as its settings say.</summary>
    bool Full(Network n) => n.Load * (n.Freeway >= 0 && Each(n) > 0 ? Each(n) : 30) > n.Lanes;

    /// <summary>How many cars the lanes near the player hold: many in a town, few on a lonely road.</summary>
    /// <summary>The streets are empty, but for what is parked.</summary>
    public bool None
    {
        get => _none;
        set
        {
            if (_none == value) return;
            _none = value;
            _most = Most();
            if (value) foreach (var c in _cars) Leave(c);
            else if (!Told) Fill();
        }
    }
    bool _none;

    /// <summary>
    /// As None, for a while: when it ends, nothing is put back near the players. The cars come as they do while somebody drives, far away and out of sight.
    /// </summary>
    public bool Quiet
    {
        get => _quiet;
        set
        {
            if (_quiet == value) return;
            _quiet = value;
            if (value) { None = true; return; }
            _none = false;
            _most = Most();
        }
    }
    bool _quiet;

    int Most()
    {
        if (_none) return 0;
        if (_set.TownEach + _set.FreewayEach + _set.RoadEach == 0) return _cars.Length;
        float reach = _set.ComeAt + 100, most = 0;
        foreach (var n in _near)
        {
            if (Each(n) == 0) return _cars.Length;
            foreach (var l in n.Links)
            {
                if (l.Kind != LinkKind.Lane) continue;
                var p = l.At(l.Length / 2);
                if (FromPlayer(l.X + p.X, l.Y + p.Y) < reach) most += l.Length / Each(n);
            }
        }
        return Math.Min((int)MathF.Ceiling(most), _cars.Length);
    }

    /// <summary>From the closest of them, when there are more.</summary>
    double FromPlayer(double x, double y)
    {
        double least = Away(_player, x, y);
        foreach (var o in _others) least = Math.Min(least, Away(o.Now, x, y));
        return least;
    }

    static Shape Looks(in Player player)
    {
        var (sin, cos) = MathF.SinCos(player.Heading);
        return new() { X = player.X, Y = player.Y, Z = player.Height, WayX = cos, WayY = sin, Radius = player.Width / 2, Reach = (player.Length - player.Width) / 2, Vx = player.Velocity.X, Vy = player.Velocity.Y, Here = true, Corners = true };
    }

    static double Away(in Player p, double x, double y) => Math.Sqrt((x - p.X) * (x - p.X) + (y - p.Y) * (y - p.Y));

    void Think(TrafficCar c)
    {
        // one too many goes already where others appear
        if (c.Doing != Doing.Away && !c.Keep && (FromPlayer(c.X, c.Y) > (_here > _most && _others.Count == 0 ? _set.ComeAt : _set.GoAt) || _others.Count > 0 && Spare(c))) Leave(c);
        switch (c.Doing)
        {
            case Doing.Away:
                // one place is tried each time, far enough away not to be seen
                if (_none) break;                                       // also around the others
                if (_others.Count > 0) AppearForOne(c);
                else if (_searches == 0 && _near.Count > 0 && _here < _most) Appear(c, _set.ComeAt, Math.Min(_set.GoAt, _set.ComeAt + 250), false);
                break;
            case Doing.Parked:
                if (_step >= c.Until && _searches == 0) SetOff(c);
                break;
            case Doing.Hit:
                if (_step % (ThinksEvery * 8) < ThinksEvery) GetBack(c);
                break;
            default:
                if (c.Swings.Count == 0) Decide(c);
                break;
        }
    }

    /// <summary>Out of the world. It comes back somewhere else.</summary>
    void Leave(TrafficCar c)
    {
        Forget(c);
        if (c.Doing != Doing.Away) _here--;
        if (c.Goal != null) _taken.Remove(c.Goal);
        (c.By, c.Wrecked) = (0, false);
        (c.Doing, c.Goal, c.GoalHub, c.Speed, c.Around, c.Why) = (Doing.Away, null, -1, 0, false, "not in the world");
        c.Route.Clear();
        c.Swings.Clear();
        (c.Blocked, c.Turned, c.SwingOn, c.Signal, c.SignalFor) = (false, false, 0, 0, null);
        _shapes[c.Number].Here = false;
        (c.X, c.Y, c.Heading, c.Pitch, c.Steer) = (0, 0, 0, 0, 0);
        if (!_bodies.IsAwake(c.Body)) _bodies.Drive(c.Body, default, new(0, 0, Nowhere), Quaternion.Identity, default);
    }

    /// <summary>Lets go of every crossing.</summary>
    static void Forget(TrafficCar c)
    {
        foreach (var t in c.Held) t.Crossing!.Holders.Remove((c, t));
        c.Held.Clear();
        c.Wants?.Crossing!.Wanting.Remove(c);
        (c.Wants, c.WaitsAt) = (null, null);
    }

    /// <summary>All cars around a player who has just come here.</summary>
    void Fill()
    {
        int most = Math.Min(_most, _cars.Length);
        if (most < _cars.Length) foreach (var c in _cars) if (!c.Keep) Leave(c);
        for (int i = 0; i < most; i++)
        {
            var c = _cars[i * _cars.Length / most];         // some of every kind
            if (c.Keep && c.Doing != Doing.Away) continue;
            Leave(c);
            for (int k = 0; k < 6 && c.Doing == Doing.Away; k++) Appear(c, Close, _set.ComeAt + 100, _luck.Share() < .25f);
        }
    }

    void Appear(TrafficCar c, float from, float to, bool parked, Around? of = null)
    {
        var near = of?.Near ?? _near;
        if (_bodies.IsAwake(c.Body) || near.Count == 0) return;
        for (int tries = 0; tries < 6; tries++)
        {
            float all = 0;
            foreach (var n in near) all += Holds(n);
            float pick = _luck.Share() * all;
            Network net = near[0];
            foreach (var n in near) { net = n; if ((pick -= Holds(n)) < 0) break; }
            if (parked && !c.Kind.Wide)
            {
                if (net.Spaces.Count == 0) continue;
                var space = net.Spaces[_luck.Below(net.Spaces.Count)];
                var p = space.In.At(space.In.Length);
                if (_taken.Contains(space) || Filled(space) || From(of, space.In.X + p.X, space.In.Y + p.Y) is var d && (d < from || d > to)) continue;
                _taken.Add(space);
                (c.GoalHub, c.Goal) = (net.Hub, space);
                c.Route.Add(space.In);
                (c.At, c.S) = (0, space.In.Length);
                Pose(c, true);
                Park(c);
                _here++;
                return;
            }
            if (net.Links.Count == 0) continue;                                // a town without roads
            var link = net.Links[_luck.Below(net.Links.Count)];
            float s = _luck.Share() * link.Length;
            var at = link.At(s);
            double x = link.X + at.X, y = link.Y + at.Y, far = From(of, x, y);
            if (link.Kind != LinkKind.Lane || c.Kind.Wide && !link.Wide || _luck.Share() * RoadMap.Longest > link.Length || far < from || far > to || !Room(x, y, 9 + link.Fastest * 1.2f)) continue;
            if (Full(net) || net.Freeway >= 0 && Full(Map.Hub(_router.End(net.Freeway, Forward(link))))) continue;
            c.Route.Add(link);
            (c.At, c.S) = (0, s);
            if (!NewTrip(c)) { Leave(c); return; }
            (c.Took, c.Needs, c.Stands) = (0, 0, 0);
            c.Doing = Doing.Driving;
            _here++;
            // slow enough for the crossing ahead
            c.Speed = Math.Min(link.Fastest * _set.Speed, MathF.Sqrt(2 * Brake * Math.Max(link.Length - s - c.Kind.Nose - 1, 0)));
            (c.Gas, c.Still, c.StillX, c.StillY) = (0, _step, x, y);
            Pose(c, true);
            return;
        }
    }

    float Holds(Network n) => Each(n) > 0 ? n.Lanes / Each(n) : n.Lanes;

    bool Room(double x, double y, float room)
    {
        for (int i = 0; i < _shapeCount; i++)
            if (_shapes[i].Here && Math.Abs(_shapes[i].X - x) < room && Math.Abs(_shapes[i].Y - y) < room) return false;
        return true;
    }

    // ------------------------------------------------------------ trips
    void Park(TrafficCar c)
    {
        Forget(c);
        (c.Doing, c.Speed, c.Around, c.Stands, c.Why) = (Doing.Parked, 0, false, 0, "parked");
        c.Until = _step + (long)(_luck.Between(_set.StayLeast, Math.Max(_set.StayMost, _set.StayLeast)) / Step);
        ref var s = ref _shapes[c.Number];
        (s.Vx, s.Vy) = (0, 0);
        Place(c);
    }

    /// <summary>A parked car leaves its space, when its lane is free.</summary>
    void SetOff(TrafficCar c)
    {
        var here = c.Goal!;
        if (Storms(c)) return;
        if (Comes(c, here.Out, 4)) { c.Why = "waits for a gap to leave its parking space"; return; }
        c.Route.Clear();
        c.Route.Add(here.In);
        c.Route.Add(here.Out);
        (c.At, c.S) = (0, here.In.Length);
        c.Goal = null;
        if (!NewTrip(c))
        {
            c.Route.RemoveRange(1, c.Route.Count - 1);
            (c.GoalHub, c.Goal, c.Until) = (here.In.Network.Hub, here, _step + 1200);
            return;
        }
        _taken.Remove(here);
        (c.Doing, c.Gas, c.Still, c.StillX, c.StillY, c.Took, c.Needs) = (Doing.Driving, 0, _step, c.X, c.Y, 0, 0);
    }

    bool SetOff(TrafficCar c, int hub, Space space)
    {
        var here = c.Goal!;
        c.Route.Clear();
        c.Route.Add(here.In);
        c.Route.Add(here.Out);
        (c.At, c.S) = (0, here.In.Length);
        _taken.Add(space);
        (c.GoalHub, c.Goal) = (hub, space);
        if (Extend(c, null))
        {
            _taken.Remove(here);
            (c.Doing, c.Gas, c.Still, c.StillX, c.StillY, c.Took, c.Needs) = (Doing.Driving, 0, _step, c.X, c.Y, 0, 0);
            return true;
        }
        _taken.Remove(space);
        c.Route.RemoveRange(1, c.Route.Count - 1);
        (c.GoalHub, c.Goal) = (here.In.Network.Hub, here);
        return false;
    }

    /// <summary>Another destination for a car that is on the last link of its route.</summary>
    bool NewTrip(TrafficCar c, Link? not = null)
    {
        var net = c.Route[^1].Network;
        int here = net.Hub;
        if (here < 0)
        {
            // on a freeway its lane says which way it goes
            here = _router.End(net.Freeway, Forward(c.Route[^1]));
        }
        for (int tries = 0; tries < 6; tries++)
        {
            int goal = here;
            if (c.Kind.Wide || _luck.Share() < _set.FarTrips || tries > 3)
                for (int hops = 1 + _luck.Below(2); hops > 0; hops--)
                {
                    var on = Map.From(goal);
                    if (on.Length > 0) goal = on[_luck.Below(on.Length)].To;
                }
            // nobody sets off to a town that is full, or over a road that is
            if (goal != here && (Full(Map.Hub(goal)) || _router.Toward(here, goal, out var first) && (Full(Map.Hub(_router.End(first.Freeway, first.Forward))) || Each(Map.Freeway(first.Freeway)) > 0 && Full(Map.Freeway(first.Freeway))))) continue;
            if (c.Goal != null) _taken.Remove(c.Goal);
            (c.GoalHub, c.Goal) = (goal, null);
            if (Extend(c, not)) return true;
        }
        // a delivery truck can't get to every town from everywhere, but always onto some freeway
        if (!c.Kind.Wide) return false;
        (c.GoalHub, c.Goal) = (Anywhere, null);
        return Extend(c, not);
    }

    static bool Forward(Link l)
    {
        while (l.Leaves == null) l = l.Next[0];
        return l.Leaves.Value.Forward;
    }

    /// <summary>Plans on from the end of the route: to the space that it goes to, or to the end of this hub or freeway. A freeway comes with the way through the hub behind it, since that says in which lane to arrive.</summary>
    bool Extend(TrafficCar c, Link? not)
    {
        if (!Plans(c, not)) return false;
        if (c.GoalHub == Anywhere && c.Route[^1].Leaves is { } end) c.GoalHub = _router.End(end.Freeway, end.Forward);
        return true;
    }

    bool Plans(TrafficCar c, Link? not)
    {
        _searches++;
        var last = c.Route[^1];
        bool enters = last.Leaves != null;
        var from = enters ? Map.Over(last) : last;
        var net = from.Network;
        if (net.Hub >= 0) return Through(c, net, from, enters, not, out _) is { } way && Add(c, way);

        bool forward = Forward(from);
        var next = Map.Hub(_router.End(net.Freeway, forward));
        List<Link>? best = null;
        float least = float.MaxValue;
        for (int lane = 0; lane < 2; lane++)
        {
            var gate = new Gate(net.Freeway, forward, lane);
            if (from.Leaves == gate) (best = _best).Clear();
            else if (from.Leaves != null || _router.Find(from, new(Gate: gate), out float seconds, not, enters, c.Kind.Wide) is not { } way) continue;
            else
            {
                if (Through(c, next, next.Enter[gate], true, null, out float more) == null || seconds + more >= least) continue;
                (least, best) = (seconds + more, _best);
                _best.Clear();
                _best.AddRange(_router.Find(from, new(Gate: gate), out _, not, enters, c.Kind.Wide)!);
                continue;
            }
            if (Through(c, next, next.Enter[gate], true, null, out _) == null) best = null;
        }
        if (best == null) return false;
        Add(c, best);
        var end = c.Route[^1].Leaves!.Value;
        return Add(c, Through(c, next, next.Enter[end], true, null, out _)!);
    }

    bool Add(TrafficCar c, List<Link> way)
    {
        c.Route.AddRange(way);
        var net = way.Count > 0 ? way[^1].Network : null;
        if (net != null && net != c.On?.Network && net.Load++ == 0) _counted.Add(net);
        return true;
    }

    /// <summary>The way through a hub: to a space in it, or to the freeway that leads on.</summary>
    List<Link>? Through(TrafficCar c, Network net, Link from, bool withFrom, Link? not, out float seconds)
    {
        seconds = 0;
        if (c.GoalHub == Anywhere)
        {
            foreach (var on in Map.From(net.Hub))
                if (_router.Find(from, new(Gate: new Gate(on.Freeway, on.Forward, 0), AnyLane: true), out seconds, not, withFrom, c.Kind.Wide) is { } way) return way;
            return null;
        }
        if (net.Hub != c.GoalHub) return _router.Toward(net.Hub, c.GoalHub, out var first)
            ? _router.Find(from, new(Gate: new Gate(first.Freeway, first.Forward, 0), AnyLane: true), out seconds, not, withFrom, c.Kind.Wide) : null;
        if (c.Goal == null)
        {
            // a delivery truck doesn't park: its trip ends here, and the next one leads on
            if (net.Spaces.Count == 0 || c.Kind.Wide) return null;
            Space? found = null;
            for (int i = 0; i < 12; i++)
            {
                var s = net.Spaces[_luck.Below(net.Spaces.Count)];
                if (_taken.Contains(s) || Filled(s)) continue;
                found = s;
                var (a, b) = (from.At(0), s.In.At(0));
                if (Vector3.Distance(a, b) > 120 || i > 8) break;      // a trip and not a few meters
            }
            if (found == null) return null;
            _taken.Add(c.Goal = found);
        }
        return _router.Find(from, new(Link: c.Goal.In), out seconds, not, withFrom);
    }

    /// <summary>Another way to where it goes, or to somewhere else, from the end of the link it is on or of the last crossing it may drive through. Without a link that is no good.</summary>
    bool Turn(TrafficCar c, int hub, Space? goal, Link? not)
    {
        int keep = c.At;
        for (int i = c.At + 1; i < c.Route.Count; i++) if (c.Held.Contains(c.Route[i])) keep = i;
        if (c.Route[keep].Kind == LinkKind.In) return false;
        _rest.Clear();
        for (int i = keep + 1; i < c.Route.Count; i++) _rest.Add(c.Route[i]);
        var (oldHub, oldGoal) = (c.GoalHub, c.Goal);
        c.Route.RemoveRange(keep + 1, _rest.Count);
        (c.GoalHub, c.Goal) = (hub, goal);
        if (Extend(c, not))
        {
            if (oldGoal != null && oldGoal != c.Goal) _taken.Remove(oldGoal);
            if (c.Goal != null) _taken.Add(c.Goal);
            if (c.Wants != null && !c.Route.Contains(c.Wants)) { c.Wants.Crossing!.Wanting.Remove(c); c.Wants = null; }
            return true;
        }
        if (c.Goal != null && c.Goal != oldGoal) _taken.Remove(c.Goal);
        (c.GoalHub, c.Goal) = (oldHub, oldGoal);
        c.Route.RemoveRange(keep + 1, c.Route.Count - keep - 1);
        c.Route.AddRange(_rest);
        return false;
    }
}
