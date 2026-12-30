using System.Numerics;
using System.Runtime.InteropServices;
using CarPhysics;

namespace Traffic;

/// <summary>Turning around in a street that is blocked, forward and back as often as it takes, and the streets that others stay out of meanwhile.</summary>
public sealed partial class Cars
{
    const float Gives = 12, BehindYou = 30;             // seconds that it waits in a blocked street before it turns around, and behind the player, who may only be at a light
    const float ShutFor = 90;                             // seconds that others stay out of a street after somebody last stood in it and couldn't pass

    readonly List<(Link Link, long Until)> _shut = new(32);
    readonly List<Swing> _swings = new(400);

    /// <summary>The street in which something lies that this car can't get around.</summary>
    void Shut(TrafficCar c)
    {
        int i = c.At;
        for (float s = c.S + c.Kind.Nose + c.Gap; s > c.Route[i].Length && i + 1 < c.Route.Count; i++) s -= c.Route[i].Length;
        var link = c.Route[i];
        if (link.Network.Hub < 0 || c.Around && i == c.At) return;
        long until = _step + (long)(ShutFor / Step);
        for (int k = 0; k < _shut.Count; k++) if (_shut[k].Link == link) { _shut[k] = (link, until); return; }
        link.Shut = true;
        _shut.Add((link, until));
    }

    /// <summary>Opens those again at which nobody has stood for a while, or all.</summary>
    void Open(bool all)
    {
        for (int k = _shut.Count - 1; k >= 0; k--)
            if (all || _shut[k].Until < _step) { _shut[k].Link.Shut = false; _shut.RemoveAt(k); }
    }

    static bool ShutAhead(TrafficCar c)
    {
        for (int i = c.At + 1; i < c.Route.Count; i++) if (c.Route[i].Shut) return true;
        return false;
    }

    /// <summary>Another way for one that is on its way into a blocked street: around it, or to another place when its own is in there.</summary>
    void Avoid(TrafficCar c)
    {
        if (_searches > 0 || c.Around || !ShutAhead(c) || !Turn(c, c.GoalHub, c.Goal, null) || !ShutAhead(c)) return;
        for (int i = c.At + 1; i < c.Route.Count; i++) if (c.Route[i].Shut) { NewWay(c, c.Route[i]); return; }
    }

    // ------------------------------------------------------------ the turn itself
    /// <summary>Would it touch anything there, or leave the road? x, y: from where the world counts. Only cars and things when it is on its way already.</summary>
    bool Hits(TrafficCar c, in Swing p, IWorld? world, Vector2 origin, float room)
    {
        var (sin, cos) = MathF.SinCos(p.Heading);
        var at = new Vector2((float)(p.X - origin.X), (float)(p.Y - origin.Y));
        float reach = c.Kind.Length / 2 - c.Kind.Half, middle = (c.Kind.Nose + c.Kind.Tail) / 2;
        for (int e = -1; e <= 1; e++)
        {
            float d = middle + reach * e;
            Vector2 q = at + new Vector2(cos, sin) * d;
            if (world != null && world.PushOut(q, c.Kind.Half + .08f, p.Z + .3f) != Vector2.Zero) return true;
            for (int j = 0; j < _shapeCount; j++)
            {
                ref readonly var o = ref _shapes[j];
                if (j == c.Number || !o.Here || MathF.Abs(o.Z - p.Z) > 2) continue;
                float dx = (float)(o.X - origin.X) - q.X, dy = (float)(o.Y - origin.Y) - q.Y;
                if (MathF.Abs(dx) > 6 || MathF.Abs(dy) > 6) continue;
                for (int i = 0; i < o.Circles; i++)
                {
                    var (x, y, r) = o.Circle(i);
                    float wide = c.Kind.Half + r + room;
                    if ((dx + x) * (dx + x) + (dy + y) * (dy + y) < wide * wide) return true;
                }
            }
        }
        if (world == null) return false;
        for (int k = 0; k < 4; k++)
        {
            float a = k < 2 ? c.Kind.Nose : c.Kind.Tail, b = (k & 1) == 0 ? c.Kind.Half : -c.Kind.Half;
            var g = world.GroundAt(at + new Vector2(cos * a - sin * b, sin * a + cos * b), p.Z + .5f);
            if (g.Surface != Surface.Road || MathF.Abs(g.Height - p.Z) > .6f) return true;
        }
        return false;
    }

