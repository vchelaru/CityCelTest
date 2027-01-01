using System.Diagnostics;
using System.Globalization;
using CityGen;

namespace CityCelTest;

/// <summary>
/// Where the time of a jump goes, as one line for the recording of the session and, in a browser, for the console:
/// "jump to=Watase seconds=48.2 frames=1450 town=0.1/3/80 lanes=0.0/1/2 ground=41.0/1300/5200 fade=0.1/4/0 shown=1.9/2/0 work=Ground:2100,card:900".
/// Each part has its seconds, its frames and the milliseconds that the jump itself worked in them; the rest of a part went into the frames around that work.
/// "work" is there where one thread does everything, as in a browser: the milliseconds of all steps by what they made.
/// </summary>
sealed class JumpWatch
{
    readonly List<(string What, int Frames, double Wall, double Work)> _parts = [];
    readonly long _began = Stopwatch.GetTimestamp();
    long _last;
    /// <summary>Where the car goes, for the sign.</summary>
    public string To = "";
    /// <summary>What the jump is at. Its own steps say so.</summary>
    public string Part = "fade";

    public JumpWatch()
    {
        _last = _began;
        if (Beside.Alone) Beside.Sums = [];
    }

    public double Seconds => Stopwatch.GetElapsedTime(_began).TotalSeconds;

    /// <summary>After the jump's work of a frame, which began then.</summary>
    public void Frame(long began)
    {
        long now = Stopwatch.GetTimestamp();
        int i = _parts.FindIndex(p => p.What == Part);
        if (i < 0) { i = _parts.Count; _parts.Add((Part, 0, 0, 0)); }
        var p = _parts[i];
        _parts[i] = (Part, p.Frames + 1, p.Wall + Stopwatch.GetElapsedTime(_last, now).TotalSeconds, p.Work + Stopwatch.GetElapsedTime(began, now).TotalMilliseconds);
        _last = now;
    }

    /// <summary>The line, once the picture comes back. No step is counted from now on.</summary>
    public string End()
    {
        var sums = Beside.Sums;
        Beside.Sums = null;
        string work = sums is { Count: > 0 } ? " work=" + string.Join(',', sums.OrderByDescending(s => s.Value).Select(s => string.Create(CultureInfo.InvariantCulture, $"{s.Key.Replace(' ', '_')}:{s.Value:0}"))) : "";
        return string.Create(CultureInfo.InvariantCulture, $"jump to={(To == "" ? "-" : To.Replace(' ', '_'))} seconds={Seconds:0.0} frames={_parts.Sum(p => p.Frames)} ")
            + string.Join(' ', _parts.Select(p => string.Create(CultureInfo.InvariantCulture, $"{p.What}={p.Wall:0.0}/{p.Frames}/{p.Work:0}"))) + work;
    }
}
