using CarPhysics;
using Online;
using Traffic;
using Flat3 = System.Numerics.Vector3;
using Does = Online.Does;
using Player = Traffic.Player;
using Turn = System.Numerics.Quaternion;

namespace CityCelTest;

/// <summary>
/// The same traffic for all players. The host's computer calculates it around everybody, and the others show it. Who hits a car moves it on their own computer, so that the hit feels as it
/// does alone, and tells the host where it is until it lies still. Then the host has it back. No graphics.
/// </summary>
sealed class SharedTraffic
{
    const float Step = (float)Car.Step;
    const float Farthest = 1000;                         // m from a player: beyond that no car is told
    const double Gone = 2.5, Lost = .6;                  // s without news until a car isn't there any more, and until the host takes one back
    const double Asks = .6;                              // s in which the host has to agree that a car is moved here
    const float Least = .05f, Slow = .5f;                // m and m/s: below both, a car that is touched here isn't moved
    const float Touches = 9;                             // m between the middles of two that hit each other, a truck too
    const float Fastest = 60;                            // m/s that somebody moves a car
    const int Most = 12, MostInStorm = 40;               // cars that one player moves at once
    const float Storm = 25, Blows = 70;                  // m/s, from which the wind moves cars too, and how far around a player
    const float Highest = 60;                            // m above the ground
    const double Later = 10;                             // s after somebody moved a car in which its hits still come
    const double Fresh = .3;                             // s after a hit in which nobody else gets the car

    sealed class One
    {
        public Smooth? Net;
        public Moving Last;
        public double Heard = double.NegativeInfinity;
        public Pose Shown;
        public (double X, double Y, float Height, float Heading) Off;                     // from what is told to what is shown, after it moved here
        public bool Awake;
        public int Came = -1;                            // the how manieth time it was here, by the host's count; -1: it never was
        public bool Here;
        public double Began = double.NaN, Ended = double.NaN;            // when it came here and when it went, for About
        public string Why = "";                                          // it went
        // where it isn't the host's: moved here, since when, and since when it lies still
        public bool Mine, Had, Old;                      // Had: the host agreed. Old: it still says so about the time before
        public bool Moves;                               // it doesn't only lean against something, so the host has to know
        public (double X, double Y) From;
        public int Claim;                                // which time it is, see Moving
        public double Since, Lies = double.NaN;
        // at the host: when it was hit here, and when each of the others last told about it, for the how manieth time
        public double Hit = double.NegativeInfinity;
        public Rate Goes;                                // m that the one who moves it may move it
        public readonly double[] Moved = [.. Enumerable.Repeat(double.NegativeInfinity, Party.Players)];                     // when each of the others last did
        public readonly double[] Told = [.. Enumerable.Repeat(double.NegativeInfinity, Party.Players)];
        public readonly int[] Claims = new int[Party.Players];
        public readonly uint?[] Stamps = new uint?[Party.Players];                          // of the last that each of them said
        public readonly (double At, Moving What)[] Sent = [.. Enumerable.Repeat((double.NegativeInfinity, default(Moving)), Party.Players)];
    }

    readonly Party _party;
    readonly Car _car;
    readonly OtherCars _others;
    readonly Dents _dents;
    readonly byte[] _out = new byte[1200];
    readonly List<(double Late, int Number)> _due = [];
    readonly List<Player> _players = [];
    readonly Online.Player?[] _who = new Online.Player?[Party.Players];                      // whose packets came
    One[] _all = [];
    byte[] _came = [];                                   // at the host: how often each car came into the world
    Cars? _traffic;
    double _time;
    bool Tells => _party is Host;

    /// <summary>Told about a car that has just come here, and how it was hit before. True: it was here already, and these are its hits now.</summary>
    public Action<TrafficCar, IReadOnlyList<byte[]>, bool>? Renewed;
    /// <summary>Told about a hit that another player saw.</summary>
    public Action<TrafficCar, Blow>? Bent;

