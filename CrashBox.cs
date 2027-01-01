using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace CityCelTest;

/// <summary>
/// The window that tells a player where the files of a crash are, see CrashNote. SDL's own message box: a window of the system, which needs nothing of the game's drawing and
/// so also comes up when the graphics card is what failed. It takes the mouse, Tab, Enter (the first button) and Esc (Close), but no gamepad.
/// Never in a run without a window: Program.cs only gives it to Crash then.
/// </summary>
public static unsafe class CrashBox
{
    [StructLayout(LayoutKind.Sequential)]
    struct Button { public uint Flags; public int Id; public byte* Text; }

    [StructLayout(LayoutKind.Sequential)]
    struct Data { public uint Flags; public nint Window; public byte* Title, Message; public int Buttons; public Button* First; public nint Colors; }

    const uint Error = 0x10, Enter = 1, Esc = 2;

    /// <summary>SDL's window of the game, which the box then stays in front of. 0: there is none yet.</summary>
    public static Func<nint> Window = () => 0;

    public static void Show(CrashNote note)
    {
        try
        {
            nint sdl = 0;
            foreach (string file in OwnDraws.Sdl()) if (NativeLibrary.TryLoad(file, out sdl)) break;
            if (sdl == 0) return;
            note.Ask(n => Box(sdl, n), Open, text => Copy(sdl, text));
        }
        catch (Exception e) { Console.Error.WriteLine($"The window about the crash failed: {e.Message}"); }         // the files are written, and the error itself goes on
    }

    static int Box(nint sdl, CrashNote note)
    {
        if (!NativeLibrary.TryGetExport(sdl, "SDL_ShowMessageBox", out nint show)) return -1;
        var texts = new[] { CrashNote.Title, note.Text }.Concat(CrashNote.Buttons).Select(t => Marshal.StringToCoTaskMemUTF8(t)).ToArray();
        try
        {
            var buttons = stackalloc Button[CrashNote.Buttons.Length];
            for (int i = 0; i < CrashNote.Buttons.Length; i++)
                buttons[i] = new() { Flags = i == 0 ? Enter : i == CrashNote.Buttons.Length - 1 ? Esc : 0, Id = i, Text = (byte*)texts[2 + i] };
            var data = new Data { Flags = Error, Window = Window(), Title = (byte*)texts[0], Message = (byte*)texts[1], Buttons = CrashNote.Buttons.Length, First = buttons };
            int chosen = -1;
            return ((delegate* unmanaged[Cdecl]<Data*, int*, int>)show)(&data, &chosen) == 0 ? chosen : -1;
        }
        finally { foreach (nint t in texts) Marshal.FreeCoTaskMem(t); }
    }

    static void Open(string folder) => Process.Start(new ProcessStartInfo(folder) { UseShellExecute = true })?.Dispose();

    static void Copy(nint sdl, string text)
    {
        if (!NativeLibrary.TryGetExport(sdl, "SDL_SetClipboardText", out nint set)) return;
        nint utf8 = Marshal.StringToCoTaskMemUTF8(text);
        try { ((delegate* unmanaged[Cdecl]<byte*, int>)set)((byte*)utf8); }
        finally { Marshal.FreeCoTaskMem(utf8); }
    }
}