    /// <summary>Plans a turn into the lane that leads back, and a new way from there. False when there is no room for one, or somebody comes.</summary>
    bool TurnAround(TrafficCar c)
    {
        var here = c.Route[c.At];
        if (_searches > 0 || here.Network.Hub < 0 || here.Kind is not (LinkKind.Lane or LinkKind.Turn)) return false;
        // one after the other
        foreach (var o in _cars) if (o.Swings.Count > 0 && Math.Abs(o.X - c.X) + Math.Abs(o.Y - c.Y) < 25) return false;
        if (here.Kind == LinkKind.Turn) return Out(c, here);
        Link? back = null;
        float least = 6;
        foreach (var l in here.Network.Links)
        {
            if (l.Kind != LinkKind.Lane) continue;
            var from = l.At(0);
            if (Math.Abs(l.X + from.X - c.X) + Math.Abs(l.Y + from.Y - c.Y) > l.Length * 1.5f + 10) continue;
            var (s, far) = l.Closest(c.X, c.Y);
            var way = l.Way(s);
            if (far < least && way.X * c.WayX + way.Y * c.WayY < -.8f && MathF.Abs(l.At(s).Z - c.Height) < 1) (least, back) = (far, l);
        }
        if (back == null) return false;
        _searches++;
        return Plan(c, back, -1, false, 1.2f);
    }

    /// <summary>The same where its road ends, into this lane. It has to, so it doesn't leave the search to others.</summary>
    bool TurnAround(TrafficCar c, Link back)
    {
        if ((_step / ThinksEvery + c.Number) % 4 != 0) return false;
        foreach (var o in _cars) if (o.Swings.Count > 0 && Math.Abs(o.X - c.X) + Math.Abs(o.Y - c.Y) < 25) return false;
        _searches++;
        return Plan(c, back, -1, false, 1.2f);
    }

    /// <summary>From where it lies on the road after a hit into a lane that it can't get into in one go.</summary>
    bool TurnBack(TrafficCar c)
    {
        if (_searches > 0) return false;
        foreach (var o in _cars) if (o.Swings.Count > 0 && Math.Abs(o.X - c.X) + Math.Abs(o.Y - c.Y) < 25) return false;
        _searches++;
        foreach (var net in _around)
            foreach (var l in net.Links)
            {
                if (l.Kind != LinkKind.Lane) continue;
                var from = l.At(0);
                if (Math.Abs(l.X + from.X - c.X) + Math.Abs(l.Y + from.Y - c.Y) > l.Length * 1.5f + 10) continue;
                var (s, far) = l.Closest(c.X, c.Y);
                if (far > 6 || MathF.Abs(l.At(s).Z - c.Height) > 1) continue;
                // the shorter way around first
                var way = l.Way(s);
                int side = c.WayX * way.Y - c.WayY * way.X > 0 ? 1 : -1;
                if (Plan(c, l, side, false, 0) || Plan(c, l, side, true, 0) || Plan(c, l, -side, false, 0) || Plan(c, l, -side, true, 0)) return true;
            }
        return false;
    }

    /// <summary>A turn into this lane, to the left (1) or the right (-1), that begins forward or backward. least: how far it has to turn at least.</summary>
    bool Plan(TrafficCar c, Link lane, int side, bool back, float least)
    {
        const float step = .15f, tight = 3.3f, longest = 7;
        const int legs = 7;
        var origin = Car.Near(new((float)c.X, (float)c.Y));
        var world = World?.From(origin);
        _swings.Clear();
        var p = new Swing(c.X, c.Y, c.Height, c.Heading, 0, false);
        float bend = c.Kind.Wheelbase / tight, steer = MathF.Atan(bend);
        for (int leg = 0; leg < legs; leg++)
        {
            bool backward = (leg & 1) == 1 != back;
            float gone = 0;
            for (; gone < longest; gone += step)
            {
                float turned = (p.Heading - c.Heading) * side;
                if (turned >= least && _swings.Count % 3 == 0 && _swings.Count > 0 && (!backward || back && leg == 0) && CanJoin(c, p, lane)) return Begin(c, lane, side);
                if (backward && gone > 3.5f || turned > MathF.PI) break;
                // the rear axle goes straight along the car, and the front one swings it around
                float way = backward ? -step : step, heading = p.Heading + side * step / tight, rear = c.Kind.Rear;
                float middle = (p.Heading + heading) / 2;
                double x = p.X + rear * MathF.Cos(p.Heading) + way * MathF.Cos(middle) - rear * MathF.Cos(heading), y = p.Y + rear * MathF.Sin(p.Heading) + way * MathF.Sin(middle) - rear * MathF.Sin(heading);
                var next = new Swing(x, y, world?.GroundAt(new((float)(x - origin.X), (float)(y - origin.Y)), p.Z + .5f).Height ?? p.Z, heading, backward ? -side * steer : side * steer, backward);
                if (Hits(c, next, world, origin, .3f)) break;
                _swings.Add(p = next);
            }
            if (gone < .4f) return false;
        }
        return false;
    }