    public SharedTraffic(Party party, Car car, OtherCars others, Dents dents)
    {
        (_party, _car, _others, _dents) = (party, car, others, dents);
        dents.Begin();
        if (!Tells) dents.Clear();
        party.Allows = Allows;
        party.AboutTraffic = Write;
        party.OfTraffic = Read;
    }

    /// <summary>Before the own car goes on. time: until then it has.</summary>
    public void Begin(double time) => _time = time - Step * _car.Share;

    /// <summary>The own traffic goes on where it is.</summary>
    public void End()
    {
        if (_traffic == null) return;
        if (_traffic.Told) _traffic.Listen(false);
        else foreach (var c in _traffic.All) if (c.By != 0) GoesOn(_traffic, c, _all[c.Number]);
    }

    /// <summary>After each step of the own car, instead of Cars.Move.</summary>
    public void Move(Cars? traffic)
    {
        _time += Step;
        if (traffic != _traffic)
        {
            if (Tells) foreach (var c in _traffic?.All ?? []) if (_all[c.Number] is { Here: true } o) IsGone(c.Number, o.Came);
            _traffic = traffic;
            _all = [.. Enumerable.Range(0, traffic?.All.Count ?? 0).Select(_ => new One())];
            if (!Tells) traffic?.Listen(true);
            else if (traffic != null)
            {
                if (_came.Length > 0) traffic.Count(_came);
                _came = new byte[_all.Length];
                foreach (var c in traffic.All) (_all[c.Number].Came, _all[c.Number].Here) = (c.Came, c.Doing != Doing.Away);
            }
        }
        if (traffic == null || _car.Things is not { } things) return;
        if (Tells) _others.Players(_players); else _players.Clear();
        traffic.Move(Player.Of(_car), System.Runtime.InteropServices.CollectionsMarshal.AsSpan(_players));
        _silent = 0;
        foreach (var c in traffic.All)
        {
            var o = _all[c.Number];
            bool was = o.Here && c.Doing != Doing.Away;
            if (Tells) Keep(traffic, things, c, o); else Follow(traffic, things, c, o);
            if (Tells) _came[c.Number] = c.Came;
            if (Tells && o.Here && (c.Doing == Doing.Away || c.Came != o.Came)) IsGone(c.Number, o.Came);
            if (o.Here && c.Doing == Doing.Away) o.Ended = _time;
            o.Here = c.Doing != Doing.Away;
            if (!o.Here || was && Came(c) == o.Came) continue;
            o.Came = Came(c);
            o.Began = _time;
            _dents.Now(c.Number, o.Came);
            Renewed?.Invoke(c, _dents.Of(c.Number, o.Came), false);
        }
        if (_silent > 0) Log?.Invoke(FormattableString.Invariant($"traffic silent cars={_silent} heard={_silentFor:0.00} nearest={_silentNear:0} delay={(_party[0]?.Car.Delay ?? 0) * 1000:0}"));
    }

    /// <summary>For tests that compare two computers: s since this car came here, and s since it went with why ("silent": nothing was heard of it, "told": the host said so). NaN: never.</summary>
    public (double Here, double Gone, string Why) About(TrafficCar c) => c.Number < _all.Length && _all[c.Number] is var o ? (_time - o.Began, _time - o.Ended, o.Why) : (double.NaN, double.NaN, "");
    int _silent;                                         // cars that went in this step because nothing was heard of them
    double _silentFor, _silentNear;
    /// <summary>For the recording: a car that the host still tells about went here, because nothing was heard of it for Gone.</summary>
    public Action<string>? Log;

    /// <summary>All others are told: they would see it until they have heard nothing of it for a while, and its dents could come back on a later one, because they only know the last bits of came.</summary>
    void IsGone(int number, int came)
    {
        _dents.Forget(number, came);
        _party.Say(Kind.Mends, [(byte)number, (byte)(came & 3)]);
    }

