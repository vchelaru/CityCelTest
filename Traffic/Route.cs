using System.Numerics;
using CityGen;

namespace Traffic;

/// <summary>
/// The quickest way from the player's car along the lanes to where a quest leads, as a line that gets shorter with every meter. What takes long is done
/// beside the game: until then there is no line. No graphics.
/// </summary>
/// <param name="around">m at the speed of its road that the way may be longer before turning around on the spot is better.</param>
/// <param name="shortest">The way with the fewest meters, as for a race, and not the quickest.</param>
/// <param name="reach">See WaysTo.Steps.</param>
public sealed class Route(RoadMap map, float around = 60, bool shortest = false, float reach = 0)
{
    const float Off = 13, Again = 3, Seen = 80;                   // m: from here on the car has left the way; between two looks for a new one; ahead and back, where the car is looked for on it

    readonly List<Vector2> _way = new(4096);
    readonly List<float> _after = new(4096);                      // m along the line from each of its points to its last
    int _region = -1;
    Task<Lanes>? _lanes;
    Task<WaysTo>? _ways;
    Vector2? _goal;                                              // that _ways leads to
    Vector2 _looked;
    bool _new, _paid;
    readonly List<WayTurn> _turns = new(64);
    (Task<Found> Way, Vector2 Goal)? _paying;                    // the way of a delivery, looked for beside the game
    sealed record Found(List<Vector2> Way, List<WayTurn> Turns);
    Route? _pays;                                                // what looks for it there, and nothing else: one search at a time
    Vector2 _start;

    /// <summary>Whether there is a line to show.</summary>
    public bool Leads => _way.Count > 1;
    /// <summary>The line: Start, and then the points from First on.</summary>
    public IReadOnlyList<Vector2> Points => _way;
    public int First { get; private set; } = 1;
    /// <summary>The crossings on the line, in its order, where the driver has to choose a road. Those behind Start are among them.</summary>
    public IReadOnlyList<WayTurn> Turns => _turns;
    /// <summary>Counts up whenever the line is another one, so that who reads it knows that its points and turns are new.</summary>
    public int Laid { get; private set; }
    /// <summary>The car itself on a road, or the closest place on one.</summary>
    public Vector2 Start => _start;
    /// <summary>Where the quest leads. The last point of the line is the closest place to it on a road.</summary>
    public Vector2 Goal => _goal ?? default;
    /// <summary>Meters along the line from Start to the goal, the dots at its end included. 0 without a line.</summary>
    public float Left => Leads ? Vector2.Distance(_start, _way[First]) + _after[First] + Vector2.Distance(_way[^1], Goal) : 0;

    /// <summary>Every frame. goal: null when no quest leads anywhere. height: of the car, or null for a place that is only known from above. wait: until the line is there, for pictures.</summary>
    /// <summary>
    /// delivers: the drive is a delivery of a quest. The line is then the way that one is paid by, from where the car is, see Paid, and leads back where the car
    /// faces the longer one. It is looked for beside the game, as the ways of every line are: a search of its own for each look, since it can lead over
    /// roads without lanes. Until one is done the line stays as it is, and without wait it is there in a later call at the earliest.
    /// </summary>
    public void Follow(Vector2? goal, Vector2 car, float? height, float heading, bool wait = false, bool delivers = false)
    {
        if (goal != _goal)
        {
            (_goal, _ways) = (goal, null);
            None();
        }
        if (_paid != delivers)
        {
            (_paid, _new) = (delivers, true);
            None();
        }
        if (_paying is { } found)
        {
            if (wait) Beside.Wait(found.Way);
            if (!found.Way.IsCompleted) return;
            _paying = null;
            if (found.Way.IsCompletedSuccessfully && _paid && found.Goal == goal) { Lay(found.Way.Result.Way, found.Way.Result.Turns, car); return; }
        }
        if (goal is not { } to) return;
        if (_ways == null && !Begin(to, wait)) return;
        if (wait) Beside.Wait(_ways!);
        if (!_ways!.IsCompletedSuccessfully) return;
        if (_way.Count > 1 && Along(car) && !Against(heading)) return;
        if (!_new && Vector2.DistanceSquared(car, _looked) < Again * Again) return;
        (_looked, _new) = (car, false);
        if (delivers)
        {
            _paying = (Beside.Do(Pays(_pays ??= new(map), to, car, height, heading)), to);
            if (wait) Follow(goal, car, height, heading, true, true);
            return;
        }
        First = 1;
        if (!_ways.Result.From(car, height, heading, _way, around, _turns) || _way.Count < 2) { None(); return; }
        Lies(car);
    }

