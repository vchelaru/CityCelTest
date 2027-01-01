namespace CityCelTest;

/// <summary>How high the driving camera looks, and how steep the ground is that it looks along. No graphics.</summary>
public sealed class CameraRise
{
    /// <summary>m that the camera is at most lower or higher than usual.</summary>
    public const float Behind = 1.5f;
    /// <summary>
    /// s. Wheels that touch nothing for less than this are a hop, and the car still moves as the hill did, so the camera goes on with it. On a fast descent the
    /// wheels were off the road in every seventh frame, and each of those left the camera 5 cm behind the car.
    /// </summary>
    public const float Hop = .25f;

    public float Z { get; private set; }
    public float Slope { get; private set; }
    float _uphill, _air;

    /// <summary>uphill: how steep the ground rises ahead of the car, or null in the air.</summary>
    public void Place(float height, float? uphill) => (Z, Slope, _uphill, _air) = (height, uphill ?? 0, uphill ?? 0, uphill == null ? Hop : 0);

    /// <summary>After a frame. height, speed: of the car.</summary>
    public void Follow(float height, float speed, float? uphill, float seconds)
    {
        _air = uphill == null ? _air + seconds : 0;
        _uphill = uphill ?? _uphill;
        float rises = _air < Hop ? _uphill : 0;
        Slope += (rises - Slope) * (1 - MathF.Exp(-3 * seconds));
        Z += rises * speed / MathF.Sqrt(1 + rises * rises) * seconds;          // up and down a hill with the car, without delay
        Z += (height - Z) * (1 - MathF.Exp(-4 * seconds));                    // slow, so that a curb kicks the car and not the picture
        Z = Math.Clamp(Z, height - Behind, height + Behind);                  // but a fast car that jumps stays in it
    }
}
