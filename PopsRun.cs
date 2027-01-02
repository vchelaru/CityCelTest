using System.Runtime.InteropServices;
using Microsoft.Xna.Framework.Input;
using Flat = System.Numerics.Vector2;

namespace CityCelTest;

public sealed partial class CityGame
{
    /// <summary>
    /// A tool for issue 105, not for players: --pops SECONDS plays the real game by holding keys down, so that the same minute can be measured under different windows. It drives at
    /// about 40 km/h, steers left and right in turn, swings the camera with the arrow keys, backs up when it stands, and closes the game after SECONDS.
    /// --maximized, --full (the screen without a frame), --full-own (the screen is the game's alone) and --vsync-off choose how the picture is shown.
    /// </summary>
    internal sealed class PopsRun(CityGame game, double seconds)
    {
        double _now, _stuck, _back;
        Flat _was, _from;
        Flat? _last;
        int _frames, _active, _backs;
        double _path, _waited;

        public static PopsRun? From(CityGame game, string[] args) => Array.IndexOf(args, "--pops") is >= 0 and var i ? new(game, double.Parse(args[i + 1], System.Globalization.CultureInfo.InvariantCulture)) : null;

        /// <summary>The keys held in this frame.</summary>
        public Keys[] Step(double step)
        {
            var car = game._car.Latest;
            if (_now == 0)
            {
                if (Environment.GetCommandLineArgs().Contains("--maximized")) Sdl("SDL_MaximizeWindow");
                Hint();
                Sdl("SDL_RaiseWindow");
                _from = car.InWorld;
                if (!game.IsActive && (_waited += step) < 10) return [];           // the minute begins when the window has the keyboard
            }
            _now += step;
            _frames++;
            if (!game.IsActive && (int)_now != (int)(_now - step)) Sdl("SDL_RaiseWindow");          // once a second, when something else took the keyboard
            if (game.IsActive) _active++;
            if (_now > seconds)
            {
                Console.WriteLine(FormattableString.Invariant($"pops: {_frames} frames, {_active} with the keyboard, {_backs} times backed up, {_path:F0} m driven, ended {Flat.Distance(_from, car.InWorld):F0} m from the start"));
                game.Exit();
                return [];
            }
            _path += Flat.Distance(car.InWorld, _last ?? car.InWorld);
            _last = car.InWorld;
            if (Flat.Distance(car.InWorld, _was) > 2) (_was, _stuck) = (car.InWorld, 0);
            else _stuck += step;
            if (_stuck > 2 && _back <= 0) { (_back, _stuck) = (1.5, 0); _backs++; }
            var keys = new List<Keys>();
            if (_back > 0) { _back -= step; keys.Add(Keys.S); keys.Add(Keys.D); return [.. keys]; }
            if (car.Speed < 11) keys.Add(Keys.W);
            double t = _now % 16;
            if (t is > 5 and < 6.2) keys.Add(Keys.A);
            if (t is > 13 and < 14.2) keys.Add(Keys.D);
            if (t is > 1 and < 3) keys.Add(Keys.Right);
            if (t is > 8 and < 10) keys.Add(Keys.Left);
            return [.. keys];
        }

        /// <summary>Windows lets a program that was started in the background take the keyboard only when SDL insists.</summary>
        internal static unsafe void Hint()
        {
            foreach (string file in OwnDraws.Sdl())
                if (NativeLibrary.TryLoad(file, out nint sdl) && NativeLibrary.TryGetExport(sdl, "SDL_SetHint", out nint set))
                {
                    fixed (byte* name = "SDL_FORCE_RAISEWINDOW\0"u8, value = "1\0"u8) ((delegate* unmanaged[Cdecl]<byte*, byte*, int>)set)(name, value);
                    return;
                }
        }

        void Sdl(string call) => Sdl(game.Window.Handle, call);

        internal static unsafe void Sdl(nint window, string call)
        {
#if DX
            if (call == "SDL_RaiseWindow") DxWindow.Raise(window);          // issue 105: the window is one of Windows Forms there
            else if (call == "SDL_MaximizeWindow") DxWindow.Maximize(window);
            return;
#else
            foreach (string file in OwnDraws.Sdl())
                if (NativeLibrary.TryLoad(file, out nint sdl) && NativeLibrary.TryGetExport(sdl, call, out nint does)) { ((delegate* unmanaged[Cdecl]<nint, void>)does)(window); return; }
#endif
        }
    }

    PopsRun? _pops;
}