    // ------------------------------------------------------------ dents
    /// <summary>The how manieth time a car is in the world. The others only know the last two bits of it.</summary>
    public int Came(TrafficCar c) => Tells || c.Number >= _all.Length ? c.Came : _all[c.Number].Last.Came;      // right after joining again none are known yet

    static byte[] Dent(TrafficCar c, int came, byte[] hit) => [(byte)c.Number, (byte)(came & 3), .. hit];

    /// <summary>A hit that leaves something was seen here, and all others are told. False when nobody bends this car any more.</summary>
    public bool Hit(TrafficCar c, in Bump hit)
    {
        var bytes = hit.Bytes();
        if (!_dents.Ask(c.Number, Came(c), bytes)) return false;
        _party.Say(Kind.Dent, Dent(c, Came(c), bytes));
        return true;
    }

    bool Allows(int from, Kind kind, byte[] data)
    {
        if (kind != Kind.Dent || Believes(from, data)) return true;
        ((Host)_party).SayTo(from, Kind.Mends, data);                    // there it shows already
        return false;
    }

    bool Believes(int from, byte[] data)
    {
        return data.Length > 2 && _traffic is { } traffic && data[0] < traffic.All.Count && traffic.All[data[0]] is { Doing: not Doing.Away } c && data[1] == (c.Came & 3) && Bump.Read(data.AsSpan(2)) != null
            && (_time - _all[c.Number].Moved[from] < Later || Reaches(from, c.X, c.Y, c.Height, c.Speed, 2 * News(from)));                 // its hits may wait for a while, see Party.Say
    }

    /// <summary>What another player saw. The host lets only what fits through.</summary>
    public void Take(in Happening h)
    {
        if (h.Data.Length < 3 || h.Data[1] > 3 || Bump.Read(h.Data.AsSpan(2)) is not { } hit) return;
        int came = h.Data[1];
        if (_traffic is not { } traffic)                                 // it has just joined
        {
            if (!Tells) _dents.Told(h.Data[0], came, h.Data[2..], false, h.Order);
            return;
        }
        if (h.Data[0] >= traffic.All.Count) return;
        var (c, here) = (traffic.All[h.Data[0]], _all[h.Data[0]].Here);
        if (Tells)
        {
            if (!here || came != (c.Came & 3)) return;
            came = c.Came;
        }
        // of the car that it was before. One that it will be is on its way
        else if (here && (came - Came(c) & 3) == 3) return;
        var (last, other) = _dents.Told(c.Number, came, h.Data[2..], h.From == _party.Number, h.Order);
        if (!here || came != Came(c)) return;
        if (last) Bent?.Invoke(c, Dents.Blow(hit));
        if (other) Renewed?.Invoke(c, _dents.Of(c.Number, came), true);
    }

    /// <summary>The host doesn't believe a hit, or a car is gone.</summary>
    public void Mend(in Happening h)
    {
        if (Tells || h.Data.Length < 2) return;
        var (number, came) = (h.Data[0], (int)h.Data[1]);
        if (h.Data.Length == 2)
        {
            _dents.Forget(number, came);
            if (number < _all.Length && _all[number].Last.Came == came) _all[number].Net = null;
        }
        else if (_dents.Remove(number, came, h.Data.AsSpan(2)) && _traffic is { } traffic && number < traffic.All.Count && _all[number].Here && Came(traffic.All[number]) == came)
            Renewed?.Invoke(traffic.All[number], _dents.Of(number, came), true);
    }

    /// <summary>For one who has just come.</summary>
    public void Tell(int number)
    {
        if (_party is not Host host || _traffic is not { } traffic) return;
        foreach (var c in traffic.All)
            if (c.Doing != Doing.Away) foreach (var hit in _dents.Known(c.Number, c.Came)) host.SayTo(number, Kind.Dent, Dent(c, c.Came, hit));
    }

