using System.Numerics;

namespace CarPhysics;

/// <summary>The cars of players at other computers. They are where those say, and between a hit and the news of what it did there, they move by themselves. Without other players there are none.</summary>
public sealed partial class Movables
{
    readonly List<MovableKind> _guests = new();
    readonly List<int> _guestAt = new();                // their numbers

    /// <summary>What a car with these values is to others that hit it.</summary>
    public static MovableKind Guest(CarValues v) => new("player", v.Mass, Car.Outline(v, .24f))
    {
        Guided = true, Grip = .4f, Bounce = .15f, Drag = .02f, GripAlong = .25f, GripAcross = .75f, Spring = 1.5f, WheelRadius = v.WheelRadius,
        Wheels = [.. from x in new[] { 1, -1 } from y in new[] { 1, -1 } select new Vector3(x * v.Wheelbase / 2 + v.AxlesAhead, y * v.Track / 2, 0)],
    };

    /// <summary>What a plane that somebody else flies is to a car: its body, on wheels. The wing is over the roofs.</summary>
    public static MovableKind GuestPlane(float mass) => new("player", mass, Solid.Profile([new(-5.4f, .8f), new(1.9f, .25f), new(1.9f, 1.6f), new(-5.4f, 1.5f)], 1.3f, new(-.4f, 0, .7f)))
    {
        Guided = true, Grip = .4f, Bounce = .15f, Drag = .02f, GripAlong = .25f, GripAcross = .75f, Spring = 1.5f, WheelRadius = .2f,
        Wheels = [new(1.2f, 0, 0), new(-.5f, 1.2f, 0), new(-.5f, -1.2f, 0), new(-5, 0, 0)],
    };

    /// <summary>These from now on, out of the world until Drive puts them somewhere.</summary>
    public void SetGuests(params MovableKind[] kinds)
    {
        _guests.Clear();
        _guests.AddRange(kinds);
        for (int k = 0; k < Math.Max(kinds.Length, _guestAt.Count); k++)
            if (k >= _guestAt.Count) Come(kinds[k]);
            else
            {
                Settle(_guestAt[k]);
                Unlink(_guestAt[k]);
                _bodies[_guestAt[k]] = Asleep(k < kinds.Length ? kinds[k] : _bodies[_guestAt[k]].Kind, default, new(0, 0, Nowhere), 0);
                Link(_guestAt[k]);
                _widest = Math.Max(_widest, _bodies[_guestAt[k]].Kind.Solid.Radius);
            }
    }

    public int Guests => _guests.Count;
    public int GuestAt(int k) => _guestAt[k];

    void Come(MovableKind kind)
    {
        if (_all == _bodies.Length) Array.Resize(ref _bodies, _all + Spare);
        if (_awake.Length < _bodies.Length) Array.Resize(ref _awake, _bodies.Length);
        _bodies[_all] = Asleep(kind, default, new(0, 0, Nowhere), 0);
        _hit.Add(new(kind.Name, 0, 0, Nowhere, 0, "-"));
        _guestAt.Add(_all);
        _widest = Math.Max(_widest, kind.Solid.Radius);
        Link(_all++);
    }

    void GuestsBack()
    {
        _guestAt.Clear();
        foreach (var kind in _guests) Come(kind);
    }

    /// <summary>One that is awake sleeps at once, where it is.</summary>
    public void Settle(int i)
    {
        ref var b = ref _bodies[i];
        if (!b.Awake) return;
        for (int k = b.Order; k < _count - 1; k++) _bodies[_awake[k] = _awake[k + 1]].Order = k;
        _count--;
        (b.Awake, b.Fresh, b.Before, b.TurnBefore, b.LeanBefore, b.LeanSpeed) = (false, true, b.At, b.Turn, b.Lean, default);
    }

