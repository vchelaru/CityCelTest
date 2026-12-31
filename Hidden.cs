using System.Runtime.InteropServices;
using Microsoft.Xna.Framework;

namespace CityCelTest;

/// <summary>Runs a game without showing its window, for pictures and measurements.</summary>
public static class Hidden
{
    [DllImport("libc")] static extern int setenv(string name, string value, int overwrite);

    /// <summary>Before the game is made: on a Mac, keeps it out of the Dock and leaves the keyboard where it is. On Windows, picks the faster graphics card.</summary>
    public static void Prepare()
    {
        // SDL reads this itself, and doesn't see what .NET's own Environment sets
        if (OperatingSystem.IsMacOS()) setenv("SDL_MAC_BACKGROUND_APP", "1", 1);
        // the graphics card that the game itself takes, see Program.cs: another one can hide what the player sees
        if (OperatingSystem.IsWindows()) NativeLibrary.TryLoad("nvapi64.dll", out _);
    }

    /// <summary>Game.Run would show the window; single frames don't.</summary>
    public static void Run(Game game, Func<bool> done)
    {
        game.InactiveSleepTime = TimeSpan.Zero;
        do game.RunOneFrame(); while (!done());
    }
}
