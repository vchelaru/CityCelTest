using System.Globalization;

namespace CityCelTest;

/// <summary>StripesDx SECONDS FOLDER [blt]: StripeRun on DirectX. With blt the window keeps the swap chain that MonoGame makes (it copies each picture to the desktop's compositor);
/// without, it gets one of the flip model, which hands the picture over and waits for the screen that the window is on. The rest is the game's DxWindow.cs.</summary>
static class StripesDx
{
    [STAThread]
    static void Main(string[] args)
    {
        DxWindow.Prepare(args.Contains("blt") ? ["--blt"] : []);
        using var run = new StripeRun(double.Parse(args[0], CultureInfo.InvariantCulture), args[1]);
        run.Run();
    }
}
