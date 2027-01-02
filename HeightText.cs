namespace CityCelTest;

/// <summary>What the dial of the plane shows of its height over the sea: a needle that goes around once in 500 m and keeps going, and four digits for all of it.</summary>
public static class HeightText
{
    public const float Around = 500;                                            // m

    /// <summary>Degrees clockwise from the top, 0 to 360. Below the sea it stays at 0, as the digits do.</summary>
    public static float Needle(float height) => height > 0 ? height % Around / Around * 360 : 0;

    /// <summary>The whole meters that the digits show, 0 to 9999. As on the counter of a car, a meter counts when it is full.</summary>
    public static int Shown(float height) => (int)Math.Clamp(height, 0, 9999);

    /// <summary>One digit of them. place: 0 for the thousands, 3 for the meters.</summary>
    public static int Digit(int shown, int place) => shown / (place switch { 0 => 1000, 1 => 100, 2 => 10, _ => 1 }) % 10;
}
