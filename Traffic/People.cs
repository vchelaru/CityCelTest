using System.Numerics;
using CarPhysics;

namespace Traffic;

/// <summary>A car, as people see it: its middle, how far it reaches ahead, back and to the sides, and the way it moves.</summary>
public readonly record struct Danger(double X, double Y, float Z, float Heading, float Nose, float Tail, float Half, Vector2 Velocity, bool InLane = false)
{
    /// <summary>m from its wheels to above its roof.</summary>
    public const float Top = 1.8f;
    public static Danger Of(in Player p) => new(p.X, p.Y, p.Height, p.Heading, p.Length / 2, -p.Length / 2, p.Width / 2, p.Velocity);

    /// <summary>Is this place under it, or closer to it than this?</summary>
    public bool Covers(double x, double y, float z, float room) => z < Z + Top && z > Z - 1.6f && In(x, y) is var p && p.X < Nose + room && p.X > Tail - room && MathF.Abs(p.Y) < Half + room;
    /// <summary>A place as the driver has it: ahead, and to the left.</summary>
    public Vector2 In(double x, double y)
    {
        var (sin, cos) = MathF.SinCos(Heading);
        float dx = (float)(x - X), dy = (float)(y - Y);
        return new(dx * cos + dy * sin, dy * cos - dx * sin);
    }
    public (double X, double Y) Out(Vector2 p)
    {
        var (sin, cos) = MathF.SinCos(Heading);
        return (X + p.X * cos - p.Y * sin, Y + p.X * sin + p.Y * cos);
    }
}

/// <summary>
/// The people on the sidewalks of the hubs around the player: always the same ones, as with Cars. They walk, wait at the roads that they
/// cross, and stand in pairs. No car ever touches them: they leap out of its way, and when there is no time or no room left, over it.
/// Nothing that drives knows about them, so a recorded drive is the same without them. No graphics.
/// </summary>
public sealed class People
{
    const float Dt = (float)Car.Step, Room = .25f;                   // m that stay between them and a car
    const double Early = 900;                                       // m from a hub: its sidewalks are made from here on
    readonly RoadMap _map;
    readonly PeopleSettings _set;
    readonly Person[] _all;
    readonly Task<Walkways>?[] _hubs;
    readonly List<Network> _near = new();
    readonly List<Walkways> _walks = new();
    readonly List<Danger> _cars = new();
    readonly IReadOnlyList<TrafficCar> _traffic;
    double _nearX = double.MaxValue, _nearY;
    Player _player;
    Luck _luck;
    long _step;
    IWorld? _seen, _view;
    Vector2 _seenFrom;

    /// <summary>The world, counted from 0,0. Without one the ground is level and nothing is in the way.</summary>
    public IWorld? World;
    public IReadOnlyList<Person> All => _all;

    public People(RoadMap map, PeopleSettings set, IReadOnlyList<TrafficCar> traffic)
    {
        (_map, _set, _traffic, _hubs, _luck) = (map, set, traffic, new Task<Walkways>?[map.Hubs], new((ulong)set.Seed));
        _all = Enumerable.Range(0, (int)set.People).Select(i => new Person(i, PersonKind.All[i % PersonKind.All.Length])).ToArray();
    }

    Walkways Of(int hub) => CityGen.Beside.Wait(Begin(hub));
    Task<Walkways> Begin(int hub) => _hubs[hub] ??= CityGen.Beside.Do(Walkways.Steps(_map.Plan(hub), _map.Layout(hub), _map.Hub(hub)));

