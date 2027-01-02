namespace CityGen;

/// <summary>One car of a kind of train. Model: its piece. Half: half of its length between the buffers. Axle: from its middle to where it stands on the rails. Turned: its front looks to the end of the train.</summary>
public sealed record TrainCar(string Model, double Half, double Axle, bool Turned = false);

/// <summary>A kind of train, as numbers. Top in km/h, Start and Brake in m/s². Stops: at the stations. Freight: for lines that carry freight, the others for lines that carry passengers.</summary>
public sealed record TrainKind(string Name, TrainCar[] Cars, double Top, double Start, double Brake, bool Stops, bool Freight)
{
    /// <summary>Asked for each car in every frame, so without Sum, which leaves something for the collector.</summary>
    public double Length { get { double all = 0; foreach (var c in Cars) all += 2 * c.Half; return all; } }

    static readonly TrainCar Front = new("traincar_front", Timetable.Apart / 2, 4.4), Middle = new("traincar", Timetable.Apart / 2, 4.4);
    /// <summary>A flat wagon with containers: load 1 to 3, as art/freight.py has them.</summary>
    static TrainCar Wagon(int load) => new($"flatcar_{load}", 10.2, 7);

    /// <summary>What the plan can name. A new kind is a line here.</summary>
    public static readonly TrainKind[] All =
    [
        new("local", [Front, Middle, Front with { Turned = true }], 80, .8, .9, true, false),
        new("express", [Front, Middle, Middle, Middle, Front with { Turned = true }], 100, .7, .9, false, false),
        new("freight", [new("locomotive", 9, 5.5), .. new[] { 1, 2, 1, 3, 2, 1, 3, 2 }.Select(Wagon)], 75, .25, .5, false, true),
    ];
}

/// <summary>Where a car is, in the coordinates of the land, on its two axles. Way: where its front looks, with the climb. Speed: below 0 when it runs backward.</summary>
public readonly record struct TrainPlace(double X, double Y, double Z, double WayX, double WayY, double WayZ, double Speed);

/// <summary>
/// When each train of a railway over the land is where. All of it follows from the seconds of the drive, so all who play together see the same trains and nothing is sent.
/// The clock goes in pulses. Two trains can pass each other at places: in the double parts, and at both ends of a line that has ends. At each pulse every train stands at a place, and until the
/// next one it runs to the next place. At a place a train only ever stands when both, the number of the place and that of the pulse, are even or both are odd. So no two trains ever get the
/// same single part, wherever the double parts lie.
/// </summary>
public sealed class RailTimes
{
    /// <summary>s: at a station, and from when a single part is free until a train comes the other way. m: between a train and the turnout before it. How slowly a train goes that has time. m: between two speeds.</summary>
    const double Stands = 20, Clear = 10, Margin = 10, Slowest = .6, Step = 5;

    /// <summary>A train. Dir: 1 along the line, -1 against it, at the first pulse. Phase: how many places it is ahead of the first one in its own direction.</summary>
    public sealed record Train(TrainKind Kind, int Dir, int Phase);
    /// <summary>Where trains pass. Part: which double part, -1 at the end of a line. Spare: which of the two places in a part that counts as two, else 0.</summary>
    readonly record struct Place(int Part, int Spare);
    /// <summary>The way from one place to the next: when the middle of the train is where, and how fast, from the pulse on. Before the first and after the last time it stands.</summary>
    sealed record Run(double[] T, double[] S, double[] V, double Needs);

    readonly RailLine _line;
    readonly double[] _stations;
    readonly List<Place> _places = new();
    readonly Dictionary<(TrainKind, int From, int Dir), Run> _runs = new();
    readonly double _longest;
    (TrainKind Kind, int From, int Dir) _slowest;
    double _needs;
    public readonly List<Train> Trains = new();

    /// <summary>Seconds from one pulse to the next, and until every train is again where it was.</summary>
    public double Pulse { get; private set; }
    public double Period => Pulse * Around;
    /// <summary>How many places there are, and how many a train comes to until it is back.</summary>
    public int Places => _places.Count;
    int Around => Loop ? Places : 2 * (Places - 1);
    bool Loop => _line.Plan.Loop;

    RailTimes(RailLine line, double longest, double[] stations) => (_line, _longest, _stations) = (line, longest, stations);

    /// <summary>How long a double part has to be for a train of this length.</summary>
    public static double Needs(double length) => Math.Ceiling((length + 2 * (RailRules.Parts + Margin)) / 10) * 10;

