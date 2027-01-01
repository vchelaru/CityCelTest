using System.Numerics;

namespace CarPhysics;

/// <summary>
/// What the wind does to things. A wind that can't push a thing over the ground against its grip does nothing to it at all, asleep or awake, so nothing creeps in a light wind.
/// </summary>
public sealed partial class Movables
{
    const float BlowsTo = 700;                          // m from the car. What gets farther comes to rest there. Somebody may see it from 400 m on, and by then most of it lies where the wind left it
    const float AsksEvery = 50;                         // m
    const float Crowd = 150;                            // m. When those that the wind has are all closer than this, the next ones wait, so that a heap of things gets quiet
    const float Swept = 36;                             // m/s that the wind gets something to. Walls are looked for .3 m ahead, which is a step at this speed
    const float Stuck = .1f, Freed = 3;                 // m/s along the wind below which it gets nowhere, and m/s from which on a hit has freed it
    const int MostBlown = 40, MostAwake = 64;           // that the wind has at once: the closest to the car. What it leaves comes to rest, and is awake until then
    const int LooksEvery = 12, AtOnce = 3;              // steps between two looks at what sleeps, and how many it wakes in one

    /// <summary>At the ground where nothing stands, in m/s along x and y: Car.Wind.</summary>
    public Vector2 Wind;
    /// <summary>What houses leave of it at a place, as for the car. Null: all of it everywhere.</summary>
    public Shelter? Shelter;
    /// <summary>How hard it pushes, in kg/m for each square meter. 0: not at all.</summary>
    public float Air;
    /// <summary>In m/s: a truck that a stronger one carries off loses its boxes. 0: none does.</summary>
    public float Unloads;

    /// <summary>Is the wind carrying it off, or did it since it began to move?</summary>
    public bool Carried(int i) => _bodies[i].Awake && _bodies[i].Carried;
    /// <summary>Is that wind so strong that it takes the load off a truck, too?</summary>
    public bool Unloaded(int i) => Unloads > 0 && Wind.LengthSquared() >= Unloads * Unloads && Carried(i);

    readonly float _lightest, _lightestStanding;        // the push for each square meter that moves nothing of any kind, and nothing that stands in the world
    long _steps;
    readonly List<(float Far, int One)> _lifts = new(256);               // One: a body, or below 0 one of those that stand
    readonly List<Standing> _windy = new(256);          // that stand around the car, and where it was when they were asked for
    static readonly Comparison<(float Far, int One)> Closer = static (a, b) => a.Far != b.Far ? a.Far.CompareTo(b.Far) : a.One.CompareTo(b.One);
    (double X, double Y) _asked = (double.MaxValue, 0);

    static float Least(IEnumerable<MovableKind> kinds) => kinds.Select(k => (k.Wheels.Length > 0 ? Math.Min(k.Grip, Math.Min(k.GripAlong, k.GripAcross) / k.Catches) : k.Grip) * Gravity * k.Mass / k.Solid.Largest).DefaultIfEmpty(float.MaxValue).Min();

    /// <summary>The push of the wind on one that stands still, for each part of what its grip on the ground holds, or of what tips it over: over 1 it goes.</summary>
    float Strain(in Body b, Turned axes, Vector2 wind, out float area, out Vector3 arm)
    {
        float speed = wind.Length();
        var way = axes.In(new(wind / speed, 0));
        (area, arm) = b.Kind.Solid.Seen(way);
        float push = Air * area * speed * speed, weight = b.Kind.Mass * Gravity;
        if (b.Kind.Wheels.Length == 0 || axes.Z.Z < .7f) return push / (b.Kind.Grip * weight);
        float slides = push * b.Kind.Catches * new Vector2(way.X / b.Kind.GripAlong, way.Y / b.Kind.GripAcross).Length() / weight;
        if (b.Kind.Catches == 1) return slides;
        area *= b.Kind.Catches;
        return Math.Max(slides, push * b.Kind.Catches * MathF.Abs(way.Y) * (b.Kind.Solid.Center.Z + arm.Z) / (weight * MathF.Abs(b.Kind.Wheels[0].Y)));
    }

    /// <summary>The wind at a thing: Wind, less behind houses.</summary>
    Vector2 Here(in Body b) => Shelter == null ? Wind : Shelter.At(_whole, _origin, new Vector2(b.At.X, b.At.Y) + (b.Origin - _origin), Wind).Wind;

    /// <summary>Would the wind carry it off where nothing stands? Houses only take from the wind, so they are asked only for these.</summary>
    bool Moves(in Body b) => Strain(b, b.Axes, Wind, out _, out _) > 1;

    /// <summary>wind: what blows on it where it is.</summary>
    bool Carries(in Body b, out Vector2 wind, out float area, out Vector3 arm)
    {
        wind = Wind;
        if (!(Strain(b, b.Axes, wind, out area, out arm) > 1)) return false;
        if (Shelter == null) return true;
        wind = Here(b);
        return Strain(b, b.Axes, wind, out area, out arm) > 1;
    }