    // ------------------------------------------------------------ at the host
    void Keep(Cars traffic, Movables things, TrafficCar c, One o)
    {
        bool awake = things.IsAwake(c.Body);
        if (awake && !o.Awake) o.Hit = _time;
        o.Awake = awake;
        if (c.By == 0) return;
        if (awake)                                       // it was hit here too, and goes on from that
        {
            traffic.GiveBack(c);
            (o.Net, o.Hit) = (null, _time);
            return;
        }
        if (o.Net is not { Any: true } net || _party[c.By] == null || _time - o.Heard > Lost) { GoesOn(traffic, c, o); return; }
        bool lies = o.Last.Does == Does.Lies;
        var p = lies ? net.Newest : Show(net, c);
        traffic.Hold(c, c.By, p.X, p.Y, p.Height, TurnOf(p), lies ? default : p.Velocity);
        if (lies) traffic.GiveBack(c);
    }

    /// <summary>Whoever moved it is gone. It falls and rolls on here from the last that was heard of it.</summary>
    void GoesOn(Cars traffic, TrafficCar c, One o)
    {
        if (o.Net is { Any: true } net && o.Last.Does == Does.Hit)
        {
            var p = net.Newest;
            traffic.Hold(c, c.By, p.X, p.Y, p.Height, TurnOf(p), p.Velocity);
            _car.Things!.Let(c.Body, p.Turning);
        }
        traffic.GiveBack(c);
        (o.Net, o.Hit) = (null, _time);
    }

    // ------------------------------------------------------------ at the others
    void Follow(Cars traffic, Movables things, TrafficCar c, One o)
    {
        bool awake = things.IsAwake(c.Body);
        if (o.Net is not { Any: true } net || _time - o.Heard > Gone && !o.Mine)
        {
            if (c.Doing != Doing.Away)
            {
                o.Why = o.Net == null ? "told" : "silent";
                // one that left the Farthest m around this player is no longer told, and goes the same way: that is as it should be
                if (o.Net != null && Math.Sqrt((c.X - _car.Latest.InWorld.X) * (c.X - _car.Latest.InWorld.X) + (c.Y - _car.Latest.InWorld.Y) * (c.Y - _car.Latest.InWorld.Y)) is var far && far < Farthest - 100)
                    (_silent, _silentFor, _silentNear) = (_silent + 1, _time - o.Heard, _silent == 0 ? far : Math.Min(_silentNear, far));
            }
            things.Settle(c.Body);
            traffic.Gone(c);
            (o.Net, o.Mine) = (null, false);
            return;
        }
        var told = Show(net, c);
        bool fresh = c.Doing == Doing.Away || told.Put != o.Shown.Put || Math.Abs(told.X - o.Shown.X) + Math.Abs(told.Y - o.Shown.Y) > 20 && !o.Mine;
        o.Shown = told;
        if (fresh)
        {
            things.Settle(c.Body);
            (o.Off, o.Mine, awake) = (default, false, false);
        }
        if (awake && !o.Mine) (o.Mine, o.Moves, o.From, o.Since, o.Lies) = (true, false, (c.X, c.Y), _time, double.NaN);
        if (o.Mine)
        {
            var (x, y, height, heading, _, _) = Stands(things, c);
            o.Off = (x - told.X, y - told.Y, height - told.Height, MathF.IEEERemainder(heading - told.Heading, MathF.Tau));
            if (!o.Moves && awake && (Math.Abs(x - o.From.X) + Math.Abs(y - o.From.Y) > Least || things.Motion(c.Body).Velocity.Length() > Slow))
                (o.Moves, o.Had, o.Old, o.Since, o.Claim) = (true, false, o.Last.By == _party.Number, _time, (o.Claim + 2) % 3 - 1);
            if (!awake) { if (double.IsNaN(o.Lies)) o.Lies = _time; }
            else if (!double.IsNaN(o.Lies)) (o.Since, o.Lies) = (_time, double.NaN);                      // hit once more
            bool agrees = o.Last.By == _party.Number;
            o.Old &= agrees;
            o.Had |= agrees && !o.Old;
            // until the host has it back, or when it never agreed
            if (!agrees && (o.Moves && o.Had || _time - o.Since > Asks) || _time - o.Lies > Gone)
            {
                things.Settle(c.Body);
                o.Mine = false;
            }
            else
            {
                traffic.Tell(c, Doing.Hit, 0, false, 0, 0, 0, default, default, c.Steer, false);
                return;
            }
        }
        float left = MathF.Exp(-Step / .12f);
        o.Off = (o.Off.X * left, o.Off.Y * left, o.Off.Height * left, o.Off.Heading * left);
        var doing = o.Last.Does switch { Does.Drives => Doing.Driving, Does.Parked => Doing.Parked, _ => Doing.Hit };
        var p = told with { X = told.X + o.Off.X, Y = told.Y + o.Off.Y, Height = told.Height + o.Off.Height, Heading = told.Heading + o.Off.Heading };
        traffic.Tell(c, doing, o.Last.Signal, fresh, p.X, p.Y, p.Height, TurnOf(p), p.Velocity, p.WheelAngle, true);
    }

