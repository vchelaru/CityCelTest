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
    /// <summary>A hit that another computer saw and this one didn't: the speed that it gives, and where, from the middle of the car in its own directions.</summary>
    public void Shove(Vector2 change, Vector2 at)
    {
        const float fastest = 6;                        // rad/s
        var ahead = Direction(_heading);
        var arm = ahead * (at.X - Ahead) + Left(ahead) * at.Y;
        Strikes(arm, change, -.7f, .7f, Bumper);
        Kick(change);
        _velocity += change;
        _turning = Math.Clamp(_turning + Cross(arm, change) / Inertia, Math.Min(-fastest, _turning), Math.Max(fastest, _turning));
    }
}
