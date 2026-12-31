using System.Numerics;
using System.Runtime.InteropServices;
using CarPhysics;

namespace Traffic;

public sealed partial class Cars
{
    const float Hopeless = 75, Hidden = 400, Within = 120;              // seconds until a car that nothing helps is taken away, and m from the player where nobody looks, and inside which it stays
    const float OverWalks = 20;                           // seconds until one that was hit takes a way over a sidewalk

    readonly Link _try = new();
    readonly List<Vector3> _points = new(256);

    void TakeAway(TrafficCar c, string why)
    {
        TakenAway++;
        OnTakenAway?.Invoke(c, why);
        Leave(c);
    }

    /// <summary>Any other destination that it can reach without a link that is no good.</summary>
    bool NewWay(TrafficCar c, Link not)
    {
        for (int tries = 0; tries < 6; tries++)
        {
            int goal = c.GoalHub;
            if (tries > 1 && Map.From(goal) is { Length: > 0 } on) goal = on[_luck.Below(on.Length)].To;
            if (Turn(c, goal, null, not)) return true;
        }
        return false;
    }

    /// <summary>It hasn't moved for a while.</summary>
    void Trouble(TrafficCar c)
    {
        float still = (_step - c.Still) * Step;
        if (c.Blocker != TrafficCar.Nobody && Wreck(c.Blocker) && still > (c.Blocker <= TrafficCar.Thing ? 1.5f : _set.WayAround) && _step % 32 < ThinksEvery && GetAround(c)) return;
        // another way over the crossing, for one that has waited much longer than a red light takes
        if (still > 40 && c.Wants != null && _searches == 0 && (_step + c.Number * 8) % 1200 < ThinksEvery) NewWay(c, c.Wants);
        if (c.Blocked && _step % 32 < ThinksEvery)
        {
            if (Wreck(c.Blocker) && still > Gives) Shut(c);
            if (still > (c.Blocker == TrafficCar.Player ? BehindYou : Gives) && (_step / 32 + c.Number) % 8 == 0 && TurnAround(c)) return;
        }
        if (still > Hopeless && Unseen(c)) TakeAway(c, c.Why);
    }

    /// <summary>Can it be taken away without anybody noticing? It is far away, or not close and behind buildings from wherever the camera may be around the player.</summary>
    bool Unseen(TrafficCar c)
    {
        if (c.Keep || !Unseen(c, _player)) return false;
        foreach (var o in _others) if (!Unseen(c, o.Now)) return false;
        return true;
    }

    bool Unseen(TrafficCar c, in Player from)
    {
        if (Away(from, c.X, c.Y) is var far && far < Within) return false;
        if (far > Hidden) return true;
        // one that is much higher looks over the roofs
        if (World == null || MathF.Abs(from.Height - c.Height) > 3 || (_step / ThinksEvery + c.Number) % 32 != 0) return false;
        var origin = Car.Near(new((float)from.X, (float)from.Y));
        var world = World.From(origin);
        const float camera = 8;                               // m from the car
        Vector2 you = new((float)(from.X - origin.X), (float)(from.Y - origin.Y)), it = new((float)(c.X - origin.X), (float)(c.Y - origin.Y)), way = new(c.WayX, c.WayY);
        for (int i = 0; i < 5; i++)
            for (int k = -1; k <= 1; k++)
                if (world.Sees(you + (i == 0 ? default : camera * new Vector2(i < 3 ? 3 - 2 * i : 0, i < 3 ? 0 : 7 - 2 * i)), it + way * (k * 2.2f))) return false;
        return true;
    }