    const float Seen = 150;                             // m from the car that is driven. Farther away nobody sees a thing move, and at some point this computer's world has no ground
    const float Crawls = .3f;                           // m/s below which a guest wakes nothing: one that stands in a stack lets it lie, also when it was put there

    /// <summary>How many things the guests were held against in the last step, to see what they cost.</summary>
    public int GuestLooks { get; private set; }

    /// <summary>A thing that this guest woke since the last time that somebody asked, or -1.</summary>
    public int Woke(int i)
    {
        int woke = _bodies[i].Woke - 1;
        _bodies[i].Woke = 0;
        return woke;
    }

    /// <summary>
    /// A guest that drives wakes the loose things in its way, as a train does, and they find it then as they find each other. They take their speed from the speed that it is told
    /// to have, and never from how far it came since the step before: where it appears inside things, they only move out of it, as out of each other. It has its own weight in a
    /// hit, and is back at its speed in the next step, because its computer alone says where it is. Cars are left to whoever moves the traffic.
    /// </summary>
    void GuestsWake(in Hitter car, float dt)
    {
        GuestLooks = 0;
        Span<Solid.Touch> touches = stackalloc Solid.Touch[4];
        foreach (int g in _guestAt)
        {
            ref var b = ref _bodies[g];
            if (b.Awake || b.At.Z < Nowhere / 2) continue;
            (b.Spin, b.Hit, b.Shoved, b.Held) = (default, default, default, default);       // what things did to it in the last step. Drive gave it its speed again
            if (b.Passes || b.Velocity.LengthSquared() < Crawls * Crawls) continue;
            b.At += new Vector3(b.Origin - _origin, 0);
            b.Origin = _origin;
            if (car.Solid != null && Vector3.DistanceSquared(b.At, car.At) > Seen * Seen) continue;
            float pace = b.Velocity.Length() * dt;
            for (int k = Around(b.At, b.Kind.Solid.Radius + pace) - 1; k >= 0; k--)
                if (_kinds[_standing[k].Kind].Wheels.Length == 0 && Stands(_standing[k])) Keep(_standing[k], Into(b, _bodies[_all], dt, touches));
            float reach = b.Kind.Solid.Radius + _widest + pace + .5f;
            for (int x = Index(_origin.X, b.At.X - reach); x <= Index(_origin.X, b.At.X + reach); x++)
                for (int y = Index(_origin.Y, b.At.Y - reach); y <= Index(_origin.Y, b.At.Y + reach); y++)
                    for (int i = _cells.TryGetValue(Key(x, y), out int first) ? first : -1; i >= 0; i = _bodies[i].Next)
                    {
                        ref var o = ref _bodies[i];
                        if (o.Awake || o.Passes || o.Kind.Guided || o.Kind.Wheels.Length > 0 || !Into(b, o, dt, touches)) continue;
                        Wake(i, dt);
                        if (b.Woke == 0) b.Woke = i + 1;
                    }
        }
    }

    /// <summary>Does a guest move into a thing in this step, or is it inside? What it drives over, it leaves alone.</summary>
    bool Into(in Body guest, in Body o, float dt, Span<Solid.Touch> touches)
    {
        GuestLooks++;
        int n = Touches(guest, o, dt, touches, out _);
        for (int k = 0; k < n; k++)
            if (touches[k].Normal.Z < Under && (touches[k].Apart < -.01f || -Vector3.Dot(guest.Velocity, touches[k].Normal) * dt > Math.Max(touches[k].Apart, .0002f))) return true;
        return false;
    }

    /// <summary>Where a loose thing touches a guest that its player steers. The guest is to it what the driven car is: its front throws light things up, and what is below it stays there.</summary>
    void Shoved(int a, int guest, int n, Span<Solid.Touch> touches, Vector3 to)
    {
        ref readonly var b = ref _bodies[a];
        ref readonly var o = ref _bodies[guest];
        for (int k = 0; k < n; k++)
        {
            var t = touches[k];
            if (t.Normal.Z < -Under) continue;
            if (b.Kind.Lift > 0 && MathF.Abs(t.Normal.Z) < .5f && Vector3.Dot(o.VelocityAt(t.Point - to) - b.VelocityAt(t.Point), t.Normal) > 2)
                t = t with { Normal = Vector3.Normalize(t.Normal + new Vector3(0, 0, b.Kind.Lift)) };
            Add(a, guest, Key(a, guest), t, t.Point - to, MathF.Min(b.Kind.Grip, .35f));
        }
    }