    static IEnumerable<Found?> Pays(Route by, Vector2 to, Vector2 car, float? height, float heading)
    {
        var (way, turns) = (new List<Vector2>(), new List<WayTurn>());
        if (!by.Paid(to, car, height, heading, way, turns)) way.Clear();
        yield return new(way, turns);
    }

    void Lay(List<Vector2> way, List<WayTurn> turns, Vector2 car)
    {
        None();
        First = 1;
        if (way.Count < 2) return;
        _way.AddRange(way);
        _turns.AddRange(turns);
        Lies(car);
    }

    /// <summary>No line.</summary>
    void None()
    {
        _way.Clear();
        _turns.Clear();
        Laid++;
    }

    /// <summary>The line is new: from where the car is.</summary>
    void Lies(Vector2 car)
    {
        Laid++;
        _start = _way[0];
        _after.Clear();
        for (int i = 0; i < _way.Count; i++) _after.Add(0);
        for (int i = _way.Count - 2; i >= 0; i--) _after[i] = _after[i + 1] + Vector2.Distance(_way[i], _way[i + 1]);
        Along(car);
    }

    /// <summary>The whole way from a place where the car isn't yet, without following it.</summary>
    public bool From(Vector2 goal, Vector2 place, float? height, float heading, List<Vector2> way) => From(goal, place, height, heading, way, around);

    bool From(Vector2 goal, Vector2 place, float? height, float heading, List<Vector2> way, float before, List<WayTurn>? turns = null)
    {
        if (goal != _goal) (_goal, _ways) = (goal, null);
        if (_ways == null) Begin(goal, true);
        Beside.Wait(_ways!);
        return _ways!.Result.From(place, height, heading, way, before, turns);
    }

    /// <summary>The way that a quest pays by, in m, from a place to another: see Paid. front: what the car stands before. Straight where no road leads there.</summary>
    public float Meters(Vector2 from, Vector2 front, Vector2 to)
    {
        var way = new List<Vector2>();
        return Paid(to, from, null, MathF.Atan2(from.X - front.X, front.Y - from.Y), way) ? Length(way, to) : Vector2.Distance(from, to);
    }

    /// <summary>
    /// The way that a quest pays by, and that the line on the map shows for such a drive: the shorter of the two that a car has from a place, facing one way on
    /// its road or the other, each as Drives lays it. So the same drive always pays the same, however the player has parked. heading: one of the two ways.
    /// False when no road leads there. turns: the crossings on it where the driver has to choose a road.
    /// </summary>
    public bool Paid(Vector2 to, Vector2 from, float? height, float heading, List<Vector2> way, List<WayTurn>? turns = null)
    {
        var other = new List<Vector2>();
        var others = turns == null ? null : new List<WayTurn>();
        bool one = Drives(to, from, height, heading, way, turns), back = Drives(to, from, height, heading + MathF.PI, other, others);
        if (back && (!one || Length(other, to) < Length(way, to)))
        {
            way.Clear();
            way.AddRange(other);
            turns?.Clear();
            turns?.AddRange(others!);
        }
        return one || back;
    }

    /// <summary>How long the way is for a car that stands at a place and faces a way, as Drives lays it. Straight where no road leads there.</summary>
    public float Meters(Vector2 from, float? height, float heading, Vector2 to)
    {
        var way = new List<Vector2>();
        return Drives(to, from, height, heading, way, null) ? Length(way, to) : Vector2.Distance(from, to);
    }

