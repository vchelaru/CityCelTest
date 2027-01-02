using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Xna.Framework;

namespace CityCelTest;

/// <summary>Runs a game without showing its window, for pictures and measurements.</summary>
public static class Hidden
{
    /// <summary>--hidden: a game as it is played, but without its window, for Tests/together.py.</summary>
    public static readonly bool Asked = Environment.GetCommandLineArgs().Contains("--hidden");

    [DllImport("libc")] static extern int setenv(string name, string value, int overwrite);

    /// <summary>Before the game is made: on a Mac, keeps it out of the Dock and leaves the keyboard where it is. On Windows, picks the faster graphics card.</summary>
    public static void Prepare()
    {
        // SDL reads this itself, and doesn't see what .NET's own Environment sets
        if (OperatingSystem.IsMacOS()) setenv("SDL_MAC_BACKGROUND_APP", "1", 1);
        // the graphics card that the game itself takes, see Program.cs: another one can hide what the player sees
        if (OperatingSystem.IsWindows()) NativeLibrary.TryLoad("nvapi64.dll", out _);
    }

    /// <summary>Run has begun: no window shows what is drawn. On Vulkan, Capture.ToScreen then draws into a picture of its own.</summary>
    public static bool Running;

    /// <summary>Game.Run would show the window; single frames don't.</summary>
    public static void Run(Game game, Func<bool> done)
    {
        game.InactiveSleepTime = TimeSpan.Zero;
        Running = true;
        do
        {
            long began = Stopwatch.GetTimestamp();
            game.RunOneFrame();
            if (Asked && 1000 / 60.0 - Stopwatch.GetElapsedTime(began).TotalMilliseconds is > 0 and var rest) Thread.Sleep(TimeSpan.FromMilliseconds(rest));      // no screen makes it wait
        }
        while (!done());
    }
}