    /// <summary>After every step of the car that somebody drives, and of the traffic. seconds: of the traffic, for its lights. others: cars that are pushed around.</summary>
    public void Move(in Player player, double seconds, ReadOnlySpan<Danger> others = default)
    {
        _step++;
        bool jumped = _step == 1 || Math.Abs(player.X - _player.X) + Math.Abs(player.Y - _player.Y) > 100;
        _player = player;
        if (Math.Abs(player.X - _nearX) + Math.Abs(player.Y - _nearY) > 50) Look();
        _cars.Clear();
        _cars.Add(Danger.Of(player));
        foreach (var o in others) _cars.Add(o);
        foreach (var c in _traffic)
            if (c.Doing != Doing.Away && FromPlayer(c.X, c.Y) < _set.GoAt)
                _cars.Add(new(c.X, c.Y, c.Height, c.Heading, c.Kind.Nose, c.Kind.Tail, c.Kind.Half, c.Speed * new Vector2(MathF.Cos(c.Heading), MathF.Sin(c.Heading)), c.Doing is Doing.Driving or Doing.Parked));
        if (jumped)
        {
            foreach (var p in _all) Leave(p);
            foreach (var p in _all) if (p.Does == Does.Away) Appear(p, 6, _set.GoAt, 30);
        }
        long tick = _step * PersonKind.PerSecond / (long)Math.Round(1 / Car.Step);
        foreach (var p in _all)
        {
            if ((_step + p.Number) % 12 == 0) Think(p, seconds);
            if (p.Does == Does.Away) continue;
            if (p.Does == Does.Walks) Walk(p);
            else if (p.Does == Does.Leaps) Fly(p);
            if ((_step + p.Number) % 4 == 0)
            {
                p.Ground = GroundAt(p.X, p.Y, p.Ground + .7f);
                if (p.Does == Does.Walks) Around(p);
                if (p.Does != Does.Leaps) Watch(p);
            }
            if (p.Does != Does.Leaps) p.Z += Math.Clamp(p.Ground - p.Z, -4 * Dt, 2 * Dt);
            KeepClear(p);
            Show(p, tick);
        }
    }

    double FromPlayer(double x, double y) => Math.Sqrt((x - _player.X) * (x - _player.X) + (y - _player.Y) * (y - _player.Y));

    void Look()
    {
        (_nearX, _nearY) = (_player.X, _player.Y);
        _map.Near(_player.X, _player.Y, Early, _near);
        foreach (var n in _near) if (n.Hub >= 0) Begin(n.Hub);
        _map.Near(_player.X, _player.Y, _set.GoAt, _near);
        _walks.Clear();
        foreach (var n in _near) if (n.Hub >= 0 && Of(n.Hub) is { Meters: > 0 } w) _walks.Add(w);
    }

    // ------------------------------------------------------------ coming and going
    static void Leave(Person p)
    {
        (p.Does, p.Way) = (Does.Away, null);
        if (p.With is { } other) (p.With, other.With) = (null, null);
    }

    void Appear(Person p, float from, float to, int tries)
    {
        float all = 0;
        foreach (var w in _walks) all += w.Meters;
        for (; tries > 0 && all > 0; tries--)
        {
            float pick = _luck.Share() * all;
            var walks = _walks[0];
            foreach (var w in _walks) { walks = w; if ((pick -= w.Meters) < 0) break; }
            var way = walks.All[_luck.Below(walks.All.Count)];
            if (way.Over != null || _luck.Share() * 60 > way.Length) continue;
            bool talks = way.Spots.Count > 0 && _luck.Share() < _set.Talkers;
            float s = _luck.Share() * way.Length;
            bool back = _luck.Share() < .5f;
            var spot = talks ? way.Spots[_luck.Below(way.Spots.Count)] : default;
            var at = talks ? spot.At : way.At(back, s);
            double x = way.A.X + at.X, y = way.A.Y + at.Y, far = FromPlayer(x, y);
            if (far < from || far > to || !Empty(x, y, talks ? 1.6f : 1)) continue;
            var other = talks ? Array.Find(_all, o => o.Does == Does.Away && (o.Number + p.Number) % 2 == 1) : null;        // one speaks while the other laughs, see Show
            if (other == null) { Put(p, way, back, talks ? 0 : s); return; }
            foreach (var (one, side) in new[] { (p, 1), (other, -1) })
            {
                Put(one, way, back, 0);
                (one.X, one.Y, one.Does) = (x - spot.Along.X * .42f * side, y - spot.Along.Y * .42f * side, Does.Talks);
                one.Heading = MathF.Atan2(spot.Along.Y * side, spot.Along.X * side);
                one.Z = one.Ground = GroundAt(one.X, one.Y, float.MaxValue);
            }
            (p.With, other.With) = (other, p);
            return;
        }
    }

    /// <summary>Puts somebody on a sidewalk, s meters along it.</summary>
    internal void Put(Person p, Walkway way, bool back, float s)
    {
        Leave(p);
        var at = way.At(back, s);
        (p.Does, p.Way, p.Back, p.S, p.X, p.Y, p.Aside, p.AsideTo) = (Does.Walks, way, back, s, way.A.X + at.X, way.A.Y + at.Y, 0, 0);
        var on = way.At(back, s + 1) - way.At(back, s - 1);
        p.Heading = MathF.Atan2(on.Y, on.X);
        p.Z = p.Ground = GroundAt(p.X, p.Y, float.MaxValue);
    }

