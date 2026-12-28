using System.Diagnostics;
using Microsoft.Xna.Framework.Graphics;

namespace CityCelTest;

/// <summary>
/// A drive through the big city at 120 frames per second, of which the middle is recorded like with V. Prints how long frames take without and with it.
/// quit: ends the game while it records. finish: waits for the graphics card in every frame, so that its work counts too.
/// </summary>
sealed class VideoRun(double seconds, bool quit, bool finish)
{
    const int Rate = 120, Warm = 2 * Rate, Around = 5 * Rate;
    readonly int _recorded = (int)(seconds * Rate);
    readonly List<double> _off = new(), _on = new(), _offApart = new(), _onApart = new();
    int _n = -1;
    long _due, _start, _last;

    public bool Next(CityGame game)
    {
        _n++;
        if (_n == 0) _due = Stopwatch.GetTimestamp();
        _due = Math.Max(_due + Stopwatch.Frequency / Rate, Stopwatch.GetTimestamp() - Stopwatch.Frequency / Rate);
        while (Stopwatch.GetTimestamp() is var now && now < _due)
            if (_due - now > Stopwatch.Frequency / 500) Thread.Sleep(1);
        _start = Stopwatch.GetTimestamp();
        CityRuns.UpTheAvenue(game, _n == 0, 1f / Rate);
        if (_n == Warm + Around) game.Video.Toggle(game.GraphicsDevice);
        if (_n == Warm + Around + _recorded)
        {
            if (quit) return false;
            game.Video.Toggle(game.GraphicsDevice);
        }
        if (_n < Warm + Around + _recorded + Around) return true;
        Print("without video", _off, _offApart);
        Print("with video", _on, _onApart);
        Console.WriteLine($"{game.Video.Last.Path}, {game.Video.Last.Repeated} frames repeated");
        return false;
    }

    public void AfterDraw(GraphicsDevice device)
    {
        if (finish) FrameTimer.glFinish();
        long now = Stopwatch.GetTimestamp();
        // one second after a change belongs to neither
        int i = _n - Warm - Around;
        bool on = i >= 0 && i < _recorded, off = _n >= Warm && i < 0 || i >= _recorded + Rate;
        if (on || off)
        {
            (on ? _on : _off).Add(Stopwatch.GetElapsedTime(_start, now).TotalMilliseconds);
            (on ? _onApart : _offApart).Add(Stopwatch.GetElapsedTime(_last, _start).TotalMilliseconds);
        }
        _last = _start;
    }

    static void Print(string name, List<double> ms, List<double> apart)
    {
        ms.Sort();
        apart.Sort();
        Console.WriteLine(FormattableString.Invariant($"{name}: frame median {ms[ms.Count / 2]:F2} ms, 95% {ms[ms.Count * 95 / 100]:F2} ms, worst {ms[^1]:F2} ms; from one to the next median {apart[apart.Count / 2]:F2} ms, worst {apart[^1]:F2} ms"));
    }
}
