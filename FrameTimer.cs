using System.Diagnostics;
using System.Runtime.InteropServices;

namespace CityCelTest;

/// <summary>Frame times of a few hundred frames, after some to warm up.</summary>
public sealed class FrameTimer(int warm, int measured)
{
    [DllImport("/System/Library/Frameworks/OpenGL.framework/OpenGL")] static extern void glFinish();
    [DllImport("opengl32.dll", EntryPoint = "glFinish")] static extern void WindowsFinish();
    /// <summary>Waits for the graphics card. A page can't.</summary>
    internal static void Finish()
    {
#if VULKAN
        return;          // spike of issue 105: no OpenGL to wait for, so measured frames end when the draws are handed over
#endif
#pragma warning disable CS0162
        if (OperatingSystem.IsWindows()) WindowsFinish();
        else if (!OperatingSystem.IsBrowser()) glFinish();
    }

    /// <summary>What a frame may draw at most, so that it stays under 8.3 ms, which is 120 frames per second. README.md says how a new place stays below it.</summary>
    public const int MostDraws = 700, MostTriangles = 10_000_000;

    public readonly int Length = warm + measured;
    readonly double[] _frame = new double[measured], _cpu = new double[measured];
    long _last, _allocated;
    double _draws, _triangles;
    int _mostDraws, _mostTriangles;

    /// <summary>Call right after drawing. start: when drawing began. Prints a line after the last frame.</summary>
    public void Frame(int n, string name, bool wait, long start, CelRenderer renderer)
    {
        int i = n - warm;
        long submitted = Stopwatch.GetTimestamp();
        if (wait) Finish();
        long now = Stopwatch.GetTimestamp();
        if (i == 0) (_allocated, _draws, _triangles, _mostDraws, _mostTriangles) = (GC.GetAllocatedBytesForCurrentThread(), 0, 0, 0, 0);
        if (i >= 0)
        {
            _frame[i] = Stopwatch.GetElapsedTime(_last, now).TotalMilliseconds;
            _cpu[i] = Stopwatch.GetElapsedTime(start, submitted).TotalMilliseconds;
            _draws += renderer.DrawCalls;
            _triangles += renderer.Triangles;
            (_mostDraws, _mostTriangles) = (Math.Max(_mostDraws, renderer.DrawCalls), Math.Max(_mostTriangles, renderer.Triangles));
        }
        _last = now;
        if (i != measured - 1) return;
        long bytes = GC.GetAllocatedBytesForCurrentThread() - _allocated;
        Array.Sort(_frame);
        Array.Sort(_cpu);
        Console.WriteLine($"{name}{(wait ? " + glFinish" : "")}: frame mean {_frame.Average():F2} ms, median {_frame[measured / 2]:F2} ms, worst 1% {_frame[measured * 99 / 100]:F2} ms, worst {_frame[^1]:F2} ms; "
            + $"cpu draw median {_cpu[measured / 2]:F2} ms; {_draws / measured:F0} draws, {_triangles / measured / 1e6:F1} M triangles; {bytes / measured} bytes a frame");
        if (_mostDraws <= MostDraws && _mostTriangles <= MostTriangles) return;
        Console.WriteLine($"  OVER THE BUDGET of {MostDraws} draws and {MostTriangles / 1e6:F0} M triangles: up to {_mostDraws} draws and {_mostTriangles / 1e6:F1} M triangles in a frame");
        Environment.ExitCode = 1;
    }
}
