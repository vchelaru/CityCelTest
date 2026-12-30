namespace CityCelTest;

/// <summary>How fast the free camera flies: slowly near the ground, and the faster the higher it is above it.</summary>
public sealed class FlySpeed
{
    const float Near = 9, Fast = 40 / 9f;       // m/s at the ground, and how many times that with Shift
    const float PerMeter = .3f;                 // m/s for each meter of height: 200 m/s at the clouds, two minutes across the land, and half a minute with Shift
    const float Top = 2000;                     // m: higher up it gets no faster, or going up would never end
    const float Lag = .7f;                      // s: over the edge of a cliff the ground is followed this slowly
    float? _ground;

    /// <summary>In m/s. ground: the height beneath the camera, or null where there is no land and the speed stays the same.</summary>
    public float At(float height, float? ground, bool fast, float seconds)
    {
        if (ground is { } g) _ground = _ground is { } last ? g + (last - g) * MathF.Exp(-seconds / Lag) : g;
        float above = PerMeter * Math.Clamp(height - (_ground ?? height), 0, Top);
        return MathF.Sqrt(Near * Near + above * above) * (fast ? Fast : 1);
    }
}