    bool Empty(double x, double y, float room)
    {
        foreach (var o in _all) if (o.Does != Does.Away && Math.Abs(o.X - x) < room && Math.Abs(o.Y - y) < room) return false;
        foreach (var c in _cars) if (Math.Abs(c.X - x) < 4 && Math.Abs(c.Y - y) < 4 && c.In(x, y) is var p && MathF.Abs(p.X) < 3.5f && MathF.Abs(p.Y) < 2) return false;
        return true;
    }

    /// <summary>What everybody's place counts from while they ask the world: the player's, for they are close to it.</summary>
    Vector2 Here => Car.Near(new((float)_player.X, (float)_player.Y));

    /// <summary>The world from there. It stays the same for a long time, and each new one is garbage.</summary>
    IWorld From(Vector2 origin)
    {
        if (_seen != World || _seenFrom != origin) (_seen, _seenFrom, _view) = (World, origin, World!.From(origin));
        return _view!;
    }

    float GroundAt(double x, double y, float below)
    {
        if (World == null) return 0;
        var origin = Here;
        return From(origin).GroundAt(new((float)(x - origin.X), (float)(y - origin.Y)), below).Height;
    }

    // ------------------------------------------------------------ on their way
    void Think(Person p, double seconds)
    {
        if (p.Does != Does.Away && FromPlayer(p.X, p.Y) > _set.GoAt) Leave(p);
        switch (p.Does)
        {
            case Does.Away:
                if ((_step / 12 + p.Number) % 4 == 0) Appear(p, _set.ComeAt, _set.GoAt, 6);
                break;
            case Does.Waits:
                if (Clear(p.Way!, seconds, p.Way!.Length / p.Kind.Speed)) (p.Does, p.Since) = (Does.Walks, _step);
                else if (_step > p.Until) GoOn(p, p.Back ? p.Way!.B : p.Way!.A, p.Way, false);
                break;
            case Does.Minds:
                if (_step > p.Until) BackToTheWay(p);
                break;
            case Does.Talks:
                if (p.With == null) BackToTheWay(p);                    // the other one had to leap
                break;
            case Does.Walks:
                // over to the other line while somebody slower is on theirs
                var (sin, cos) = MathF.SinCos(p.Heading);
                var line = p.Way!.At(p.Back, p.S);
                float own = (float)(p.Way.A.Y + line.Y - p.Y) * cos - (float)(p.Way.A.X + line.X - p.X) * sin;
                p.AsideTo = 0;
                foreach (var o in _all)
                {
                    if (o == p || o.Does is Does.Away or Does.Leaps) continue;
                    float dx = (float)(o.X - p.X), dy = (float)(o.Y - p.Y), ahead = dx * cos + dy * sin, left = dy * cos - dx * sin;
                    if (ahead > -.6f && ahead < 2 && MathF.Abs(left - own) < .45f && (o.Does != Does.Walks || o.Kind.Speed < p.Kind.Speed)) p.AsideTo = 1;
                }
                break;
        }
    }

    void Walk(Person p)
    {
        var way = p.Way!;
        p.Aside += Math.Clamp(p.AsideTo - p.Aside, -Dt, Dt);
        while (true)
        {
            var at = Vector2.Lerp(way.At(p.Back, p.S), way.At(!p.Back, way.Length - p.S), p.Aside);
            var to = new Vector2((float)(way.A.X + at.X - p.X), (float)(way.A.Y + at.Y - p.Y));
            float far = to.Length();
            if (far < .6f)
            {
                if ((p.S += .1f) < way.Length) continue;
                GoOn(p, p.Back ? way.A : way.B, way, true);
                if (p.Does != Does.Walks) return;
                way = p.Way!;
                continue;
            }
            to *= p.Kind.Speed * Dt / far;
            (p.X, p.Y) = (p.X + to.X, p.Y + to.Y);
            Face(p, MathF.Atan2(to.Y, to.X), 6);
            return;
        }
    }

