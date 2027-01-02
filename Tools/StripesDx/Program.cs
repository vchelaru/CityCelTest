using System.Globalization;
using System.Reflection;
using System.Runtime.InteropServices;
using Microsoft.Xna.Framework.Graphics;

namespace CityCelTest;

/// <summary>StripesDx SECONDS FOLDER [blt]: StripeRun on DirectX. With blt the window keeps the swap chain that MonoGame makes (it copies each picture to the desktop's compositor);
/// without, it gets one of the flip model, which hands the picture over and waits for the screen that the window is on. What the game's own helpers ask SDL and OpenGL is asked of Windows and of the swap chain here.</summary>
static class StripesDx
{
    [STAThread]
    static void Main(string[] args)
    {
        SetProcessDpiAwarenessContext(-4);          // per monitor, so that 2560 are 2560 px of the screen as under SDL
        Flips = !args.Contains("blt");
        using var run = new StripeRun(double.Parse(args[0], CultureInfo.InvariantCulture), args[1]);
        run.Run();
    }

    public static bool Flips;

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