    /// <summary>
    /// The way of a car that stands at a place and faces a way, as a Driver drives it from there: it doesn't turn around on the spot, and on a road without
    /// lanes it can only go on the way that it faces. height: of the car, or null for a place that is only known from above. False when no road leads there.
    /// </summary>
    bool Drives(Vector2 to, Vector2 from, float? height, float heading, List<Vector2> way, List<WayTurn>? turns)
    {
        bool Lanes(Vector2 goal, Vector2 place, float faces, List<Vector2> line, List<WayTurn>? turned) => From(goal, place, height, faces, line, Driver.Around, turned);
        way.Clear();
        turns?.Clear();
        if (OffLanes.Between(map, to, from, heading, Lanes, turns != null) is { } off)
        {
            // as the Driver: with no way from a road without lanes it is lost, and to one it drives as far as the lanes lead
            if (off.Way.Count < 2 && off.Here) return false;
            way.AddRange(off.Way);
            if (way.Count > 1) turns?.AddRange(off.Turns);
        }
        return way.Count > 1 || Lanes(to, from, heading, way, turns) && way.Count > 1;
    }

    /// <summary>Meters along a way, and from its end on a road to the place itself.</summary>
    static float Length(List<Vector2> way, Vector2 to)
    {
        float meters = Vector2.Distance(way[^1], to);
        for (int i = 1; i < way.Count; i++) meters += Vector2.Distance(way[i - 1], way[i]);
        return meters;
    }

    bool Begin(Vector2 goal, bool wait)
    {
        int region = map.RegionAt(goal.X, goal.Y);
        if (region != _region) (_region, _lanes) = (region, null);
        while (_lanes == null)
        {
            if (map.There(region) is { } nets) _lanes = Beside.Do(Lanes.Steps(nets, Over(nets)));
            else if (!wait) return false;
            else if (!Beside.Step()) Beside.Idle("the lanes of a region");
        }
        if (wait) Beside.Wait(_lanes);
        if (!_lanes.IsCompletedSuccessfully) return false;
        _ways = Beside.Do(WaysTo.Steps(_lanes.Result, goal, shortest, reach));
        _new = true;
        return true;
    }

    /// <summary>As RoadMap.Over, for another thread.</summary>
    Func<Link, Link> Over(Network[] nets)
    {
        var hubs = nets.Where(n => n.Hub >= 0).ToDictionary(n => n.Hub);
        var freeways = nets.Where(n => n.Freeway >= 0).ToDictionary(n => n.Freeway);
        return l =>
        {
            var gate = l.Leaves!.Value;
            var plan = map.Way(gate.Freeway);
            return (l.Network.Hub >= 0 ? freeways[gate.Freeway] : hubs[map.HubOf(gate.Forward ? plan.To : plan.From)]).Enter[gate];
        };
    }

    /// <summary>Whether the car drives back along the line. After turning around in an opening of a freeway it is still close to it, but its own side leads elsewhere.</summary>
    bool Against(float heading)
    {
        var way = _way[First] - _way[First - 1];
        return way.X * MathF.Cos(heading) + way.Y * MathF.Sin(heading) < -.5f * way.Length();
    }

    /// <summary>Moves the beginning of the line to where the car is on it. False when it isn't on it.</summary>
    bool Along(Vector2 car)
    {
        float least = float.MaxValue;
        int next = First;
        void Look(int i)
        {
            Vector2 a = _way[i - 1], d = _way[i] - a;
            float far = Vector2.DistanceSquared(car, a + d * Math.Clamp(Vector2.Dot(car - a, d) / d.LengthSquared(), 0, 1));
            if (far < least) (least, next) = (far, i);
        }
        float gone = 0;
        for (int i = First; i < _way.Count && gone < Seen; i++) { Look(i); gone += Vector2.Distance(_way[i - 1], _way[i]); }
        gone = 0;
        for (int i = First - 1; i > 0 && gone < Seen; i--) { Look(i); gone += Vector2.Distance(_way[i - 1], _way[i]); }
        if (least > Off * Off) return false;
        (First, _start) = (next, car);
        return true;
    }
}