    // ------------------------------------------------------------ around something in its lane
    /// <summary>A way past what stands ahead: as its route, but moved to the side there. Only when nobody comes the other way.</summary>
    bool GetAround(TrafficCar c)
    {
        if (c.Around) return false;
        // its parking space is near there: it goes somewhere else
        if (c.Route[^1].Kind == LinkKind.In && c.Left < 60 && (c.Route[c.At].Kind == LinkKind.In ? !PastSpace(c) : !NewWay(c, c.Route[^1]))) return false;
        const float back = 3, step = .5f, room = .2f;
        // ---- everything that stands there, along its way and to the left of it
        float from = float.MaxValue, to = 0, left = float.MinValue, right = float.MaxValue;
        float most = Math.Min(c.Left, 45);
        int n = (int)(most / step);
        if (n < 30) return false;
        Span<Vector3> way = stackalloc Vector3[n + 1];
        for (int k = 0; k <= n; k++) way[k] = Point(c, k * step, c.X, c.Y);
        for (int pass = 0; pass < 3; pass++)
            for (int j = 0; j < _shapeCount; j++)
            {
                ref readonly var o = ref _shapes[j];
                if (j == c.Number || !o.Here || o.Speed > .5f || j < _cars.Length && _cars[j].Doing == Doing.Parked) continue;
                for (int e = 0; e < o.Circles; e++)
                {
                    var (x, y, r) = o.Circle(e);
                    var p = new Vector3((float)(o.X - c.X) + x, (float)(o.Y - c.Y) + y, o.Z);
                    var (s, off) = Beside(way, p, step);
                    if (s <= 0 || MathF.Abs(off) > c.Kind.Half + r + .1f && !(s > from - 3 && s < to + 6 && MathF.Abs(off) < 2.5f)) continue;
                    if (pass > 0 && s > to + 9) continue;
                    if (pass == 0 && j != Index(c.Blocker)) continue;
                    (from, to) = (Math.Min(from, s - r), Math.Max(to, s + r));
                    (left, right) = (Math.Max(left, off + r), Math.Min(right, off - r));
                }
            }
        if (from > to) return false;
        for (int side = -1; side <= 1; side += 2)                                    // past its right side first, over the middle of the road
        {
            float aside = side < 0 ? right - c.Kind.Half - room : left + c.Kind.Half + room;
            if (side < 0 ? aside > 0 : aside < 0) aside = 0;
            if (MathF.Abs(aside) > 4.5f) continue;
            float outBy = Math.Max(from - c.Kind.Nose + 1.2f, 3.5f), backAt = to - c.Kind.Tail + .5f, end = backAt + 3 + MathF.Abs(aside) * 2;
            if (end > most) continue;
            // ---- the link in which that ends: the new one goes on to its end
            int last = c.At;
            float past = c.Route[last].Length - c.S;
            while (past < end && last + 1 < c.Route.Count) past += c.Route[++last].Length;
            if (c.Route[last].Kind is LinkKind.In or LinkKind.Shift || c.Route.FindIndex(c.At, last + 1 - c.At, l => l.Around) >= 0) continue;
            bool may = true;
            // over a crossing when it is free
            for (int i = c.At; i <= last; i++)
                if (c.Route[i] is { Kind: LinkKind.Turn } t && !t.Crossing!.Plain && !c.Held.Contains(t))
                    may &= (!t.Crossing.Lights || t.Crossing.Green(Seconds, t.Vertical) || t.Crossing.Late(Seconds, t.Vertical)) && !Crossed(c, t);
            if (!may) continue;
            var points = _points;
            points.Clear();
            for (float s = -back; s < past; s += step)
            {
                Vector3 p = Point(c, s, c.X, c.Y), q = Point(c, s + .2f, c.X, c.Y);
                var d = Vector2.Normalize(new(q.X - p.X, q.Y - p.Y));
                float share = s < 0 ? 0 : s < outBy ? Smooth(s / outBy) : s < backAt ? 1 : 1 - Smooth((s - backAt) / (end - backAt));
                points.Add(p + new Vector3(-d.Y, d.X, 0) * (aside * share));
            }
            points.Add(Point(c, past, c.X, c.Y));
            _try.Lay(c.X, c.Y, CollectionsMarshal.AsSpan(points), 4);
            if (!Free(c, _try, back + end, true) || Comes(c, _try, _try.Length / 3 + 3)) continue;
            var link = Of(c, CollectionsMarshal.AsSpan(points), c.Route[last], 4);
            link.Aside = (Math.Sign(aside), back + backAt - 3, -Math.Sign(aside), back + end);
            // a turn on that way shows once it is past the thing, or at the latest where it begins
            float begins = back - c.S;
            for (int i = c.At; i <= last; begins += c.Route[i++].Length)
                if (Way(c.Route[i]) is var turns && turns != 0)
                {
                    link.Aside = (MathF.Abs(aside) > .5f ? Math.Sign(aside) : turns, Math.Min(link.Aside.Back, begins), turns, link.Length);
                    break;
                }
            for (int i = c.At; i <= last; i++)
                if (c.Route[i] is { Kind: LinkKind.Turn } t && !t.Crossing!.Plain && !c.Held.Contains(t))
                {
                    t.Crossing.Holders.Add((c, t));
                    c.Held.Add(t);
                }
            if (c.Wants != null) { c.Wants.Crossing!.Wanting.Remove(c); c.Wants = null; }
            Take(c, link, last, back);
            c.Why = "drives around something";
            return true;
        }
        return false;
    }