    // ------------------------------------------------------------ both
    Pose Show(Smooth net, TrafficCar c)
    {
        var here = _car.Latest.InWorld;
        net.Meets(Math.Abs(net.Newest.X - here.X) + Math.Abs(net.Newest.Y - here.Y), _car.Motion.Velocity.Length());
        return net.Show(_time);
    }

    static Turn TurnOf(in Pose p) => Turn.CreateFromAxisAngle(Flat3.UnitZ, p.Heading) * Turn.CreateFromAxisAngle(Flat3.UnitY, p.Pitch) * Turn.CreateFromAxisAngle(Flat3.UnitX, p.Roll);

    static (double X, double Y, float Height, float Heading, float Pitch, float Roll) Stands(Movables things, TrafficCar c)
    {
        var origin = Car.Near(new((float)c.X, (float)c.Y));
        var (at, turn) = things.Place(c.Body, origin);
        Flat3 ahead = Flat3.Transform(Flat3.UnitX, turn), left = Flat3.Transform(Flat3.UnitY, turn), up = Flat3.Transform(Flat3.UnitZ, turn);
        return ((double)origin.X + at.X, (double)origin.Y + at.Y, at.Z, MathF.Atan2(ahead.Y, ahead.X), -MathF.Asin(Math.Clamp(ahead.Z, -1, 1)), MathF.Atan2(left.Z, up.Z));
    }

    Moving Of(Movables things, TrafficCar c, One o)
    {
        if (c.Doing != Doing.Hit)
            return new(c.Number, c.Doing == Doing.Parked ? Does.Parked : Does.Drives, c.Signal, c.Came & 3, 0, c.X, c.Y, c.Height, c.Heading, c.Pitch, 0, new Flat3(MathF.Cos(c.Heading), MathF.Sin(c.Heading), 0) * c.Speed, 0, c.Steer);
        bool moves = things.IsAwake(c.Body) || c.By != 0;
        var (x, y, height, heading, pitch, roll) = Stands(things, c);
        var (velocity, spin) = moves ? things.Motion(c.Body) : default;
        return new(c.Number, moves ? Does.Hit : Does.Lies, 0, c.Came & 3, c.By, x, y, height, heading, pitch, roll, velocity, spin.Z, 0);
    }

