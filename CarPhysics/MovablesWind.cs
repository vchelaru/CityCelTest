using System.Numerics;

namespace CarPhysics;

/// <summary>
/// What the wind does to things. A wind that can't push a thing over the ground against its grip does nothing to it at all, asleep or awake, so nothing creeps in a light wind.
/// </summary>
public sealed partial class Movables
{
    const float BlowsTo = 80;                           // m from the car. What gets farther comes to rest there
    const float Swept = 36;                             // m/s that the wind gets something to. Walls are looked for .3 m ahead, which is a step at this speed
    const float Stuck = .1f, Freed = 3;                 // m/s along the wind below which it gets nowhere, and m/s from which on a hit has freed it
    const int MostBlown = 40;                           // awake, from which on the wind wakes no more. What those hit wakes too, but the wind has only so many
    const int LooksEvery = 12, AtOnce = 3;              // steps between two looks at what sleeps, and how many it wakes in one

    /// <summary>At the ground, in m/s along x and y: Car.Wind.</summary>
    public Vector2 Wind;
    /// <summary>How hard it pushes, in kg/m for each square meter. 0: not at all.</summary>
    public float Air;
    /// <summary>In m/s: a truck that a stronger one carries off loses its boxes. 0: none does.</summary>
    public float Unloads;

    /// <summary>Is the wind carrying it off, or did it since it began to move?</summary>
    public bool Carried(int i) => _bodies[i].Awake && _bodies[i].Carried;
    /// <summary>Is that wind so strong that it takes the load off a truck, too?</summary>
    public bool Unloaded(int i) => Unloads > 0 && Wind.LengthSquared() >= Unloads * Unloads && Carried(i);

    readonly float _lightest, _lightestStanding;        // the push for each square meter that moves nothing of any kind, and no parked car
    long _steps;
    int _next;                                          // whose turn it is to be looked at

    static float Least(IEnumerable<MovableKind> kinds) => kinds.Select(k => (k.Wheels.Length > 0 ? Math.Min(k.Grip, Math.Min(k.GripAlong, k.GripAcross)) : k.Grip) * Gravity * k.Mass / k.Solid.Largest).DefaultIfEmpty(float.MaxValue).Min();

    /// <summary>The push of the wind on one that stands still, or none when its grip on the ground is stronger.</summary>
    bool Carries(in Body b, out float area, out Vector3 arm)
    {
        float speed = Wind.Length();
        var way = b.Axes.In(new(Wind / speed, 0));
        (area, arm) = b.Kind.Solid.Seen(way);
        float push = Air * area * speed * speed, weight = b.Kind.Mass * Gravity;
        if (b.Kind.Wheels.Length == 0 || b.Axes.Z.Z < .7f) return push > b.Kind.Grip * weight;
        return push * new Vector2(way.X / b.Kind.GripAlong, way.Y / b.Kind.GripAcross).Length() > weight;
    }

    bool Reached(in Body b, Vector3 car) => Vector3.DistanceSquared(b.At + new Vector3(b.Origin - _origin, 0), car) < BlowsTo * BlowsTo;

    /// <summary>Wakes some of what the wind can move around the car.</summary>
    void Lift(Vector3 car)
    {
        if (_steps++ % LooksEvery != 0) return;
        int left = Math.Min(AtOnce, MostBlown - _count);
        for (int k = 0; k < _all && left > 0; k++)
        {
            int i = _next = (_next + 1) % _all;
            ref readonly var b = ref _bodies[i];
            if (i == Count || b.Awake || b.Kind.Fixed || b.Rested == Wind || !Reached(b, car) || !Carries(b, out _, out _)) continue;
            Wake(i, 0);
            left--;
        }
        if (left <= 0 || Air * Wind.LengthSquared() <= _lightestStanding) return;
        for (int k = Around(car, BlowsTo) - 1; k >= 0 && left > 0; k--)
            if (Stands(k) && Reached(_bodies[_all], car) && Carries(_bodies[_all], out _, out _))
            {
                Keep(k, true);
                Wake(_all - 1, 0);
                left--;
            }
    }

    /// <summary>One step of the wind on one that is awake. What it holds against a wall or in a heap is left alone after two seconds, so that it can sleep.</summary>
    void Blow(ref Body b, Vector3 car, float dt)
    {
        if (b.Order >= MostBlown || !Reached(b, car) || !Carries(b, out float area, out var arm)) return;
        var way = Vector2.Normalize(Wind);
        var goes = new Vector2(b.Velocity.X, b.Velocity.Y);
        if (b.Rested == Wind)
        {
            if (goes.Length() < Freed) return;
            (b.Rested, b.Gets) = (default, 1);
        }
        b.Gets = Math.Min(b.Gets + (Vector2.Dot(goes, way) - b.Gets) * dt, 1);
        if (b.Gets < Stuck) b.Rested = Wind;
        (b.Blown, b.Carried) = (true, true);
        var through = Wind - goes;
        float share = Air * area * through.Length() / b.Kind.Mass * dt;
        var gets = through * (share / (1 + share));                         // never more than the wind has, however light it is
        float along = Vector2.Dot(gets, way), most = Math.Max(Swept - Vector2.Dot(goes, way), 0);
        if (along > most) gets *= most / along;
        b.Push(b.Axes.Out(arm), new Vector3(gets, 0) * b.Kind.Mass);
    }
}
