using System.Diagnostics;
using System.Globalization;
using System.Runtime;
using System.Runtime.InteropServices;
using CityGen;

namespace CityCelTest;

/// <summary>What a frame does, in this order. A part that comes twice, as with a picture for a menu, counts together. Loading: a turn of it, in place of all others. Jump: its work of a frame, see MapJump.cs. Card: the wait for it, see FrameQueue.cs. Between: from one frame to the next.</summary>
enum FramePart { Loading, Input, Jump, Around, Physics, Hit, Dress, Upload, Fall, Others, Move, Setup, Find, Shadows, Solids, Marks, Clouds, Sky, Puffs, Leaves, Shards, Lines, Rain, Finish, Hud, Present, Card, Between }

/// <summary>
/// Writes a line into the recording for every frame that somebody sees as a stutter, with where its time went. In all other frames it only reads the clock once
/// for each part, and a few counters of .NET. Without a recording it does nothing, unless somebody listens (Tells). No graphics.
/// Which frame this is and which part of it was finished last is also kept where a page can read it (At), for a frame that never returns: see index.html.
/// </summary>
static class SlowFrames
{
    /// <summary>ms. In a longer frame a screen of 60 Hz missed at least one picture. It is also twice as long as usual: on a computer that is slow all the time only what sticks out is written.</summary>
    public const double Least = 30;

    static readonly double[] _parts = new double[Enum.GetValues<FramePart>().Length];
    static FrameTimes _times = new();
    static LateFrames _late = new();
    /// <summary>ms that the screen shows one picture for: what "late" and "held" count against. The game sets it from ScreenFacts, and until then it is that of 60 Hz.</summary>
    public static double Screen = 1000 / 60.0;
    /// <summary>Whether the window has the focus, for "unfocused" in the line "frames". The game sets it before every frame.</summary>
    public static bool Focus = true;
    static SessionLog? _log;
    /// <summary>Gets the lines when there is no recording, as in a browser: --cross prints them.</summary>
    public static Action<string>? Tells;
    /// <summary>Whoever listens hears only of frames that took so many ms, and nothing else: a page writes those of a second to its console.</summary>
    public static double TellsFrom;
    static readonly nint _at = Marshal.AllocHGlobal(2 * sizeof(int));
    static SlowFrames() => Marshal.WriteInt64(_at, 0);
    static int _frames;
    /// <summary>The address of two numbers outside the memory that .NET moves: how many frames have begun, and the part of this one that was finished last, as its number plus 1. 0: none yet.</summary>
    public static nint At => _at;
    static bool _on;
    static long _began, _last;
    /// <summary>In ticks of Stopwatch. A test has a clock of its own, which no other program slows down.</summary>
    internal static Func<long> Clock = Stopwatch.GetTimestamp;
    static double _usual = 1000 / 60.0;
    static Counters _then;
    /// <summary>What the garbage collector counts. A test has counters of its own, which no other test moves.</summary>
    internal static Func<Garbage> Reads = Garbage.Read;

    /// <summary>Since the start of the game. Own: of the thread that draws.</summary>
    readonly record struct Counters(TimeSpan Jit, TimeSpan Own, long Methods, long OwnMethods, TimeSpan Pause, TimeSpan Cpu, Garbage Garbage)
    {
        public static Counters Now => new(JitInfo.GetCompilationTime(), JitInfo.GetCompilationTime(true), JitInfo.GetCompiledMethodCount(), JitInfo.GetCompiledMethodCount(true), GC.GetTotalPauseDuration(),
            OperatingSystem.IsBrowser() ? default : Environment.CpuUsage.TotalTime, Reads());
    }

    /// <summary>A frame begins, and the one before is over. The others: of the picture and the ride, for the line of every ten seconds.</summary>
    public static void Begin(SessionLog? log, float sharpness, int wide, int high, int drawnWide, int drawnHigh, RideWatch? ride = null)
    {
        Marshal.WriteInt32(_at, ++_frames);
        Marshal.WriteInt32(_at, sizeof(int), 0);
        if (log == null && Tells == null) { (_log, _on) = (null, false); return; }
        Did(FramePart.Between);
        var now = Counters.Now;
        if (_on && _log == log)
        {
            double ms = Stopwatch.GetElapsedTime(_began, _last).TotalMilliseconds;
            if (ms <= Math.Max(Least, 2 * _usual)) _late.Add(ms, Screen, _parts, (now.Pause - _then.Pause).TotalMilliseconds, (now.Own - _then.Own).TotalMilliseconds);
            else if (log != null || ms >= TellsFrom) Note(Text(ms, now));
            if (_times.Add(ms, _parts[(int)FramePart.Present], _parts[(int)FramePart.Card], sharpness, wide, high, drawnWide, drawnHigh, Screen, Focus, now.Garbage - _then.Garbage) is { } line)
            {
                string? late = _late.Line();
                if (log != null || TellsFrom == 0)
                {
                    Note(line + ride?.Line());
                    if (late != null) Note(late);
                }
            }
            _usual += (Math.Min(ms, 100) - _usual) * .02;
        }
        else (_times, _late, _last) = (new(), new(), Clock());
        (_log, _on, _then, _began) = (log, true, now, _last);
        Array.Clear(_parts);
        _longest = default;

        void Note(string line) { if (log != null) log.Note(line); else Tells!(line); }
    }

    static (string? What, float At, double Ms) _longest;

    /// <summary>
    /// One step of the work inside a part, begun at that tick of Clock. The longest of a frame is at the end of its line, as longest=Caster:8000 or longest=city@612:8000.
    /// A turn of loading is many steps, and in Firefox one of them took 8 s of the 10 after which it offers to end the page (#74). at: how far the loading was (of LoadingCity.All), or NaN.
    /// </summary>
    public static void Step(string what, float at, long began)
    {
        if (!_on) return;
        double ms = Stopwatch.GetElapsedTime(began, Clock()).TotalMilliseconds;
        if (ms > _longest.Ms) _longest = (what, at, ms);
    }

    /// <summary>What was done since the last call belongs to this part.</summary>
    public static void Did(FramePart part)
    {
        if (part != FramePart.Between) Marshal.WriteInt32(_at, sizeof(int), (int)part + 1);
        if (!_on) return;
        long now = Clock();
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
            $"slow ms={ms:0} usual={_usual:0} parts={string.Join(',', parts)} jit={own.TotalMilliseconds:0} methods={ownMethods} jitbeside={Math.Max((jit - own).TotalMilliseconds, 0):0} methodsbeside={methods - ownMethods} pause={(now.Pause - _then.Pause).TotalMilliseconds:0} gc={(now.Garbage - _then.Garbage).Runs} cpu={(now.Cpu - _then.Cpu).TotalMilliseconds:0} beside={Beside.Since(_began)}{(_longest.What == null ? "" : $" longest={_longest.What}{(float.IsNaN(_longest.At) ? "" : $"@{_longest.At:0}")}:{_longest.Ms:0}")}");
    }
}
