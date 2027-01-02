using System.Numerics;
using CarPhysics;
using CityGen;

namespace CityCelTest;

/// <summary>
/// The eye behind the plane. CameraOrbit and World.Eye are for a car, for which every house is higher than it and the ground is close: for a plane they moved the eye by meters from one frame to the next, over roofs, between towers
/// and over mountains. This one wants to stay where it is. Only what reaches up to the plane counts: a house there brings the eye closer and higher, and a slope lifts it, both seen some time ahead and always gradually.
/// Trees count for nothing, as for the car. Rather than jump, the eye may pass through the corner of a house. No graphics.
/// </summary>
public sealed class PlaneCamera
{
    const float In = 4, Out = 2.5f;          // per second: how quickly it gives way, and goes back to where it wants to be
    const float Ahead = 1, Look = .1f;   // s that it looks ahead, in steps of so many
    const float Least = .42f;                // of its distance: right behind the tail. Where the plane is, it has room
    const float Higher = 6;                  // m that it would be higher over the very middle of the plane
    const float OverGround = 1.5f;           // m
    readonly List<(Plot Walls, float Eaves)> _near = new();
    float _share = 1, _shareSpeed, _lift, _liftSpeed;

    /// <summary>Of its distance, for tests.</summary>
    internal float Share => _share;

    /// <summary>m that a slope lifts it, for the recording.</summary>
    internal float Lift => _lift;

    /// <summary>What holds the eye, for the recording: "free", "house" or "ground".</summary>
    public string Held { get; private set; } = "free";

    /// <summary>at: the plane. height: of its wheels, as the camera takes it. velocity: of the plane. back: the way from it to the eye. slope: how steep it climbs. seconds: since the last time, or infinity when it was put somewhere.</summary>
    public void Turn(World near, Vector2 at, float height, Vector3 velocity, Vector2 back, float distance, float up, float slope, float seconds)
    {
        Vector2 flat = new(velocity.X, velocity.Y);
        near.Around(at, distance + World.Beside + flat.Length() * Ahead, _near);
        _near.RemoveAll(b => !near.Reaches(b.Walls, height + .5f + Math.Min(velocity.Z, 0) * Ahead));
        float free = 1, lift = 0;
        for (float t = 0; t < Ahead + .01f; t += Look)
        {
            var p = at + flat * t;
            if (_near.Count > 0) free = Math.Min(free, near.Sight(p, p + back * distance, World.Beside, _near));
            float z = height + velocity.Z * t + up - slope * distance;
            lift = Math.Max(lift, near.GroundAt(p + back * distance, z + 1).Height + OverGround - z);
        }
        Held = free < 1 ? "house" : lift > 0 ? "ground" : "free";
        free = Math.Max(free, Least);
        (_share, _shareSpeed) = CameraOrbit.Spring(_share, _shareSpeed, free, free < _share ? In : Out, seconds);
        (_lift, _liftSpeed) = CameraOrbit.Spring(_lift, _liftSpeed, lift, lift > _lift ? In : Out, seconds);
    }

    /// <summary>Moved: as World.Eye says it.</summary>
    public (Vector3 Eye, float Moved) Eye(Vector2 at, float height, Vector2 back, float distance, float up, float slope)
    {
        float far = distance * _share;
        return (new(at + back * far, height + up - slope * far + (1 - _share) * Higher + _lift), distance - far);
    }
}
