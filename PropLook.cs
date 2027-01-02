namespace CityCelTest;

/// <summary>
/// How a propeller is seen at the speed it turns at, as the eye sees a real one: blades while it stands or turns slowly, and more and more a see-through disc as it
/// speeds up. The two change into each other evenly. The speed comes from the throttle alone, which the other players are told, so everybody sees the same.
/// </summary>
public static class PropLook
{
    const float Idles = 9, Most = 30;                        // radians per second of the propeller as it is drawn: a real one only flickers
    const float BladesUntil = 4, DiscFrom = 34;              // radians per second. Slower, the blades are all there; faster, only the disc is
    const float DiscMost = .28f;                             // of what is behind the disc, how much it covers

    /// <summary>Radians per second of the propeller as it is drawn. Without gas it stands.</summary>
    public static float Turns(float throttle) => Idles * Math.Clamp(throttle * 10, 0, 1) + Most * Math.Clamp(throttle, 0, 1);

    /// <summary>How far the blades have given way to the disc at this speed, 0 to 1.</summary>
    public static float Blur(float turns) => Math.Clamp((MathF.Abs(turns) - BladesUntil) / (DiscFrom - BladesUntil), 0, 1);

    /// <summary>How much the blades cover of what is behind them, 1 to 0.</summary>
    public static float Blades(float turns) => 1 - Blur(turns);

    /// <summary>The same of the disc, 0 to DiscMost.</summary>
    public static float Disc(float turns) => DiscMost * Blur(turns);

    /// <summary>The streaks of the disc turn so much more slowly than the blades. A whole number: the two streaks are where they were after half a turn.</summary>
    public const int StreaksSlower = 32;

    /// <summary>How far the propeller has turned, kept small. Its blades and its streaks are where they were after so many radians.</summary>
    public static float Kept(float turned) => turned % (MathF.Tau * StreaksSlower);
}