    /// <summary>Is somebody else on the crossing, in the way of this turn?</summary>
    static bool Crossed(TrafficCar c, Link turn)
    {
        foreach (var h in turn.Crossing!.Holders) if (h.Car != c && turn.Crossing.Meet(h.Turn, turn)) return true;
        return false;
    }

    /// <summary>On its way into a parking space: through it and out again.</summary>
    bool PastSpace(TrafficCar c)
    {
        if (_searches > 0) return false;
        var space = c.Goal!;
        c.Route.Add(space.Out);
        if (NewTrip(c)) return true;
        if (c.Goal != null) _taken.Remove(c.Goal);
        _taken.Add(space);
        (c.GoalHub, c.Goal) = (space.In.Network.Hub, space);
        c.Route.RemoveRange(c.Route.LastIndexOf(space.Out), c.Route.Count - c.Route.LastIndexOf(space.Out));
        return false;
    }

    static float Smooth(float t) { t = Math.Clamp(t, 0, 1); return t * t * (3 - 2 * t); }

    /// <summary>Where a point lies along a way, and how far to the left of it.</summary>
    static (float S, float Off) Beside(ReadOnlySpan<Vector3> way, Vector3 p, float step)
    {
        (float S, float Off) best = (-1, 0);
        float least = 36;
        for (int k = 0; k + 1 < way.Length; k++)
        {
            float x = way[k + 1].X - way[k].X, y = way[k + 1].Y - way[k].Y, dx = p.X - way[k].X, dy = p.Y - way[k].Y, d = dx * dx + dy * dy;
            if (d >= least || MathF.Abs(p.Z - way[k].Z) > 2) continue;
            (least, best) = (d, (k * step, (dy * x - dx * y) / MathF.Sqrt(x * x + y * y)));
        }
        return best;
    }

    /// <summary>A link of its own for one car, that ends where another one does.</summary>
    static Link Of(TrafficCar c, ReadOnlySpan<Vector3> points, Link end, float speed)
    {
        var link = new Link(LinkKind.Lane, end.Road, speed, c.X, c.Y, points.ToArray()) { Leaves = end.Leaves, Rank = end.Rank, Vertical = end.Vertical, Network = end.Network, Number = end.Number };
        link.Next.AddRange(end.Next);
        return link;
    }

    /// <summary>Drives on by a link of its own in place of its route up to the link with this number.</summary>
    static void Take(TrafficCar c, Link link, int last, float s)
    {
        c.Route.RemoveRange(0, last + 1);
        c.Route.Insert(0, link);
        (c.At, c.S, c.Around) = (0, s, true);
    }

