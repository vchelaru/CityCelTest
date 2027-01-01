namespace Daylight;

/// <summary>
/// The hours that somebody who goes to sleep can wake up at: each of the next 24 full hours, so choice 1 is the next one and choice 24 the same hour a day later.
/// now: the hour on the clock, such as 14.5 for 14:30.
/// </summary>
public static class Sleep
{
    public const int Choices = 24;

    /// <summary>The hour on the clock at waking, 0 to 23.</summary>
    public static int Hour(double now, int choice) => ((int)Math.Floor(now) + choice) % 24;

    /// <summary>How many hours of sleep that is: more than 0, and 24 at most.</summary>
    public static double Lasts(double now, int choice) => Math.Floor(now) + choice - now;

    /// <summary>Midnight passes before waking.</summary>
    public static bool NextDay(double now, int choice) => Math.Floor(now) + choice >= 24;

    /// <summary>The choice that wakes at this hour of the clock.</summary>
    public static int Choice(double now, int hour) => ((hour - (int)Math.Floor(now) - 1) % 24 + 24) % 24 + 1;
}
