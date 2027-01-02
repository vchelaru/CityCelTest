using System.Runtime.InteropServices;
using CityCelTest;
using Microsoft.Xna.Framework;

// a laptop with two graphics cards gives a program the slow one, unless it has loaded NVIDIA's driver before its first window
if (OperatingSystem.IsWindows()) NativeLibrary.TryLoad("nvapi64.dll", out _);

#if DX
DxWindow.Prepare(args);
#endif

// the line of the loading screen, for Tests/published.py
if (args.Contains("--version")) { Console.WriteLine(Built.Line); return; }

if (args.Contains("--land"))
{
    // pictures of the land in land.txt, which isn't in the game yet: --land <folder> [names]
    Hidden.Prepare();
    using var views = new LandViews(args);
    Hidden.Run(views, () => views.Done);
    return;
}

// --pair: the first test, one car and one building. Otherwise the city.
if (Array.IndexOf(args, "--damage") is >= 0 and var at)      // pictures of damaged cars, into the folder that follows
{
    Hidden.Prepare();
    using var damage = new DamageRuns(args[at + 1], args[(at + 2)..]);
    Hidden.Run(damage, () => damage.Done);
    return;
}
if (Array.IndexOf(args, "--stripes") is >= 0 and var stripes)      // issue 105: striped ground under a car at a constant speed, see StripeRun.cs
{
    using var run = new StripeRun(double.Parse(args[stripes + 1], System.Globalization.CultureInfo.InvariantCulture), args[stripes + 2]);
    run.Run();
    return;
}
if (Array.IndexOf(args, "--plan") is >= 0 and var p) CityFiles.OtherPlan = Path.GetFullPath(args[p + 1]);      // another file in place of city.txt, as in citycli
// the city has no railway over the land yet, so that playing together with one is tested in the rail world of the tests
if (args.Contains("--together") && args.Contains("--rails")) (CityFiles.OtherPlan, CityFiles.OtherLand) = (Path.GetFullPath("Tests/rail_world.txt"), Path.GetFullPath("Tests/rail_world_land.txt"));
bool pair = args.Contains("--pair"), hidden = args.Contains("--shots") || args.Contains("--bench") || args.Contains("--costs") || args.Contains("--turns") || args.Contains("--memory") || args.Contains("--night-bench") || args.Contains("--sharpness-bench") || args.Contains("--night-drive") || args.Contains("--drive") || args.Contains("--cross") || args.Contains("--map") || args.Contains("--follow") || Hidden.Asked;
if (hidden) Hidden.Prepare();
else Crash.Tell = CrashBox.Show;                // a run without a window never shows one
Crash.OnPurpose = args.Contains("--crash");
Game? made = null;
SessionLog? Recording() => (made as CityGame)?.Session;
CrashBox.Window = () => made?.Window?.Handle ?? 0;
Crash.Watch(Recording);
try
{
    using Game game = made = pair ? new CelGame(args) : new CityGame(args);
    if (hidden) Hidden.Run(game, () => game is CelGame { Done: true } or CityGame { Done: true });
    else game.Run();
}
catch (Exception e) when (Crash.Write(e, Recording())) { Environment.Exit(1); }        // the player has been told, so the system has nothing to add
