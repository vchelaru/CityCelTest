using System.Numerics;
using CarPhysics;

namespace Traffic;

/// <summary>
/// The traffic of several players, each at a computer of their own. One of these computers calculates it, around all of them: as many cars as there are in the settings are shared out
/// between those who are far from each other. The others are told where the cars are. A car that somebody hits is moved by that player's computer until it lies still.
/// </summary>
public sealed partial class Cars
{
    const float Together = 400;                           // m: players this close to each other have the same cars around them
    const float Known = 900;                              // m around the own car, where the world has its ground

    /// <summary>One of the players, and what there is around.</summary>
    sealed class Around
    {
        public Player Now;
        public bool Jumped = true;
        public double NearX = double.MaxValue, NearY;
        public List<Network> Near = new();
        public int Of;                                    // the first player who is close to this one
        public int Lanes;                                 // how many cars the lanes here hold
        public int Has, Wants;                            // cars, for the first of those who are close to each other
    }

    readonly List<Around> _others = new();
    readonly List<Around> _all = new();                   // the player at this computer too
    Around? _own;
    int _lying;                                           // up to here in _shapes are things. The other players follow

    /// <summary>Another computer says what all cars do, see Tell.</summary>
    public bool Told { get; private set; }
    /// <summary>Steps since the traffic began.</summary>
    public long Steps => _step;

    bool IsPlayer(int shape) => shape == _cars.Length || shape >= _lying && _others.Count > 0;

    /// <summary>Counted from Car.Near of that place. Null where this computer has none.</summary>
    public IWorld? Ground(double x, double y) => Ground(Car.Near(new((float)x, (float)y)));
    /// <summary>Null also where another player is, far from here.</summary>
    IWorld? Ground(Vector2 origin) => World == null || _others.Count > 0 && Away(_player, origin.X, origin.Y) > Known ? null : World.From(origin);

    // ------------------------------------------------------------ the computer that calculates it
    /// <summary>Who plays too, now. False when nobody does.</summary>
    bool Join(ReadOnlySpan<Player> others, bool jumped)
    {
        if (others.Length == 0)
        {
            if (_others.Count > 0) (_shapeCount, _nearX) = (_lying, double.MaxValue);
            _others.Clear();
            return false;
        }
        while (_others.Count > others.Length) _others.RemoveAt(_others.Count - 1);
        while (_others.Count < others.Length) _others.Add(new());
        _own ??= new() { Jumped = false, Near = _near };
        _all.Clear();
        _all.Add(_own);
        _all.AddRange(_others);
        (_own.Now, _own.Jumped) = (_player, _own.Jumped | jumped);
        for (int k = 0; k < others.Length; k++)
        {
            var o = _others[k];
            o.Jumped |= _step == 1 || Math.Abs(others[k].X - o.Now.X) + Math.Abs(others[k].Y - o.Now.Y) > 100;
            o.Now = others[k];
        }
        return true;
    }

    /// <summary>Which cars are for whom, and what the other players look like to the traffic.</summary>
    void Share()
    {
        bool counts = _step % 60 == 1;
        foreach (var a in _all)
        {
            if (Math.Abs(a.Now.X - a.NearX) + Math.Abs(a.Now.Y - a.NearY) <= 100) continue;
            (a.NearX, a.NearY) = (a.Now.X, a.Now.Y);
            Map.Near(a.NearX, a.NearY, _set.ComeAt + 100, a.Near);
            a.Lanes = Most(a);
            counts = true;
        }
        _shapeCount = _lying;
        while (_shapes.Length < _lying + _others.Count) Array.Resize(ref _shapes, _shapes.Length * 2);
        foreach (var o in _others) _shapes[_shapeCount++] = Looks(o.Now);
        if (counts || _all.Exists(a => a.Jumped)) ShareOut();
        foreach (var a in _all)
        {
            if (a.Jumped) FillFor(_all[a.Of]);
            a.Jumped = false;
        }
    }

    void ShareOut()
    {
        int all = 0;
        for (int k = 0; k < _all.Count; k++)
        {
            var a = _all[k];
            (a.Of, a.Has) = (k, 0);
            for (int i = 0; i < k; i++) if (_all[i].Of == i && Away(_all[i].Now, a.Now.X, a.Now.Y) < Together) { a.Of = i; break; }
            if (a.Of == k) all += a.Lanes;
        }
        foreach (var a in _all) a.Wants = all <= _cars.Length ? a.Lanes : a.Lanes * _cars.Length / all;
        foreach (var c in _cars) if (c.Doing != Doing.Away) Closest(c).Has++;
    }

    Around Closest(TrafficCar c)
    {
        var best = _all[0];
        for (int k = 1; k < _all.Count; k++) if (_all[k].Of == k && Away(_all[k].Now, c.X, c.Y) < Away(best.Now, c.X, c.Y)) best = _all[k];
        return best;
    }

    int Most(Around a)
    {
        if (_set.TownEach + _set.FreewayEach + _set.RoadEach == 0) return _cars.Length;
        float reach = _set.ComeAt + 100, most = 0;
        foreach (var n in a.Near)
        {
            if (Each(n) == 0) return _cars.Length;
            foreach (var l in n.Links)
                if (l.Kind == LinkKind.Lane && l.At(l.Length / 2) is var p && Away(a.Now, l.X + p.X, l.Y + p.Y) < reach) most += l.Length / Each(n);
        }
        return Math.Min((int)MathF.Ceiling(most), _cars.Length);
    }

