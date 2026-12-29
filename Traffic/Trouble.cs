using System.Numerics;
using CarPhysics;

namespace Traffic;

public sealed partial class Cars
{
    const float Hopeless = 75, Hidden = 400;              // seconds until a car that nothing helps is taken away, and m from the player where nobody sees it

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
            if (tries > 1 && Map.From(goal).Count() is var n && n > 0) goal = Map.From(goal).ElementAt(_luck.Below(n)).To;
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
        if (still > Hopeless && !c.Keep && FromPlayer(c.X, c.Y) > Hidden) TakeAway(c, c.Why);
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
        c.No = "end near";
        if (n < 30) return false;
        c.No = "";
        Span<Vector3> way = stackalloc Vector3[n + 1];
        for (int k = 0; k <= n; k++) way[k] = Point(c, k * step, c.X, c.Y);
        for (int pass = 0; pass < 3; pass++)
            for (int j = 0; j < _shapeCount; j++)
            {
                ref readonly var o = ref _shapes[j];
                if (j == c.Number || !o.Here || o.Speed > .5f || j < _cars.Length && _cars[j].Doing == Doing.Parked) continue;
                for (int e = -1; e <= 1; e++)
                {
                    var p = new Vector3((float)(o.X - c.X) + o.WayX * o.Reach * e, (float)(o.Y - c.Y) + o.WayY * o.Reach * e, o.Z);
                    var (s, off) = Beside(way, p, step);
                    if (s <= 0 || MathF.Abs(off) > c.Kind.Half + o.Radius + .1f && !(s > from - 3 && s < to + 6 && MathF.Abs(off) < 2.5f)) continue;
                    if (pass > 0 && s > to + 9) continue;
                    if (pass == 0 && j != Index(c.Blocker)) continue;
                    (from, to) = (Math.Min(from, s - o.Radius), Math.Max(to, s + o.Radius));
                    (left, right) = (Math.Max(left, off + o.Radius), Math.Min(right, off - o.Radius));
                }
            }
        if (from > to) { c.No = "nothing there"; return false; }
        foreach (int side in new[] { -1, 1 })                                    // past its right side first, over the middle of the road
        {
            float aside = side < 0 ? right - c.Kind.Half - room : left + c.Kind.Half + room;
            if (side < 0 ? aside > 0 : aside < 0) aside = 0;
            if (MathF.Abs(aside) > 4.5f) { c.No += $" {side}: aside {aside:0.0}"; continue; }
            float outBy = Math.Max(from - c.Kind.Nose + 1.2f, 3.5f), backAt = to - c.Kind.Tail + .5f, end = backAt + 3 + MathF.Abs(aside) * 2;
            if (end > most) { c.No += $" {side}: end {end:0} most {most:0}"; continue; }
            // ---- the link in which that ends: the new one goes on to its end
            int last = c.At;
            float past = c.Route[last].Length - c.S;
            while (past < end && last + 1 < c.Route.Count) past += c.Route[++last].Length;
            if (c.Route[last].Kind is LinkKind.In or LinkKind.Shift) { c.No += " in/shift"; continue; }
            bool may = true;
            // over a crossing when it is free
            for (int i = c.At; i <= last; i++)
                if (c.Route[i] is { Kind: LinkKind.Turn } t && !t.Crossing!.Plain && !c.Held.Contains(t))
                    may &= (!t.Crossing.Lights || t.Crossing.Green(Seconds, t.Vertical) || t.Crossing.Late(Seconds, t.Vertical)) && !t.Crossing.Holders.Exists(h => h.Car != c && t.Crossing.Meet(h.Turn, t));
            if (!may) { c.No += $" turn not held {side} end {end:0} from {from:0} to {to:0} aside {aside:0.0} " + string.Join("/", c.Route.Skip(c.At).Take(last - c.At + 1).Where(l => l.Kind == LinkKind.Turn && !l.Crossing!.Plain).Select(t => $"{t.Road} {t.Side} light {t.Crossing!.Lights} {t.Crossing.Green(Seconds, t.Vertical)} by {string.Join("+", t.Crossing.Holders.Where(h => h.Car != c && t.Crossing.Meet(h.Turn, t)).Select(h => $"{h.Car.Number} {h.Car.Why} {h.Car.X:0},{h.Car.Y:0}"))}")); continue; }
            var points = new List<Vector3>();
            for (float s = -back; s < past; s += step)
            {
                Vector3 p = Point(c, s, c.X, c.Y), q = Point(c, s + .2f, c.X, c.Y);
                var d = Vector2.Normalize(new(q.X - p.X, q.Y - p.Y));
                float share = s < 0 ? 0 : s < outBy ? Smooth(s / outBy) : s < backAt ? 1 : 1 - Smooth((s - backAt) / (end - backAt));
                points.Add(p + new Vector3(-d.Y, d.X, 0) * (aside * share));
            }
            points.Add(Point(c, past, c.X, c.Y));
            var link = Of(c, points, c.Route[last], 4);
            if (!Free(c, link, back + end, true)) { c.No += $" {side}: not free {_free}"; continue; }
            if (Comes(c, link, link.Length / 3 + 3)) { c.No += $" {side}: comes"; continue; }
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
    static Link Of(TrafficCar c, List<Vector3> points, Link end, float speed)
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

    string _free = "";
    /// <summary>Is there road below it and nothing solid or standing beside it, up to some meters of it?</summary>
    bool Free(TrafficCar c, Link link, float length, bool road)
    {
        var origin = Car.Near(new((float)link.X, (float)link.Y));
        var world = World?.From(origin);
        for (float s = 3; s < length && s < link.Length; s += .75f)
        {
            var p = link.At(s);
            var at = new Vector2((float)(link.X - origin.X) + p.X, (float)(link.Y - origin.Y) + p.Y);
            if (world != null && (world.PushOut(at, c.Kind.Half + .08f, p.Z + .3f) != Vector2.Zero || road && world.GroundAt(at, p.Z + .5f).Surface != Surface.Road)) { _free = $"world at {s:0} {world.GroundAt(at, p.Z + .5f).Surface} {world.PushOut(at, c.Kind.Half + .08f, p.Z + .3f)}"; return false; }
            for (int j = 0; j < _shapeCount; j++)
            {
                ref readonly var o = ref _shapes[j];
                if (j == c.Number || !o.Here || MathF.Abs(o.Z - p.Z) > 2) continue;
                float dx = (float)(o.X - link.X) - p.X, dy = (float)(o.Y - link.Y) - p.Y, wide = c.Kind.Half + o.Radius + .1f;
                for (int e = -1; e <= 1; e++)
                    if ((dx + o.WayX * o.Reach * e) * (dx + o.WayX * o.Reach * e) + (dy + o.WayY * o.Reach * e) * (dy + o.WayY * o.Reach * e) < wide * wide) { _free = $"{j} {(j < _cars.Length ? _cars[j].Doing.ToString() + _cars[j].Speed : "")} at {s:0}"; return false; }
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

    /// <summary>Back to a lane, once it stands still.</summary>
    void GetBack(TrafficCar c)
    {
        if (_bodies.IsAwake(c.Body)) { c.HitAt = _step; return; }
        float still = c.Stands = (_step - c.HitAt) * Step;
        if (still < 1.5f) return;
        if (still > Hopeless && !c.Keep && FromPlayer(c.X, c.Y) > Hidden) { TakeAway(c, $"after a bump: {c.Why}"); return; }
        var (_, turn) = _bodies.Place(c.Body, default);
        if (Vector3.Transform(Vector3.UnitZ, turn).Z < .9f) { c.Why = "lies on its side"; return; }
        c.Why = "finds no way back to a lane from here";
        (Link Lane, Link Way)? best = null;
        float least = float.MaxValue;
        foreach (var net in Map.Near(c.X, c.Y, 1))
            foreach (var l in net.Links)
            {
                if (l.Kind != LinkKind.Lane) continue;
                float ex = (float)(c.X - l.X) - l.At(0).X, ey = (float)(c.Y - l.Y) - l.At(0).Y;
                if (ex * ex + ey * ey > (l.Length + 20) * (l.Length + 20)) continue;
                var (s, far) = l.Closest(c.X, c.Y);
                if (far > 14 || MathF.Abs(l.At(s).Z - c.Height) > 2) continue;
                foreach (float ahead in new[] { 5f, 8, 12, 17 })
                {
                    float join = s + ahead;
                    if (join > l.Length - .5f) break;
                    var way = l.Way(join);
                    float turned = MathF.Acos(Math.Clamp(way.X * c.WayX + way.Y * c.WayY, -1, 1)), cost = far + ahead + turned * 8;
                    if (cost >= least || Curve(c, l, join) is not { } link) continue;
                    if (!Free(c, link, 3 + ahead + far, false) || Comes(c, link, 4)) { c.Why = "waits until its way back is free"; continue; }
                    (best, least) = ((l, link), cost);
                }
            }
        if (best is not { } b) return;
        c.Route.Clear();
        c.Route.Add(b.Way);
        (c.At, c.S, c.Around) = (0, 3, true);
        if (!(c.GoalHub >= 0 && Extend(c, null)) && !NewTrip(c)) { c.Route.Clear(); c.Around = false; return; }
        (c.Doing, c.Gas, c.Still, c.StillX, c.StillY) = (Doing.Driving, 0, _step, c.X, c.Y);
    }

    /// <summary>From where it stands into a lane, or null when it would have to turn tighter than it can.</summary>
    Link? Curve(TrafficCar c, Link lane, float join)
    {
        const float tightest = 3.2f;
        var world = World?.From(Car.Near(new((float)c.X, (float)c.Y)));
        var origin = Car.Near(new((float)c.X, (float)c.Y));
        var end = lane.At(join);
        Vector2 a = new(c.WayX, c.WayY), b = lane.Way(join), q = new((float)(lane.X - c.X) + end.X, (float)(lane.Y - c.Y) + end.Y);
        float pull = q.Length() * 1.1f, z = c.Height;
        var points = new List<Vector3> { new(a.X * -3, a.Y * -3, z) };
        int n = Math.Max((int)(q.Length() / .4f), 6);
        Vector2 before = a * -.4f, at = default;
        for (int i = 0; i <= n; i++)
        {
            float t = (float)i / n, u = 1 - t;
            var p = a * (pull * t * u * u) + q * (t * t * (3 - 2 * t)) - b * (pull * t * t * u);
            if (i > 0)
            {
                Vector2 d = at - before, e = p - at;
                if (MathF.Abs(MathF.Atan2(d.X * e.Y - d.Y * e.X, Vector2.Dot(d, e))) > e.Length() / tightest * 1.05f + .02f) return null;
                (before, at) = (at, p);
            }
            float height = world?.GroundAt(new Vector2((float)(c.X - origin.X) + p.X, (float)(c.Y - origin.Y) + p.Y), z + .5f).Height ?? z + (end.Z - z) * t;
            points.Add(new(p, height));
        }
        for (float s = join + 1; s < lane.Length; s++) if (lane.At(s) is var p) points.Add(new((float)(lane.X - c.X) + p.X, (float)(lane.Y - c.Y) + p.Y, p.Z));
        if (lane.At(lane.Length) is var l) points.Add(new((float)(lane.X - c.X) + l.X, (float)(lane.Y - c.Y) + l.Y, l.Z));
        return Of(c, points, lane, 3.5f);
    }

    // ------------------------------------------------------------ things
    /// <summary>What lies around and isn't where it began: a crate that was pushed onto a road.</summary>
    void LookForThings()
    {
        _shapeCount = _cars.Length + 1;
        for (int i = 0; i < _first && _shapeCount < _shapes.Length; i++)
        {
            var begins = _bodies.Begins(i);
            var (at, turn) = _bodies.Place(i, Car.Near(begins.Position));
            var from = begins.Position - Car.Near(begins.Position);
            if (MathF.Abs(at.X - from.X) + MathF.Abs(at.Y - from.Y) < .3f) continue;
            var ahead = Vector3.Transform(Vector3.UnitX, turn);
            var solid = _bodies.Kind(i).Solid;
            var o = Car.Near(begins.Position);
            float length = MathF.Max(MathF.Sqrt(ahead.X * ahead.X + ahead.Y * ahead.Y), .01f);
            var v = _bodies.Motion(i).Velocity;
            _shapes[_shapeCount++] = new() { X = (double)o.X + at.X, Y = (double)o.Y + at.Y, Z = at.Z, WayX = ahead.X / length, WayY = ahead.Y / length, Radius = solid.Wide, Reach = Math.Max(solid.Long - solid.Wide, 0), Vx = v.X, Vy = v.Y, Here = true };
        }
    }
}