    /// <summary>Null without trains in the plan, or with a mistake.</summary>
    public static RailTimes? Build(Region region, RailLine line, List<Mistake> mistakes)
    {
        var plan = line.Plan;
        int before = mistakes.Count;
        void Bad(FormattableString why) => mistakes.Add(new(plan.Line, plan.Name + " " + FormattableString.Invariant(why)));
        if (plan.Trains.Length == 0) return null;
        foreach (var k in plan.Trains.Distinct())
            if (plan.Use == (k.Freight ? "passenger" : "freight")) Bad($"is a line for {plan.Use}, and a {k.Name} train is not: write 'both', or leave it out of trains=");

        // the middle of a train stands where the middle of the town's own train does
        var stations = new List<double>();
        foreach (var (hub, from, to, way) in line.Towns)
        {
            var rails = region.Hubs[hub].Railways[0];
            if (rails.Stop is not { } stop) continue;
            double v = stop.V - stop.Way * (Timetable.Cars - 1) / 2.0 * Timetable.Apart, share = (v - rails.Line.A) / (rails.Line.B - rails.Line.A);
            stations.Add(from + (way > 0 ? share : 1 - share) * (to - from));
        }
        double longest = plan.Trains.Max(k => k.Length), needs = Needs(longest);
        string name = plan.Trains.First(k => k.Length == longest).Name;
        var times = new RailTimes(line, longest, stations.ToArray());
        string On(double s) => line.At(s, 0) is var (x, y, _) ? FormattableString.Invariant($"{x:0},{y:0}") : "";

        foreach (var (from, to) in line.Doubles)
            if (to - from < needs - .5) Bad($"has two tracks of {to - from:0} m at {On((from + to) / 2)}, and a {name} train of {longest:0} m needs {needs:0} m to wait there: write double={needs:0} {times.Toward(region, (from + to) / 2)}");
        if (!plan.Loop)
            foreach (double end in new[] { 0, line.Length })
                if (line.Aside(Math.Abs(end - longest - Margin)) > 0 || line.Aside(Math.Abs(end - Margin)) > 0)
                    Bad($"has two tracks up to its end at {On(end)}, where a train turns round on one: give it double=<m>, which lies in the middle of the way");
        if (mistakes.Count > before) return null;

        // ---- the places, as many as the trains need
        int parts = line.Doubles.Count, trains = plan.Trains.Length;
        var twice = new HashSet<int>();
        int Count() => parts + twice.Count + (plan.Loop ? 0 : 2);
        int Room() => plan.Loop ? Math.Max(Count() / 2 * 2, 1) : Count() - 1;
        bool Fits() => trains <= Room() && (!plan.Loop || Count() % 2 == 0) || trains == 1;
        foreach (int i in Enumerable.Range(0, parts).OrderByDescending(i => line.Doubles[i].To - line.Doubles[i].From).ThenBy(i => i))
            if (!Fits() && line.Doubles[i].To - line.Doubles[i].From >= Needs(2 * longest + 2 * Margin)) twice.Add(i);
        if (trains > Room())
        {
            Bad($"has room for {Room()} train{(Room() > 1 ? "s" : "")}, and trains= names {trains}: {times.Advice(region, needs)}{(parts > 0 ? FormattableString.Invariant($", or make one of them {Needs(2 * longest + 2 * Margin):0} m long, which counts as two") : "")}, or name fewer trains");
            return null;
        }
        // a loop with trains both ways needs an even number of places. Without one that is long enough for two, the trains pass through that one which lies closest to its neighbors
        double Middle(int i) => (line.Doubles[(i + parts) % parts].From + line.Doubles[(i + parts) % parts].To) / 2 + (i < 0 ? -line.Length : i >= parts ? line.Length : 0);
        int unused = Fits() ? -1 : Enumerable.Range(0, parts).Where(i => !twice.Contains(i)).MinBy(i => Middle(i + 1) - Middle(i - 1));
        if (!plan.Loop) times._places.Add(new(-1, 0));
        for (int i = 0; i < parts; i++)
        {
            if (i == unused) continue;
            times._places.Add(new(i, twice.Contains(i) ? -1 : 0));
            if (twice.Contains(i)) times._places.Add(new(i, 1));
        }
        if (!plan.Loop) times._places.Add(new(-1, 1));
        else if (parts == 0) times._places.Add(new(-1, 0));

        // ---- the trains, evenly among the places that are free for them
        if (plan.Loop)
            for (int dir = 1; dir >= -1; dir -= 2)
            {
                var its = plan.Trains.Where((_, i) => i % 2 == (dir > 0 ? 0 : 1)).ToArray();
                for (int i = 0; i < its.Length; i++) times.Trains.Add(new(its[i], dir, 2 * (i * Math.Max(times.Places / 2, 1) / its.Length)));
            }
        else
            for (int i = 0; i < trains; i++) times.Trains.Add(new(plan.Trains[i], 1, 2 * (i * (times.Places - 1) / trains)));
        times.Time();
        return times;
    }

