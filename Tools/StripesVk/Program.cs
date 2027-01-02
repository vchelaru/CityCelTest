using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using Microsoft.Xna.Framework.Graphics;

namespace CityCelTest;

/// <summary>StripesVk SECONDS FOLDER: StripeRun on Vulkan. MonoGame's native runtime says nothing about its swap chain, so the line has what Windows says; the present mode is in the report of issue 105.</summary>
static class StripesVk
{
    static void Main(string[] args)
    {
        if (!OperatingSystem.IsWindows())
        {
            // not Windows: without a window, as Hidden.cs does it. The runtime has SDL2 linked in and makes its window hidden; only Game.Run shows it.
            setenv("SDL_MAC_BACKGROUND_APP", "1", 1);
            using var hidden = new StripeRun(double.Parse(args[0], CultureInfo.InvariantCulture), args[1]);
            hidden.InactiveSleepTime = TimeSpan.Zero;
            bool over = false;
            hidden.Exiting += (_, _) => over = true;
            while (!over) hidden.RunOneFrame();
            return;
        }
        SetProcessDpiAwarenessContext(-4);          // per monitor, so that 2560 are 2560 px of the screen
        using var run = new StripeRun(double.Parse(args[0], CultureInfo.InvariantCulture), args[1]);
        run.Run();
    }

    [DllImport("libc")] static extern int setenv(string name, string value, int overwrite);

    static nint Own()
    {
        using var process = Process.GetCurrentProcess();
        process.Refresh();
        return process.MainWindowHandle;
    }

    /// <summary>Gives the window the keyboard.</summary>
    public static void Raise()
    {
        if (!OperatingSystem.IsWindows()) return;
        nint window = Own();
        if (window == 0 || GetForegroundWindow() == window) return;
        uint front = GetWindowThreadProcessId(GetForegroundWindow(), out _), own = GetCurrentThreadId();
        AttachThreadInput(front, own, true);
        SetForegroundWindow(window);
        AttachThreadInput(front, own, false);
    }

    /// <summary>The line of ScreenFacts, from Windows.</summary>
    public static string Facts(GraphicsDevice device, bool vsync)
    {
        if (!OperatingSystem.IsWindows())
            return $"backend=vulkan hidden window={device.PresentationParameters.BackBufferWidth}x{device.PresentationParameters.BackBufferHeight} vsync={(vsync ? "on" : "off")} card=\"{device.Adapter.Description}\"";
        nint window = Own();
        if (window == 0) window = GetForegroundWindow();          // the run begins when the window has the keyboard
        nint dc = GetDC(window);
        int hz = GetDeviceCaps(dc, 116);
        ReleaseDC(window, dc);
        GetClientRect(window, out var client);
        GetWindowRect(window, out var at);
        var p = device.PresentationParameters;
        return string.Create(CultureInfo.InvariantCulture,
            $"backend=vulkan screen hz={hz} size={GetSystemMetrics(0)}x{GetSystemMetrics(1)} window={p.BackBufferWidth}x{p.BackBufferHeight} client={client.Right}x{client.Bottom} at={at.Left},{at.Top} mode=window vsync={(vsync ? "on" : "off")} card=\"{device.Adapter.Description}\"");
    }

    struct Rect { public int Left, Top, Right, Bottom; }

    [DllImport("user32")] static extern bool SetProcessDpiAwarenessContext(nint context);
    [DllImport("user32")] static extern nint GetForegroundWindow();
    [DllImport("user32")] static extern bool SetForegroundWindow(nint window);
    [DllImport("user32")] static extern uint GetWindowThreadProcessId(nint window, out uint process);
    [DllImport("user32")] static extern bool AttachThreadInput(uint from, uint to, bool attach);
    [DllImport("kernel32")] static extern uint GetCurrentThreadId();
    [DllImport("user32")] static extern nint GetDC(nint window);
    [DllImport("user32")] static extern int ReleaseDC(nint window, nint dc);
    [DllImport("gdi32")] static extern int GetDeviceCaps(nint dc, int what);
    [DllImport("user32")] static extern bool GetClientRect(nint window, out Rect rect);
    [DllImport("user32")] static extern bool GetWindowRect(nint window, out Rect rect);
    [DllImport("user32")] static extern int GetSystemMetrics(int what);
}
