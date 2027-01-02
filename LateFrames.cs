using System.Globalization;

namespace CityCelTest;

/// <summary>
/// Where the time went in the frames that the screen showed late, and that are too short for a line of their own (SlowFrames.Least): one line for each ten seconds that had any.
/// It reads no clock: the parts and the counters are those that SlowFrames has of every frame anyway.
/// </summary>
sealed class LateFrames
{
    /// <summary>A frame is late from so many pictures of the screen on, as "late" in the line "frames" counts it.</summary>
    public const double From = 1.5;
    const int Most = 4;

    readonly double[] _late = new double[Enum.GetValues<FramePart>().Length], _others = new double[Enum.GetValues<FramePart>().Length];
    double _lateMs, _othersMs, _pause, _jit;
    int _n, _rest, _paused, _compiled;

    /// <summary>After a frame that got no line "slow". screen: ms that the screen shows one picture for. parts: ms of each FramePart. pause: ms of the garbage collector in it. jit: ms that .NET compiled on the thread that draws.</summary>
    public void Add(double ms, double screen, ReadOnlySpan<double> parts, double pause, double jit)
    {
        bool late = ms >= From * screen;
        var sums = late ? _late : _others;
        for (int i = 0; i < sums.Length; i++) sums[i] += parts[i];
        if (!late) { _rest++; _othersMs += ms; return; }
        _n++;
        _lateMs += ms;
        (_pause, _jit) = (_pause + pause, _jit + jit);
        if (pause > 0) _paused++;
        if (jit > 0) _compiled++;
    }

    /// <summary>The line of what came since the last one, or null without a late frame. Begins anew.</summary>
    public string? Line()
    {
        string? line = null;
        if (_n > 0)
        {
            // the parts that the late frames spent the most more in than the others did
            var parts = _late.Select((sum, i) => (Late: sum / _n, Others: _rest == 0 ? 0 : _others[i] / _rest, Name: ((FramePart)i).ToString().ToLowerInvariant()))
                .Where(p => p.Late - p.Others >= .05).OrderByDescending(p => p.Late - p.Others).Take(Most)
                .Select(p => string.Create(CultureInfo.InvariantCulture, $"{p.Name}:{p.Late:0.0}/{p.Others:0.0}"));
            line = string.Create(CultureInfo.InvariantCulture,
                $"late frames={_n} others={_rest} ms={_lateMs / _n:0.0}/{(_rest == 0 ? 0 : _othersMs / _rest):0.0} parts={string.Join(',', parts)} pause={_pause:0.0} paused={_paused} jit={_jit:0.0} compiled={_compiled}");
        }
        Array.Clear(_late);
        Array.Clear(_others);
        (_lateMs, _othersMs, _pause, _jit, _n, _rest, _paused, _compiled) = (0, 0, 0, 0, 0, 0, 0, 0);
        return line;
    }
}