    /// <summary>For whoever drives a car here: the push of the wind on it, as a share of what moves it away. From 1 on it goes, as soon as it is its turn. turned: at the worst angle to the wind instead of its own.</summary>
    public float Strain(int i, bool turned = false)
    {
        if (Air * Wind.LengthSquared() <= _lightest) return 0;
        ref readonly var b = ref _bodies[i];
        var wind = Here(b);
        if (!turned) return Strain(b, b.Axes, wind, out _, out _);
        const int angles = 24;
        float most = 0;
        for (int k = 0; k < angles; k++) most = Math.Max(most, Strain(b, Turned.Of(Quaternion.CreateFromAxisAngle(Vector3.UnitZ, k * MathF.Tau / angles)), wind, out _, out _));
        return most;
    }

    bool Reached(in Body b, Vector3 car) => Far(b, car) < BlowsTo * BlowsTo;
    float Far(in Body b, Vector3 car) => Vector3.DistanceSquared(b.At + new Vector3(b.Origin - _origin, 0), car);

    /// <summary>Wakes some of what the wind can move around the car, the closest first. Where somebody looks has no part in it, so that a recorded drive repeats.</summary>
    void Lift(Vector3 car)
    {
        if (_steps++ % LooksEvery != 0) return;
        float within = float.MaxValue;                  // the distance of the last one that the wind has
        if (_count >= MostBlown)
        {
            _lifts.Clear();
            for (int k = 0; k < _count; k++) _lifts.Add((Far(_bodies[_awake[k]], car), _awake[k]));
            _lifts.Sort(Closer);
            for (int k = 0; k < _count; k++) _bodies[_lifts[k].One].Left = k >= MostBlown;
            within = _lifts[MostBlown - 1].Far;
            if (within < Crowd * Crowd) return;
        }
        if (_count >= MostAwake) return;
        _lifts.Clear();
        for (int i = 0; i < _all; i++)
        {
            ref readonly var b = ref _bodies[i];
            if (i == Count || b.Awake || b.Kind.Fixed || b.Kind.Guided || b.Rested == Wind || !Reached(b, car) || !Moves(b)) continue;
            _lifts.Add((Far(b, car), i));
        }
        if (Air * Wind.LengthSquared() > _lightestStanding)
        {
            // those that stand are asked for again only when the car has come some way
            var here = (X: (double)_origin.X + car.X, Y: (double)_origin.Y + car.Y);
            if (Math.Abs(here.X - _asked.X) + Math.Abs(here.Y - _asked.Y) > AsksEvery)
            {
                _asked = here;
                Around(car, BlowsTo + AsksEvery);
                _windy.Clear();
                _windy.AddRange(_standing);
            }
            for (int k = 0; k < _windy.Count; k++)
                if (Stands(_windy[k]) && Reached(_bodies[_all], car) && Moves(_bodies[_all])) _lifts.Add((Far(_bodies[_all], car), -1 - k));
        }
        _lifts.Sort(Closer);
        // those behind houses are passed over, and only now asked for: as far as the closest three that the wind gets at
        for (int n = 0, tried = 0; n < _lifts.Count && tried < AtOnce && _lifts[n].Far < within; n++)
        {
            int i = _lifts[n].One;
            if (Shelter != null && (i >= 0 || Stands(_windy[-1 - i])) && !Carries(_bodies[i < 0 ? _all : i], out _, out _, out _)) continue;
            tried++;
            if (i < 0)
            {
                if (!Stands(_windy[-1 - i])) continue;
                Keep(_windy[-1 - i]);
                i = _all - 1;
            }
            Wake(i, 0);
        }
    }

    /// <summary>One step of the wind on one that is awake. What it holds against a wall or in a heap is left alone after two seconds, so that it can sleep.</summary>
    void Blow(ref Body b, Vector3 car, float dt)
    {
        if (b.Left || b.Kind.Guided || !Reached(b, car) || !Carries(b, out var wind, out float area, out var arm)) return;
        var way = Vector2.Normalize(wind);
        var goes = new Vector2(b.Velocity.X, b.Velocity.Y);
        if (b.Rested == Wind)
        {
            if (goes.Length() < Freed) return;
            (b.Rested, b.Gets) = (default, 1);
        }
        b.Gets = Math.Min(b.Gets + (Vector2.Dot(goes, way) - b.Gets) * dt, 1);
        if (b.Gets < Stuck) b.Rested = Wind;
        (b.Blown, b.Carried) = (true, true);
        var through = wind - goes;
        float share = Air * area * through.Length() / b.Kind.Mass * dt;
        var gets = through * (share / (1 + share));                         // never more than the wind has, however light it is
        float along = Vector2.Dot(gets, way), most = Math.Max(Swept - Vector2.Dot(goes, way), 0);
        if (along > most) gets *= most / along;
        b.Push(b.Axes.Out(arm), new Vector3(gets, 0) * b.Kind.Mass);
    }
}