    /// <summary>Is there road below it and nothing solid or standing beside it, up to some meters of it?</summary>
    bool Free(TrafficCar c, Link link, float length, bool road, float room = .1f)
    {
        var origin = Car.Near(new((float)link.X, (float)link.Y));
        var world = Ground(origin);
        for (float s = 3; s < length && s < link.Length; s += .75f)
        {
            var p = link.At(s);
            var at = new Vector2((float)(link.X - origin.X) + p.X, (float)(link.Y - origin.Y) + p.Y);
            if (world != null && (world.PushOut(at, c.Kind.Half + .08f, p.Z + .3f) != Vector2.Zero || road && world.GroundAt(at, p.Z + .5f).Surface != Surface.Road)) return false;
            for (int j = 0; j < _shapeCount; j++)
            {
                ref readonly var o = ref _shapes[j];
                if (j == c.Number || !o.Here || MathF.Abs(o.Z - p.Z) > 2) continue;
                float dx = (float)(o.X - link.X) - p.X, dy = (float)(o.Y - link.Y) - p.Y;
                for (int e = 0; e < o.Circles; e++)
                {
                    var (x, y, r) = o.Circle(e);
                    float wide = c.Kind.Half + r + room;
                    if ((dx + x) * (dx + x) + (dy + y) * (dy + y) < wide * wide) return false;
                }
            }
        }
        return true;
    }

    // ------------------------------------------------------------ after a hit
    void WasHit(TrafficCar c)
    {
        Forget(c);
        (c.Doing, c.Around, c.HitAt, c.Speed, c.Why) = (Doing.Hit, false, _step, 0, "was hit");
        c.Route.Clear();
        c.Swings.Clear();
        (c.Blocked, c.Turned, c.SwingOn) = (false, false, 0);
        _shapes[c.Number].Corners = true;
    }

    /// <summary>Where it is now that it moves by itself.</summary>
    void Lie(TrafficCar c)
    {
        if (!_bodies.Moved(c.Body, false)) return;
        var origin = Car.Near(new((float)c.X, (float)c.Y));
        var (at, turn) = _bodies.Place(c.Body, origin);
        var ahead = Vector3.Transform(Vector3.UnitX, turn);
        (c.X, c.Y, c.Height) = ((double)origin.X + at.X, (double)origin.Y + at.Y, at.Z);
        (c.Heading, c.Pitch) = (MathF.Atan2(ahead.Y, ahead.X), -MathF.Asin(Math.Clamp(ahead.Z, -1, 1)));
        (c.WayX, c.WayY) = (MathF.Cos(c.Heading), MathF.Sin(c.Heading));
        var v = _bodies.Motion(c.Body).Velocity;
        ref var s = ref _shapes[c.Number];
        (s.X, s.Y, s.Z, s.WayX, s.WayY, s.Vx, s.Vy) = (c.X, c.Y, c.Height, c.WayX, c.WayY, v.X, v.Y);
    }

    static readonly float[] Ahead = [5, 8, 12, 17];       // m ahead

    /// <summary>Would the wind carry it off again somewhere on its way?</summary>
    bool Storms(TrafficCar c) => _bodies.Strain(c.Body, true) >= 1;

