using System.Runtime.InteropServices;

namespace CityCelTest;

/// <summary>
/// Lets the graphics card fall two frames behind and no more. Without it, a card that is slower than the main thread takes up to 15 frames on credit, and then one frame waits 200 ms for all of them.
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
    readonly Queue<IntPtr> _sent = new();    // one after each frame that the card may not have drawn yet

    /// <summary>So many frames may wait. More only for measurements.</summary>
    public int Most { get; set; } = 2;

    /// <summary>On the thread that draws, once there is a device.</summary>
    public FrameQueue()
    {
        if (!OperatingSystem.IsWindows()) return;
        IntPtr fence = wglGetProcAddress("glFenceSync"), wait = wglGetProcAddress("glClientWaitSync"), delete = wglGetProcAddress("glDeleteSync");
        if (fence == 0 || wait == 0 || delete == 0) return;
        (_fence, _await, _delete) = (Marshal.GetDelegateForFunctionPointer<Fence>(fence), Marshal.GetDelegateForFunctionPointer<Await>(wait), Marshal.GetDelegateForFunctionPointer<Delete>(delete));
    }

    /// <summary>After a frame was handed over: waits until no more than those are left.</summary>
    public void Wait()
    {
        if (_fence == null) return;
        _sent.Enqueue(_fence(Done, 0));
        while (_sent.Count > Most)
        {
            var oldest = _sent.Dequeue();
            _await!(oldest, Flush, Longest);
            _delete!(oldest);
        }
    }
}