    /// <summary>Between two lines, and where they meet, something may stand: along its side.</summary>
    void Around(Person p)
    {
        if (World == null) return;
        var origin = Here;
        var push = From(origin).PushOut(new((float)(p.X - origin.X), (float)(p.Y - origin.Y)), .25f, p.Z + .3f);
        (p.X, p.Y) = (p.X + push.X - push.Y * .5f, p.Y + push.Y + push.X * .5f);
    }

    static void Face(Person p, float way, float fast) => p.Heading += Math.Clamp(MathF.IEEERemainder(way - p.Heading, MathF.Tau), -fast * Dt, fast * Dt);

    /// <summary>From a corner on: along a sidewalk, or across a road once that is clear. Back to where they came from only when nothing else is there.</summary>
    void GoOn(Person p, Corner at, Walkway from, bool cross)
    {
        cross &= p.Kind.Speed > .6f;                                    // whoever is as slow as Tome stays on this side
        int ways = 0;
        foreach (var w in at.Ways) if (w != from && (w.Over == null || cross)) ways++;
        var next = from;
        if (ways > 0)
        {
            int pick = _luck.Below(ways);
            foreach (var w in at.Ways) if (w != from && (w.Over == null || cross) && pick-- == 0) next = w;
        }
        else if (from.Over != null && !cross) { p.Until = _step + (long)(20 / Dt); return; }       // nowhere else to go: they wait on
        (p.Way, p.Back, p.S, p.Does) = (next, next == from ? !p.Back : next.B == at, 0, Does.Walks);
        if (next.Over != null) (p.Does, p.Until) = (Does.Waits, _step + (long)((12 + 25 * _luck.Share()) / Dt));
    }

    /// <summary>Is there time to cross this road before anybody drives through?</summary>
    bool Clear(Walkway way, double now, float takes)
    {
        if (way.Crossing is { Lights: true } x)
        {
            if (takes > 17) return false;                              // longer than it is ever red
            for (double t = now; t < now + takes + 1; t++) if (x.Blue(t, way.NorthSouth)) return false;
        }
        Vector2 a = way.At(false, 0), b = way.At(false, way.Length);
        double ox = way.A.X, oy = way.A.Y;
        bool Close(double x, double y, float room)
        {
            var p = new Vector2((float)(x - ox), (float)(y - oy)) - a;
            var d = b - a;
            return (p - d * Math.Clamp(Vector2.Dot(p, d) / d.LengthSquared(), 0, 1)).Length() < room;
        }
        bool Comes(Link l, float left)
        {
            for (float s = 0; s < l.Length && s < left; s += 1.5f)
                if (l.At(s) is var p && Close(l.X + p.X, l.Y + p.Y, 1.6f)) return true;
            if (l.Length < left)
                foreach (var next in l.Next) if (Comes(next, left - l.Length)) return true;
            return false;
        }
        foreach (var c in _traffic)
        {
            if (c.Doing == Doing.Away) continue;
            if (c.Doing == Doing.Parked)
            {
                // it may drive off meanwhile, and nobody knows yet where to
                float left = Math.Min(takes + 1 - (float)(c.Until * Car.Step - now), takes + 1) * 9;
                if (left > 0 && c.Goal is { } space && Close(c.X, c.Y, left + 10) && Comes(space.Out, left)) return false;
                continue;
            }
            float far = -c.S, reach = Math.Max(c.Speed + 2, 9) * (takes + 1);
            if (!Close(c.X, c.Y, reach + 10)) continue;
            if (Close(c.X, c.Y, 3)) return false;
            if (c.Doing != Doing.Driving) continue;
            for (int i = c.At; i < c.Route.Count && far < reach; far += c.Route[i++].Length)
            {
                var l = c.Route[i];
                if (i > c.At && l is { Kind: LinkKind.Turn, Crossing.Lights: true } && !Opens(l, now, takes + 1)) break;       // it stops there
                for (float s = Math.Max(i == c.At ? c.S : 0, 0); s < l.Length && far + s < reach; s += 1.5f)
                    if (l.At(s) is var p && Close(l.X + p.X, l.Y + p.Y, 1.6f)) return false;
            }
        }
        // and whoever drives as they like
        if (!Close(_player.X, _player.Y, 12 + _player.Velocity.Length() * 3)) return true;
        return _player.Velocity.Length() < 1 && !Close(_player.X, _player.Y, 3);
    }

