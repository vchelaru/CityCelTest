using System.Diagnostics;
using System.Runtime.InteropServices;

namespace CityCelTest;

/// <summary>Frame times of a few hundred frames, after some to warm up.</summary>
public sealed class FrameTimer(int warm, int measured)
{
    [DllImport("/System/Library/Frameworks/OpenGL.framework/OpenGL")] internal static extern void glFinish();

    public readonly int Length = warm + measured;
    readonly double[] _frame = new double[measured], _cpu = new double[measured];
    long _last, _allocated;
    double _draws, _triangles;

    /// <summary>Call right after drawing. start: when drawing began. Prints a line after the last frame.</summary>
    public void Frame(int n, string name, bool wait, long start, CelRenderer renderer)
    {
        int i = n - warm;
        long submitted = Stopwatch.GetTimestamp();
        if (wait && !OperatingSystem.IsBrowser()) glFinish();
        long now = Stopwatch.GetTimestamp();
        if (i == 0) (_allocated, _draws, _triangles) = (GC.GetAllocatedBytesForCurrentThread(), 0, 0);
        if (i >= 0)
        {
            _frame[i] = Stopwatch.GetElapsedTime(_last, now).TotalMilliseconds;
            _cpu[i] = Stopwatch.GetElapsedTime(start, submitted).TotalMilliseconds;
            _draws += renderer.DrawCalls;
            _triangles += renderer.Triangles;
        }
        _last = now;
        if (i != measured - 1) return;
        long bytes = GC.GetAllocatedBytesForCurrentThread() - _allocated;
        Array.Sort(_frame);
        Array.Sort(_cpu);
        Console.WriteLine($"{name}{(wait ? " + glFinish" : "")}: frame median {_frame[measured / 2]:F2} ms, 95% {_frame[measured * 95 / 100]:F2} ms, worst {_frame[^1]:F2} ms; "
            + $"cpu draw median {_cpu[measured / 2]:F2} ms; {_draws / measured:F0} draws, {_triangles / measured / 1e6:F1} M triangles; {bytes / measured} bytes a frame");
    }
}
