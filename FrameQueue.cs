using System.Runtime.InteropServices;

namespace CityCelTest;

/// <summary>
/// Lets the graphics card fall one frame behind and no more. Without it, a card that is slower than the main thread takes up to 15 frames on credit, and then one frame waits 200 ms for all of them.
/// On Windows only: elsewhere it does nothing.
/// </summary>
public sealed class FrameQueue
{
    delegate IntPtr Fence(uint condition, uint flags);
    delegate uint Await(IntPtr fence, uint flags, ulong nanoseconds);
    delegate void Delete(IntPtr fence);
    [DllImport("opengl32.dll", CharSet = CharSet.Ansi)] static extern IntPtr wglGetProcAddress(string name);

    const uint Done = 0x9117, Flush = 1;
    const ulong Longest = 1_000_000_000;
    readonly Fence? _fence;
    readonly Await? _await;
    readonly Delete? _delete;
    IntPtr _last;                            // after the frame before

    /// <summary>For measurements.</summary>
    public bool Off { get; set; }

    /// <summary>On the thread that draws, once there is a device.</summary>
    public FrameQueue()
    {
        if (!OperatingSystem.IsWindows()) return;
        IntPtr fence = wglGetProcAddress("glFenceSync"), wait = wglGetProcAddress("glClientWaitSync"), delete = wglGetProcAddress("glDeleteSync");
        if (fence == 0 || wait == 0 || delete == 0) return;
        (_fence, _await, _delete) = (Marshal.GetDelegateForFunctionPointer<Fence>(fence), Marshal.GetDelegateForFunctionPointer<Await>(wait), Marshal.GetDelegateForFunctionPointer<Delete>(delete));
    }

    /// <summary>After a frame was handed over: waits until the one before it is drawn.</summary>
    public void Wait()
    {
        if (_fence == null) return;
        if (_last != 0)
        {
            if (!Off) _await!(_last, Flush, Longest);
            _delete!(_last);
        }
        _last = _fence(Done, 0);
    }
}