    /// <summary>One that stands in a crossing with its street blocked goes back a little and takes another street.</summary>
    bool Out(TrafficCar c, Link turn)
    {
        const float step = .15f, most = 6;
        if (turn.From == null) return false;
        _searches++;
        var origin = Car.Near(new((float)c.X, (float)c.Y));
        var world = World?.From(origin);
        _swings.Clear();
        var p = new Swing(c.X, c.Y, c.Height, c.Heading, 0, true);
        for (float gone = 0; gone < most; gone += step)
        {
            if (_swings.Count % 4 == 3)
                foreach (var other in turn.From.Next)
                    if (other != turn && other.Kind == LinkKind.Turn && other.Next.Count > 0 && other.Next[0] is { Kind: LinkKind.Lane, Shut: false } lane && CanJoin(c, p, lane)) return Begin(c, lane, other.Side);
            double x = p.X - step * c.WayX, y = p.Y - step * c.WayY;
            var next = new Swing(x, y, world?.GroundAt(new((float)(x - origin.X), (float)(y - origin.Y)), p.Z + .5f).Height ?? p.Z, c.Heading, 0, true);
            if (Hits(c, next, world, origin, .3f)) return false;
            _swings.Add(p = next);
        }
        return false;
    }

    float _joined;                                        // m of the way that CanJoin found last until it is in the lane
    /// <summary>Can it drive from this pose into a lane now?</summary>
    bool CanJoin(TrafficCar c, in Swing p, Link lane)
    {
        var (s, far) = lane.Closest(p.X, p.Y);
        Vector2 way = new(MathF.Cos(p.Heading), MathF.Sin(p.Heading));
        foreach (float ahead in Ahead)
        {
            if (s + ahead > lane.Length - .5f) return false;
            if (Curve(p.X, p.Y, p.Z, way, lane, s + ahead) && Free(c, _try, _joined = 3 + ahead + far, true, .3f)) return !Comes(c, _try, 7);
        }
        return false;
    }

    /// <summary>side: to which it turns, 1 for the left.</summary>
    bool Begin(TrafficCar c, Link lane, int side)
    {
        var last = _swings[^1];
        var link = new Link(LinkKind.Lane, lane.Road, 3.5f, last.X, last.Y, CollectionsMarshal.AsSpan(_points)) { Leaves = lane.Leaves, Rank = lane.Rank, Vertical = lane.Vertical, Network = lane.Network, Number = lane.Number, Aside = (side, _joined, 0, 0) };
        link.Next.AddRange(lane.Next);
        _rest.Clear();
        _rest.AddRange(c.Route);
        var (at, s, goal, hub, around) = (c.At, c.S, c.Goal, c.GoalHub, c.Around);
        // at the end of a road its way goes on in this lane already
        bool goesOn = at + 2 < _rest.Count && _rest[at + 1].Around && _rest[at + 2] == lane;
        c.Route.Clear();
        c.Route.Add(link);
        (c.At, c.S, c.Around) = (0, 3, true);
        if (goesOn) c.Route.AddRange(_rest.Skip(at + 3));
        else if (hub >= 0 && Extend(c, null) && !ShutAhead(c) || Anew()) { }
        else
        {
            c.Route.Clear();
            c.Route.AddRange(_rest);
            (c.At, c.S, c.Around) = (at, s, around);
            return false;
        }
        Forget(c);
        c.Swings.Clear();
        c.Swings.Add(new(c.X, c.Y, c.Height, c.Heading, 0, false));
        c.Swings.AddRange(_swings);
        (c.SwingAt, c.Speed, c.Pause, c.Blocked, c.Why) = (0, 0, _step + (long)(.5f / Step), false, "turns around");
        _shapes[c.Number].Corners = c.Turned = true;
        return true;

        bool Anew()
        {
            c.Route.RemoveRange(1, c.Route.Count - 1);
            // a parking space in the blocked street is of no use, but stays its own until it has another one
            return NewTrip(c) || Kept();
        }
        bool Kept() { if (c.Goal != null) _taken.Remove(c.Goal); (c.GoalHub, c.Goal) = (hub, goal); if (goal != null) _taken.Add(goal); return false; }
    }

