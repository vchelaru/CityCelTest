using System.Numerics;
using CarPhysics;

namespace PlanePhysics;

/// <summary>What EasyPilot asks: the forces of Airplane.cs, turned around.</summary>
public sealed partial class Airplane
{
    /// <summary>m from the ground to the center of mass when it stands.</summary>
    public float Stands { get; } = StandsOn(values);
    public static float StandsOn(PlaneValues values) => values.Wheels.Max(w => -w.Z) - values.Mass * Gravity / values.Spring.Sum();

    /// <summary>The ground right below.</summary>
    public GroundPoint Below => _near.GroundAt(_now.Position, _now.Height + .5f);

    float Lifts(PlaneState s, float speed) => .5f * Density(s.Height) * speed * speed * Values.WingArea;

    /// <summary>The angle in radians at which it would climb now without getting slower.</summary>
    internal float Gains(PlaneState s, float speed)
    {
        float drag = Lifts(s, speed) * (Wing(Air.Attack, s.Flaps, 1).Drag + Values.DragWindmill * (1 - s.Throttle));
        return Math.Clamp((Thrust(s.Throttle, speed, Density(s.Height)) - drag) / (Values.Mass * Gravity), -1, 1);
    }

    /// <summary>The angle of attack at which the wing carries so many times the weight, as long as it doesn't stall.</summary>
    internal float AttackFor(float load, PlaneState s, float speed)
    {
        var v = Values;
        float level = -(v.Pitch + AtFlaps(v.FlapPitch, s.Flaps)) / v.PitchElevator, turns = -v.PitchSlope / v.PitchElevator;
        float lift = load * v.Mass * Gravity / Math.Max(Lifts(s, speed), 1);
        return (lift - v.Lift - AtFlaps(v.FlapLift, s.Flaps) - v.LiftElevator * level) / (v.LiftSlope + v.LiftElevator * turns);
    }

    /// <summary>The elevator in radians, edge down, that holds an angle of attack while the nose turns up so fast.</summary>
    internal float ElevatorFor(float attack, float pitches, PlaneState s, float speed)
    {
        var v = Values;
        return -(v.Pitch + v.PitchSlope * MathF.Sin(attack) + AtFlaps(v.FlapPitch, s.Flaps) + v.PitchDamping * pitches * v.Chord / (2 * Math.Max(speed, 5))) / v.PitchElevator;
    }

    /// <summary>m in a step that it is moved aside at most, which is 6 m/s: faster than any hit that is no crash. A wing that sinks into the crown of a tree is far inside it at once, and the plane jumped by 0.8 m.</summary>
    public const float AsideAtMost = .05f;

    /// <summary>Something that isn't ground holds it: moves it aside, and takes the speed that it had into it.</summary>
    public void Aside(Vector2 by)
    {
        if (by == Vector2.Zero) return;
        var way = Vector2.Normalize(by);
        var v = _now.Velocity;
        float into = Math.Min(Vector2.Dot(new(v.X, v.Y), way), 0);
        _now = _now with { Position = _now.Position + by * Math.Min(AsideAtMost / by.Length(), 1), Velocity = v - new Vector3(way * into, 0) };
    }
}
