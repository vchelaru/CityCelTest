using System.Diagnostics;
using System.Globalization;
using System.Runtime;
using CityGen;

namespace CityCelTest;

/// <summary>What a frame does, in this order. A part that comes twice, as in the mirror, counts together. Card: the wait for it, see FrameQueue.cs. Between: from one frame to the next.</summary>
enum FramePart { Input, Around, Physics, Hit, Dress, Upload, Fall, Others, Move, Setup, Mirror, Find, Shadows, Solids, Marks, Clouds, Sky, Puffs, Leaves, Shards, Lines, Rain, Finish, Hud, Present, Card, Between }

/// <summary>
/// Writes a line into the recording for every frame that somebody sees as a stutter, with where its time went. In all other frames it only reads the clock once
/// for each part, and a few counters of .NET. Without a recording it does nothing. No graphics.
/// </summary>
static class SlowFrames
{
    /// <summary>ms. In a longer frame a screen of 60 Hz missed at least one picture. It is also twice as long as usual: on a computer that is slow all the time only what sticks out is written.</summary>
    public const double Least = 30;

    static readonly double[] _parts = new double[Enum.GetValues<FramePart>().Length];
    static FrameTimes _times = new();
    static SessionLog? _log;
    /// <summary>Gets the lines when there is no recording, as in a browser: --cross prints them.</summary>
    public static Action<string>? Tells;
    static bool _on;
    static long _began, _last;
    static double _usual = 1000 / 60.0;
    static Counters _then;

    /// <summary>Since the start of the game. Own: of the thread that draws.</summary>
    readonly record struct Counters(TimeSpan Jit, TimeSpan Own, long Methods, long OwnMethods, TimeSpan Pause, TimeSpan Cpu)
    {
        public static Counters Now => new(JitInfo.GetCompilationTime(), JitInfo.GetCompilationTime(true), JitInfo.GetCompiledMethodCount(), JitInfo.GetCompiledMethodCount(true), GC.GetTotalPauseDuration(),
            OperatingSystem.IsBrowser() ? default : Environment.CpuUsage.TotalTime);
    }

    /// <summary>A frame begins, and the one before is over. The others: of the picture and the ride, for the line of every ten seconds.</summary>
    public static void Begin(SessionLog? log, float sharpness, int wide, int high, int drawnWide, int drawnHigh, RideWatch? ride = null)
    {
        if (log == null && Tells == null) { (_log, _on) = (null, false); return; }
        Did(FramePart.Between);
        var now = Counters.Now;
        if (_on && _log == log)
        {
            double ms = Stopwatch.GetElapsedTime(_began, _last).TotalMilliseconds;
            if (ms > Math.Max(Least, 2 * _usual)) Note(Text(ms, now));
            if (_times.Add(ms, _parts[(int)FramePart.Present], _parts[(int)FramePart.Card], sharpness, wide, high, drawnWide, drawnHigh) is { } line) Note(line + ride?.Line());
            _usual += (Math.Min(ms, 100) - _usual) * .02;
        }
        else (_times, _last) = (new(), Stopwatch.GetTimestamp());
        (_log, _on, _then, _began) = (log, true, now, _last);
        Array.Clear(_parts);

        void Note(string line) { if (log != null) log.Note(line); else Tells!(line); }
    }

    /// <summary>What was done since the last call belongs to this part.</summary>
    public static void Did(FramePart part)
    {
        if (!_on) return;
        long now = Stopwatch.GetTimestamp();
        _parts[(int)part] += Stopwatch.GetElapsedTime(_last, now).TotalMilliseconds;
        _last = now;
    }

    static string Text(double ms, in Counters now)
    {
        var parts = _parts.Select((took, i) => (Took: took, Name: ((FramePart)i).ToString().ToLowerInvariant())).Where(p => p.Took >= 1).OrderByDescending(p => p.Took)
            .Select(p => string.Create(CultureInfo.InvariantCulture, $"{p.Name}:{p.Took:0}"));
        TimeSpan own = now.Own - _then.Own, jit = now.Jit - _then.Jit;
        long ownMethods = now.OwnMethods - _then.OwnMethods, methods = now.Methods - _then.Methods;
        return string.Create(CultureInfo.InvariantCulture,
            $"slow ms={ms:0} usual={_usual:0} parts={string.Join(',', parts)} jit={own.TotalMilliseconds:0} methods={ownMethods} jitbeside={Math.Max((jit - own).TotalMilliseconds, 0):0} methodsbeside={methods - ownMethods} pause={(now.Pause - _then.Pause).TotalMilliseconds:0} cpu={(now.Cpu - _then.Cpu).TotalMilliseconds:0} beside={Beside.Since(_began)}");
    }
}