    /// <summary>on: it touches nothing for now, because it isn't where its player has it and is on its way there.</summary>
    public void Pass(int i, bool on) => _bodies[i].Passes = on;

    /// <summary>One that was moved by Drive goes on by itself from there, as fast as it was.</summary>
    public void Let(int i, float turning)
    {
        if (!_bodies[i].Awake) Wake(i, 0);
        _bodies[i].Spin = new(0, 0, turning);
    }

    /// <summary>Brings one that is awake closer to this motion over the ground. share: 0 not at all, 1 all the way.</summary>
    public void Steer(int i, Vector2 velocity, float turning, float share)
    {
        ref var b = ref _bodies[i];
        b.Velocity += new Vector3((velocity - new Vector2(b.Velocity.X, b.Velocity.Y)) * share, 0);
        b.Spin.Z += (turning - b.Spin.Z) * share;
        b.Still = 0;
    }

    /// <summary>
    /// What the driven car did to a guest since the last time that somebody asked: the speed that it gave, and where one push there would turn it as much, from the guest's middle in
    /// its own directions. False: they didn't touch.
    /// </summary>
    public bool Met(int i, out Vector2 gave, out Vector2 at)
    {
        ref var b = ref _bodies[i];
        (gave, at) = (b.Gave / b.Kind.Mass, default);
        if (b.GavePush > 0 && b.Gave != default)
        {
            var arm = b.GaveAt / b.GavePush;
            arm += new Vector2(b.Gave.Y, -b.Gave.X) * ((b.GaveTurn - Cross(arm, b.Gave)) / b.Gave.LengthSquared());
            var own = b.Axes.In(new(arm, 0)) + b.Kind.Solid.Center;
            at = new(own.X, own.Y);
        }
        bool met = b.Met;
        (b.Met, b.Gave, b.GaveAt, b.GaveTurn, b.GavePush) = (false, default, default, 0, 0);
        return met;

        static float Cross(Vector2 a, Vector2 b) => a.X * b.Y - a.Y * b.X;
    }

    /// <summary>Two flat ends touch at both corners, and rub there: only all of it together says how much the hit turns.</summary>
    void Meets(in Contact c)
    {
        ref var b = ref _bodies[c.A];
        if (!b.Kind.Guided) return;
        var push = c.Normal * c.Push + c.Along * c.PushAlong + c.Across * c.PushAcross;
        b.Met = true;
        b.Gave += new Vector2(push.X, push.Y);
        b.GaveTurn += c.ArmA.X * push.Y - c.ArmA.Y * push.X;
        b.GavePush += c.Push;
        b.GaveAt += new Vector2(c.ArmA.X, c.ArmA.Y) * c.Push;
    }
}

public sealed partial class Car
{
    /// <summary>A hit that another computer saw and this one didn't: the speed that it gives, and where, from the middle of the car in its own directions. met: see Blow.</summary>
    public void Shove(Vector2 change, Vector2 at, Vector2? met = null)
    {
        const float fastest = 6;                        // rad/s
        var ahead = Direction(_heading);
        var arm = ahead * (at.X - Ahead) + Left(ahead) * at.Y;
        Strikes(arm, change, -.7f, .7f, Bumper, met);
        Kick(change);
        _velocity += change;
        _turning = Math.Clamp(_turning + Cross(arm, change) / Inertia, Math.Min(-fastest, _turning), Math.Max(fastest, _turning));
    }
}
