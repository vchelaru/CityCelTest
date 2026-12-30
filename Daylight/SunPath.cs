using System.Numerics;

namespace Daylight;

/// <summary>
/// Where the sun is at an hour: +x is east, +y north, +z up. It runs around a tilted circle: up due east, highest due south at 12,
/// down due west, then quickly under the ground. The circle and the length of the day are the ones that put it at the place the
/// city was painted for at 14:00.
/// </summary>
public static class SunPath
{
    public static readonly Vector3 Painted = Vector3.Normalize(new Vector3(-.50f, -.62f, .75f));       // kit.SUN
    static readonly double Tilt = Math.Atan2(.62, .75), PaintedAngle = Math.Acos(.50 / Math.Sqrt(.50 * .50 + .62 * .62 + .75 * .75));
    static readonly double HalfDay = Math.PI / 2 / ((Math.PI / 2 - PaintedAngle) / 2);
    public static readonly double Rise = 12 - HalfDay, Set = 12 + HalfDay;

    const double Step = .005 * Math.PI / 180;                                // shadows stand still in between, so their edges don't swim
    const double Lowest = 10 * Math.PI / 180, Ease = 8 * Math.PI / 180;     // shadows get no longer than from this height

    /// <summary>0 at sunrise, half a turn at sunset, a full turn at the next sunrise.</summary>
    static double Angle(double hour) => hour >= Rise && hour <= Set ? (hour - Rise) / (Set - Rise) * Math.PI
        : Math.PI + ((hour - Set + 24) % 24) / (24 - Set + Rise) * Math.PI;

    static (double East, double North, double Up) At(double angle) => (Math.Cos(angle), -Math.Sin(angle) * Math.Sin(Tilt), Math.Sin(angle) * Math.Cos(Tilt));

    /// <summary>Where the disc stands in the sky.</summary>
    public static Vector3 Disc(double hour)
    {
        var (x, y, z) = At(Angle(hour));
        return new((float)x, (float)y, (float)z);
    }

    /// <summary>How large the disc is drawn, from its middle to its edge, in radians: larger when it is low. up: the height of its middle, as Disc has it.</summary>
    public static float Radius(float up) => (4.2f - 2 * Math.Clamp(up * 2, 0, 1)) * MathF.PI / 180;

    /// <summary>How far the two flat rings around it reach, in its radius.</summary>
    public const float Outer = 2.55f, Inner = 1.65f;

    /// <summary>Toward the topmost point of the disc, which is the last of it that goes behind a mountain.</summary>
    public static Vector3 Top(double hour)
    {
        var disc = Disc(hour);
        float height = MathF.Asin(disc.Z) + Radius(disc.Z), flat = MathF.Cos(height) / MathF.Sqrt(disc.X * disc.X + disc.Y * disc.Y);
        return new(disc.X * flat, disc.Y * flat, MathF.Sin(height));
    }

    /// <summary>Toward the light: with the disc, but never lower than 10 degrees, and in small steps.</summary>
    public static Vector3 Light(double hour)
    {
        double painted = Math.PI - PaintedAngle, steps = Math.Round((Angle(hour) - painted) / Step);
        if (steps == 0) return Painted;
        var (x, y, z) = At(painted + steps * Step);
        double height = Math.Asin(z), over = height - (Lowest - Ease);
        if (height < Lowest + Ease) height = Lowest + (over > 0 ? over * over / (4 * Ease) : 0);
        double flat = Math.Cos(height) / Math.Sqrt(x * x + y * y);
        return new((float)(x * flat), (float)(y * flat), (float)Math.Sin(height));
    }

    /// <summary>How much sunlight there is: 1, but fading to 0 in the last 25 minutes of the day and back in the first.</summary>
    public static float Strength(double hour)
    {
        float t = (float)Math.Clamp(Math.Min(hour - Rise, Set - hour) / (25 / 60.0), 0, 1);
        return t * t * (3 - 2 * t);
    }
}
