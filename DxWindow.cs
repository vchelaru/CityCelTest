#if DX
using System.Globalization;
using System.Reflection;
using System.Runtime.InteropServices;
using Microsoft.Xna.Framework.Graphics;

namespace CityCelTest;

/// <summary>Issue 105, the game on DirectX (MonoGame's WindowsDX), which Windows builds unless -p:DX=false is given: what the game's helpers ask SDL and OpenGL elsewhere is asked of Windows and of the swap chain here.
/// Tools/StripesDx uses it too.</summary>
static class DxWindow
{
    /// <summary>The window gets a swap chain of the flip model, which hands the picture over and waits for the screen that the window is on. --blt keeps the one that MonoGame makes,
    /// which copies each picture to the desktop's compositor.</summary>
    public static bool Flips;

    /// <summary>First of all in Program.cs.</summary>
    public static void Prepare(string[] args)
    {
        SetProcessDpiAwarenessContext(-4);          // per monitor, so that 2560 are 2560 px of the screen as under SDL
        Flips = !args.Contains("--blt");
    }

    /// <summary>Flip now, and again whenever MonoGame has made a swap chain of its own kind after a change of the window.</summary>
    public static void Flipped(GraphicsDevice device)
    {
        if (!Flips) return;
        Flip(device);
        device.DeviceReset += (_, _) =>
        {
            var chain = (SharpDX.DXGI.SwapChain)typeof(GraphicsDevice).GetField("_swapChain", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(device)!;
            if (chain.Description.SwapEffect != SharpDX.DXGI.SwapEffect.FlipDiscard) Flip(device);
        };
    }

    static readonly FieldInfo ContextIn = typeof(GraphicsDevice).GetField("_d3dContext", BindingFlags.NonPublic | BindingFlags.Instance)!, ViewIn = typeof(GraphicsDevice).GetField("_renderTargetView", BindingFlags.NonPublic | BindingFlags.Instance)!,
        DepthIn = typeof(GraphicsDevice).GetField("_depthStencilView", BindingFlags.NonPublic | BindingFlags.Instance)!;

    /// <summary>Before each picture. A swap chain of the flip model takes the window's picture out of the card's hands whenever one is handed over, and MonoGame, which
    /// knows no such chain, doesn't put it back: SetRenderTarget(null) does nothing when no other picture was drawn into since. Then Clear still colors the window,
    /// and everything drawn after it goes nowhere: a loading screen of one color, in every frame in which loading drew into no picture of its own.</summary>
    public static void Bound(GraphicsDevice device)
    {
        if (!Flips || device.RenderTargetCount != 0) return;
        ((SharpDX.Direct3D11.DeviceContext)ContextIn.GetValue(device)!).OutputMerger.SetTargets((SharpDX.Direct3D11.DepthStencilView?)DepthIn.GetValue(device), (SharpDX.Direct3D11.RenderTargetView?)ViewIn.GetValue(device));
    }

    /// <summary>Replaces MonoGame's swap chain by one of the flip model, once, before the first picture. MonoGame offers no setting for it, so this reaches into its fields.</summary>
    public static void Flip(GraphicsDevice device)
    {
        const BindingFlags inside = BindingFlags.NonPublic | BindingFlags.Instance;
        FieldInfo chainIn = typeof(GraphicsDevice).GetField("_swapChain", inside)!, viewIn = typeof(GraphicsDevice).GetField("_renderTargetView", inside)!;
        var d3d = (SharpDX.Direct3D11.Device)typeof(GraphicsDevice).GetField("_d3dDevice", inside)!.GetValue(device)!;
        var context = (SharpDX.Direct3D11.DeviceContext)typeof(GraphicsDevice).GetField("_d3dContext", inside)!.GetValue(device)!;
        var old = (SharpDX.DXGI.SwapChain)chainIn.GetValue(device)!;
        var description = old.Description;
        context.OutputMerger.SetRenderTargets((SharpDX.Direct3D11.RenderTargetView?)null);
        ((IDisposable)viewIn.GetValue(device)!).Dispose();
        old.Dispose();
        context.Flush();
        description.SwapEffect = SharpDX.DXGI.SwapEffect.FlipDiscard;
        description.BufferCount = 2;
        description.SampleDescription = new(1, 0);
        description.Flags = SharpDX.DXGI.SwapChainFlags.None;
        using var dxgi = d3d.QueryInterface<SharpDX.DXGI.Device>();
        using var adapter = dxgi.Adapter;
        using var factory = adapter.GetParent<SharpDX.DXGI.Factory>();
        var chain = new SharpDX.DXGI.SwapChain(factory, d3d, description);
        using var back = SharpDX.Direct3D11.Resource.FromSwapChain<SharpDX.Direct3D11.Texture2D>(chain, 0);
        chainIn.SetValue(device, chain);
        viewIn.SetValue(device, new SharpDX.Direct3D11.RenderTargetView(d3d, back));
        device.SetRenderTarget(null);
    }

    /// <summary>ScreenFacts.Read under DirectX: the screen that the window is on as Windows says it, and the card and swap chain in place of what OpenGL's driver says.
    /// swap: pictures of the screen that a finished one waits for, which is the vsync that was asked for.</summary>
    public static ScreenFacts Screen(nint window, GraphicsDevice device, int wide, int high, bool vsync)
    {
        var facts = new ScreenFacts(0, 0, 0, wide, high, "unknown", vsync, vsync ? 1 : 0, device.Adapter.Description, "DirectX 11", null);
        var monitor = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
        var mode = new DevMode { Size = (short)Marshal.SizeOf<DevMode>() };
        if (GetMonitorInfoW(MonitorFromWindow(window, 2), ref monitor) && EnumDisplaySettingsW(monitor.Device, -1, ref mode))
            facts = facts with { Hz = mode.Hz, ScreenWide = mode.Wide, ScreenHigh = mode.High };
        var p = device.PresentationParameters;
        bool framed = (GetWindowLongW(window, -16) & 0xC00000) == 0xC00000;          // WS_CAPTION
        try
        {
            var d = ((SharpDX.DXGI.SwapChain)typeof(GraphicsDevice).GetField("_swapChain", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(device)!).Description;
            facts = facts with { Mode = !d.IsWindowed ? "fullscreen" : framed ? "window" : "borderless", Driver = $"swap chain {d.SwapEffect}, {d.BufferCount} buffers" };
        }
        catch (Exception e) { facts = facts with { Driver = "swap chain unknown: " + e.Message.Replace('"', '\'') }; }
        return facts;
    }

    /// <summary>SDL_MaximizeWindow.</summary>
    public static void Maximize(nint window) => ShowWindow(window, 3);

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
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct MonitorInfo { public int Size; public Rect All, Work; public uint Flags; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Device; }
    /// <summary>DEVMODEW, of which only the size and the rate of the screen are read.</summary>
    [StructLayout(LayoutKind.Explicit, Size = 220, CharSet = CharSet.Unicode)]
    struct DevMode { [FieldOffset(68)] public short Size; [FieldOffset(172)] public int Wide; [FieldOffset(176)] public int High; [FieldOffset(184)] public int Hz; }

    [DllImport("user32")] static extern nint MonitorFromWindow(nint window, uint otherwise);
    [DllImport("user32", CharSet = CharSet.Unicode)] static extern bool GetMonitorInfoW(nint monitor, ref MonitorInfo info);
    [DllImport("user32", CharSet = CharSet.Unicode)] static extern bool EnumDisplaySettingsW(string device, int mode, ref DevMode found);
    [DllImport("user32")] static extern int GetWindowLongW(nint window, int what);
    [DllImport("user32")] static extern bool ShowWindow(nint window, int how);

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
    [DllImport("user32")] static extern bool SetProcessDpiAwarenessContext(nint context);
}
#endif