    /// <summary>The first of those who are close to each other who has the fewest of the cars that belong there. Null: all have theirs.</summary>
    Around? Poorest()
    {
        Around? best = null;
        for (int k = 0; k < _all.Count; k++) if (_all[k] is var a && a.Of == k && a.Has < a.Wants && (best == null || a.Has * best.Wants < best.Has * a.Wants)) best = a;
        return best;
    }

    /// <summary>One of too many here, while others have too few, and nobody would see it go.</summary>
    bool Spare(TrafficCar c)
    {
        if (Closest(c) is var a && a.Has <= a.Wants || Poorest() == null || !Unseen(c)) return false;
        a.Has--;
        return true;
    }

    void AppearForOne(TrafficCar c)
    {
        if (_searches > 0 || Poorest() is not { } a) return;
        Appear(c, _set.ComeAt, Math.Min(_set.GoAt, _set.ComeAt + 250), false, a);
        if (c.Doing != Doing.Away) a.Has++;
    }

    /// <summary>Cars around somebody who has just come here, of those that are nowhere or too many elsewhere.</summary>
    void FillFor(Around a)
    {
        if (None) return;
        foreach (var c in _cars)
        {
            if (a.Has >= a.Wants) return;
            if (c.Doing != Doing.Away)
            {
                if (c.Keep || FromPlayer(c.X, c.Y) < _set.GoAt && !(Closest(c) != a && Spare(c))) continue;
                Leave(c);
            }
            for (int k = 0; k < 6 && c.Doing == Doing.Away; k++) Appear(c, Close, _set.ComeAt + 100, _luck.Share() < .25f, a);
            if (c.Doing != Doing.Away) a.Has++;
        }
    }

    /// <summary>How far a place for a new car is from the player whom it is for. No place at all when somebody else would see it, or when it is closer to somebody else: it would count
    /// as one of theirs, who have enough, and go again at once.</summary>
    double From(Around? of, double x, double y)
    {
        if (of == null) return FromPlayer(x, y);
        double far = Away(of.Now, x, y);
        for (int k = 0; k < _all.Count; k++) if (_all[k] != of && Away(_all[k].Now, x, y) is var d && (_all[_all[k].Of] == of ? d < Close : d < Hidden || _all[k].Of == k && d <= far)) return -1;
        return far;
    }

    /// <summary>Another player's computer moves this one now.</summary>
    public void Hold(TrafficCar c, int by, double x, double y, float height, Quaternion turn, Vector3 velocity)
    {
        if (c.Doing == Doing.Away) return;
        if (c.Doing != Doing.Hit) WasHit(c);
        (c.By, c.Why) = (by, "was hit by somebody else");
        _bodies.Settle(c.Body);
        Drive(c, x, y, height, turn, velocity);
        Lie(c);
    }

    /// <summary>It lies still there, and goes on from here.</summary>
    public void GiveBack(TrafficCar c) => (c.By, c.HitAt) = (0, _step);

    void Kept(TrafficCar c)
    {
        c.HitAt = _step;
        if (FromPlayer(c.X, c.Y) > _set.GoAt + 100) Leave(c);
    }

    void Drive(TrafficCar c, double x, double y, float height, Quaternion turn, Vector3 velocity)
    {
        var origin = Car.Near(new((float)x, (float)y));
        _bodies.Drive(c.Body, origin, new((float)(x - origin.X), (float)(y - origin.Y), height), turn, velocity);
    }

    // ------------------------------------------------------------ those that are told
    /// <summary>told: no car does anything by itself from now on. All of them are gone at first.</summary>
    public void Listen(bool told)
    {
        Told = told;
        Reset();
    }

    /// <summary>Goes on counting how often each car came into the world, after another traffic that others were told about.</summary>
    public void Count(ReadOnlySpan<byte> came)
    {
        for (int i = 0; i < Math.Min(came.Length, _cars.Length); i++) _cars[i].Came = came[i];
    }

    /// <summary>The clock that the lights go by. It hurries or waits a little until it is right.</summary>
    public void Time(long steps)
    {
        long off = steps - _step;
        if (Math.Abs(off) > 120)
        {
            foreach (var c in _cars) c.SignalSince += off;
            _step = steps;
        }
        else if (Math.Abs(off) > 3) _step += Math.Sign(off);
    }

    /// <summary>Where a car is and what it does. fresh: it wasn't here before. drives: false while a hit here moves its body.</summary>
    public void Tell(TrafficCar c, Doing doing, int signal, bool fresh, double x, double y, float height, Quaternion turn, Vector3 velocity, float steer, bool drives)
    {
        if (c.Doing == Doing.Away) { _here++; fresh = true; }
        if (signal != c.Signal) (c.Signal, c.SignalSince) = (signal, _step);
        if (fresh) c.Came++;
        (c.Doing, c.Steer) = (doing, steer);
        if (drives)
        {
            Drive(c, x, y, height, turn, velocity);
            if (fresh) Drive(c, x, y, height, turn, velocity);               // so that it isn't drawn on its way from where it was
        }
        Lie(c);
        c.Speed = doing == Doing.Hit ? 0 : velocity.X * c.WayX + velocity.Y * c.WayY;
        c.Rolled += c.Speed * Step;
    }

    public void Gone(TrafficCar c)
    {
        if (c.Doing != Doing.Away) Leave(c);
    }
}
