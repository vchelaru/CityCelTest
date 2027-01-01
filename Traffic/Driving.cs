using System.Numerics;
using CarPhysics;

namespace Traffic;

public sealed partial class Cars
{
    const float Brake = 2.2f, Gas = 1.9f, Hard = 7;       // m/s2: for what it sees coming, to get faster, and at most
    const float Behind = 1.6f, BehindWreck = 9.5f;        // m that it leaves to a car in a queue, and to what it may have to drive around
    const float Closes = 1;                               // m less than it could that a queue closes up, for each car in it
    const float Seen = 90;                                // m that it looks ahead at most
    const float Slows = .5f;                              // of the wind that carries it off, from which on it drives slower
    const float Patience = 12, Round = 40;                // seconds after which others let it go first, and the same at a light, where it is once around

    /// <summary>A place on its way, d meters from its middle, counted from x, y.</summary>
    static Vector3 Point(TrafficCar c, float d, double x, double y)
    {
        int i = c.At;
        float s = c.S + d;
        while (s > c.Route[i].Length && i + 1 < c.Route.Count) s -= c.Route[i++].Length;
        while (s < 0 && i > 0) s += c.Route[--i].Length;
        var l = c.Route[i];
        var p = l.At(s);
        return new((float)(l.X - x) + p.X, (float)(l.Y - y) + p.Y, p.Z);
    }

    /// <summary>Speed from which it can brake to another one in some meters.</summary>
    static float Limit(float to, float meters) => MathF.Sqrt(to * to + 2 * Brake * Math.Max(meters, 0));

    /// <summary>How far it looks ahead at a speed.</summary>
    static float Sees(float v) => Math.Min(v * v / (2 * Brake) + v * 1.3f + 14, Seen);

    // ------------------------------------------------------------ every step: along the way
    void Drive(TrafficCar c)
    {
        if (c.Swings.Count > 0) { Swings(c); return; }
        c.Speed = Math.Max(c.Speed + c.Gas * Step, 0);
        c.S += c.Speed * Step;
        c.Rolled += c.Speed * Step;
        c.Took += Step;
        while (c.S > c.Route[c.At].Length && c.At + 1 < c.Route.Count)
        {
            c.Needs += c.Route[c.At].Length / c.Route[c.At].Fastest;
            c.S -= c.Route[c.At++].Length;
            c.Around = c.Turned = false;
        }
        if (c.S > c.Route[c.At].Length) (c.S, c.Speed) = (c.Route[c.At].Length, 0);
        Pose(c, false);
    }

    /// <summary>Puts it on its way: both axles are on the line. fresh: it wasn't here before.</summary>
    void Pose(TrafficCar c, bool fresh)
    {
        var middle = c.Route[c.At];
        var o = middle.At(c.S);
        double x = middle.X + o.X, y = middle.Y + o.Y;
        Vector3 front = Point(c, c.Kind.Front, x, y), rear = Point(c, c.Kind.Rear, x, y), more = Point(c, c.Kind.Front + .3f, x, y);
        var along = Vector3.Normalize(front - rear);
        var at = rear - along * c.Kind.Rear;
        (c.X, c.Y, c.Height) = (x + at.X, y + at.Y, at.Z);
        (c.Heading, c.Pitch) = (MathF.Atan2(along.Y, along.X), -MathF.Asin(along.Z));
        (c.WayX, c.WayY) = (MathF.Cos(c.Heading), MathF.Sin(c.Heading));
        c.Steer = MathF.IEEERemainder(MathF.Atan2(more.Y - front.Y, more.X - front.X) - c.Heading, MathF.Tau);
        ref var s = ref _shapes[c.Number];
        s = new() { X = c.X + c.WayX * (c.Kind.Nose + c.Kind.Tail) / 2, Y = c.Y + c.WayY * (c.Kind.Nose + c.Kind.Tail) / 2, Z = c.Height, WayX = c.WayX, WayY = c.WayY, Radius = c.Kind.Half, Reach = c.Kind.Length / 2 - c.Kind.Half, Vx = c.WayX * c.Speed, Vy = c.WayY * c.Speed, Here = true };
        Place(c);
        if (fresh) c.Came++;
        if (fresh) Place(c);                                // so that it isn't drawn on its way from where it was
    }