    // ---- where

    /// <summary>The next town that the line comes to, for the plan: what is said about a way stands before the place it leads to.</summary>
    string Toward(Region region, double s)
    {
        foreach (double at in Loop ? new[] { s, s - _line.Length } : [s])
            foreach (var t in _line.Towns)
                if (t.From >= at - .01) return $"on the way to {region.Plan.Hubs[t.Hub].Name}";
        return "on the way to its end";
    }

    /// <summary>Where one more part of two tracks belongs: on a way between two towns that has none, the longest, or else on the longest one, with a point between.</summary>
    string Advice(Region region, double needs)
    {
        var fixedAt = _line.Towns.Select(t => (t.From, t.To)).ToList();
        if (fixedAt.Count == 0 || !Loop) { fixedAt.Insert(0, (0, 0)); if (!Loop) fixedAt.Add((_line.Length, _line.Length)); }
        if (Loop) fixedAt.Add((fixedAt[0].From + _line.Length, 0));
        var ways = fixedAt.Zip(fixedAt.Skip(1), (a, b) => (From: a.To, To: b.From)).Where(w => w.To - w.From > 1).ToList();
        var free = ways.Where(w => w.To - w.From > needs && !_line.Doubles.Exists(d => d.From < w.To && d.To > w.From)).ToList();
        var (from, to) = (free.Count > 0 ? free : ways).MaxBy(w => w.To - w.From);
        var (x, y, _) = _line.At((from + to) / 2, 0);
        string where = Toward(region, (from + to) / 2);
        return free.Count > 0 ? FormattableString.Invariant($"add double={needs:0} {where}, where {to - from:0} m have one track (around {x:0},{y:0})")
            : FormattableString.Invariant($"add a point near {x:0},{y:0} {where}, with double={needs:0} before and after it");
    }

    /// <summary>Where the middle of a train stands at a pulse.</summary>
    double Spot(int place, TrainKind kind)
    {
        var (part, spare) = _places[place];
        if (part >= 0)
        {
            var (from, to) = _line.Doubles[part];
            return (from + to) / 2 + spare * ((to - from) / 2 - RailRules.Parts - Margin - _longest / 2);
        }
        if (Loop) return 0;
        // the last station is the end of the way for a train that stops there
        double end = spare == 0 ? kind.Length / 2 + 2 : _line.Length - kind.Length / 2 - 2;
        if (kind.Stops && _stations.Length > 0 && _line.Towns is { Count: > 0 } towns)
        {
            var town = spare == 0 ? towns[0] : towns[^1];
            double at = spare == 0 ? _stations[0] : _stations[^1];
            if (at >= town.From && at <= town.To && (spare == 0 ? town.From < 1 && at >= end : town.To > _line.Length - 1 && at <= end)) return at;
        }
        return end;
    }

    bool AtStation(double s) => _stations.Any(a => Math.Abs(_line.Within(a) - _line.Within(s)) < .5);

    // ---- when

    /// <summary>The pulse is as long as the slowest way between two places takes. Every other train goes slower, and stands for the time that is still left.</summary>
    void Time()
    {
        var all = new List<(TrainKind Kind, int From, int Dir)>();
        foreach (var t in Trains)
            for (int i = 0; i < Around; i++) if (Where(t, i) is var (from, dir) && !all.Contains((t.Kind, from, dir))) all.Add((t.Kind, from, dir));
        double[] needs = Beside.Each(all.Count, i => Way(all[i].Kind, all[i].From, all[i].Dir, 1).Needs).ToArray();
        _needs = needs.Max();
        _slowest = all[Array.IndexOf(needs, _needs)];         // now, because all others go slower from here on, until they take as long
        Pulse = Math.Ceiling(_needs - 1e-6);
        for (int i = 0; i < all.Count; i++)
        {
            var (kind, from, dir) = all[i];
            double slow = Slowest, fast = 1;
            if (Way(kind, from, dir, slow).Needs > Pulse)
                for (int k = 0; k < 20; k++) { double mid = (slow + fast) / 2; if (Way(kind, from, dir, mid).Needs > Pulse) slow = mid; else fast = mid; }
            else fast = slow;
            var run = Way(kind, from, dir, fast);
            double wait = (Pulse - run.Needs) / 2;
            for (int n = 0; n < run.T.Length; n++) run.T[n] += wait;
            _runs[all[i]] = run;
        }
    }

