using System.Globalization;
using System.Reflection;
using System.Runtime.InteropServices;
using Microsoft.Xna.Framework.Graphics;

namespace CityCelTest;

/// <summary>StripesDx SECONDS FOLDER: StripeRun on DirectX. What the game's own helpers ask SDL and OpenGL is asked of Windows and of the swap chain here.</summary>
static class StripesDx
{
    [STAThread]
    static void Main(string[] args)
    {
        SetProcessDpiAwarenessContext(-4);          // per monitor, so that 2560 are 2560 px of the screen as under SDL
        using var run = new StripeRun(double.Parse(args[0], CultureInfo.InvariantCulture), args[1]);
        run.Run();
    }

    /// <summary>Gives the window the keyboard, as SDL_RaiseWindow with SDL_FORCE_RAISEWINDOW does.</summary>
    public static void Raise(nint window)
    {
        if (GetForegroundWindow() == window) return;
        uint front = GetWindowThreadProcessId(GetForegroundWindow(), out _), own = GetCurrentThreadId();
        AttachThreadInput(front, own, true);
        SetForegroundWindow(window);
        AttachThreadInput(front, own, false);
    }

    /// <summary>The line of ScreenFacts, with what the swap chain really is.</summary>
    public static string Facts(nint window, GraphicsDevice device, bool vsync)
    {
        nint dc = GetDC(window);
        int hz = GetDeviceCaps(dc, 116);
        ReleaseDC(window, dc);
        GetClientRect(window, out var client);
        string chain = "unknown";
        try
        {
            var field = typeof(GraphicsDevice).GetField("_swapChain", BindingFlags.NonPublic | BindingFlags.Instance);
            dynamic? swap = field?.GetValue(device);
            if (swap != null)
            {
                var d = swap.Description;
                chain = $"effect={d.SwapEffect} buffers={d.BufferCount} flags={d.Flags} windowed={d.IsWindowed} format={d.ModeDescription.Format} usage={d.Usage} type={((object)swap).GetType().FullName}";
            }
            else chain = "no _swapChain; fields: " + string.Join(" ", typeof(GraphicsDevice).GetFields(BindingFlags.NonPublic | BindingFlags.Instance).Select(f => f.Name).Where(n => n.Contains("wap", StringComparison.OrdinalIgnoreCase)));
        }
        catch (Exception e) { chain = "failed: " + e.Message; }
        var p = device.PresentationParameters;
        return string.Create(CultureInfo.InvariantCulture,
            $"backend=directx11 screen hz={hz} size={GetSystemMetrics(0)}x{GetSystemMetrics(1)} window={p.BackBufferWidth}x{p.BackBufferHeight} client={client.Right}x{client.Bottom} mode=window vsync={(vsync ? "on" : "off")} swapchain=[{chain}] card=\"{device.Adapter.Description}\"");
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
    [DllImport("user32")] static extern int GetSystemMetrics(int what);
}
