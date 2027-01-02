using System.Runtime.CompilerServices;

namespace CityCelTest;

/// <summary>Spike of issue 105, what MonoGame's Vulkan doesn't take as OpenGL does.</summary>
static class VulkanSpike
{
#if VULKAN
    static readonly HashSet<string> Told = new();
#endif

    /// <summary>The length of a vertex or index buffer. Vulkan's allocator refuses a buffer of 0 bytes and the runtime then crashes (MGG_Vulkan.cpp, MGVK_BufferCreate), so an empty one gets 1 element. Each place is told once.</summary>
    public static int Some(int count, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
    {
#if VULKAN
        if (count > 0) return count;
        if (Told.Add(file + line)) Console.Error.WriteLine($"vulkan: empty buffer at {Path.GetFileName(file)}:{line}");
        return 1;
#else
        return count;          // OpenGL takes an empty one
#endif
    }
}