    /// <summary>The cars that this one should hear of again, the latest first. to: 0 is the host, who only hears of those that are moved here.</summary>
    ReadOnlySpan<byte> Write(int to, int most)
    {
        if (_traffic is not { } traffic || _car.Things is not { } things) return default;
        double x, y;
        float height;                                    // of the one around whom the cars are: what is told counts from there, and reaches only 327 m up and down
        if (!Tells) (x, y, height) = (_car.Latest.InWorld.X, _car.Latest.InWorld.Y, _car.Latest.Height);
        else if (_party[to]?.Car is { Any: true } there) (x, y, height) = (there.Newest.X, there.Newest.Y, there.Newest.Height);
        else return default;
        _due.Clear();
        foreach (var c in traffic.All)
        {
            var o = _all[c.Number];
            if (c.Doing == Doing.Away || !Tells && !(o.Mine && o.Moves)) continue;
            double far = Math.Sqrt((c.X - x) * (c.X - x) + (c.Y - y) * (c.Y - y));
            if (far > Farthest) continue;
            var (at, last) = o.Sent[to];
            bool moves = things.IsAwake(c.Body) || c.By != 0, stands = c.Doing == Doing.Parked || !moves && c.Speed == 0;
            double every = !Tells ? 0 : far > 400 ? .5 : far > 150 ? .2 : moves ? 0 : stands ? .5 : .06;
            if (last.By != c.By || last.Came != (c.Came & 3) || last.Signal != c.Signal || (last.Does == Does.Parked) != (c.Doing == Doing.Parked) || stands && last.Velocity != default) every = 0;
            if (_time - at is var since && since >= every) _due.Add((since / Math.Max(every, .03), c.Number));
        }
        if (_due.Count == 0) return default;
        _due.Sort((a, b) => b.Late.CompareTo(a.Late));
        var w = new Writer(_out.AsSpan(0, most));
        var head = new Moving.Head((uint)(long)(_time * 1000), (uint)traffic.Steps, (int)x, (int)y, (int)height);
        head.Write(ref w);
        foreach (var (_, n) in _due)
        {
            var m = Of(things, traffic.All[n], _all[n]);
            if (!Tells) m = m with { By = _party.Number, Came = _all[n].Last.Came, Signal = _all[n].Claim };
            if (w.Left < m.Size) break;
            m.Write(ref w, head);
            _all[n].Sent[to] = (_time, m);
        }
        return w.Written;
    }

    /// <summary>Anything may be in it.</summary>
    void Read(int from, ReadOnlySpan<byte> bytes)
    {
        if (_traffic is not { } traffic || _car.Things is not { } things) return;
        var r = new Reader(bytes);
        var head = Moving.Head.Read(ref r);
        if (!r.Ok) return;
        double delay = _party[from]?.Car.Delay ?? 0;
        if (_party[from] != _who[from])                                  // another clock
        {
            _who[from] = _party[from];
            foreach (var o in _all) (o.Stamps[from], o.Told[from]) = (null, double.NegativeInfinity);
        }
        if (!Tells) traffic.Time(head.Step + (long)(delay / Step));
        while (r.Left > 0)
        {
            var read = Moving.Read(ref r, head, n => n < traffic.All.Count ? traffic.All[n].Kind.Wheelbase : 0);
            if (!r.Ok) return;
            if (read is not { } m) continue;
            if (m.X < _party.Land.X0 || m.X > _party.Land.X1 || m.Y < _party.Land.Y0 || m.Y > _party.Land.Y1) continue;
            var (c, o) = (traffic.All[m.Number], _all[m.Number]);
            if (o.Stamps[from] is { } last && (int)(head.Stamp - last) is <= 0 and > -10000) continue;       // it came twice, or too late, see Smooth.Take
            o.Stamps[from] = head.Stamp;
            if (Tells && !Gives(things, c, o, from, m)) continue;
            o.Net ??= new() { GoesOn = 1 };
            o.Net.Delay = delay;
            o.Net.Take(head.Stamp, m.Pose, _party.Now);                        // not _time, which is still before this frame: after a long one the news would seem to have come early
            (o.Last, o.Heard) = (m, _party.Now);
        }
    }