    static bool Opens(Link l, double now, float within)
    {
        for (double t = now; t < now + within; t++) if (l.Crossing!.Blue(t, l.Vertical)) return true;
        return false;
    }

    void BackToTheWay(Person p)
    {
        var way = p.Way!;
        float best = float.MaxValue;
        for (float s = 0; s < way.Length; s += .5f)
        {
            var at = way.At(p.Back, s);
            float dx = (float)(way.A.X + at.X - p.X), dy = (float)(way.A.Y + at.Y - p.Y), far = dx * dx + dy * dy;
            if (far < best) (best, p.S) = (far, s);
        }
        (p.Does, p.Aside, p.AsideTo) = (Does.Walks, 0, 0);
    }

    // ------------------------------------------------------------ out of the way
    /// <summary>Does a car come at them?</summary>
    void Watch(Person p)
    {
        foreach (var c in _cars)
        {
            float dx = (float)(p.X - c.X), dy = (float)(p.Y - c.Y), speed = c.Velocity.Length();
            if (MathF.Abs(dx) + MathF.Abs(dy) > 6 + speed * _set.Afraid * 1.5f || MathF.Abs(p.Z - c.Z) > 2.5f) continue;
            if (c.InLane)                                             // it follows its lane, wherever its nose points
            {
                if (speed > .5f && c.Covers(p.X, p.Y, p.Z, .35f)) { Leap(p, c, .2f); return; }
                continue;
            }
            if (speed < 1) continue;
            var on = c.Velocity / speed;
            float ahead = dx * on.X + dy * on.Y, aside = MathF.Abs(dy * on.X - dx * on.Y), wide = MathF.Abs(MathF.Cos(c.Heading) * on.Y - MathF.Sin(c.Heading) * on.X);
            float half = c.Half + (c.Nose - c.Half) * wide, nose = c.Nose + (c.Half - c.Nose) * wide;          // of a car that slides sideways
            if (aside > half + .4f || ahead < 0 || (ahead - nose) / speed > _set.Afraid) continue;
            Leap(p, c, Math.Max(ahead - nose, 0) / speed);
            return;
        }
    }

    /// <summary>Can somebody stand there?</summary>
    bool Free(double x, double y, float z, float room = .3f)
    {
        if (World == null) return true;
        var origin = Here;
        var near = From(origin);
        var at = new Vector2((float)(x - origin.X), (float)(y - origin.Y));
        return near.PushOut(at, room, z + .3f) == Vector2.Zero && MathF.Abs(near.GroundAt(at, z + 1).Height - z) < .7f;
    }

    void Leap(Person p, in Danger c, float left)
    {
        float speed = c.Velocity.Length();
        var on = speed > .5f ? c.Velocity / speed : new Vector2(MathF.Cos(c.Heading), MathF.Sin(c.Heading));
        var side = new Vector2(-on.Y, on.X);
        float dx = (float)(p.X - c.X), dy = (float)(p.Y - c.Y), now = dx * side.X + dy * side.Y;
        float least = float.MaxValue;
        (double X, double Y) best = default;
        foreach (int way in (ReadOnlySpan<int>)[-1, 1])
            foreach (float far in (ReadOnlySpan<float>)[c.Half + 1.1f, c.Half + 1.9f])
                foreach (float along in (ReadOnlySpan<float>)[0, 1, -1])
                {
                    var by = side * (way * far - now) + on * along;
                    double x = p.X + by.X, y = p.Y + by.Y;
                    float cost = by.Length() + (way * now < 0 ? 1.5f : 0) + (by.Length() > left * 12 ? 2 : 0);
                    if (cost >= least || !Free(x, y, p.Ground) || !Free(p.X + by.X / 2, p.Y + by.Y / 2, p.Ground, .1f)) continue;
                    if (World != null && Here is var o && From(o).GroundAt(new((float)(x - o.X), (float)(y - o.Y)), p.Ground + 1).Surface == Surface.Road) cost += 2;
                    foreach (var q in _all) if (q != p && q.Does != Does.Away && Math.Abs((q.Does == Does.Leaps ? q.ToX : q.X) - x) < .6 && Math.Abs((q.Does == Does.Leaps ? q.ToY : q.Y) - y) < .6) cost += 3;
                    if (cost >= least) continue;
                    bool taken = false;
                    foreach (var other in _cars) taken |= other.Covers(x, y, p.Ground, .5f);
                    if (!taken) (least, best) = (cost, (x, y));
                }
        if (p.With is { } friend) (p.With, friend.With) = (null, null);
        if (p.Does != Does.Leaps) p.Frights++;
        (p.Does, p.Since, p.FromX, p.FromY) = (Does.Leaps, _step, p.X, p.Y);
        bool found = least < float.MaxValue;
        (p.ToX, p.ToY) = found ? best : (p.X, p.Y);
        // no room anywhere: over it
        (p.Takes, p.High) = found ? (Math.Clamp(left * .9f, .15f, .4f), .3f) : (.7f, Danger.Top + .5f);
        // it is their right side that goes ahead
        if (found) p.Heading = (float)Math.Atan2(best.Y - p.Y, best.X - p.X) + MathF.PI / 2;
    }

