namespace CityCelTest;

/// <summary>Which of the frames that the game draws go into a video of 60 a second. No graphics.</summary>
public sealed class VideoClock
{
    public const int Rate = 60;
    const double Early = .25 / Rate;                 // in the middle between two frames at 120 a second, so that small delays never change which is taken
    const double Follow = .002 / Rate;

    double? _start;
    long _last = -1;

    /// <summary>The place in the video of a frame drawn at this time in seconds, or null when it isn't needed. A number that is left out had no frame in time.</summary>
    public long? Take(double time)
    {
        double start = _start ??= time;
        long number = (long)Math.Floor((time - start + Early) * Rate);
        if (number <= _last) return null;
        _last = number;
        // a screen's 120 a second are never exactly that: without this, every few minutes the taken frames would be one, two or three apart for a while
        _start = start + Math.Clamp(time - start - (double)number / Rate, -Follow, Follow);
        return number;
    }

    /// <summary>The largest size with the shape of the window that fits into the video, in its middle, for a window that was resized meanwhile.</summary>
    public static (int X, int Y, int Width, int Height) Fit(int width, int height, int videoWidth, int videoHeight)
    {
        if (width / 2 * 2 == videoWidth && height / 2 * 2 == videoHeight) return (0, 0, videoWidth, videoHeight);
        double scale = Math.Min((double)videoWidth / width, (double)videoHeight / height);
        int w = (int)Math.Round(width * scale), h = (int)Math.Round(height * scale);
        return ((videoWidth - w) / 2, (videoHeight - h) / 2, w, h);
    }
}
