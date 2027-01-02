using System.Diagnostics;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CityCelTest;

/// <summary>
/// The start of the program in the recording, until a few seconds after the ring is gone, so that a report of a start that looked wrong answers itself.
/// "start phase=land ms=26800 frames=1490": a phase of loading, how long it took and how many pictures were drawn in it.
/// "shows what=loading bare=0 at=1200": what the window shows from 1.2 s after the program began: loading, title or game. bare=1: the window was read back and
/// had one color all over, which is a cover with nothing on it. It is read twice a second, a few pixels of it.
/// --slow-start 3: a tool for tests, the start stands still for 3 s as it does while another thread is busy, and the program ends when the start is over.
/// --start-shots FOLDER: each reading also as a picture there.
/// </summary>
sealed class StartWatch(Action<string> note)
{
    /// <summary>So long after the ring it still watches, and so long a cover may be bare: a fade.</summary>
    public const double After = 3, Fade = 1;
    const double Every = .5;
    static readonly string[] Args = Environment.GetCommandLineArgs();
    static readonly double Slow = Array.IndexOf(Args, "--slow-start") is >= 0 and var s ? double.Parse(Args[s + 1], System.Globalization.CultureInfo.InvariantCulture) : 0;
    static readonly string? Shots = Array.IndexOf(Args, "--start-shots") is >= 0 and var f ? Args[f + 1] : null;
    static readonly long Began = Stopwatch.GetTimestamp() - (long)((DateTime.Now - Process.GetCurrentProcess().StartTime).TotalSeconds * Stopwatch.Frequency);

    string? _phase, _shows;
    long _phaseBegan, _loaded;
    int _frames, _shot;
    double _read = double.MinValue;
    bool _bare;
    readonly Color[] _pixel = new Color[1];

    static double Now => Stopwatch.GetElapsedTime(Began).TotalSeconds;

    /// <summary>The test tool asks the start to stand still now.</summary>
    public bool Idle => Slow > 0 && _phaseBegan != 0 && Stopwatch.GetElapsedTime(_phaseBegan).TotalSeconds < Slow && _phase == First;
    const string First = "files";
    /// <summary>The start is over, and a run with --slow-start ends.</summary>
    public bool Over => _loaded != 0 && Stopwatch.GetElapsedTime(_loaded).TotalSeconds > After;
    public bool Ends => Slow > 0 && Over;

    /// <summary>Loading goes on with this phase. Null: it is done.</summary>
    public void Phase(string? name)
    {
        long now = Stopwatch.GetTimestamp();
        if (_phase != null) note($"start phase={_phase} ms={Stopwatch.GetElapsedTime(_phaseBegan, now).TotalMilliseconds:F0} frames={_frames}");
        (_phase, _phaseBegan, _frames) = (name, now, 0);
        if (name == null) _loaded = now;
    }

    /// <summary>A picture is finished and not yet handed over. what: loading, title or game.</summary>
    public void Drew(GraphicsDevice device, string what)
    {
        if (Over) return;
        _frames++;
        double now = Now;
        if (now - _read >= Every)
        {
            _read = now;
            _bare = Bare(device);
            if (Shots != null)
            {
                Directory.CreateDirectory(Shots);
                Capture.Save(device, Path.Combine(Shots, $"{_shot++:D3}_{(int)(1000 * now):D6}_{what}{(_bare ? "_bare" : "")}.png"));
            }
        }
        string shows = $"what={what} bare={(_bare ? 1 : 0)}";
        if (shows == _shows) return;
        note($"shows {_shows = shows} at={1000 * now:F0}");
    }

    /// <summary>A few pixels across the window, all of one color.</summary>
    bool Bare(GraphicsDevice device)
    {
#if VULKAN
        return false;                                                 // issue 105: reading the window there ends in a lost device, see Capture.cs
#else
        var size = device.PresentationParameters;
        Color? first = null;
        for (int y = 1; y < 6; y++)
            for (int x = 1; x < 8; x++)
            {
                device.GetBackBufferData(new Rectangle(x * size.BackBufferWidth / 8, y * size.BackBufferHeight / 6, 1, 1), _pixel, 0, 1);
                if ((first ??= _pixel[0]) != _pixel[0]) return false;
            }
        return true;
#endif
    }
}