    /// <summary>Back to a lane, once it stands still.</summary>
    void GetBack(TrafficCar c)
    {
        if (_bodies.IsAwake(c.Body)) { c.HitAt = _step; return; }
        if (Storms(c)) { (c.HitAt, c.Stands, c.Why) = (_step, 0, "waits for the wind to drop"); return; }
        float still = c.Stands = (_step - c.HitAt) * Step;
        if (still < 1.5f) return;
        if (still > Hopeless && Unseen(c)) { TakeAway(c, $"after a bump: {c.Why}"); return; }
        if (c.Wrecked) { c.Why = "is a wreck"; return; }
        var (_, turn) = _bodies.Place(c.Body, default);
        if (Vector3.Transform(Vector3.UnitZ, turn).Z < .9f) { c.Why = "lies on its side"; return; }
        c.Why = "finds no way back to a lane from here";
        (Link Lane, Link Way)? best = null;
        float least = float.MaxValue;
        bool road = false;                                    // there is a way that stays on the road, though maybe not now
        Map.Near(c.X, c.Y, 1, _around);
        foreach (var net in _around)
            foreach (var l in net.Links)
            {
                if (l.Kind != LinkKind.Lane) continue;
                float ex = (float)(c.X - l.X) - l.At(0).X, ey = (float)(c.Y - l.Y) - l.At(0).Y;
                if (ex * ex + ey * ey > (l.Length + 20) * (l.Length + 20)) continue;
                var (s, far) = l.Closest(c.X, c.Y);
                if (far > 14 || MathF.Abs(l.At(s).Z - c.Height) > 2) continue;
                foreach (float ahead in Ahead)
                {
                    float join = s + ahead;
                    if (join > l.Length - .5f) break;
                    var way = l.Way(join);
                    float turned = MathF.Acos(Math.Clamp(way.X * c.WayX + way.Y * c.WayY, -1, 1)), cost = far + ahead + turned * 8;
                    if (cost >= least || !Curve(c.X, c.Y, c.Height, new(c.WayX, c.WayY), l, join)) continue;
                    // over a sidewalk only when there is no other way
                    float off = Off(_try, 3 + ahead + far);
                    if (off == 0) road = true;
                    else if (still < OverWalks || cost + off * 20 >= least) continue;
                    else cost += off * 20;
                    if (!Free(c, _try, 3 + ahead + far, false) || Comes(c, _try, 4)) { c.Why = "waits until its way back is free"; continue; }
                    (best, least) = ((l, Of(c, CollectionsMarshal.AsSpan(_points), l, 3.5f)), cost);
                    var there = l.At(join);
                    float left = ((float)(l.Y - c.Y) + there.Y) * c.WayX - ((float)(l.X - c.X) + there.X) * c.WayY;
                    if (MathF.Abs(left) > .5f) best.Value.Way.Aside = (Math.Sign(left), 3 + ahead + far, 0, 0);
                }
            }
        if (best is not { } b)
        {
            if (!road && still > 3 && TurnBack(c)) (c.Doing, c.Gas, c.Still, c.StillX, c.StillY) = (Doing.Driving, 0, _step, c.X, c.Y);
            return;
        }
        c.Route.Clear();
        c.Route.Add(b.Way);
        (c.At, c.S, c.Around) = (0, 3, true);
        if (!(c.GoalHub >= 0 && Extend(c, null)) && !NewTrip(c)) { c.Route.Clear(); c.Around = false; return; }
        (c.Doing, c.Gas, c.Still, c.StillX, c.StillY) = (Doing.Driving, 0, _step, c.X, c.Y);
    }

    /// <summary>How many m of a way aren't on a road. One that stands beside the road has to get there first, and that doesn't count.</summary>
    float Off(Link way, float length)
    {
        const float step = .75f;
        var origin = Car.Near(new((float)way.X, (float)way.Y));
        if (Ground(origin) is not { } world) return 0;
        bool been = false;
        float off = 0;
        for (float s = 3; s < length && s < way.Length; s += step)
        {
            var p = way.At(s);
            bool on = world.GroundAt(new((float)(way.X - origin.X) + p.X, (float)(way.Y - origin.Y) + p.Y), p.Z + .5f).Surface == Surface.Road;
            been |= on;
            if (been && !on) off += step;
        }
        return off;
    }

    /// <summary>Lays the line to try from where it stands into a lane. False when it would have to turn tighter than it can.</summary>
    bool Curve(double x, double y, float z, Vector2 a, Link lane, float join)
    {
        const float tightest = 3.2f;
        var world = Ground(x, y);
        var origin = Car.Near(new((float)x, (float)y));
        var end = lane.At(join);
        Vector2 b = lane.Way(join), q = new((float)(lane.X - x) + end.X, (float)(lane.Y - y) + end.Y);
        float pull = q.Length() * 1.1f;
        var points = _points;
        points.Clear();
        points.Add(new(a.X * -3, a.Y * -3, z));
        int n = Math.Max((int)(q.Length() / .4f), 6);
        Vector2 before = a * -.4f, at = default;
        for (int i = 0; i <= n; i++)
        {
            float t = (float)i / n, u = 1 - t;
            var p = a * (pull * t * u * u) + q * (t * t * (3 - 2 * t)) - b * (pull * t * t * u);
            if (i > 0)
            {
                Vector2 d = at - before, e = p - at;
                if (MathF.Abs(MathF.Atan2(d.X * e.Y - d.Y * e.X, Vector2.Dot(d, e))) > e.Length() / tightest * 1.05f + .02f) return false;
                (before, at) = (at, p);
            }
            float height = world?.GroundAt(new Vector2((float)(x - origin.X) + p.X, (float)(y - origin.Y) + p.Y), z + .5f).Height ?? z + (end.Z - z) * t;
            points.Add(new(p, height));
        }
        for (float s = join + 1; s < lane.Length; s++) if (lane.At(s) is var p) points.Add(new((float)(lane.X - x) + p.X, (float)(lane.Y - y) + p.Y, p.Z));
        if (lane.At(lane.Length) is var l) points.Add(new((float)(lane.X - x) + l.X, (float)(lane.Y - y) + l.Y, l.Z));
        _try.Lay(x, y, CollectionsMarshal.AsSpan(points), 3.5f);
        return true;
    }

