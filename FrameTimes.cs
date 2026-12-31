using System.Diagnostics;

namespace CityCelTest;

/// <summary>How long the frames take while someone plays, for the recording: a line for each ten seconds. The mean and the worst count. A median hides frames that pile up.</summary>
public sealed class FrameTimes
{
    const double Each = 10_000;
    readonly double[] _ms = new double[4096];
    double _sum, _main, _shown, _waited;
    int _n;
    long _ended;

    /// <summary>After a frame. drawn: when all of it was sent, shown: when it was handed over, now: when the card had drawn the one before. Gives the line when it is time for one.</summary>
    public string? Add(long drawn, long shown, long now, float sharpness, int wide, int high)
    {
        long began = _ended;
        _ended = now;
        if (began == 0) return null;
        double Between(long a, long b) => Stopwatch.GetElapsedTime(a, b).TotalMilliseconds;
        double all = Between(began, now);
        _sum += _ms[_n++] = all;
        (_main, _shown, _waited) = (_main + Between(began, drawn), _shown + Between(drawn, shown), _waited + Between(shown, now));
        if (_sum < Each && _n < _ms.Length) return null;
        Array.Sort(_ms, 0, _n);
        var line = FormattableString.Invariant($"frames mean={_sum / _n:F1} worst1%={_ms[_n - 1 - _n / 100]:F1} longest={_ms[_n - 1]:F1} main={_main / _n:F1} shown={_shown / _n:F1} card={_waited / _n:F1} sharpness={sharpness} window={wide}x{high}");
        (_n, _sum, _main, _shown, _waited) = (0, 0, 0, 0, 0);
        return line;
    }
}