    void Fly(Person p)
    {
        float t = (_step - p.Since) * Dt, share = Math.Min(t / p.Takes, 1), before = Math.Clamp((t - Dt) / p.Takes, 0, 1);
        // KeepClear may have moved them meanwhile, so it is what is left that they fly
        if (before < 1) (p.X, p.Y) = (p.X + (p.ToX - p.X) * (share - before) / (1 - before), p.Y + (p.ToY - p.Y) * (share - before) / (1 - before));
        float air = p.Ground + p.High * 4 * share * (1 - share);
        p.Z = Math.Max(air, p.Z - 5 * Dt);
        if (share < 1 || p.Z > p.Ground + .02f || t < p.Takes + .12f) return;
        (p.Does, p.Until, p.Z) = (Does.Minds, _step + (long)(_set.Upset * (.7f + .6f * _luck.Share()) / Dt), p.Ground);
    }

    /// <summary>Whatever happens, nobody is where a car is: in every step they are beside it, or above it.</summary>
    void KeepClear(Person p)
    {
        for (int again = 0; again < 3; again++)
        {
            bool moved = false;
            foreach (var c in _cars)
            {
                if (Math.Abs(c.X - p.X) + Math.Abs(c.Y - p.Y) > 5 || !c.Covers(p.X, p.Y, p.Z, Room)) continue;
                if (p.Does != Does.Leaps) Leap(p, c, .1f);
                moved = true;
                var at = c.In(p.X, p.Y);
                const float more = Room + .01f;
                float least = float.MaxValue;
                (double X, double Y) to = default;
                foreach (var q in (ReadOnlySpan<Vector2>)[new(at.X, c.Half + more), new(at.X, -c.Half - more), new(c.Nose + more, at.Y), new(c.Tail - more, at.Y)])
                    if (Vector2.Distance(q, at) is var far && far < least && far < (c.Velocity.Length() < 3 ? 3 : .8f) && c.Out(q) is var w && Free(w.X, w.Y, p.Ground, .15f)) (least, to) = (far, w);
                if (least < float.MaxValue) (p.X, p.Y) = to;
                else p.Z = c.Z + Danger.Top;
            }
            if (!moved) return;
        }
        // between cars from all sides
        foreach (var c in _cars) if (c.Covers(p.X, p.Y, p.Z, Room)) p.Z = c.Z + Danger.Top;
    }

    // ------------------------------------------------------------ what they look like
    void Show(Person p, long tick)
    {
        var k = p.Kind;
        switch (p.Does)
        {
            // all of one kind walk in step, so that they are one model at a time. Each model more is up to 7 draw calls
            case Does.Walks: p.Picture = (int)((tick + p.Number % PersonKind.All.Length) % k.Walk); break;
            case Does.Waits:
                var across = p.Way!.At(p.Back, p.Way.Length) - p.Way.At(p.Back, 0);
                Face(p, MathF.Atan2(across.Y, across.X), 4);
                p.Picture = k.Stand;
                break;
            case Does.Talks: p.Picture = k.Talk + (int)((tick / 14 + p.Number) % 2); break;
            case Does.Leaps:
                float share = (_step - p.Since) * Dt / p.Takes;
                p.Picture = k.Leap + (share >= 1 && p.Z < p.Ground + .3f ? 5 : Math.Min((int)(share * 5), 4));
                break;
            case Does.Minds:
                Danger last = _cars[0];
                Face(p, (float)Math.Atan2(last.Y - p.Y, last.X - p.X), 7);
                p.Picture = k.After + (int)(tick / k.Beat % 2);
                break;
        }
    }
}