    /// <summary>At which place a train is at a pulse, and the way it goes on.</summary>
    (int Place, int Dir) Where(Train t, long pulse)
    {
        int at = (int)((t.Phase + t.Dir * pulse) % Around + Around) % Around;
        return Loop ? (at, t.Dir) : at < Places - 1 ? (at, 1) : (Around - at, -1);
    }

    /// <summary>From stop to stop as fast as the line lets it, or at a share of that. The whole train has to be through a bend before it goes faster.</summary>
    Run Way(TrainKind kind, int place, int dir, double share)
    {
        int next = place + dir;
        double turns = 0;
        if (next >= Places) (next, turns) = (next - Places, _line.Length);
        if (next < 0) (next, turns) = (next + Places, -_line.Length);
        double from = Spot(place, kind), to = Spot(next, kind) + turns;
        var stops = new List<double> { from };
        if (kind.Stops)
            stops.AddRange(_stations.SelectMany(s => Loop ? new[] { s - _line.Length, s, s + _line.Length } : [s])
                .Where(s => (s - from) * dir > 1 && (to - s) * dir > 1).OrderBy(s => s * dir));
        stops.Add(to);

        double Ready(double s) => kind.Stops && AtStation(s) ? Stands / 2 : Clear / 2;
        var (t, at, v) = (new List<double>(), new List<double>(), new List<double>());
        double time = Ready(from);
        for (int i = 1; i < stops.Count; i++)
        {
            if (i > 1) time += Stands;
            double far = Math.Abs(stops[i] - stops[i - 1]);
            int n = Math.Max((int)Math.Ceiling(far / Step), 2);
            double each = far / n;
            var speed = new double[n + 1];
            for (int k = 1; k < n; k++) speed[k] = Most(kind, stops[i - 1] + dir * each * k) * share;
            for (int k = 1; k <= n; k++) speed[k] = Math.Min(speed[k], Math.Sqrt(speed[k - 1] * speed[k - 1] + 2 * kind.Start * each));
            for (int k = n - 1; k >= 0; k--) speed[k] = Math.Min(speed[k], Math.Sqrt(speed[k + 1] * speed[k + 1] + 2 * kind.Brake * each));
            for (int k = 0; k <= n; k++)
            {
                if (k > 0) time += 2 * each / (speed[k - 1] + speed[k]);
                t.Add(time); at.Add(k == n ? stops[i] : stops[i - 1] + dir * each * k); v.Add(speed[k]);
            }
        }
        return new(t.ToArray(), at.ToArray(), v.ToArray(), time + Ready(to));
    }

    /// <summary>m/s that a train may have with its middle there.</summary>
    double Most(TrainKind kind, double s)
    {
        int cell = (int)Math.Floor(s / Step), reach = (int)Math.Ceiling(kind.Length / 2 / Step);
        double most = Math.Min(kind.Top, _line.Plan.Speed);
        for (int i = cell - reach; i <= cell + reach + 1; i++) most = Math.Min(most, Limit(i));
        return most / 3.6;
    }

    readonly Dictionary<int, double> _limits = new();

    /// <summary>km/h at every fifth meter of the line: in its bends, and in the turnouts.</summary>
    double Limit(int cell)
    {
        lock (_limits) if (_limits.TryGetValue(cell, out double known)) return known;
        double s = _line.Within(cell * Step), bend = Math.Abs(_line.Bend(s)), aside = _line.Aside(s);
        double most = bend < 1e-5 ? double.PositiveInfinity : RailRules.SpeedIn(1 / bend);
        if (aside > 0 && aside < RailRules.Apart / 2) most = Math.Min(most, RailRules.Turning);
        lock (_limits) return _limits[cell] = most;
    }

    /// <summary>Where the middle of a train is, its speed along the line, and the way it goes or is about to go.</summary>
    public (double S, double Speed, int Dir) At(int train, double seconds)
    {
        var t = Trains[train];
        long pulse = (long)Math.Floor(seconds / Pulse);
        var (place, dir) = Where(t, pulse);
        var (s, v) = On(_runs[(t.Kind, place, dir)], seconds - pulse * Pulse);
        return (s, v * dir, dir);
    }