    void Place(TrafficCar c) => Place(c, c.Speed);

    /// <summary>speed: below 0 backward.</summary>
    void Place(TrafficCar c, float speed)
    {
        var origin = Car.Near(new((float)c.X, (float)c.Y));
        var turn = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, c.Heading) * Quaternion.CreateFromAxisAngle(Vector3.UnitY, c.Pitch);
        _bodies.Drive(c.Body, origin, new((float)(c.X - origin.X), (float)(c.Y - origin.Y), c.Height), turn, new(c.WayX * speed, c.WayY * speed, -MathF.Sin(c.Pitch) * speed));
    }

    // ------------------------------------------------------------ a few times a second: how fast
    void Decide(TrafficCar c)
    {
        Release(c);
        if (c.Route.Count > 40 && c.At > 12) { c.Route.RemoveRange(0, c.At - 6); c.At = 6; }
        var last = c.Route[^1];
        if (last.Kind != LinkKind.In && _searches < 2 && c.Left < 450 && !Extend(c, null) && !NewTrip(c) && c.Left < 5) { TakeAway(c, "found no way on"); return; }
        if (last.Kind == LinkKind.In && c.Left < .12f) { c.Trips++; Park(c); return; }

        float v = c.Speed, nose = c.Kind.Nose, mood = _set.Speed * (.94f + c.Number % 7 * .02f);
        float seen = Sees(v);
        bool may = MayChangeLane(c);
        Look(c, seen);
        c.Merges = v < 1 && (!may || c.Blocker != TrafficCar.Nobody && Wreck(c.Blocker) && c.Gap < 14);

        // ---- bends, crossings and the end of its way
        float limit = c.Route[c.At].Fastest * mood, to = c.Route[c.At].Length - c.S - nose;
        string why = "";
        float free = seen;                                  // m that it can go on, as far as it looks
        c.WaitsFor = c.Blocker;
        if (!may) (limit, why) = (Math.Min(limit, Limit(0, c.Route[c.At].Length - c.S - 1)), v < 1 ? "waits for a gap to change lanes" : "");
        Link? must = null;                                  // the turn that it has to take, or it would stand on rails before it
        for (int i = Math.Max(c.At - 2, 0); i <= c.At; i++) must = Beyond(c, i, out int k, out _) ? c.Route[k] : must;
        for (int i = c.At + 1; i < c.Route.Count && to < seen; to += c.Route[i++].Length)
        {
            var l = c.Route[i];
            if (l.Around)
            {
                // it stops, and then goes forward and back as the road has room
                if (to < 1 && v < .3f && TurnAround(c, l.Next[0])) return;
                (limit, free) = (Math.Min(limit, Limit(0, to - .3f)), Math.Min(free, Math.Max(to, 0)));
                if (v < .3f && to < 1) why = "waits for room to turn around";
                break;
            }
            limit = Math.Min(limit, Limit(l.Fastest * mood, to));
            if (l.Kind != LinkKind.Turn || l.Crossing!.Plain) continue;
            float line = to - (l.From?.Wait ?? 0);          // m to where it waits
            if (to > 0) free = Math.Min(free, Math.Max(line, 0));          // its light may still change
            if (l == must && c.Held.Contains(l)) continue;
            bool room = !Beyond(c, i, out int beyond, out float farther);
            var next = room ? null : c.Route[beyond];
            bool goes = next == null || !next.Crossing!.Lights || next.Crossing.Green(Seconds, next.Vertical);
            if (c.Held.Contains(l))
            {
                // gives the right back while it can still stop, when the light has changed or it couldn't leave the crossing any more
                if (line < (v < 1 ? 0 : v * v / 6 + .5f) || Clear(c, l, to, out _, out _) && goes && (!l.Crossing.Lights || l.Crossing.Green(Seconds, l.Vertical)))
                {
                    must = next ?? must;
                    continue;
                }
                l.Crossing.Holders.Remove((c, l));
                c.Held.Remove(l);
                if (next != null && c.Held.Remove(next)) next.Crossing!.Holders.Remove((c, next));
            }
            // it drives onto rails only when it can leave them: where the next crossing is too close to wait before it, it needs the right to that one, too
            if ((next == null || goes && c.Held.Contains(next) || l.Crossing.Green(Seconds, l.Vertical) && to < v * v / (2 * Brake) + v * .8f + 5 && Asks(c, beyond, to + farther, ref why, true)) && Asks(c, i, to, ref why))
            {
                must = next ?? must;
                continue;
            }
            limit = Math.Min(limit, Limit(0, line - .3f));
            break;
        }
        float left = c.Left;
        if (left < seen) limit = Math.Min(limit, MathF.Sqrt(2 * 1.4f * Math.Max(c.Route[^1].Kind == LinkKind.In ? left : left - nose - 1, 0)));
        float gas = v < limit ? Gas * (1 - v * v / (limit * limit)) : Math.Max((limit - v) / .25f, -Hard);
        if (limit < .05f && v < .3f) gas = -Hard;

        // ---- a strong wind: slower the closer it is to carry the car off, and then it stands until it does
        float strain = _bodies.Strain(c.Body);
        if (strain > Slows)
        {
            limit *= Math.Max((1 - strain) / (1 - Slows), 0);
            gas = Math.Min(gas, v < limit ? Gas * (1 - v * v / (limit * limit)) : Math.Max((limit - v) / .25f, -Hard));
            if (strain >= 1) why = "waits for the wind to drop";
        }

        // ---- what is in its way
        if (c.Blocker != TrafficCar.Nobody)
        {
            ref readonly var o = ref _shapes[Index(c.Blocker)];
            float along = Math.Max(o.Vx * c.WayX + o.Vy * c.WayY, 0), room = Far(c.Blocker) ? BehindWreck : Behind;
            free = Math.Min(free, Math.Max(c.Gap - room - Closes, 0) + (c.Blocker < 0 ? 0 : _cars[c.Blocker].Doing == Doing.Driving ? _cars[c.Blocker].Free : 0));
            float wish = room + v * .8f + v * Math.Max(v - along, -v) / (2 * MathF.Sqrt(Gas * Brake)), gap = Math.Max(c.Gap, .05f);
            gas = Math.Min(gas, c.Gap < room && along < .3f ? -Hard : Math.Max(Gas * (1 - wish * Math.Abs(wish) / (gap * gap)), -Hard));
            // no harder than it takes, unless it must
            if (why == "" && v < 1) why = c.Blocker switch { TrafficCar.Player => "waits behind you", <= TrafficCar.Thing => "something lies in its way", var b => _cars[b].Doing == Doing.Hit ? "a car stands in its way after a bump" : Say(Said.Behind, b) };
        }
        (c.Gas, c.Free) = (gas, free);
        c.Why = why != "" ? why : v < .3f ? "sets off" : "on its way";

        if (Math.Abs(c.X - c.StillX) + Math.Abs(c.Y - c.StillY) > 1) (c.Still, c.StillX, c.StillY) = (_step, c.X, c.Y);
        c.Stands = (_step - c.Still) * Step;
        c.Blocked = c.Stands > 5 && c.Blocker != TrafficCar.Nobody && (Wreck(c.Blocker) || c.Blocker >= 0 && _cars[c.Blocker].Blocked);
        if ((_step / ThinksEvery + c.Number) % 32 == 0) Avoid(c);
        if (c.Stands > 1.5f && strain < 1) Trouble(c);
    }

    /// <summary>Is this link of its way one over rails, and the next crossing so close that the car would wait for that one with its tail on them? to: from the one line to the other.</summary>
    static bool Beyond(TrafficCar c, int i, out int next, out float to)
    {
        (next, to) = (i, 0);
        if (c.Route[i] is not { Crossing.Rails: true } rails) return false;
        for (to = rails.Length; ++next < c.Route.Count && to - rails.Length < c.Kind.Length + 1; to += c.Route[next].Length)
            if (c.Route[next] is { Kind: LinkKind.Turn, Crossing.Plain: false }) return true;
        return false;
    }

    /// <summary>Once it has gone as far as it can, does it stand at the end of its road? It turns around there, which takes room behind it.</summary>
    static bool AtEnd(TrafficCar c)
    {
        if (c.Doing != Doing.Driving) return false;
        float to = -c.S;
        for (int i = c.At; i + 1 < c.Route.Count && (to += c.Route[i].Length) < 12 + c.Free; i++) if (c.Route[i + 1].Around) return true;
        return false;
    }

    int Index(int blocker) => blocker >= 0 ? blocker : blocker == TrafficCar.Player ? _cars.Length : _cars.Length + 1 + TrafficCar.Thing - blocker;
    /// <summary>Something that may stand there for long.</summary>
    bool Wreck(int blocker) => blocker <= TrafficCar.Thing || (blocker == TrafficCar.Player ? _shapes[_cars.Length].Speed < .5f : _cars[blocker].Doing == Doing.Hit);

    /// <summary>Does one stay farther behind it than in a queue?</summary>
    bool Far(int blocker) => Wreck(blocker) || blocker >= 0 && AtEnd(_cars[blocker]);

    /// <summary>What stands or drives on its way first, and how far it is from its nose.</summary>
    void Look(TrafficCar c, float seen)
    {
        const float step = 1.5f, margin = .05f;
        int n = Math.Min((int)(seen / step) + 2, 64);
        Span<Vector3> way = stackalloc Vector3[n];
        float front = c.Kind.Nose - c.Kind.Half;
        for (int k = 0; k < n; k++) way[k] = Point(c, front + k * step, c.X, c.Y);
        (c.Blocker, c.Gap) = (TrafficCar.Nobody, float.MaxValue);
        float all = n * step + 6;
        for (int j = 0; j < _shapeCount; j++)
        {
            ref readonly var o = ref _shapes[j];
            if (j == c.Number || !o.Here) continue;
            float dx = (float)(o.X - c.X), dy = (float)(o.Y - c.Y);
            if (dx * dx + dy * dy > all * all) continue;
            float wide = c.Kind.Half + o.Radius + margin;
            // a car that changes lanes has a place in both of them
            if (j < _cars.Length && _cars[j].On is { Kind: LinkKind.Shift }) wide += 2;
            // its own corners swing out where it parks
            if (o.Corners && c.Route[c.At].Kind is LinkKind.In or LinkKind.Out) wide += .3f;
            for (int e = 0; e < o.Circles; e++)
            {
                var (x, y, r) = o.Circle(e);
                float d = Meets(way, new(dx + x, dy + y, o.Z), wide - o.Radius + r, step);
                if (d < 0 && IsPlayer(j)) d = MeetsSoon(c, way, new(dx + x, dy + y, o.Z), new(o.Vx, o.Vy, 0), wide - o.Radius + r, step);
                if (d < 0) continue;
                d -= c.Kind.Half + r;
                if (d < c.Gap) (c.Gap, c.Blocker) = (d, j < _cars.Length ? j : j == _cars.Length ? TrafficCar.Player : TrafficCar.Thing - (j - _cars.Length - 1));
            }
            // what follows is only to be polite, and not to one that can't go before this one does: they would wait for each other for good
            if (j < _cars.Length && _cars[j] is var asks && (asks.Merges || asks.Turned || asks.Around) && StandsBehind(asks, c)) continue;
            // one that waits beside its lane to get into it is let in, by whoever can still stop for it
            if (j < _cars.Length && _cars[j].Merges && !c.Merges && c.On is { Network.Freeway: >= 0 } && o.WayX * c.WayX + o.WayY * c.WayY > .7f)
            {
                float d = dx * c.WayX + dy * c.WayY - c.Kind.Length - (c.Speed < 4 ? 2 : 8);              // in a queue one goes in between
                if (d > c.Speed * c.Speed / (2 * Brake) && MathF.Abs(dy * c.WayX - dx * c.WayY) < 5 && d < c.Gap) (c.Gap, c.Blocker) = (d, j);
            }
            // and out of the place that somebody needs to turn around
            if (j < _cars.Length && _cars[j] is { Turned: true } u)
            {
                float reach = c.Kind.Half + u.Kind.Length / 2;
                for (int i = u.SwingAt; i < u.Swings.Count; i += 4)
                    if (Meets(way, new((float)(u.Swings[i].X - c.X), (float)(u.Swings[i].Y - c.Y), u.Swings[i].Z), reach, step) is >= 0 and var d) Keep(d - reach);
                for (float s = 0; s < 9 && u.S + s < u.Route[u.At].Length; s += 1)
                    if (Meets(way, Point(u, s, c.X, c.Y), wide, step) is >= 0 and var d) Keep(d - wide);
                // one that stands there already waits, too: the turn was planned past it
                void Keep(float d) { if (d > -reach + .01f && (d > 1 || c.Speed < .5f && !c.Turned) && d < c.Gap) (c.Gap, c.Blocker) = (Math.Max(d, 0), j); }
            }
            // it stays out of the lane that somebody uses to get around something
            if (j < _cars.Length && _cars[j] is { Around: true, Doing: Doing.Driving } a && a.WayX * c.WayX + a.WayY * c.WayY < .3f)
                for (float s = 0; a.S + s < a.Route[a.At].Length; s += 2)
                {
                    var p = Point(a, s, c.X, c.Y);
                    float d = Meets(way, p, wide, step);
                    if (d > 4 && d - 3 < c.Gap) (c.Gap, c.Blocker) = (d - 3, j);
                }
        }
    }

    /// <summary>How far along a turn, or its way around something, it meets a part of the player where that will be within two seconds, or -1.</summary>
    float MeetsSoon(TrafficCar c, ReadOnlySpan<Vector3> way, Vector3 p, Vector3 v, float wide, float step)
    {
        float d = -1;
        for (float t = .5f; t <= 2 && d < 0; t += .5f) d = Meets(way, p + v * t, wide, step);
        if (d < 0) return d;
        int i = c.At;
        for (float s = c.S + c.Kind.Nose - c.Kind.Half + d; s > c.Route[i].Length && i + 1 < c.Route.Count; i++) s -= c.Route[i].Length;
        return c.Route[i].Kind == LinkKind.Turn || c.Around && i == c.At ? d : -1;
    }

    /// <summary>Does it wait behind this car, or behind others that do?</summary>
    bool StandsBehind(TrafficCar c, TrafficCar first)
    {
        for (int n = 0; n < 12 && c.Doing == Doing.Driving && c.Swings.Count == 0 && c.Blocker >= 0; n++)
        {
            if (c.Blocker == first.Number) return true;
            c = _cars[c.Blocker];
        }
        return false;
    }

    /// <summary>How far along a way a circle touches it first, or -1.</summary>
    static float Meets(ReadOnlySpan<Vector3> way, Vector3 p, float wide, float step)
    {
        for (int k = 0; k + 1 < way.Length; k++)
        {
            Vector3 a = way[k];
            float dx = p.X - a.X, dy = p.Y - a.Y;
            if (dx * dx + dy * dy > (wide + step) * (wide + step) || MathF.Abs(p.Z - a.Z) > 2) continue;
            float x = way[k + 1].X - a.X, y = way[k + 1].Y - a.Y, t = (dx * x + dy * y) / (x * x + y * y);
            if (k == 0 && t <= 0) return -1;                                    // beside it or behind it
            t = Math.Clamp(t, 0, 1);
            dx -= x * t;
            dy -= y * t;
            if (dx * dx + dy * dy < wide * wide) return (k + t) * step;
        }
        return -1;
    }

    // ------------------------------------------------------------ crossings
    static void Release(TrafficCar c)
    {
        for (int h = c.Held.Count - 1; h >= 0; h--)
        {
            var turn = c.Held[h];
            int i = c.Route.IndexOf(turn);
            // its whole length has to be out
            float past = c.S + c.Kind.Tail;
            for (int k = i + 1; k < c.At; k++) past += c.Route[k].Length;
            if (i >= 0 ? i >= c.At || past < .2f : c.Around) continue;
            turn.Crossing!.Holders.Remove((c, turn));
            c.Held.RemoveAt(h);
        }
    }

    /// <summary>May it drive over the crossing that is this far from its nose? Once it may, it keeps the right until it has left.</summary>
    /// <param name="now">However far away it is.</param>
    bool Asks(TrafficCar c, int i, float to, ref string why, bool now = false)
    {
        var turn = c.Route[i];
        var x = turn.Crossing!;
        float v = c.Speed;
        if (c.Wants != turn)
        {
            if (to > 45 && !now) return false;
            // when it only takes another way over the same crossing it has still waited
            if (c.WaitsAt != x) (c.WaitsAt, c.WantsSince) = (x, _step);
            c.Wants?.Crossing!.Wanting.Remove(c);
            c.Wants = turn;
            x.Wanting.Add(c);
        }
        if (v > 1 && to > 3) c.WantsSince = _step;                              // it hasn't had to wait yet
        c.WantsIn = Math.Max(to, 0) / Math.Max(v, 3);
        c.Stuck = false;
        if (x.Lights && !x.Green(Seconds, turn.Vertical) && !(turn.Side < 0 && to < 1 + (turn.From?.Wait ?? 0) && v < 1 && x.Late(Seconds, turn.Vertical))) { why = v < 1 ? x.Rails ? "waits for a train" : "waits at a red light" : ""; return false; }
        if (!Clear(c, turn, to, out bool queues, out int by))
        {
            // the others needn't wait for it then, unless it is one of them who is in its way: that one will soon be gone
            bool crosses = !queues && by >= 0 && Holds(x, by);
            c.WaitsFor = by;
            c.Stuck = !crosses;
            why = v >= 1 ? "" : Say(crosses ? Said.Lets : queues ? Said.Queues : Said.Room, by);
            return false;
        }
        if (!now && to > v * v / (2 * Brake) + v * .8f + 5) return false;              // early enough
        foreach (var (holder, other) in x.Holders)
            if (other != turn && x.Meet(other, turn)) { c.WaitsFor = holder.Number; why = v < 1 ? Say(Said.Lets, holder.Number) : ""; return false; }
        float mine = (Math.Max(to, 0) + turn.Length + c.Kind.Length) / Math.Max(Math.Min(turn.Fastest, v + 2), 2);
        foreach (var o in x.Wanting)
        {
            // one that stands farther back doesn't come yet
            if (o == c || o.Stuck || o.Speed < 1 && o.WantsIn > 1 || !x.Meet(o.Wants!, turn) || o.WantsIn > mine || !First(o, c)) continue;
            if (x.Lights && !x.Green(Seconds, o.Wants!.Vertical)) continue;
            c.WaitsFor = o.Number;
            why = v < 1 ? "gives way" : "";
            return false;
        }
        if (PlayerCrosses(c, turn)) { why = v < 1 ? "lets you cross" : ""; return false; }
        x.Holders.Add((c, turn));
        c.Held.Add(turn);
        x.Wanting.Remove(c);
        (c.Wants, c.WaitsAt) = (null, null);
        return true;
    }

    /// <summary>Somebody in front of it goes first, and behind the crossing there has to be room for all of it. by: who is in its way.</summary>
    bool Clear(TrafficCar c, Link turn, float to, out bool queues, out int by)
    {
        queues = false;
        float gap = c.Gap, needs = to + turn.Length + c.Kind.Length + BehindWreck;
        by = c.Blocker;
        if (by == TrafficCar.Nobody && needs > Sees(c.Speed))
        {
            // a slow one doesn't look that far for its driving, and would stop in the middle of the crossing
            Look(c, needs);
            (by, gap) = (c.Blocker, c.Gap);
            (c.Blocker, c.Gap) = (TrafficCar.Nobody, float.MaxValue);
        }
        if (by == TrafficCar.Nobody) return true;
        ref readonly var o = ref _shapes[Index(by)];
        queues = gap < to && o.Vx * c.WayX + o.Vy * c.WayY < 2;
        // the one ahead makes room as far as it can go itself
        float free = by >= 0 && _cars[by].Doing == Doing.Driving ? _cars[by].Free : o.Speed > 2.5f ? Seen : 0;
        return !queues && gap - to - turn.Length + free > c.Kind.Length + (Far(by) ? BehindWreck : Behind + .6f);
    }

    static bool Holds(Crossing x, int car)
    {
        foreach (var h in x.Holders) if (h.Car.Number == car) return true;
        return false;
    }

    enum Said { Behind, Lets, Queues, Room }
    readonly string?[,] _said;                            // each sentence is made once, for each that it can be about

    string Say(Said what, int blocker)
    {
        ref string? s = ref _said[(int)what, blocker >= 0 ? blocker + 2 : blocker == TrafficCar.Player ? 0 : 1];
        if (s != null) return s;
        string who = blocker switch { TrafficCar.Player => "you", <= TrafficCar.Thing => "something", _ => $"car {blocker}" };
        return s = what switch
        {
            Said.Behind => $"behind {who}", Said.Lets => $"lets {who} cross", Said.Queues => $"queues at a crossing behind {who}",
            _ => $"waits for room behind the crossing, where {who} stands",
        };
    }

    float Waited(TrafficCar c) => (_step - c.WantsSince) * Step;

    /// <summary>Who goes first: one that has waited long, then the larger road, then who doesn't turn right across the others, then who was there first.</summary>
    bool First(TrafficCar a, TrafficCar b)
    {
        // at a light, one that turns right has its time when the green ends. When it got none the last time either, the others let it go
        if (a.Wants!.Crossing!.Lights && a.Wants.Side < 0 != b.Wants!.Side < 0) return b.Wants.Side < 0 ? Waited(b) < Round : Waited(a) >= Round;
        bool p = Waited(a) > Patience, q = Waited(b) > Patience;
        if (p != q) return p;
        if (!p)
        {
            if (a.Wants!.Rank != b.Wants!.Rank) return a.Wants.Rank < b.Wants.Rank;
            if ((a.Wants.Side < 0) != (b.Wants.Side < 0)) return b.Wants.Side < 0;
        }
        return a.WantsSince != b.WantsSince ? a.WantsSince < b.WantsSince : a.Number < b.Number;
    }

    /// <summary>The player keeps to no rules: whoever would be hit within the next seconds waits, but not for ever.</summary>
    bool PlayerCrosses(TrafficCar c, Link turn)
    {
        for (int j = _cars.Length; j < _shapeCount; j++) if (IsPlayer(j) && Crosses(j, c, turn)) return true;
        return false;
    }

    bool Crosses(int player, TrafficCar c, Link turn)
    {
        ref readonly var o = ref _shapes[player];
        if (o.Speed < 2 || Waited(c) > 2 * Patience) return false;
        float x = (float)(o.X - turn.X), y = (float)(o.Y - turn.Y);
        if ((o.X - c.X) * c.WayX + (o.Y - c.Y) * c.WayY < 0) return false;      // it comes from behind
        for (float s = 0; s < turn.Length; s += 1.5f)
        {
            var p = turn.At(s);
            if (MathF.Abs(p.Z - o.Z) > 2) continue;
            for (float t = .25f; t < 2.6f; t += .25f)
                if ((x + o.Vx * t - p.X) * (x + o.Vx * t - p.X) + (y + o.Vy * t - p.Y) * (y + o.Vy * t - p.Y) < 4) return true;
        }
        return false;
    }

    // ------------------------------------------------------------ into another lane
    /// <summary>Will somebody drive over the end of this link within some seconds?</summary>
    bool Comes(TrafficCar c, Link link, float seconds)
    {
        for (int j = 0; j < _shapeCount; j++)
        {
            ref readonly var o = ref _shapes[j];
            if (j == c.Number || !o.Here || j >= _cars.Length && (!IsPlayer(j) || o.Speed < .4f)) continue;
            // two that wait at the same thing from both sides: the first of them that goes has its whole way
            bool around = j < _cars.Length && _cars[j].Around;
            if (!around && c.Merges && j < _cars.Length && _cars[j].Merges) continue;
            float reach = around ? 40 : o.Speed * seconds + 6;
            if (Math.Abs(o.X - c.X) + Math.Abs(o.Y - c.Y) > reach + 30) continue;
            var other = j < _cars.Length ? _cars[j] : null;
            if (other is { Doing: not Doing.Driving }) continue;
            // beside parked cars two lanes are so close together that one in the other lane passes this near: as much room as in Look
            float wide = c.Kind.Half + o.Radius + .05f;
            for (float d = -2; d < reach; d += 2)
            {
                var p = other != null ? Point(other, d, link.X, link.Y) : new((float)(o.X - link.X) + o.WayX * d, (float)(o.Y - link.Y) + o.WayY * d, o.Z);
                for (int k = 1; k <= 4; k++)
                {
                    var (q, way) = (link.At(link.Length * k / 4), link.Way(link.Length * k / 4));
                    float dx = p.X - q.X, dy = p.Y - q.Y;
                    if (MathF.Abs(p.Z - q.Z) < 2 && dx * dx + dy * dy < 3.2f && MathF.Abs(dy * way.X - dx * way.Y) < wide) return true;
                }
            }
        }
        return false;
    }

    /// <summary>
    /// Before it changes lanes on a freeway: is the other lane free? When somebody is there it finds another way from its own lane, and where there is none
    /// it falls back behind them.
    /// </summary>
    bool MayChangeLane(TrafficCar c)
    {
        if (c.At + 1 >= c.Route.Count || c.Route[c.At + 1].Kind != LinkKind.Shift) return true;
        float to = c.Route[c.At].Length - c.S;
        if (to > c.Speed * c.Speed / (2 * Brake) + 6 || !Beside(c)) return true;
        var shift = c.Route[c.At + 1];
        // the lane of a ramp has one way on: it waits there for a gap
        if (shift.Network.Freeway < 0) return false;
        // it asks once, and again when it is there
        if (_searches > 0 || to > c.Speed * .3f + 1 && (_step / ThinksEvery + c.Number) % 16 != 0) return false;
        return Turn(c, c.GoalHub, c.Goal, shift) || Turn(c, _router.End(shift.Network.Freeway, Forward(c.Route[c.At])), null, shift) || NewWay(c, shift) || Turn(c, Anywhere, null, shift);
    }

    bool Beside(TrafficCar c)
    {
        for (int j = 0; j < _shapeCount; j++)
        {
            ref readonly var o = ref _shapes[j];
            if (j == c.Number || !o.Here || j >= _cars.Length && !IsPlayer(j)) continue;
            float dx = (float)(o.X - c.X), dy = (float)(o.Y - c.Y), along = dx * c.WayX + dy * c.WayY, left = dy * c.WayX - dx * c.WayY, faster = o.Vx * c.WayX + o.Vy * c.WayY - c.Speed;
            if (MathF.Abs(left) is >= 1.7f and <= 6 && o.Vx * c.WayX + o.Vy * c.WayY >= -1 && along >= (c.Speed < 1 && faster < 4 ? -6 : -8 - 5 * Math.Max(faster, 0)) && along <= 10 + 5 * Math.Max(-faster, 0)) return true;
        }
        return false;
    }
}