    // ------------------------------------------------------------ things
    /// <summary>What lies around and isn't where it began: a crate that was pushed onto a road.</summary>
    void LookForThings()
    {
        _shapeCount = _cars.Length + 1;
        for (int i = 0; i < _first && _shapeCount < _shapes.Length; i++)
        {
            if (_bodies.Kind(i).Fixed || _bodies.Kind(i).Slight) continue;            // the lights of the crossing say when to wait for those
            var begins = _bodies.Begins(i);
            var (at, turn) = _bodies.Place(i, Car.Near(begins.Position));
            var from = begins.Position - Car.Near(begins.Position);
            if (MathF.Abs(at.X - from.X) + MathF.Abs(at.Y - from.Y) < .3f) continue;
            var o = Car.Near(begins.Position);
            _shapes[_shapeCount++] = Lies(i, (double)o.X + at.X, (double)o.Y + at.Y, at.Z, turn);
        }
        LookForPushed();
        _lying = _shapeCount;
    }

    /// <summary>The parked cars that were pushed away from their places, near the player, where the traffic is. The world doesn't have them any more.</summary>
    void LookForPushed()
    {
        for (int k = 0; k < _bodies.PushedCount; k++)
        {
            int i = _bodies.Pushed(k);
            if (_bodies.Kind(i).Guided) continue;                     // another player, see Share
            var o = Car.Near(_bodies.Begins(i).Position);
            var (at, turn) = _bodies.Place(i, o);
            double x = (double)o.X + at.X, y = (double)o.Y + at.Y;
            if (FromPlayer(x, y) > _set.GoAt + 100) continue;
            if (_shapeCount == _shapes.Length) Array.Resize(ref _shapes, _shapes.Length * 2);
            _shapes[_shapeCount++] = Lies(i, x, y, at.Z, turn);
        }
    }

    Shape Lies(int i, double x, double y, float z, Quaternion turn)
    {
        var ahead = Vector3.Transform(Vector3.UnitX, turn);
        var solid = _bodies.Kind(i).Solid;
        float length = MathF.Max(MathF.Sqrt(ahead.X * ahead.X + ahead.Y * ahead.Y), .01f);
        var v = _bodies.Motion(i).Velocity;
        return new() { X = x, Y = y, Z = z, WayX = ahead.X / length, WayY = ahead.Y / length, Radius = solid.Wide, Reach = Math.Max(solid.Long - solid.Wide, 0), Vx = v.X, Vy = v.Y, Here = true, Corners = true };
    }

    /// <summary>Does something lie in this parking space?</summary>
    bool Filled(Space s)
    {
        if (_shapeCount == _cars.Length + 1) return false;
        var p = s.In.At(s.In.Length);
        for (int j = _cars.Length + 1; j < _shapeCount; j++)
            if (Math.Abs(_shapes[j].X - s.In.X - p.X) < 3 && Math.Abs(_shapes[j].Y - s.In.Y - p.Y) < 3 && MathF.Abs(_shapes[j].Z - p.Z) < 2) return true;
        return false;
    }
}