    static (double S, double V) On(Run run, double t)
    {
        if (t <= run.T[0]) return (run.S[0], 0);
        if (t >= run.T[^1]) return (run.S[^1], 0);
        int i = Array.BinarySearch(run.T, t);
        if (i < 0) i = ~i - 1;
        if (i >= run.T.Length - 1) return (run.S[^1], 0);
        double takes = run.T[i + 1] - run.T[i], since = t - run.T[i], gains = (run.V[i + 1] - run.V[i]) / takes;
        if (run.S[i + 1] == run.S[i]) return (run.S[i], 0);
        return (run.S[i] + Math.Sign(run.S[i + 1] - run.S[i]) * (run.V[i] * since + gains * since * since / 2), run.V[i] + gains * since);
    }

    /// <summary>One car of a train. It stands with both axles on the rails, in a bend and on a grade too. Where a line ends the train goes back without turning round, so its first car is then the last one.</summary>
    public TrainPlace Car(int train, int number, double seconds)
    {
        var (kind, first, _) = Trains[train];
        var (s, speed, dir) = At(train, seconds);
        int face = Loop ? first : 1;
        double back = -kind.Length / 2;
        for (int i = 0; i < number; i++) back += 2 * kind.Cars[i].Half;
        var car = kind.Cars[number];
        double middle = s - face * (back + car.Half);
        if (car.Turned) face = -face;
        // on the left, as all traffic in Japan
        var (ax, ay, az) = _line.At(middle + face * car.Axle, dir);
        var (bx, by, bz) = _line.At(middle - face * car.Axle, dir);
        double length = Math.Sqrt((ax - bx) * (ax - bx) + (ay - by) * (ay - by) + (az - bz) * (az - bz));
        return new((ax + bx) / 2, (ay + by) / 2, (az + bz) / 2, (ax - bx) / length, (ay - by) / length, (az - bz) / length, speed * face);
    }

    /// <summary>
    /// When there is a train on a piece of the line, in one period, in order: for a level crossing. Until can be over the period, for a train that is there at its end. Two trains at once, or one right
    /// after the other, are one time.
    /// </summary>
    public List<(double From, double Until)> Taken(double from, double to)
    {
        var all = new List<(double From, double Until)>();
        foreach (var t in Trains)
            for (int pulse = 0; pulse < Around; pulse++)
            {
                var (place, dir) = Where(t, pulse);
                var run = _runs[(t.Kind, place, dir)];
                foreach (double turn in Loop ? new[] { -_line.Length, 0, _line.Length } : [0])
                {
                    double a = from + turn - t.Kind.Length / 2, b = to + turn + t.Kind.Length / 2;
                    double first = dir * (dir > 0 ? a : b), last = dir * (dir > 0 ? b : a), begins = dir * run.S[0], ends = dir * run.S[^1];
                    if (ends < first || begins > last) continue;
                    all.Add((pulse * Pulse + (begins >= first ? 0 : When(run, dir, first, false)), pulse * Pulse + (ends <= last ? Pulse : When(run, dir, last, true))));
                }
            }
        all.Sort();
        var joined = new List<(double From, double Until)>();
        foreach (var (a, b) in all)
            if (joined.Count > 0 && a <= joined[^1].Until + 1e-6) joined[^1] = (joined[^1].From, Math.Max(joined[^1].Until, b));
            else joined.Add((a, b));
        // one that is there when the period begins was there before it
        if (joined.Count > 1 && joined[0].From <= 0 && joined[^1].Until >= Period - 1e-6) { joined[^1] = (joined[^1].From, Period + joined[0].Until); joined.RemoveAt(0); }
        return joined;
    }

    /// <summary>When the middle of a train gets to a place, or when it leaves it.</summary>
    static double When(Run run, int dir, double far, bool leaves)
    {
        int i = 1;
        while (i < run.S.Length - 1 && (leaves ? dir * run.S[i] <= far : dir * run.S[i] < far)) i++;
        double way = far - dir * run.S[i - 1], takes = run.T[i] - run.T[i - 1], gains = (run.V[i] - run.V[i - 1]) / takes;
        // from way = v t + a t² / 2, in the form that also holds without a gain
        return run.T[i - 1] + (way <= 0 ? 0 : 2 * way / (run.V[i - 1] + Math.Sqrt(Math.Max(run.V[i - 1] * run.V[i - 1] + 2 * gains * way, 0))));
    }

    /// <summary>The way between two places that makes the pulse as long as it is: where the line has to get faster or another double part has to lie, for trains to come more often.</summary>
    public (double From, double To, TrainKind Kind, double Seconds) Longest()
    {
        var run = _runs[_slowest];
        return (_line.Within(run.S[0]), _line.Within(run.S[^1]), _slowest.Kind, _needs);
    }
}
