using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CityCelTest;

/// <summary>
/// Automatic runs, for checking the real app without a person. --shots DIR saves the three views, a slow move and the many scene.
/// --bench measures the many scene with vsync off.
/// </summary>
public sealed class Capture
{
    static readonly (string Name, int View, bool Many, Vector3 Move)[] Shots =
    {
        ("close", 0, false, default), ("middle", 1, false, default), ("far", 2, false, default),
        ("many_close", 0, true, default), ("many_middle", 1, true, default), ("many_far", 2, true, default),
        ("move0", 0, false, default), ("move1", 0, false, new(.013f, .009f, 0)), ("move2", 0, false, new(.026f, .018f, 0)),
        ("farmove0", 2, true, default), ("farmove1", 2, true, new(.05f, .03f, 0)), ("farmove2", 2, true, new(.10f, .06f, 0)),
    };
    const int Warm = 200, Measured = 400;

    readonly string? _dir;
    public readonly bool Bench;
    public bool Active => Bench || _dir != null;
    readonly FrameTimer _timer = new(Warm, Measured);
    int _n = -1;

    public Capture(string[] args)
    {
        Bench = args.Contains("--bench");
        int i = Array.IndexOf(args, "--shots");
        if (i >= 0) Directory.CreateDirectory(_dir = args[i + 1]);
    }

    // The bench runs middle and far, each without and then with glFinish.
    public bool Next(out int view, out bool many, out Vector3 move)
    {
        _n++;
        (view, many, move) = (0, true, default);
        if (Bench)
        {
            int run = _n / (Warm + Measured);
            if (run > 3) return false;
            view = 1 + run / 2;
            move = new Vector3(_n % (Warm + Measured) * .01f, 0, 0);
            return true;
        }
        int shot = _n / 3;                                                // a few frames each, to let things settle
        if (shot >= Shots.Length) return false;
        (_, view, many, move) = Shots[shot];
        return true;
    }

    public void AfterDraw(GraphicsDevice device, CelRenderer renderer, long start)
    {
        if (Bench) Measure(renderer, start);
        else if (_dir != null && _n % 3 == 2 && _n / 3 < Shots.Length)
        {
            Save(device, Path.Combine(_dir, Shots[_n / 3].Name + ".png"));
            Console.WriteLine($"{Shots[_n / 3].Name}: {renderer.DrawCalls} draws, {renderer.Triangles} triangles");
        }
    }

    public static Color[] Pixels(GraphicsDevice device)
    {
        var data = new Color[device.PresentationParameters.BackBufferWidth * device.PresentationParameters.BackBufferHeight];
        device.GetBackBufferData(data);
        return data;
    }

    /// <summary>The picture as the window shows it: without its alpha, which isn't 1 everywhere, see MarkRoom in Cel.fx. A viewer would let its own white through.</summary>
    public static void Save(GraphicsDevice device, string path)
    {
        int w = device.PresentationParameters.BackBufferWidth, h = device.PresentationParameters.BackBufferHeight;
        var data = Array.ConvertAll(Pixels(device), c => new Color(c, 255));
        using var t = new Texture2D(device, w, h);
        t.SetData(data);
        using var f = File.Create(path);
        t.SaveAsPng(f, w, h);
    }

    void Measure(CelRenderer renderer, long start)
    {
        int run = _n / (Warm + Measured);
        if (run < 4) _timer.Frame(_n % (Warm + Measured), run < 2 ? "middle" : "far", run % 2 == 1, start, renderer);
    }
}