    /// <summary>s from what somebody does to here, and how old what they saw of the traffic was: no more than a player with a bad line has.</summary>
    double News(int of) => .3 + 2 * Math.Min(_party[of]?.Car.Delay ?? 0, .3);

    /// <summary>Can that player have hit something there, in the time that the news of it take? speed: how fast it is. The car itself, or one that it pushes, or a storm around it.</summary>
    bool Reaches(int from, double x, double y, float height, float speed, double time)
    {
        if (_party[from]?.Car is not { Any: true } there) return false;
        var p = there.Newest;
        float blows = _car.Things!.Wind.Length() > Storm ? Blows : 0;
        if (Near(p.X, p.Y, p.Height, p.Velocity.Length(), blows)) return true;
        foreach (var c in _traffic!.All) if (c.By == from && _all[c.Number].Net is { Any: true } net && net.Newest is var q && Near(q.X, q.Y, q.Height, q.Velocity.Length(), 0)) return true;
        return false;

        bool Near(double nx, double ny, float nh, float fast, float more) =>
            Math.Sqrt((nx - x) * (nx - x) + (ny - y) * (ny - y) + (nh - height) * (nh - height)) < Touches + more + (Math.Min(fast, Fastest) + Math.Min(speed, Fastest)) * time;
    }

    bool OnGround(in Moving m)
    {
        var origin = Car.Near(new((float)m.X, (float)m.Y));
        if (_traffic!.Ground(m.X, m.Y) is not { } world) return true;    // far from here the host has none
        float ground = world.GroundAt(new((float)(m.X - origin.X), (float)(m.Y - origin.Y)), m.Height + 2).Height;
        return m.Height - ground is > -3 and < Highest;
    }

    /// <summary>Does the host let another one move this car? Whoever hits it last does, when that one can have.</summary>
    bool Gives(Movables things, TrafficCar c, One o, int to, in Moving m)
    {
        const float near = 300;                                          // m from the player's car: it drove on, or was put elsewhere
        if (m.Does is not (Does.Hit or Does.Lies) || m.By != to || c.Doing == Doing.Away || m.Came != (c.Came & 3)) return false;
        if (_party[to]?.Car is not { Any: true } there || Math.Abs(there.Newest.X - m.X) + Math.Abs(there.Newest.Y - m.Y) > near || !OnGround(m)) return false;
        // another hit than the one that it was refused or taken away for
        bool fresh = _time - o.Told[to] > .5 || m.Signal != o.Claims[to];
        o.Claims[to] = m.Signal;
        o.Told[to] = m.Does == Does.Lies ? double.NegativeInfinity : _time;
        var last = c.By == to && o.Net is { Any: true } net ? net.Newest : default;
        if (c.By == to)
        {
            double far = Math.Sqrt((last.X - m.X) * (last.X - m.X) + (last.Y - m.Y) * (last.Y - m.Y) + (last.Height - m.Height) * (last.Height - m.Height));
            if (!o.Goes.May(_time, far)) return false;
            o.Moved[to] = _time;
            return true;
        }
        if (!fresh || m.Does == Does.Lies || _time - o.Hit < Fresh) return false;
        double time = News(to);
        float speed = m.Velocity.Length();
        if (!Reaches(to, m.X, m.Y, m.Height, speed, time) || Math.Abs(c.X - m.X) + Math.Abs(c.Y - m.Y) + Math.Abs(c.Height - m.Height) > Touches + (Math.Min(speed, Fastest) + c.Speed) * time) return false;
        int has = 0;
        foreach (var other in _traffic!.All) if (other.By == to) has++;
        if (has >= (things.Wind.Length() > Storm ? MostInStorm : Most)) return false;
        (o.Net, o.Hit, o.Moved[to], o.Goes) = (null, _time, _time, new(Fastest, Fastest / 2));
        things.Settle(c.Body);
        _traffic.Hold(c, to, m.X, m.Y, m.Height, TurnOf(m.Pose), m.Velocity);
        return true;
    }
}
