using System.Numerics;

namespace CarPhysics;

public sealed partial class Car
{
    const float Mass = 700, Tall = 1.35f, Heavy = .5f;  // kg, and m: height of the body against things, and of its center of mass there
    CarValues? _bodyOf;
    Solid _body = null!;

    /// <summary>What it can push around, or null.</summary>
    public Movables? Things;

    /// <summary>How far State is between the last two steps, 0 to 1.</summary>
    public float Share => (float)(_due / Step);

    /// <summary>Hits what stands in its way, and loses the speed that this gets.</summary>
    void Hit(float dt)
    {
        if (Things == null) return;
        if (_bodyOf != Values) (_bodyOf, _body) = (Values, Solid.Box(Values.Length, Values.Width, Tall, new(Ahead, 0, Heavy)));
        var turn = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, _heading) * Quaternion.CreateFromAxisAngle(Vector3.UnitY, _pitch) * Quaternion.CreateFromAxisAngle(Vector3.UnitX, _roll);
        var hitter = new Hitter
        {
            Solid = _body, At = new Vector3(_position + Direction(_heading) * Ahead, _rise) + Vector3.Transform(new Vector3(0, 0, Heavy), turn), Turn = turn,
            Mass = Mass, Inertia = Inertia, Velocity = new(_velocity, _riseSpeed), Turning = _turning,
        };
        if (!Things.Step(dt, _near, _origin, ref hitter)) return;
        (_velocity, _turning) = (new(hitter.Velocity.X, hitter.Velocity.Y), hitter.Turning);
        _heading += hitter.TurningOut * dt;
        _position += (hitter.Out - Left(Direction(_heading)) * Ahead * hitter.TurningOut) * dt;
    }
}