    /// <summary>One step of a turn: no faster than a walk, with a stop wherever it changes direction, and never into anybody.</summary>
    void Swings(TrafficCar c)
    {
        const float length = .15f, fastest = 1.5f, gas = 1.2f;
        c.Took += Step;
        var next = c.Swings[c.SwingAt + 1];
        c.Steer += Math.Clamp(next.Steer - c.Steer, -1.6f * Step, 1.6f * Step);
        int end = c.SwingAt + 1;
        while (end + 1 < c.Swings.Count && c.Swings[end + 1].Back == next.Back && end < c.SwingAt + 12) end++;
        float to = (end - c.SwingAt) * length - c.SwingOn;
        if ((_step + c.Number) % ThinksEvery == 0)
        {
            var origin = Car.Near(new((float)c.X, (float)c.Y));
            c.SwingFree = true;
            for (int i = c.SwingAt + 1; i <= Math.Min(end, c.SwingAt + 6) && c.SwingFree; i++) c.SwingFree = !Hits(c, c.Swings[i], null, origin, .12f);
            if (Math.Abs(c.X - c.StillX) + Math.Abs(c.Y - c.StillY) > 1) (c.Still, c.StillX, c.StillY) = (_step, c.X, c.Y);
            c.Stands = (_step - c.Still) * Step;
            c.Why = c.SwingFree ? "turns around" : "waits for room to turn around";
            if (c.Stands > Hopeless && Unseen(c)) { TakeAway(c, c.Why); return; }
        }
        bool last = end == c.Swings.Count - 1, may = c.SwingFree && _step >= c.Pause && MathF.Abs(next.Steer - c.Steer) < .15f;
        float most = !may ? 0 : last ? fastest : Math.Min(fastest, MathF.Sqrt(2 * gas * to) + .08f);
        c.Speed = c.Speed > most ? Math.Max(most, c.Speed - 4 * Step) : Math.Min(most, c.Speed + gas * Step);
        c.SwingOn += c.Speed * Step;
        c.Rolled += (next.Back ? -1 : 1) * c.Speed * Step;
        if (c.SwingOn >= length)
        {
            c.SwingOn -= length;
            c.SwingAt++;
            if (c.SwingAt + 1 >= c.Swings.Count)
            {
                c.Swings.Clear();
                (c.SwingOn, c.Gas, c.Still, c.StillX, c.StillY) = (0, 0, _step, c.X, c.Y);
                return;                                             // its route begins here
            }
            if (c.Swings[c.SwingAt + 1].Back != next.Back) (c.Speed, c.SwingOn, c.Pause) = (0, 0, _step + (long)(.3f / Step));
        }
        var (a, b) = (c.Swings[c.SwingAt], c.Swings[c.SwingAt + 1]);
        float share = c.SwingOn / length, sign = b.Back ? -c.Speed : c.Speed;
        (c.X, c.Y, c.Height, c.Heading) = (a.X + (b.X - a.X) * share, a.Y + (b.Y - a.Y) * share, a.Z + (b.Z - a.Z) * share, MathF.IEEERemainder(a.Heading + (b.Heading - a.Heading) * share, MathF.Tau));
        (c.WayX, c.WayY) = (MathF.Cos(c.Heading), MathF.Sin(c.Heading));
        if (World?.From(Car.Near(new((float)c.X, (float)c.Y))) is { } world)
        {
            var o = Car.Near(new((float)c.X, (float)c.Y));
            Vector2 at = new((float)(c.X - o.X), (float)(c.Y - o.Y)), way = new(c.WayX, c.WayY);
            c.Pitch = -MathF.Atan2(world.GroundAt(at + way * c.Kind.Front, c.Height + .5f).Height - world.GroundAt(at + way * c.Kind.Rear, c.Height + .5f).Height, c.Kind.Wheelbase);
        }
        ref var s = ref _shapes[c.Number];
        float middle = (c.Kind.Nose + c.Kind.Tail) / 2;
        (s.X, s.Y, s.Z, s.WayX, s.WayY, s.Vx, s.Vy, s.Corners) = (c.X + c.WayX * middle, c.Y + c.WayY * middle, c.Height, c.WayX, c.WayY, c.WayX * sign, c.WayY * sign, true);
        Place(c, sign);
    }
}
