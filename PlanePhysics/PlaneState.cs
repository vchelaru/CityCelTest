using System.Numerics;

namespace PlanePhysics;

/// <summary>
/// What the pilot does. Pitch: 1 pulls the nose up, -1 pushes it down. Roll and Yaw: 1 left, -1 right, as a car's Steer. Throttle, Flaps
/// and Brakes: 0 to 1. Back: it is pushed backward on its wheels, 0 to 1, as by hand. Help: m/s² that it is pushed forward besides its engine, for an easy take-off, and below 0 slowed down on its wheels besides its brakes. Trim: added to Pitch, where the trim wheel holds the elevator when nobody pulls. Yaw also steers the nose wheel.
/// </summary>
public readonly record struct PilotInput(float Pitch, float Roll, float Yaw, float Throttle, float Flaps = 0, float Brakes = 0, float Trim = 0, float Back = 0, float Help = 0);

/// <summary>
/// The plane at one moment, with everything the next step depends on: a plane that is given this state flies on as the one it came from.
/// Position: of the center of mass, from Origin, see Car.Near. Height: of it, above level 0. Attitude: from the plane's own directions
/// (x ahead, y left, z up) to those of the world. Velocity: over the ground, in the world. Turning: radians per second around its own directions.
/// Elevator, Aileron, Rudder: -1 to 1, the way of PilotInput. Flaps: 0 to 1. Nose, Left, Right: how far each tire is bent, along and to the left, in m.
/// </summary>
public readonly record struct PlaneState(Vector2 Position, float Height, Quaternion Attitude, Vector3 Velocity, Vector3 Turning,
    float Throttle = 0, float Elevator = 0, float Aileron = 0, float Rudder = 0, float Flaps = 0,
    Vector2 Nose = default, Vector2 Left = default, Vector2 Right = default, Vector2 Origin = default)
{
    /// <summary>The position from 0,0, for maps and texts: far away it is only as fine as floats are there.</summary>
    public Vector2 InWorld => Origin + Position;

    public Vector3 Ahead => Vector3.Transform(Vector3.UnitX, Attitude);
    public Vector3 ToLeft => Vector3.Transform(Vector3.UnitY, Attitude);
    public Vector3 Up => Vector3.Transform(Vector3.UnitZ, Attitude);

    /// <summary>Radians. Only to show and to steer by: no force depends on them, since straight up they have no answer.</summary>
    public float Heading => MathF.Atan2(Ahead.Y, Ahead.X);
    public float NoseUp => MathF.Asin(Math.Clamp(Ahead.Z, -1, 1));
    /// <summary>1 to the left is a left turn: the left wing is down.</summary>
    public float BankLeft => MathF.Atan2(-ToLeft.Z, Up.Z);

    /// <summary>An attitude from a heading, a nose angle and a bank.</summary>
    public static Quaternion Facing(float heading, float noseUp = 0, float bankLeft = 0) => Quaternion.Normalize(
        Quaternion.CreateFromAxisAngle(Vector3.UnitZ, heading) * Quaternion.CreateFromAxisAngle(Vector3.UnitY, -noseUp) * Quaternion.CreateFromAxisAngle(Vector3.UnitX, -bankLeft));

    /// <summary>Between two steps, for a frame that falls there.</summary>
    public static PlaneState Between(PlaneState a, PlaneState b, float share) => b with
    {
        Position = Vector2.Lerp(a.Origin - b.Origin + a.Position, b.Position, share),
        Height = float.Lerp(a.Height, b.Height, share),
        Attitude = Quaternion.Slerp(a.Attitude, b.Attitude, share),
        Velocity = Vector3.Lerp(a.Velocity, b.Velocity, share),
        Elevator = float.Lerp(a.Elevator, b.Elevator, share),
        Aileron = float.Lerp(a.Aileron, b.Aileron, share),
        Rudder = float.Lerp(a.Rudder, b.Rudder, share),
        Flaps = float.Lerp(a.Flaps, b.Flaps, share),
    };
}

/// <summary>The air at the plane. Speed: through it, m/s. Attack: how far the nose points above the way through the air; Slip: how far that way comes from the right of the nose; radians.
/// Stalled: 0, the flow follows the wing, to 1, it has left it. Load: lift by weight.</summary>
public readonly record struct PlaneAir(float Speed, float Attack, float Slip, float Stalled, float Load);

/// <summary>A tire on the ground. Load: N. Slides: the tire gives all the grip it has. Sinks: how fast it came down in this step, m/s.</summary>
public readonly record struct PlaneWheel(Vector2 Position, float Height, CarPhysics.Surface Surface, float Load, bool Slides, float Sinks);
