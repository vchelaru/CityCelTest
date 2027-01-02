using System.Globalization;
using System.Runtime.InteropServices;

namespace CityCelTest;

/// <summary>
/// What shows the picture, for a line at the start of a recording: a game that stutters on one computer only is judged against its screen and its graphics card.
/// hz: of the screen that the window is on, 0 if it doesn't say. Swap: what the driver does with a finished picture, as SDL_GL_GetSwapInterval says: 1 waits for the screen, 0 doesn't,
/// -1 waits unless the picture is late. Mode: window, borderless (a window without a frame, also one that fills the screen) or fullscreen (the screen is the game's alone).
/// Sleeps: ms that MonoGame sleeps in every frame while the window has no focus (InactiveSleepTime).
/// </summary>
public readonly record struct ScreenFacts(int Hz, int ScreenWide, int ScreenHigh, int Wide, int High, string Mode, bool Vsync, int? Swap, string? Card, string? Vendor, string? Driver, double Sleeps = 0)
{
    /// <summary>ms that the screen shows one picture for. A screen that doesn't say counts as one of 60 Hz.</summary>
    public double Period => 1000.0 / (Hz > 0 ? Hz : 60);

    /// <summary>The line. The names come last, because they have spaces.</summary>
    public string Line => string.Create(CultureInfo.InvariantCulture,
        $"screen hz={Hz} size={ScreenWide}x{ScreenHigh} window={Wide}x{High} mode={Mode} vsync={(Vsync ? "on" : "off")} swap={Swap?.ToString(CultureInfo.InvariantCulture) ?? "unknown"} sleeps={Sleeps:0.#} card=\"{Card}\" vendor=\"{Vendor}\" driver=\"{Driver}\"");

    /// <summary>From the flags of an SDL window.</summary>
    public static string ModeOf(uint flags) => (flags & DesktopFull) == DesktopFull ? "borderless" : (flags & Full) != 0 ? "fullscreen" : (flags & Borderless) != 0 ? "borderless" : "window";

    const uint Full = 1, DesktopFull = 0x1001, Borderless = 0x10;
    const uint VendorName = 0x1F00, Renderer = 0x1F01, Version = 0x1F02;

    [StructLayout(LayoutKind.Sequential)]
    struct DisplayMode { public uint Format; public int Wide, High, Hz; public nint Driver; }

    /// <summary>On the thread that draws, once there is a device. window: MonoGame's, which is SDL's. vsync: as the game asked for it. What SDL or the driver doesn't say stays 0 or empty.</summary>
    public static unsafe ScreenFacts Read(nint window, int wide, int high, bool vsync)
    {
        var facts = new ScreenFacts(0, 0, 0, wide, high, "unknown", vsync, null, null, null, null);
        if (OperatingSystem.IsBrowser()) return facts;
        nint sdl = 0;
        foreach (string file in OwnDraws.Sdl()) if (NativeLibrary.TryLoad(file, out sdl)) break;
        if (sdl == 0) return facts;
        if (NativeLibrary.TryGetExport(sdl, "SDL_GetWindowFlags", out nint flags)) facts = facts with { Mode = ModeOf(((delegate* unmanaged[Cdecl]<nint, uint>)flags)(window)) };
        if (NativeLibrary.TryGetExport(sdl, "SDL_GetWindowDisplayIndex", out nint index) && NativeLibrary.TryGetExport(sdl, "SDL_GetCurrentDisplayMode", out nint mode)
            && ((delegate* unmanaged[Cdecl]<nint, int>)index)(window) is >= 0 and int display)
        {
            DisplayMode now;
            if (((delegate* unmanaged[Cdecl]<int, DisplayMode*, int>)mode)(display, &now) == 0) facts = facts with { Hz = now.Hz, ScreenWide = now.Wide, ScreenHigh = now.High };
        }
        if (NativeLibrary.TryGetExport(sdl, "SDL_GL_GetSwapInterval", out nint swap)) facts = facts with { Swap = ((delegate* unmanaged[Cdecl]<int>)swap)() };
        if (NativeLibrary.TryGetExport(sdl, "SDL_GL_GetProcAddress", out nint find))
        {
            nint get;
            fixed (byte* name = "glGetString\0"u8) get = ((delegate* unmanaged[Cdecl]<byte*, nint>)find)(name);
            string? Said(uint what) => get == 0 ? null : Marshal.PtrToStringUTF8((nint)((delegate* unmanaged<uint, byte*>)get)(what))?.Replace('"', '\'');
            facts = facts with { Card = Said(Renderer), Vendor = Said(VendorName), Driver = Said(Version) };
        }
        return facts;
    }
}
